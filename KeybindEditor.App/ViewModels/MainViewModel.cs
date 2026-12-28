using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KeybindEditor.App.Input;
using KeybindEditor.Core;
using KeybindEditor.Core.GameFiles;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.App.ViewModels;

public interface IFilePicker
{
    Task<string?> PickOpenAsync();
    Task<string?> PickSaveAsync(string suggestedName);
    Task<string?> PickFolderAsync();
}

public sealed class AccountItem(SaveLocation location) : ObservableObject
{
    private readonly DateTime _savedAt = File.GetLastWriteTime(location.Path);

    public SaveLocation Location { get; } = location;
    public string Label => WithNote($"{Location.Client.Replace("Star", "")} / {Location.Account}", $"{Localize("最終更新", "last saved")} {_savedAt:MM/dd HH:mm}");
    public string Key => $"{Location.Client}/{Location.Environment}/{Location.Account}";

    internal void OnLanguageChanged() => OnPropertyChanged(nameof(Label));
}

/// <summary>ゲームの設定がプロファイルと違っていること。</summary>
internal sealed record ExternalDifference(string Profile, int Count);

public sealed partial class MainViewModel : ObservableObject
{
    private readonly SaveStore _saves;
    private readonly IGameSource _games;
    private readonly ProfileStore _profiles;
    private readonly IGamepad _gamepad;
    private AppState _state;
    private LoadedSave? _loaded;
    private GameData? _game;
    private EditSession? _session;
    private bool _isSwitching;

    public MainViewModel(SaveStore saves, IGameSource games, ProfileStore profiles, IGamepad gamepad, Language systemLanguage)
    {
        _saves = saves;
        _games = games;
        _profiles = profiles;
        _gamepad = gamepad;
        _state = profiles.LoadState();
        DisplayLanguage.Instance.Current = _state.Language ?? systemLanguage;
        Accounts = [.. saves.Discover().Select(location => new AccountItem(location))];
        ProfileNames = [.. profiles.Names()];
        SelectedAccount = Accounts.FirstOrDefault();
    }

    public IReadOnlyList<AccountItem> Accounts { get; }
    public bool HasAccount => _session is not null;
    public bool HasManyAccounts => Accounts.Count > 1;

    /// <summary>編集の画面を出せないときの案内。</summary>
    public string? EmptyMessage =>
        HasAccount ? null
        : Accounts.Count == 0 ? Localize(
            "キー設定のセーブデータが見つかりません。ゲーム内の設定画面でキー設定を 1 か所変更して保存し、ゲームを終了してから、このアプリを再起動してください。",
            "No saved key settings were found. Change one key in the in-game settings, save it, close the game, and then restart this app.")
        : NeedsGame ? Localize(
            "デフォルトのキー設定と操作名をゲームファイルから読み込めませんでした。ゲームを一度起動して終了してからこのアプリを再起動するか、ゲームのフォルダーを選択してください。",
            "The default key settings and action names could not be read from the game files. Start the game once, close it, and restart this app, or choose the game folder.")
        : Localize("このアカウントのキー設定を読み込めませんでした。", "The key settings of this account could not be read.");

    /// <summary>保存は読めたが、ゲームのファイルを読めていないか。</summary>
    public bool NeedsGame => _loaded is not null && _session is null;

    public ObservableCollection<string> ProfileNames { get; }

    /// <summary>ファイルを選ぶ画面。ウィンドウが渡す。</summary>
    public IFilePicker? Files { get; set; }

    [ObservableProperty]
    public partial AccountItem? SelectedAccount { get; set; }

    [ObservableProperty]
    public partial string? SelectedProfile { get; set; }

    [ObservableProperty]
    public partial bool IsGamepad { get; set; } = true;

    [ObservableProperty]
    public partial bool IsButtonView { get; set; }

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<ListRow> Rows { get; private set; } = [];

    [ObservableProperty]
    public partial ListRow? SelectedRow { get; set; }

    [ObservableProperty]
    public partial EditorViewModel? Editor { get; private set; }

