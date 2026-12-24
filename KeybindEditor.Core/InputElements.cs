using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary>
/// ゲームが読み取るキー・ボタンの番号。キーボードは <c>UnityEngine.KeyCode</c>、マウスは <c>MouseElement</c>、
/// ゲームパッドは <c>GamepadElement</c>（どれも <c>Panda.ZInput</c> の割り当てが使う番号）。
/// </summary>
public static class InputElements
{
    public const int Wheel = 7;
    public const int MouseHorizontal = 9;
    public const int MouseVertical = 10;

    // 一覧に無いキーは割り当てに書いても動かない。ゲームの InputBindableElements.KeyBoardElements と同じ並び
    // （GAME-BEHAVIOR.md「読み取るキー」）
    private static readonly (int Id, string Name)[] KeyboardKeys =
    [
        .. Enumerable.Range('a', 26).Select(code => (code, ((char)code).ToString().ToUpperInvariant())),
        .. Enumerable.Range('0', 10).Select(code => (code, ((char)code).ToString())),
        .. Enumerable.Range(0, 12).Select(index => (282 + index, $"F{index + 1}")),
        .. Enumerable.Range(0, 10).Select(index => (256 + index, $"Num {index}")),
        (273, "↑"), (274, "↓"), (275, "→"), (276, "←"),
        (304, "L Shift"), (303, "R Shift"), (306, "L Ctrl"), (305, "R Ctrl"), (308, "L Alt"), (307, "R Alt"),
        (32, "Space"), (27, "Esc"), (9, "Tab"), (13, "Enter"),
        (96, "`"), (44, ","), (46, "."), (47, "/"), (59, ";"), (39, "'"), (91, "["), (93, "]"), (45, "-"), (61, "="), (92, "\\"),
    ];

    private static readonly (int Id, LocalizedText Name)[] MouseButtons =
    [
        (0, new("左クリック", "Left Click")), (1, new("右クリック", "Right Click")), (2, new("ホイールクリック", "Middle Click")),
        (3, new("マウス4", "Mouse 4")), (4, new("マウス5", "Mouse 5")), (5, new("マウス6", "Mouse 6")), (6, new("マウス7", "Mouse 7")),
    ];

    private static readonly (int Id, LocalizedText Name)[] MouseAxes =
    [
        (Wheel, new("ホイール", "Wheel")), (8, new("ホイール（横）", "Wheel (Horizontal)")),
        (MouseHorizontal, new("マウス移動（横）", "Mouse Move (Horizontal)")), (MouseVertical, new("マウス移動（縦）", "Mouse Move (Vertical)")),
    ];

    private static readonly (int Id, LocalizedText Xbox, LocalizedText PlayStation)[] GamepadButtons =
    [
        (7, "A", "✕"), (8, "B", "○"), (10, "X", "□"), (11, "Y", "△"),
        (17, "LB", "L1"), (18, "RB", "R1"), (5, "LT", "L2"), (6, "RT", "R2"),
        (19, "L3", "L3"), (20, "R3", "R3"),
        (23, DPad("↑"), DPad("↑")), (24, DPad("↓"), DPad("↓")), (25, DPad("←"), DPad("←")), (26, DPad("→"), DPad("→")),
        (13, "View", "Create"), (14, "Menu", "Options"), (15, "Guide", "PS"), (16, "Share", "Touchpad"),
        (9, Spare(1), Spare(1)), (12, Spare(2), Spare(2)),
    ];

    private static readonly (int Id, LocalizedText Name)[] GamepadAxes =
    [
        (1, new("左スティック（横）", "Left Stick (Horizontal)")), (2, new("左スティック（縦）", "Left Stick (Vertical)")),
        (3, new("右スティック（横）", "Right Stick (Horizontal)")), (4, new("右スティック（縦）", "Right Stick (Vertical)")),
        (21, new("左スティック", "Left Stick")), (22, new("右スティック", "Right Stick")),
    ];

    private static readonly Dictionary<int, string> KeyboardNames = KeyboardKeys.ToDictionary(key => key.Id, key => key.Name);
    private static readonly Dictionary<int, LocalizedText> MouseNames = MouseButtons.Concat(MouseAxes).ToDictionary(key => key.Id, key => key.Name);
    private static readonly Dictionary<int, (LocalizedText Xbox, LocalizedText PlayStation)> GamepadNames = GamepadButtons
        .Concat(GamepadAxes.Select(axis => (axis.Id, axis.Name, axis.Name)))
        .ToDictionary(button => button.Item1, button => (button.Item2, button.Item3));

    /// <summary>押して離せるボタン（軸を除く）。</summary>
    public static IReadOnlyList<int> Buttons(InputDevice device) => device switch
    {
        InputDevice.Keyboard => [.. KeyboardKeys.Select(key => key.Id)],
        InputDevice.Mouse => [.. MouseButtons.Select(button => button.Id)],
        InputDevice.Gamepad => [.. GamepadButtons.Select(button => button.Id)],
        _ => [],
    };

    /// <summary>スティック・ホイール・マウスの移動。</summary>
    public static IReadOnlyList<int> Axes(InputDevice device) => device switch
    {
        InputDevice.Mouse => [.. MouseAxes.Select(axis => axis.Id)],
        InputDevice.Gamepad => [.. GamepadAxes.Select(axis => axis.Id)],
        _ => [],
    };

    /// <summary>ゲームがこの番号の入力を読み取るか。</summary>
    public static bool IsReadable(InputDevice device, int elementId) => device switch
    {
        InputDevice.Keyboard => KeyboardNames.ContainsKey(elementId),
        InputDevice.Mouse => MouseNames.ContainsKey(elementId),
        InputDevice.Gamepad => GamepadNames.ContainsKey(elementId),
        _ => false,
    };

    /// <summary>押す・離すの状態を持たない入力（スティック・ホイール・マウスの移動）。</summary>
    public static bool IsAxis(InputDevice device, int elementId) => device switch
    {
        InputDevice.Mouse => MouseAxes.Any(axis => axis.Id == elementId),
        InputDevice.Gamepad => GamepadAxes.Any(axis => axis.Id == elementId),
        _ => false,
    };

    public static string Name(InputDevice device, int elementId, bool playStation = false) => device switch
    {
        InputDevice.Keyboard when KeyboardNames.TryGetValue(elementId, out var name) => name,
        InputDevice.Mouse when MouseNames.TryGetValue(elementId, out var name) => name.Value,
        InputDevice.Gamepad when GamepadNames.TryGetValue(elementId, out var names) => (playStation ? names.PlayStation : names.Xbox).Value,
        _ => Localize($"不明（{elementId}）", $"Unknown ({elementId})"),
    };

    private static LocalizedText DPad(string arrow) => new($"十字キー{arrow}", $"D-Pad {arrow}");
    private static LocalizedText Spare(int number) => new($"予備{number}", $"Spare {number}");

    /// <summary>「LB + X」の形。割り当て無しは「—」。</summary>
    public static string Describe(Binding binding, bool playStation = false)
    {
        if (binding.ElementId < 0) return "—";
        var name = Name(binding.Device, binding.ElementId, playStation);
        if (binding.ModifierElementId <= 0) return name;
        // マウスのボタンの補助キーはキーボードのキー
        var modifierDevice = binding.Device == InputDevice.Mouse ? InputDevice.Keyboard : binding.Device;
        return $"{Name(modifierDevice, binding.ModifierElementId, playStation)} + {name}";
    }
}
