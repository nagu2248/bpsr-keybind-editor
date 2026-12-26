using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary><see cref="InputConfiguration"/> の欄の並び。ゲームの型の宣言（dump.cs の <c>MemoryPackOrder</c>）と同じ順。</summary>
internal static class InputConfigurationFormat
{
    public static InputConfiguration? Read(TolerantReader r) => r.ReadObject<InputConfiguration>(
        x => x.Version = r.ReadInt32(),
        x => x.ControlSchemes = r.ReadList(() => Required(ReadScheme(r))),
        x => x.BehaviorSettings = ReadBehavior(r),
        x => x.ActionDefines = r.ReadList(() => Required(ReadDefinition(r))),
        x => x.PlayerBindingOverrides = r.ReadList(() => Required(ReadOverride(r))),
        x => x.ActionGroups = r.ReadList(() => Required(ReadActionGroup(r))),
        x => x.SchemeGroups = r.ReadList(() => Required(ReadSchemeGroup(r))));

    public static void Write(TolerantWriter writer, InputConfiguration value) => writer.WriteObject<InputConfiguration>(value,
        (w, x) => w.WriteInt32(x.Version),
        (w, x) => w.WriteList(x.ControlSchemes, item => WriteScheme(w, item)),
        (w, x) => WriteBehavior(w, x.BehaviorSettings),
        (w, x) => w.WriteList(x.ActionDefines, item => WriteDefinition(w, item)),
        (w, x) => w.WriteList(x.PlayerBindingOverrides, item => WriteOverride(w, item)),
        (w, x) => w.WriteList(x.ActionGroups, item => WriteActionGroup(w, item)),
        (w, x) => w.WriteList(x.SchemeGroups, item => WriteSchemeGroup(w, item)));

    private static ControlScheme? ReadScheme(TolerantReader r) => r.ReadObject<ControlScheme>(
        x => x.Name = r.ReadString(),
        x => x.Id = r.ReadInt32(),
        x => x.ActionBindings = r.ReadList(() => Required(ReadActionBindings(r))));

    private static void WriteScheme(TolerantWriter writer, ControlScheme value) => writer.WriteObject<ControlScheme>(value,
        (w, x) => w.WriteString(x.Name),
        (w, x) => w.WriteInt32(x.Id),
        (w, x) => w.WriteList(x.ActionBindings, item => WriteActionBindings(w, item)));

    private static ActionBindings? ReadActionBindings(TolerantReader r) => r.ReadObject<ActionBindings>(
        x => x.ActionId = r.ReadInt32(),
        x => x.BindingGroup = r.ReadList(() => Required(ReadGroup(r))),
        x => x.PlaceholderFlag = r.ReadInt32());

    private static void WriteActionBindings(TolerantWriter writer, ActionBindings value) => writer.WriteObject<ActionBindings>(value,
        (w, x) => w.WriteInt32(x.ActionId),
        (w, x) => w.WriteList(x.BindingGroup, item => WriteGroup(w, item)),
        (w, x) => w.WriteInt32(x.PlaceholderFlag));

    private static BindingGroup? ReadGroup(TolerantReader r) => r.ReadObject<BindingGroup>(
        x => x.Bindings = r.ReadList(() => Required(ReadBinding(r))),
        x => x.Lock = r.ReadBool());

    private static void WriteGroup(TolerantWriter writer, BindingGroup value) => writer.WriteObject<BindingGroup>(value,
        (w, x) => w.WriteList(x.Bindings, item => WriteBinding(w, item)),
        (w, x) => w.WriteBool(x.Lock));

    private static Binding? ReadBinding(TolerantReader r) => r.ReadObject<Binding>(
        x => x.Direction = r.ReadInt32(),
        x => x.DeviceType = r.ReadInt32(),
        x => x.ElementId = r.ReadInt32(),
        x => x.AxisType = r.ReadInt32(),
        x => x.ModifierElementId = r.ReadInt32());

    private static void WriteBinding(TolerantWriter writer, Binding value) => writer.WriteObject<Binding>(value,
        (w, x) => w.WriteInt32(x.Direction),
        (w, x) => w.WriteInt32(x.DeviceType),
        (w, x) => w.WriteInt32(x.ElementId),
        (w, x) => w.WriteInt32(x.AxisType),
        (w, x) => w.WriteInt32(x.ModifierElementId));

    private static BehaviorSettings? ReadBehavior(TolerantReader r) => r.ReadObject<BehaviorSettings>(
        x => x.Name = r.ReadString(),
        x => x.DoubleClickTime = r.ReadSingle(),
        x => x.EnableRepeat = r.ReadBool(),
        x => x.LongPressThreshold = r.ReadSingle(),
        x => x.ShortPressMaxTime = r.ReadSingle(),
        x => x.ShortPressMinTime = r.ReadSingle(),
        x => x.RepeatDelay = r.ReadSingle(),
        x => x.RepeatInterval = r.ReadSingle(),
        x => x.AxisDeadZone = r.ReadSingle(),
        x => x.AxisSensitivity = r.ReadSingle(),
        x => x.AxisToButtonThreshold = r.ReadSingle(),
        x => x.ClampVector2ToUnitCircle = r.ReadBool());

