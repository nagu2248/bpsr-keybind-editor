using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KeybindEditor.App.Input;
using KeybindEditor.Core;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.App.ViewModels;

/// <summary>画面の上に重ねる小さな画面。</summary>
public abstract partial class DialogViewModel(MainViewModel owner) : ObservableObject
{
    protected MainViewModel Owner { get; } = owner;

    [RelayCommand]
    protected void Close() => Owner.Dialog = null;
}

public sealed class MessageDialog(MainViewModel owner, string title, string text) : DialogViewModel(owner)
{
    public string Title { get; } = title;
    public string Text { get; } = text;
}

public sealed partial class ConfirmDialog(MainViewModel owner, IReadOnlyList<string> changes, IReadOnlyList<string> warnings) : DialogViewModel(owner)
{
    public IReadOnlyList<string> Changes { get; } = changes;
    public IReadOnlyList<string> Warnings { get; } = warnings;

    [RelayCommand]
    private void Apply() => Owner.WriteToGame();
}

/// <summary>「入力して設定」。ゲームパッドは <see cref="Poll"/>、キーボードとマウスはウィンドウからの通知で読む。</summary>
public sealed partial class CaptureDialog(MainViewModel owner, DeviceCategory device, Action<Chord> assign) : DialogViewModel(owner)
{
    private readonly ChordCapture _capture = new();
    private IReadOnlySet<int> _pressed = new HashSet<int>();
    private bool _isReady;

    public bool IsGamepad { get; } = device == DeviceCategory.Gamepad;
    public string Title => IsGamepad
        ? Localize("割り当てるボタンを押してください", "Press a controller button")
        : Localize("割り当てるキーまたはマウスボタンを押してください", "Press a key or mouse button");

    [ObservableProperty]
    public partial IReadOnlyList<Token> Tokens { get; private set; } = [];

    [ObservableProperty]
    public partial string? Problem { get; private set; }

    public void Poll(IGamepad gamepad)
    {
        if (!IsGamepad) return;
        var pressed = gamepad.Pressed();
        Problem = pressed is null
            ? Localize("ゲームパッドが見つかりません。接続するか、一覧からボタンを選択してください。", "No controller found. Connect one, or choose a button from the list.")
            : null;
        if (pressed is null) return;
        // 開いた時点で押していたボタンは、離すまで数えない
        _isReady |= pressed.Count == 0;
        if (!_isReady) return;
        foreach (var element in pressed.Except(_pressed)) Press(InputDevice.Gamepad, element);
        foreach (var element in _pressed.Except(pressed)) Release(InputDevice.Gamepad, element);
        _pressed = pressed;
    }

    public void Press(InputDevice source, int? element)
    {
        if (element is { } value)
        {
            Problem = null;
            _capture.Press(source, value);
            Tokens = _capture.Pressed is { } chord ? Token.Of(chord, Owner.PlayStationLabels) : [];
        }
        else
        {
            Problem = Localize("このキーはゲームが対応していません。別のキーを押してください。", "The game does not support this key. Press another key.");
        }
    }

    public void Release(InputDevice source, int? element)
    {
        if (element is not { } value || _capture.Release(source, value) is not { } chord || Owner.Dialog != this) return;
        Close();
        // マウスのボタンは補助キーにできない（補助キーの番号はキーボードのキーとして読まれる）
        assign(chord);
    }
}

public sealed record BackupItem(Backup Backup)
{
    public string Label => Backup.CreatedAt.ToString("yyyy/MM/dd HH:mm:ss");
}

public sealed partial class RestoreDialog(MainViewModel owner, IReadOnlyList<Backup> backups) : DialogViewModel(owner)
{
    public IReadOnlyList<BackupItem> Backups { get; } = [.. backups.Select(backup => new BackupItem(backup))];
    public bool IsEmpty => Backups.Count == 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    public partial BackupItem? Selected { get; set; }

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private void Restore() => Owner.RestoreFrom(Selected!.Backup);

    private bool CanRestore() => Selected is not null && !Owner.IsGameRunning;
}

public sealed partial class ProfilesDialog : DialogViewModel
{
    private readonly ProfileStore _profiles;

