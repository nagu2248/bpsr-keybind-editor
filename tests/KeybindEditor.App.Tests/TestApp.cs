using Avalonia;
using Avalonia.Headless;
using KeybindEditor.App.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace KeybindEditor.App.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
