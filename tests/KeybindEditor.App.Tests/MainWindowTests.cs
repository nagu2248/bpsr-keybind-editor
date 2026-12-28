using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KeybindEditor.App.Input;
using KeybindEditor.App.ViewModels;
using KeybindEditor.Core;
using KeybindEditor.Core.GameFiles;
using KeybindEditor.Core.Tests;
using Xunit;

namespace KeybindEditor.App.Tests;

/// <summary>画面の操作から保存のファイルまでを通す。環境変数 <c>SCREENSHOT_DIR</c> があれば、途中の画面を PNG で書く。</summary>
public sealed class MainWindowTests : IDisposable
{
    private const int Play = 1;
    private const int TeamVoice = 65;
    private const int LB = 17;
    private const int RB = 18;

    private readonly string _root = Directory.CreateTempSubdirectory("keybind-editor-").FullName;
    private readonly string _file;
    private readonly FakeGamepad _gamepad = new();
    private readonly FakeGames _games = new();
    private bool _running;

    public MainWindowTests()
    {
        _file = Path.Combine(_root, "save", "StarASIA", "localsave", "Env1", "1_2", "localsave.bytes");
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        File.WriteAllBytes(_file, Fixture.LocalSaveWith(Fixture.EditedInGame));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [AvaloniaFact]
    public void ボタンを押して割り当て_適用して復元する()
    {
        var original = File.ReadAllBytes(_file);
        var window = Open();
        Shoot(window, "main");

        Select(window, "パーティボイス切替");
        Shoot(window, "row");
        Click(window, "入力して設定");
        Shoot(window, "capture");
        HoldAndPress(LB, RB);
        Shoot(window, "set");
        Assert.Equal("変更 1 件", Model(window).ChangeText);

        Click(window, "ゲームに適用");
        Shoot(window, "confirm");
        Click(window, "適用");
        Assert.Equal([new ProfileKey(InputDevice.Gamepad, RB, LB)], BindingSlots.Read(Saved().FindBindings(Play, TeamVoice)!, DeviceCategory.Gamepad)[0]);
        Shoot(window, "applied");
        Click(window, "閉じる");

        Click(window, "バックアップから復元");
        var restore = Assert.IsType<RestoreDialog>(Model(window).Dialog);
        restore.Selected = Assert.Single(restore.Backups);
        Shoot(window, "restore");
        Click(window, "復元");
        Assert.Equal(original, File.ReadAllBytes(_file));
        window.Close();
    }

    [AvaloniaFact]
    public void ゲームが設定を戻したら_プロファイルを適用し直せる()
    {
        var before = File.ReadAllBytes(_file);
        var window = Open();
        Select(window, "パーティボイス切替");
        Click(window, "入力して設定");
        HoldAndPress(LB, RB);
        Click(window, "ゲームに適用");
        Click(window, "適用");
        var applied = Saved().ToBytes();
        window.Close();

        File.WriteAllBytes(_file, Fixture.LocalSaveWith(Fixture.ShippedDefault));
        window = Open();
        Assert.NotNull(Model(window).ExternalChange);
        Shoot(window, "reapply");
        Click(window, "プロファイルを再適用");
        Click(window, "適用");
        Assert.Equal(applied, Saved().ToBytes());
        Assert.NotEqual(before, File.ReadAllBytes(_file));
        window.Close();
    }

    [AvaloniaFact]
    public void 起動中は適用できない()
    {
        _running = true;
        var window = Open();
        Select(window, "ジャンプ");
        Click(window, "解除");
        Assert.True(Model(window).ChangeCount > 0);
        Assert.False(Model(window).ApplyCommand.CanExecute(null));
        Shoot(window, "running");
        window.Close();
    }

    [AvaloniaFact]
    public void 適用しなかった編集は次の起動まで残る()
    {
        var window = Open();
        Select(window, "ジャンプ");
        Click(window, "解除");
        var count = Model(window).ChangeCount;
        window.Close();
        window = Open();
        Assert.Equal(count, Model(window).ChangeCount);
        Assert.Null(Model(window).ExternalChange);
        window.Close();
    }

    [AvaloniaFact]
    public void 向きのある操作にホイールとスティックの枠を足せる()
    {
        const int photo = 3, zoom = 63, wheel = 7, rightStick = 22;
        var window = Open();
        Model(window).IsGamepad = false;
        Select(window, "カメラのズームイン/アウト");
        Click(window, "ホイールの割り当てを追加");
        Shoot(window, "wheel");
        Model(window).IsGamepad = true;
        Select(window, "カメラのズームイン/アウト");
        Click(window, "解除");
        Click(window, "スティックの割り当てを追加");
        var stick = Assert.Single(Assert.Single(Assert.Single(Model(window).Editor!.Scenes).Slots).Keys);
        stick.Element = stick.Elements.Single(option => option.Element == rightStick);
        Settle();
        Shoot(window, "stick");
        Click(window, "ゲームに適用");
        Click(window, "適用");

        var saved = Saved().FindBindings(photo, zoom)!;
        var keyboard = BindingSlots.Read(saved, DeviceCategory.KeyboardMouse);
        Assert.Equal(2, keyboard.Count);
        Assert.Equal([new ProfileKey(InputDevice.Mouse, wheel, Axis: 2)], keyboard[1]);
        Assert.Equal([new ProfileKey(InputDevice.Gamepad, rightStick)], Assert.Single(BindingSlots.Read(saved, DeviceCategory.Gamepad)));
        window.Close();
    }

    [AvaloniaFact]
    public void 起動中に外で足されたプロファイルを選べて_消されても編集中のものは残る()
    {
        var window = Open();
        var model = Model(window);
        var original = model.SelectedProfile!;
        Select(window, "ジャンプ");
        Click(window, "解除");
        var count = model.ChangeCount;

        var profiles = new ProfileStore(Path.Combine(_root, "profile"));
        profiles.Save(profiles.Load(original) with { Name = "追加", Bindings = [] });
        model.PollProfiles();
        Settle();
        Assert.Contains("追加", model.ProfileNames);
        Assert.Equal((original, count), (model.SelectedProfile, model.ChangeCount));

        model.SelectedProfile = "追加";
        Settle();
        Assert.NotEqual(count, model.ChangeCount);

        profiles.Delete("追加");
        model.PollProfiles();
        Settle();
        Assert.Equal("追加", model.SelectedProfile);
        window.Close();
    }

    [AvaloniaFact]
    public void キーボードのキーを補助キーと一緒に押して割り当てる()
    {
        var window = Open();
        Model(window).IsGamepad = false;
        Select(window, "UI非表示");
        Click(window, "入力して設定");
        window.KeyPress(Key.LeftCtrl, RawInputModifiers.None, PhysicalKey.ControlLeft, null);
        window.KeyPress(Key.K, RawInputModifiers.Control, PhysicalKey.K, null);
        window.KeyRelease(Key.K, RawInputModifiers.Control, PhysicalKey.K, null);
        Settle();
        Assert.Contains("L Ctrl + K", new Descriptions(Fixture.Game.Catalog).Slots(Model(window).Editor!.Session.Slots(Play, 21, DeviceCategory.KeyboardMouse)));
        Shoot(window, "keyboard");
        window.Close();
    }

    [AvaloniaFact]
    public void ゲームが見つからなければ_選んだフォルダーから読み_次の起動でも使う()
    {
        _games.Folder = "選んだフォルダー";
        var window = Open();
        Assert.False(Model(window).HasAccount);
        Shoot(window, "no-game");

        Model(window).Files = new FakeFiles("ゲームの無いフォルダー");
        Click(window, "ゲームのフォルダーを選択");
        Assert.IsType<MessageDialog>(Model(window).Dialog);
        Click(window, "閉じる");

        Model(window).Files = new FakeFiles(_games.Folder);
        Click(window, "ゲームのフォルダーを選択");
        Select(window, "ジャンプ");
        window.Close();

        window = Open();
        Assert.True(Model(window).HasAccount);
        window.Close();
    }

    [AvaloniaFact]
    public void 更新の後にゲームを起動するまで適用できない()
    {
        var saved = InputConfiguration.Parse(Fixture.EditedInGame);
        saved.Version--;
        File.WriteAllBytes(_file, Fixture.LocalSaveWith(saved.ToBytes()));
        var window = Open();
        Select(window, "ジャンプ");
        Click(window, "解除");
        Assert.True(Model(window).ChangeCount > 0);
        Assert.False(Model(window).ApplyCommand.CanExecute(null));
        Shoot(window, "before-migration");
        window.Close();
    }

    [AvaloniaFact]
    public void 更新前のバックアップへ戻しても_プロファイルから利用者の変更が消えない()
    {
        var window = Open();
        Select(window, "パーティボイス切替");
        Click(window, "入力して設定");
        HoldAndPress(LB, RB);
        Click(window, "ゲームに適用");
        Click(window, "適用");
        Click(window, "閉じる");

        var updated = Fixture.Defaults();
        updated.Version++;
        _games.Data = new GameData(updated.ToBytes(), null);
        window.Close();
        window = Open();
        Click(window, "バックアップから復元");
        var restore = Assert.IsType<RestoreDialog>(Model(window).Dialog);
        restore.Selected = restore.Backups[0];
        Click(window, "復元");
        var profiles = new ProfileStore(Path.Combine(_root, "profile"));
        Assert.Contains(profiles.Load(Model(window).SelectedProfile!).Bindings, entry => entry is { SchemeId: Play, ActionId: 3 });
        window.Close();
    }

    [AvaloniaFact]
    public void 読めないプロファイルを選んでも_編集で上書きしない()
    {
        var window = Open();
        var original = Model(window).SelectedProfile!;
        var profiles = new ProfileStore(Path.Combine(_root, "profile"));
        profiles.Save(profiles.Load(original) with { Name = "新しい形式", SchemaVersion = Profile.CurrentSchemaVersion + 1 });
        var path = Path.Combine(_root, "profile", "profiles", "新しい形式.json");
        var before = File.ReadAllText(path);
        Model(window).PollProfiles();
        var box = window.GetVisualDescendants().OfType<ComboBox>().Single(candidate => candidate.SelectedItem as string == original);
        box.SelectedItem = "新しい形式";
        Settle();
        Assert.IsType<MessageDialog>(Model(window).Dialog);
        Click(window, "閉じる");
        Assert.Equal((original, original), (Model(window).SelectedProfile, box.SelectedItem));
        Select(window, "ジャンプ");
        Click(window, "解除");
        Assert.Equal(before, File.ReadAllText(path));
        window.Close();

        var state = profiles.LoadState();
        profiles.SaveState(state with { Accounts = state.Accounts.ToDictionary(entry => entry.Key, entry => entry.Value with { Profile = "新しい形式" }) });
        window = Open(expectsDialog: true);
        Click(window, "閉じる");
        Select(window, "ジャンプ");
        Click(window, "解除");
        Assert.Equal(before, File.ReadAllText(path));
        window.Close();
    }

    [AvaloniaFact]
    public void ほかの画面も描ける()
    {
        var window = Open();
        Model(window).IsButtonView = true;
        Shoot(window, "buttons");
        Model(window).IsGamepad = false;
        Shoot(window, "buttons-keyboard");
        Model(window).IsButtonView = false;
        Select(window, "移動");
        Shoot(window, "move");
        Model(window).IsGamepad = true;
        Select(window, "ソーシャルモード");
        Shoot(window, "split");
        Click(window, "設定");
        Shoot(window, "settings");
        Click(window, "閉じる");
        Click(window, "プロファイルの管理");
        Shoot(window, "profiles");
        window.Close();
    }

    [AvaloniaFact]
    public void 英語に切り替えると_開いている画面もすべて英語になり_次の起動でも英語()
    {
        var window = Open();
        Select(window, "ソーシャルモード");
        Click(window, "設定");
        window.GetVisualDescendants().OfType<ComboBox>().Single(box => box.SelectedItem is LanguageItem).SelectedIndex = 1;
        Settle();
        AssertEnglish(window, "言語", "マイ設定");
        Shoot(window, "en-settings");
        window.Close();

        File.WriteAllBytes(_file, Fixture.LocalSaveWith(Fixture.ShippedDefault));
        window = Open();
        AssertEnglish(window, "マイ設定");
        Shoot(window, "en-reapply");
        window.Close();
    }

    [AvaloniaFact]
    public void 英語の画面に日本語が残らない()
    {
        var window = Open(Language.English);
        foreach (var isGamepad in new[] { true, false })
        {
            Model(window).IsGamepad = isGamepad;
            var rows = Model(window).Rows;
            foreach (var row in rows.OfType<ActionRow>()) AssertEnglish(row.Label);
            foreach (var (_, first) in rows.Zip(rows.Skip(1)).Where(pair => pair.First is HeaderRow))
            {
                Model(window).SelectedRow = first;
                Settle();
                AssertEnglish(window);
            }
            Model(window).IsButtonView = true;
            foreach (var scene in Model(window).Scenes) AssertEnglish(scene.Name);
            Settle();
            AssertEnglish(window);
            Shoot(window, isGamepad ? "en-buttons" : "en-buttons-keyboard");
            Model(window).IsButtonView = false;
        }

        Model(window).IsGamepad = true;
        Select(window, "Team Voice Chat Switch");
        Click(window, "Record");
        Shoot(window, "en-capture");
        HoldAndPress(LB, RB);
        Select(window, "Jump");
        Click(window, "Unassign");
        Select(window, "Team Voice Chat Switch");
        AssertEnglish(window);
        Shoot(window, "en-main");
        Click(window, "Apply to game");
        AssertEnglish(window);
        Shoot(window, "en-confirm");
        Click(window, "Apply");
        AssertEnglish(window);
        Click(window, "Close");
        Click(window, "Restore backup");
        AssertEnglish(window);
        Click(window, "Cancel");
        Click(window, "Manage profiles");
        AssertEnglish(window);
        Shoot(window, "en-profiles");
        window.Close();
    }

    private static void AssertEnglish(Window window, params string[] except)
    {
        AssertEnglish(window.Title!);
        foreach (var text in window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text ?? ""))
        {
            AssertEnglish(except.Aggregate(text, (rest, word) => rest.Replace(word, "")));
        }
    }