    public ProfilesDialog(MainViewModel owner, ProfileStore profiles) : base(owner)
    {
        _profiles = profiles;
        Names = [.. profiles.Names()];
        Selected = owner.SelectedProfile;
    }

    public ObservableCollection<string> Names { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand), nameof(DeleteCommand), nameof(DuplicateCommand), nameof(ExportCommand))]
    public partial string? Selected { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand))]
    public partial string NewName { get; set; } = "";

    [ObservableProperty]
    public partial string? Problem { get; private set; }

    partial void OnSelectedChanged(string? value) => NewName = value ?? "";

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Duplicate() => Try(() => Add(_profiles.Load(Selected!)));

    [RelayCommand(CanExecute = nameof(CanRename))]
    private void Rename() => Try(() =>
    {
        var (before, after) = (Selected!, NewName);
        _profiles.Save(_profiles.Load(before) with { Name = after });
        // 大文字と小文字だけを変えた名前は、Windows では同じファイルになる
        if (!string.Equals(before, after, StringComparison.OrdinalIgnoreCase)) _profiles.Delete(before);
        Reload(after);
        Owner.OnProfileRenamed(before, after);
    });

    /// <summary>使っているプロファイルは消せない。</summary>
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete() => Try(() =>
    {
        _profiles.Delete(Selected!);
        Reload(Owner.SelectedProfile);
        Owner.OnProfilesChanged();
    });

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task Export()
    {
        if (Owner.Files is null || await Owner.Files.PickSaveAsync(Selected! + ".json") is not { } path) return;
        Try(() => File.WriteAllText(path, _profiles.Load(Selected!).ToJson()));
    }

    [RelayCommand]
    private async Task Import()
    {
        if (Owner.Files is null || await Owner.Files.PickOpenAsync() is not { } path) return;
        Try(() => Add(Profile.FromJson(File.ReadAllText(path))));
    }

    private void Add(Profile profile)
    {
        var name = _profiles.UnusedName(ProfileStore.IsValidName(profile.Name) ? profile.Name : Localize("インポート", "Imported"));
        _profiles.Save(profile with { Name = name });
        Reload(name);
        Owner.OnProfilesChanged();
    }

    private void Reload(string? selected)
    {
        Names.Clear();
        foreach (var name in _profiles.Names()) Names.Add(name);
        Selected = selected;
    }

    private void Try(Action action)
    {
        Problem = null;
        try
        {
            action();
        }
        catch (Exception error) when (MainViewModel.IsExpected(error))
        {
            Problem = error.Message;
        }
    }

    private bool HasSelection() => Selected is not null;
    private bool CanDelete() => Selected is not null && Selected != Owner.SelectedProfile;

    private bool CanRename() => Selected is not null && NewName != Selected && ProfileStore.IsValidName(NewName)
        && !Names.Any(name => name != Selected && string.Equals(name, NewName, StringComparison.OrdinalIgnoreCase));
}

public sealed record LanguageItem(Language Language, string Name);

public sealed class SettingsDialog(MainViewModel owner, EditSession session) : DialogViewModel(owner)
{
    public IReadOnlyList<LanguageItem> Languages { get; } = [new(Language.Japanese, "日本語"), new(Language.English, "English")];

    public LanguageItem? SelectedLanguage
    {
        get => Languages.Single(item => item.Language == Owner.Language);
        set
        {
            if (value is null) return;
            Owner.Language = value.Language;
            OnPropertyChanged(nameof(Links));
        }
    }

    public bool PlayStationLabels
    {
        get => Owner.PlayStationLabels;
        set => Owner.PlayStationLabels = value;
    }

    public IReadOnlyList<LinkItem> Links => [.. session.DefaultLinks.Select(group => new LinkItem(Owner, session, group.Id,
        $"{Descriptions.Device(group.Category == 2 ? DeviceCategory.Gamepad : DeviceCategory.KeyboardMouse)}: {new Descriptions(session.Catalog).Link(group)}"))];
}

public sealed class LinkItem(MainViewModel owner, EditSession session, int groupId, string label)
{
    public string Label { get; } = label;

    public bool IsLinked
    {
        get => session.IsLinked(groupId);
        set
        {
            session.SetLinked(groupId, value);
            owner.OnEdited();
        }
    }
}