    private static void WriteBehavior(TolerantWriter writer, BehaviorSettings? value) => writer.WriteObject<BehaviorSettings>(value,
        (w, x) => w.WriteString(x.Name),
        (w, x) => w.WriteSingle(x.DoubleClickTime),
        (w, x) => w.WriteBool(x.EnableRepeat),
        (w, x) => w.WriteSingle(x.LongPressThreshold),
        (w, x) => w.WriteSingle(x.ShortPressMaxTime),
        (w, x) => w.WriteSingle(x.ShortPressMinTime),
        (w, x) => w.WriteSingle(x.RepeatDelay),
        (w, x) => w.WriteSingle(x.RepeatInterval),
        (w, x) => w.WriteSingle(x.AxisDeadZone),
        (w, x) => w.WriteSingle(x.AxisSensitivity),
        (w, x) => w.WriteSingle(x.AxisToButtonThreshold),
        (w, x) => w.WriteBool(x.ClampVector2ToUnitCircle));

    private static ActionDefinition? ReadDefinition(TolerantReader r) => r.ReadObject<ActionDefinition>(
        x => x.ActionId = r.ReadInt32(),
        x => x.ActionName = r.ReadString(),
        x => x.InputType = r.ReadInt32(),
        x => x.Priority = r.ReadInt32(),
        x => x.IsBlocking = r.ReadBool(),
        x => x.ResetOnCrossScheme = r.ReadBool());

    private static void WriteDefinition(TolerantWriter writer, ActionDefinition value) => writer.WriteObject<ActionDefinition>(value,
        (w, x) => w.WriteInt32(x.ActionId),
        (w, x) => w.WriteString(x.ActionName),
        (w, x) => w.WriteInt32(x.InputType),
        (w, x) => w.WriteInt32(x.Priority),
        (w, x) => w.WriteBool(x.IsBlocking),
        (w, x) => w.WriteBool(x.ResetOnCrossScheme));

    private static BindingOverride? ReadOverride(TolerantReader r) => r.ReadObject<BindingOverride>(
        x => x.SchemeId = r.ReadInt32(),
        x => x.ActionId = r.ReadInt32(),
        x => x.GroupIndex = r.ReadInt32(),
        x => x.BindingIndex = r.ReadInt32());

    private static void WriteOverride(TolerantWriter writer, BindingOverride value) => writer.WriteObject<BindingOverride>(value,
        (w, x) => w.WriteInt32(x.SchemeId),
        (w, x) => w.WriteInt32(x.ActionId),
        (w, x) => w.WriteInt32(x.GroupIndex),
        (w, x) => w.WriteInt32(x.BindingIndex));

    private static ActionGroup? ReadActionGroup(TolerantReader r) => r.ReadObject<ActionGroup>(
        x => x.Id = r.ReadInt32(),
        x => x.Category = r.ReadInt32(),
        x => x.ActionIds = r.ReadList(r.ReadInt32));

    private static void WriteActionGroup(TolerantWriter writer, ActionGroup value) => writer.WriteObject<ActionGroup>(value,
        (w, x) => w.WriteInt32(x.Id),
        (w, x) => w.WriteInt32(x.Category),
        (w, x) => w.WriteList(x.ActionIds, w.WriteInt32));

    private static SchemeGroup? ReadSchemeGroup(TolerantReader r) => r.ReadObject<SchemeGroup>(
        x => x.Id = r.ReadInt32(),
        x => x.SchemeIds = r.ReadList(r.ReadInt32),
        x => x.ModifierConfiguration = ReadModifiers(r));

    private static void WriteSchemeGroup(TolerantWriter writer, SchemeGroup value) => writer.WriteObject<SchemeGroup>(value,
        (w, x) => w.WriteInt32(x.Id),
        (w, x) => w.WriteList(x.SchemeIds, w.WriteInt32),
        (w, x) => WriteModifiers(w, x.ModifierConfiguration));

    private static ModifierConfiguration? ReadModifiers(TolerantReader r) => r.ReadObject<ModifierConfiguration>(
        x => x.KeyboardDefaultEnabled = r.ReadList(r.ReadInt32),
        x => x.KeyboardEnabled = r.ReadList(r.ReadInt32),
        x => x.GamepadDefaultEnabled = r.ReadList(r.ReadInt32),
        x => x.GamepadEnabled = r.ReadList(r.ReadInt32));

    private static void WriteModifiers(TolerantWriter writer, ModifierConfiguration? value) => writer.WriteObject<ModifierConfiguration>(value,
        (w, x) => w.WriteList(x.KeyboardDefaultEnabled, w.WriteInt32),
        (w, x) => w.WriteList(x.KeyboardEnabled, w.WriteInt32),
        (w, x) => w.WriteList(x.GamepadDefaultEnabled, w.WriteInt32),
        (w, x) => w.WriteList(x.GamepadEnabled, w.WriteInt32));

    private static T Required<T>(T? item)
        where T : TolerantObject => item ?? throw new SaveFormatException(Localize($"リストに空の {typeof(T).Name} が含まれています。", $"A list contains an empty {typeof(T).Name}."));
}