    private static void AssertEnglish(string text) => Assert.DoesNotMatch(@"[\u3000-\u30FF\u4E00-\u9FFF\uFF00-\uFFEF]", text);

    private MainWindow Open(Language systemLanguage = Language.Japanese, bool expectsDialog = false)
    {
        var model = new MainViewModel(
            new SaveStore(Path.Combine(_root, "save"), Path.Combine(_root, "backup"), _ => _running),
            _games,
            new ProfileStore(Path.Combine(_root, "profile")),
            _gamepad,
            systemLanguage);
        Assert.Equal(expectsDialog, model.Dialog is not null);
        var window = new MainWindow(model);
        window.Show();
        Settle();
        return window;
    }

    private InputConfiguration Saved() => InputConfiguration.Parse(LocalSave.Parse(File.ReadAllBytes(_file))!.ConfigurationBytes);

    private static MainViewModel Model(Window window) => (MainViewModel)window.DataContext!;

    private static void Select(Window window, string label)
    {
        var model = Model(window);
        model.SelectedRow = model.Rows.OfType<ActionRow>().Single(row => row.Label == label);
        Settle();
    }

    private void HoldAndPress(int held, int pressed)
    {
        foreach (var state in new HashSet<int>[] { [], [held], [held, pressed], [held] })
        {
            _gamepad.State = state;
            _model.PollGamepad();
        }
        Settle();
    }

