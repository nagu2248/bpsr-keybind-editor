using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary><c>Panda.ZInput.EInputDeviceType</c></summary>
public enum InputDevice
{
    None = 0,
    Keyboard = 1,
    Mouse = 2,
    Gamepad = 3,
    Touch = 100,
}

/// <summary><c>Panda.ZInput.InputType</c></summary>
public enum InputType
{
    Button = 0,
    Axis = 1,
    Vector2 = 2,
    AxisVector2 = 3,
}

/// <summary>
/// ゲームのキー設定（<c>Panda.ZInput.InputConfiguration</c>）。型と欄の名前・並びはゲームと同じ。
/// 形式と意味は GAME-BEHAVIOR.md
/// </summary>
public sealed class InputConfiguration : TolerantObject
{
    public int Version { get; set; }
    public List<ControlScheme>? ControlSchemes { get; set; }
    public BehaviorSettings? BehaviorSettings { get; set; }
    public List<ActionDefinition>? ActionDefines { get; set; }
    public List<BindingOverride>? PlayerBindingOverrides { get; set; }
    public List<ActionGroup>? ActionGroups { get; set; }
    public List<SchemeGroup>? SchemeGroups { get; set; }

    public static InputConfiguration Parse(ReadOnlyMemory<byte> bytes)
    {
        var reader = new TolerantReader(bytes);
        var result = InputConfigurationFormat.Read(reader) ?? throw new SaveFormatException(Localize("キー設定が空です。", "The key settings are empty."));
        return reader.AtEnd ? result : throw new SaveFormatException(Localize("キー設定の末尾に余分なデータがあります。", "There is extra data after the key settings."));
    }

    public byte[] ToBytes()
    {
        var writer = new TolerantWriter();
        InputConfigurationFormat.Write(writer, this);
        return writer.ToArray();
    }

    public InputConfiguration Clone() => Parse(ToBytes());

    /// <summary>その場面の操作の割り当て。無ければ null。</summary>
    public ActionBindings? FindBindings(int schemeId, int actionId) =>
        ControlSchemes?.Find(scheme => scheme.Id == schemeId)?.ActionBindings?.Find(action => action.ActionId == actionId);

    public ActionDefinition? FindDefinition(int actionId) => ActionDefines?.Find(define => define.ActionId == actionId);
}

/// <summary>場面（<c>Play</c>・<c>UI</c> など）ごとの割り当て。</summary>
public sealed class ControlScheme : TolerantObject
{
    public PackedString Name { get; set; }
    public int Id { get; set; }
    public List<ActionBindings>? ActionBindings { get; set; }
}

public sealed class ActionBindings : TolerantObject
{
    public int ActionId { get; set; }
    public List<BindingGroup>? BindingGroup { get; set; }

    /// <summary>この場面で操作を無効にするデバイスのフラグ（<see cref="DeviceCategory"/>）。立っているデバイスの枠は読み飛ばされる。</summary>
    public int PlaceholderFlag { get; set; }
}

/// <summary>操作の枠 1 つ。移動のように向きごとのキーがある操作は割り当てを複数持つ。</summary>
public sealed class BindingGroup : TolerantObject
{
    public List<Binding>? Bindings { get; set; }
    public bool Lock { get; set; }
}

public sealed class Binding : TolerantObject
{
    /// <summary>割り当て無しの <see cref="ElementId"/>。マウスの左ボタンが 0 なので 0 は使えない。</summary>
    public const int Unassigned = -1;

    public int Direction { get; set; }
    public int DeviceType { get; set; }
    public int ElementId { get; set; }
    public int AxisType { get; set; }

    /// <summary>補助キー。0 は無し。</summary>
    public int ModifierElementId { get; set; }

    public InputDevice Device => (InputDevice)DeviceType;
}

/// <remarks>
/// 書き戻すために読むだけで、変更の対象にしない。ゲームの入力の処理は起動時の設定を持ち続け、保存の値を使わない
/// （GAME-BEHAVIOR.md「使われない設定」）。
/// </remarks>
public sealed class BehaviorSettings : TolerantObject
{
    public PackedString Name { get; set; }
    public float DoubleClickTime { get; set; }
    public bool EnableRepeat { get; set; }
    public float LongPressThreshold { get; set; }
    public float ShortPressMaxTime { get; set; }
    public float ShortPressMinTime { get; set; }
    public float RepeatDelay { get; set; }
    public float RepeatInterval { get; set; }
    public float AxisDeadZone { get; set; }
    public float AxisSensitivity { get; set; }
    public float AxisToButtonThreshold { get; set; }
    public bool ClampVector2ToUnitCircle { get; set; }
}

public sealed class ActionDefinition : TolerantObject
{
    public int ActionId { get; set; }
    public PackedString ActionName { get; set; }
    public int InputType { get; set; }
    public int Priority { get; set; }
    public bool IsBlocking { get; set; }
    public bool ResetOnCrossScheme { get; set; }
}

/// <summary>利用者が変えた枠の印。ゲームは更新のときにこの枠だけを新しい既定へ移す。</summary>
public sealed class BindingOverride : TolerantObject
{
    public int SchemeId { get; set; }
    public int ActionId { get; set; }
    public int GroupIndex { get; set; }
    public int BindingIndex { get; set; }
}

/// <summary>設定画面で 1 つを変えると一緒に変わる操作の組。</summary>
public sealed class ActionGroup : TolerantObject
{
    public int Id { get; set; }
    public int Category { get; set; }
    public List<int>? ActionIds { get; set; }
}

/// <summary>補助キーを共有する場面の組。</summary>
public sealed class SchemeGroup : TolerantObject
{
    public int Id { get; set; }
    public List<int>? SchemeIds { get; set; }
    public ModifierConfiguration? ModifierConfiguration { get; set; }
}

public sealed class ModifierConfiguration : TolerantObject
{
    public List<int>? KeyboardDefaultEnabled { get; set; }
    public List<int>? KeyboardEnabled { get; set; }
    public List<int>? GamepadDefaultEnabled { get; set; }
    public List<int>? GamepadEnabled { get; set; }

    /// <summary>有効な補助キー。利用者が変えていなければ既定の一覧。</summary>
    public IReadOnlyList<int> Enabled(DeviceCategory category) =>
        (category == DeviceCategory.Gamepad ? GamepadEnabled ?? GamepadDefaultEnabled : KeyboardEnabled ?? KeyboardDefaultEnabled) ?? [];

    /// <summary>有効な補助キーが、同じ保存が持つ既定の一覧と違うか。</summary>
    public bool IsCustomized(DeviceCategory category) =>
        !Enabled(category).ToHashSet().SetEquals((category == DeviceCategory.Gamepad ? GamepadDefaultEnabled : KeyboardDefaultEnabled) ?? []);
}

/// <summary>割り当てを変える単位のデバイス。値は <c>EInputDeviceCategoryFlag</c> と同じ。</summary>
public enum DeviceCategory
{
    KeyboardMouse = 2,
    Gamepad = 4,
}

public static class DeviceCategories
{
    /// <summary>画面のタッチなど、このアプリが触らないデバイスは null。</summary>
    public static DeviceCategory? Of(InputDevice device) => device switch
    {
        InputDevice.Keyboard or InputDevice.Mouse => DeviceCategory.KeyboardMouse,
        InputDevice.Gamepad => DeviceCategory.Gamepad,
        _ => null,
    };

    /// <summary>枠のデバイス。割り当てを 1 つも持たない枠は null。</summary>
    public static DeviceCategory? Of(BindingGroup group) => group.Bindings is [var first, ..] ? Of(first.Device) : null;
}
