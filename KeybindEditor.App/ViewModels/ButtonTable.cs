using CommunityToolkit.Mvvm.Input;
using KeybindEditor.Core;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.App.ViewModels;

/// <summary>1 つの場面の、ボタンと修飾キーの組み合わせごとの操作の表。</summary>
public sealed class ButtonTable
{
    public ButtonTable(EditSession session, int schemeId, DeviceCategory device, bool playStation, Action<int> select)
    {
        var modifiers = session.UsedModifiers(schemeId, device);
        var modifierDevice = device == DeviceCategory.Gamepad ? InputDevice.Gamepad : InputDevice.Keyboard;
        Columns =
        [
            Localize("単独", "Alone"),
            .. modifiers
                .Select(modifier => InputElements.Name(modifierDevice, modifier, playStation))
                .Select(name => Localize($"{name} を押しながら", $"Holding {name}")),
        ];
        InputDevice[] devices = device == DeviceCategory.Gamepad ? [InputDevice.Gamepad] : [InputDevice.Mouse, InputDevice.Keyboard];
        Rows = [.. devices.SelectMany(source => InputElements.Buttons(source).Select(element => new ButtonRow(
            InputElements.Name(source, element, playStation),
            [.. modifiers.Prepend(0).Select(modifier => Cell(new Chord(source, element, modifier)))])))];

        ButtonCell Cell(Chord chord) => new(
            chord.Modifier == chord.ElementId && chord.Device == modifierDevice ? null
            : [.. session.AssignedActions(schemeId, chord).Select(id => new ActionLink(
                session.Catalog.ActionLabel(id, schemeId), new RelayCommand(() => select(id))))]);
    }

    public IReadOnlyList<string> Columns { get; }
    public IReadOnlyList<ButtonRow> Rows { get; }
}

public sealed record ButtonRow(string Button, IReadOnlyList<ButtonCell> Cells);

/// <param name="Actions">割り当てた操作。自分自身を修飾キーにする、ありえない組み合わせは null。</param>
public sealed record ButtonCell(IReadOnlyList<ActionLink>? Actions)
{
    public bool IsFree => Actions is { Count: 0 };
}

public sealed record ActionLink(string Label, RelayCommand Select);

public sealed record SceneItem(int SchemeId, string Name);
