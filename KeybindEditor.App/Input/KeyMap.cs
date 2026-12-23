using Avalonia.Input;

namespace KeybindEditor.App.Input;

/// <summary>ウィンドウのキーとマウスのボタンを、ゲームの番号（<c>KeyCode</c>・<c>MouseElement</c>）へ直す。</summary>
public static class KeyMap
{
    private static readonly Dictionary<Key, int> Named = new()
    {
        [Key.Up] = 273,
        [Key.Down] = 274,
        [Key.Right] = 275,
        [Key.Left] = 276,
        [Key.LeftShift] = 304,
        [Key.RightShift] = 303,
        [Key.LeftCtrl] = 306,
        [Key.RightCtrl] = 305,
        [Key.LeftAlt] = 308,
        [Key.RightAlt] = 307,
        [Key.Space] = 32,
        [Key.Escape] = 27,
        [Key.Tab] = 9,
        [Key.Enter] = 13,
        [Key.OemTilde] = 96,
        [Key.OemComma] = 44,
        [Key.OemPeriod] = 46,
        [Key.OemQuestion] = 47,
        [Key.OemSemicolon] = 59,
        [Key.OemQuotes] = 39,
        [Key.OemOpenBrackets] = 91,
        [Key.OemCloseBrackets] = 93,
        [Key.OemMinus] = 45,
        [Key.OemPlus] = 61,
        [Key.OemPipe] = 92,
    };

    /// <returns>ゲームが読み取らないキーは null。</returns>
    public static int? KeyCode(Key key) => key switch
    {
        >= Key.A and <= Key.Z => 'a' + (key - Key.A),
        >= Key.D0 and <= Key.D9 => '0' + (key - Key.D0),
        >= Key.F1 and <= Key.F12 => 282 + (key - Key.F1),
        >= Key.NumPad0 and <= Key.NumPad9 => 256 + (key - Key.NumPad0),
        _ => Named.TryGetValue(key, out var code) ? code : null,
    };

    public static int? MouseButton(PointerUpdateKind kind) => kind switch
    {
        PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.LeftButtonReleased => 0,
        PointerUpdateKind.RightButtonPressed or PointerUpdateKind.RightButtonReleased => 1,
        PointerUpdateKind.MiddleButtonPressed or PointerUpdateKind.MiddleButtonReleased => 2,
        PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton1Released => 3,
        PointerUpdateKind.XButton2Pressed or PointerUpdateKind.XButton2Released => 4,
        _ => null,
    };
}
