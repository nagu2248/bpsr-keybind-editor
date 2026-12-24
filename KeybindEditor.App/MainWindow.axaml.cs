using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KeybindEditor.App.Input;
using KeybindEditor.App.ViewModels;
using KeybindEditor.Core;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.App;

public sealed partial class MainWindow : Window, IFilePicker
{
    private static readonly TimeSpan GamepadInterval = TimeSpan.FromMilliseconds(15);
    private static readonly TimeSpan GameInterval = TimeSpan.FromSeconds(2);
    private static FilePickerFileType ProfileFile => new(Localize("プロファイル", "Profile")) { Patterns = ["*.json"] };

    private readonly MainViewModel _model;
    private readonly DispatcherTimer _gamepadTimer;
    private readonly DispatcherTimer _gameTimer;

    public MainWindow(MainViewModel model)
    {
        InitializeComponent();
        DataContext = _model = model;
        model.Files = this;
        _gamepadTimer = new DispatcherTimer(GamepadInterval, DispatcherPriority.Input, (_, _) => model.PollGamepad());
        _gameTimer = new DispatcherTimer(GameInterval, DispatcherPriority.Background, (_, _) =>
        {
            model.PollGame();
            model.PollProfiles();
        });
        AddHandler(KeyDownEvent, OnCaptureKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, OnCaptureKeyUp, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnCapturePointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnCapturePointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private CaptureDialog? KeyCapture => _model.Dialog is CaptureDialog { IsGamepad: false } capture ? capture : null;

    public async Task<string?> PickOpenAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = [ProfileFile] });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickSaveAsync(string suggestedName)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = suggestedName, FileTypeChoices = [ProfileFile] });
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickFolderAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions());
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    protected override void OnClosed(EventArgs e)
    {
        _gamepadTimer.Stop();
        _gameTimer.Stop();
        base.OnClosed(e);
    }

    // 決まる前のキーをボタンの操作や画面の移動に使わせない
    private void OnCaptureKeyDown(object? sender, KeyEventArgs e)
    {
        if (KeyCapture is not { } capture) return;
        capture.Press(InputDevice.Keyboard, KeyMap.KeyCode(e.Key));
        e.Handled = true;
    }

    private void OnCaptureKeyUp(object? sender, KeyEventArgs e)
    {
        if (KeyCapture is not { } capture) return;
        capture.Release(InputDevice.Keyboard, KeyMap.KeyCode(e.Key));
        e.Handled = true;
    }

    private void OnCapturePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (KeyCapture is not { } capture || !IsInCaptureArea(e)) return;
        capture.Press(InputDevice.Mouse, KeyMap.MouseButton(e.GetCurrentPoint(this).Properties.PointerUpdateKind));
        e.Handled = true;
    }

    private void OnCapturePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (KeyCapture is not { } capture || KeyMap.MouseButton(e.GetCurrentPoint(this).Properties.PointerUpdateKind) is not { } button) return;
        capture.Release(InputDevice.Mouse, button);
    }

    private static bool IsInCaptureArea(RoutedEventArgs e) =>
        e.Source is Visual source && source.GetSelfAndVisualAncestors().Any(visual => visual is Border { Name: "CaptureArea" });
}