    private MainViewModel _model = null!;

    private void Click(Window window, string text)
    {
        _model = Model(window);
        var button = window.GetVisualDescendants().OfType<Button>().LastOrDefault(candidate =>
                candidate.IsEffectivelyVisible && (candidate.Content as string == text || (candidate.Content as TextBlock)?.Text == text))
            ?? throw new InvalidOperationException($"「{text}」が画面に無い");
        Assert.True(button.IsEffectivelyEnabled, $"「{text}」を押せない");
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Settle();
    }

    private static void Settle() => Dispatcher.UIThread.RunJobs();

    private static void Shoot(Window window, string name)
    {
        Settle();
        if (Environment.GetEnvironmentVariable("SCREENSHOT_DIR") is not { Length: > 0 } directory) return;
        Directory.CreateDirectory(directory);
        window.CaptureRenderedFrame()!.Save(Path.Combine(directory, name + ".png"));
    }

    /// <param name="folder">フォルダーを選ぶ画面で選ぶもの</param>
    private sealed class FakeFiles(string folder) : IFilePicker
    {
        public Task<string?> PickOpenAsync() => throw new NotSupportedException();
        public Task<string?> PickSaveAsync(string suggestedName) => throw new NotSupportedException();
        public Task<string?> PickFolderAsync() => Task.FromResult<string?>(folder);
    }

    private sealed class FakeGames : IGameSource
    {
        /// <summary>ゲームのあるフォルダー。null なら、選ばなくても見つかる。</summary>
        public string? Folder { get; set; }

        public GameData Data { get; set; } = Fixture.Game;

        public GameData? Read(string client, string? folder) => folder == Folder ? Data : null;
    }

    private sealed class FakeGamepad : IGamepad
    {
        public IReadOnlySet<int> State { get; set; } = new HashSet<int>();

        public IReadOnlySet<int>? Pressed() => State;
    }
}
