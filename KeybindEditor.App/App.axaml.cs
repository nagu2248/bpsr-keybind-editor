using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using KeybindEditor.App.Input;
using KeybindEditor.App.ViewModels;
using KeybindEditor.Core;
using KeybindEditor.Core.GameFiles;

namespace KeybindEditor.App;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow(new MainViewModel(
                SaveStore.ForCurrentUser(),
                new InstalledGames(SaveStore.CurrentUserSaveRoot),
                ProfileStore.ForCurrentUser(),
                new XInputGamepad(),
                SystemLanguage.Get()));
        base.OnFrameworkInitializationCompleted();
    }
}