    [ObservableProperty]
    public partial ButtonTable? Buttons { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<SceneItem> Scenes { get; private set; } = [];

    [ObservableProperty]
    public partial SceneItem? SelectedScene { get; set; }

    [ObservableProperty]
    public partial DialogViewModel? Dialog { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand), nameof(RevertCommand))]
    public partial int ChangeCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExternalChange))]
    private partial ExternalDifference? Difference { get; set; }

    public string? ExternalChange => Difference is not { } difference ? null : Localize(
        $"ゲームのキー設定がプロファイル「{difference.Profile}」と {difference.Count} 件異なります。ゲームのアップデート、またはゲーム内の設定画面で変更された可能性があります。",
        $"The game's key settings differ from the profile “{difference.Profile}” in {Count(difference.Count, "place")} (changed by a game update or in the in-game settings).");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Notice))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    public partial bool IsGameRunning { get; private set; }

    public string ChangeText => ChangeCount > 0
        ? Localize($"変更 {ChangeCount} 件", Count(ChangeCount, "change"))
        : Localize("変更なし", "No changes");

    public string? Notice =>
        _loaded is { IsWritable: false } ? Localize(
            "セーブデータがこのアプリの対応していない形式のため、閲覧のみ可能です。",
            "This app does not support the format of the save file, so you can only view it.")
        : IsGameRunning ? Localize("ゲームの起動中は適用できません。ゲームを終了してください。", "The game is running. Close it to apply changes.")
        : _session is { IsBeforeMigration: true } ? Localize(
            "アップデート後にゲームがまだ起動されていません。ゲームを一度起動して終了してから適用してください。",
            "The game has not been started since its update. Start it once and close it before applying.")
        : _session is { IsKnownVersion: false } ? Localize(
            "キー設定のバージョンが、インストールされているゲームと異なります。プロファイルに含まれない項目は変更されません。",
            "The key settings version differs from the installed game. Settings not in the profile stay as they are.")
        : _session is { Catalog.HasSettings: false } ? Localize(
            "操作名をゲームファイルから読み込めなかったため、内部名で表示しています。",
            "Action names could not be read from the game files, so internal names are shown.")
        : null;

    public bool PlayStationLabels
    {
        get => _state.PlayStationLabels;
        set
        {
            if (value == _state.PlayStationLabels) return;
            SaveState(_state with { PlayStationLabels = value });
            Refresh();
        }
    }

    public Language Language
    {
        get => DisplayLanguage.Instance.Current;
        set
        {
            if (value == Language) return;
            SaveState(_state with { Language = value });
            DisplayLanguage.Instance.Current = value;
            foreach (var account in Accounts) account.OnLanguageChanged();
            ShowScenes();
            RebuildRows();
            Refresh();
            OnPropertyChanged(nameof(ChangeText));
            OnPropertyChanged(nameof(Notice));
            OnPropertyChanged(nameof(ExternalChange));
            OnPropertyChanged(nameof(EmptyMessage));
        }
    }

    private DeviceCategory Device => IsGamepad ? DeviceCategory.Gamepad : DeviceCategory.KeyboardMouse;

    internal static bool IsExpected(Exception error) =>
        error is SaveFormatException or SaveRejectedException or GameDataException or IOException or UnauthorizedAccessException;

    /// <summary>ゲームの起動と、押して設定の入力を見る。ウィンドウが定期的に呼ぶ。</summary>
    public void PollGame() => IsGameRunning = _loaded is not null && _saves.IsGameRunning(_loaded.Location);

    /// <summary>アプリの外で足されたか消されたプロファイルを、選択肢に反映する。ウィンドウが定期的に呼ぶ。</summary>
    public void PollProfiles()
    {
        if (!ProfileChoices(SelectedProfile).SequenceEqual(ProfileNames)) OnProfilesChanged();
    }

    public void PollGamepad() => (Dialog as CaptureDialog)?.Poll(_gamepad);

    partial void OnSelectedAccountChanged(AccountItem? value)
    {
        if (value is null) return;
        Close();
        Try(() => Open(value));
        OnOpened();
    }

    partial void OnSelectedProfileChanged(string? oldValue, string? newValue)
    {
        if (_isSwitching || newValue is null || _session is null) return;
        if (!Try(() => _session.Load(_profiles.Load(newValue))))
        {
            // 読めなかったプロファイルを選んだままにすると、次の編集が今の設定でそのファイルを上書きする
            ShowProfiles(oldValue);
            return;
        }
        Try(() => Remember(newValue));
        Difference = null;
        Refresh();
    }

    partial void OnIsGamepadChanged(bool value)
    {
        RebuildRows();
        Refresh();
    }

    partial void OnIsButtonViewChanged(bool value) => Refresh();
    partial void OnSearchChanged(string value) => RebuildRows();
    partial void OnSelectedSceneChanged(SceneItem? value) => RefreshButtons();
    partial void OnChangeCountChanged(int value) => OnPropertyChanged(nameof(ChangeText));

    partial void OnSelectedRowChanged(ListRow? value)
    {
        if (value is ActionRow row && Editor?.ActionId != row.ActionId) ShowEditor(row.ActionId, isSplit: false);
    }

    private void Open(AccountItem account)
    {
        _loaded = _saves.Load(account.Location);
        _game = ReadGame(account.Location.Client);
        if (_game is null) return;
        _session = new EditSession(_loaded.Configuration, _game);
        var hash = ProfileStore.Hash(_session.Saved);
        Difference = null;
        if (_state.Accounts.TryGetValue(account.Key, out var known) && _profiles.Names().Contains(known.Profile)
            && Try(() => _session.Load(_profiles.Load(known.Profile))))
        {
            SwitchProfile(known.Profile);
            var count = CountChanges();
            if (count > 0 && hash != known.ConfigurationHash)
                Difference = new ExternalDifference(known.Profile, count);
            else SaveAccount(account, known.Profile, hash);
        }
        else
        {
            var name = _profiles.UnusedName(Localize("マイ設定", "My settings"));
            _profiles.Save(_session.ToProfile(name));
            OnProfilesChanged();
            SwitchProfile(name);
            SaveAccount(account, name, hash);
        }

        ShowScenes();
        PollGame();
        RebuildRows();
        Refresh();
    }

    /// <summary>前のアカウントの内容を残さない。読めなかったときに、別のアカウントの設定を編集させないため。</summary>
    private void Close()
    {
        _loaded = null;
        _game = null;
        _session = null;
        Difference = null;
        Editor = null;
        Rows = [];
        Buttons = null;
        ChangeCount = 0;
    }

    private void OnOpened()
    {
        OnPropertyChanged(nameof(HasAccount));
        OnPropertyChanged(nameof(NeedsGame));
        OnPropertyChanged(nameof(EmptyMessage));
        OnPropertyChanged(nameof(Notice));
        RestoreBackupCommand.NotifyCanExecuteChanged();
        ManageProfilesCommand.NotifyCanExecuteChanged();
        OpenSettingsCommand.NotifyCanExecuteChanged();
    }

    private GameData? ReadGame(string client) =>
        (_state.GameFolders.TryGetValue(client, out var folder) ? _games.Read(client, folder) : null) ?? _games.Read(client, null);

    [RelayCommand]
    private async Task PickGameFolder()
    {
        if (Files is null || SelectedAccount is not { } account || await Files.PickFolderAsync() is not { } folder) return;
        var client = account.Location.Client;
        Try(() =>
        {
            if (_games.Read(client, folder) is null) throw new GameDataException(Localize(
                $"このフォルダーにはゲーム（{client}）が見つかりません。", $"The game ({client}) was not found in this folder."));
            SaveState(_state with { GameFolders = new Dictionary<string, string>(_state.GameFolders) { [client] = folder } });
            Open(account);
        });
        OnOpened();
    }

    /// <summary>編集のたびに呼ぶ。プロファイルへ保存し、表示を更新する。</summary>
    internal void OnEdited(bool? isSplit = null)
    {
        Try(() => _profiles.Save(_session!.ToProfile(SelectedProfile!)));
        Refresh(isSplit);
    }

    internal void OnProfilesChanged() => ShowProfiles(SelectedProfile);

    private void ShowProfiles(string? selected)
    {
        _isSwitching = true;
        ProfileNames.Clear();
        foreach (var name in ProfileChoices(selected)) ProfileNames.Add(name);
        SelectedProfile = selected;
        _isSwitching = false;
    }

    /// <summary>使っているプロファイルは、ファイルを消されても残す。編集すれば保存し直される。</summary>
    private IReadOnlyList<string> ProfileChoices(string? selected)
    {
        var names = _profiles.Names();
        return selected is not null && !names.Contains(selected) ? [selected, .. names] : names;
    }

    internal void OnProfileRenamed(string before, string after)
    {
        SaveState(_state with
        {
            Accounts = _state.Accounts.ToDictionary(entry => entry.Key, entry => entry.Value.Profile == before ? entry.Value with { Profile = after } : entry.Value),
        });
        ShowProfiles(SelectedProfile == before ? after : SelectedProfile);
    }

    [RelayCommand(CanExecute = nameof(CanApply))]
    private void Apply()
    {
        var descriptions = new Descriptions(_game!.Catalog, PlayStationLabels);
        Dialog = new ConfirmDialog(this,
            descriptions.Changes(_session!.Saved, _session.Changes),
            [.. _session.NewFindings.Select(descriptions.Finding).Distinct()]);
    }

    private bool CanApply() => ChangeCount > 0 && !IsGameRunning && _loaded is { IsWritable: true } && !_session!.IsBeforeMigration;

    internal void WriteToGame()
    {
        Dialog = null;
        Try(() =>
        {
            _saves.Write(_loaded!, _session!.Current);
            Reopen();
            Dialog = new MessageDialog(this, Localize("適用しました", "Applied"), Localize(
                "次回のゲーム起動時に反映されます。「バックアップから復元」で元の設定に戻せます。",
                "The changes take effect the next time you start the game. You can return to the previous settings with “Restore backup”."));
        });
    }

    /// <summary>ゲームの今の設定に合わせ、プロファイルもその内容にする。</summary>
    [RelayCommand(CanExecute = nameof(HasChanges))]
    private void Revert()
    {
        _session!.Revert();
        Difference = null;
        Remember(SelectedProfile!);
        OnEdited();
    }

    private bool HasChanges() => ChangeCount > 0;

    [RelayCommand(CanExecute = nameof(HasAccount))]
    private void RestoreBackup() => Dialog = new RestoreDialog(this, _saves.Backups(_loaded!.Location));

    internal void RestoreFrom(Backup backup)
    {
        Dialog = null;
        Try(() =>
        {
            _saves.Restore(_loaded!.Location, backup);
            _loaded = _saves.Load(_loaded.Location);
            _session = new EditSession(_loaded.Configuration, _game!, _session!.ToProfile(SelectedProfile!));
            Remember(SelectedProfile!);
            Editor = null;
            OnEdited();
            Dialog = new MessageDialog(this, Localize("復元しました", "Restored"), Localize(
                "復元した設定をプロファイルにも反映しました。", "The profile now matches the restored settings."));
        });
    }

    [RelayCommand(CanExecute = nameof(HasAccount))]
    private void ManageProfiles() => Dialog = new ProfilesDialog(this, _profiles);

    [RelayCommand(CanExecute = nameof(HasAccount))]
    private void OpenSettings() => Dialog = new SettingsDialog(this, _session!);

    private void Reopen()
    {
        _loaded = _saves.Load(_loaded!.Location);
        var profile = _session!.ToProfile(SelectedProfile!);
        _session = new EditSession(_loaded.Configuration, _game!);
        _session.Load(profile);
        Difference = null;
        Remember(SelectedProfile!);
        Refresh();
    }

    private void SwitchProfile(string name)
    {
        _isSwitching = true;
        SelectedProfile = name;
        _isSwitching = false;
    }

    private void Remember(string profile) => SaveAccount(SelectedAccount!, profile, ProfileStore.Hash(_session!.Saved));

    private void SaveAccount(AccountItem account, string profile, string hash) =>
        SaveState(_state with { Accounts = new Dictionary<string, AccountState>(_state.Accounts) { [account.Key] = new AccountState(profile, hash) } });

    private void SaveState(AppState state)
    {
        _state = state;
        _profiles.SaveState(state);
    }

    private void ShowScenes()
    {
        var selected = SelectedScene?.SchemeId;
        Scenes = [.. (_session?.Current.ControlSchemes ?? []).Select(scheme => new SceneItem(scheme.Id, Descriptions.Scene(scheme.Id)))];
        SelectedScene = Scenes.FirstOrDefault(scene => scene.SchemeId == selected) ?? Scenes.FirstOrDefault();
    }

    private void RebuildRows()
    {
        if (_session is null) return;
        var selected = Editor?.ActionId;
        List<ListRow> rows = [];
        foreach (var (category, actionIds) in ActionCategories.Of(_session.Current))
        {
            var actions = actionIds
                .Select(id => new ActionRow(id, _session.Catalog.ActionLabel(id, _session.SchemesOf(id)[0])))
                .Where(row => row.Label.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (actions.Count == 0) continue;
            rows.Add(new HeaderRow(category));
            rows.AddRange(actions);
        }
        Rows = rows;
        RefreshRows();
        SelectedRow = rows.OfType<ActionRow>().FirstOrDefault(row => row.ActionId == selected);
    }

    private void Refresh(bool? isSplit = null)
    {
        if (_session is null) return;
        RefreshRows();
        RefreshButtons();
        ChangeCount = CountChanges();
        if (ChangeCount == 0) Difference = null;
        if (Editor is { } editor) ShowEditor(editor.ActionId, isSplit ?? editor.IsSplit);
    }

    private void RefreshRows()
    {
        var changed = _session!.Changes.Bindings.Where(entry => entry.Device == Device).Select(entry => entry.ActionId).ToHashSet();
        foreach (var row in Rows.OfType<ActionRow>()) row.Refresh(_session, Device, changed, PlayStationLabels);
    }

    private void RefreshButtons() =>
        Buttons = IsButtonView && _session is not null && SelectedScene is { } scene
            ? new ButtonTable(_session, scene.SchemeId, Device, PlayStationLabels, id => ShowEditor(id, isSplit: false))
            : null;

    private void ShowEditor(int actionId, bool isSplit)
    {
        Editor = new EditorViewModel(this, _session!, actionId, Device, isSplit);
        SelectedRow = Rows.OfType<ActionRow>().FirstOrDefault(row => row.ActionId == actionId);
    }

    private static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    private int CountChanges() => new Descriptions(_game!.Catalog).Changes(_session!.Saved, _session.Changes).Count;

    /// <returns>最後まで実行できたか。</returns>
    private bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception error) when (IsExpected(error))
        {
            Dialog = new MessageDialog(this, Localize("エラー", "Error"), error.Message);
            return false;
        }
    }
}
