using CommunityToolkit.Mvvm.ComponentModel;
using KeybindEditor.Core;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.App.ViewModels;

/// <summary>割り当ての表示の 1 片。キーの形で囲むものと、間に置く「+」「/」。</summary>
public sealed record Token(string Text, bool IsKey)
{
    public static IReadOnlyList<Token> Of(IReadOnlyList<IReadOnlyList<ProfileKey>> slots, bool playStation)
    {
        List<Token> tokens = [];
        foreach (var slot in slots)
        {
            var keys = slot.Where(key => key.Element >= 0).ToList();
            if (keys.Count == 0) continue;
            if (tokens.Count > 0) tokens.Add(new Token("/", IsKey: false));
            foreach (var key in keys) tokens.AddRange(Of(new Chord(key.Device, key.Element, key.Modifier), playStation));
        }
        return tokens;
    }

    public static IReadOnlyList<Token> Of(Chord chord, bool playStation)
    {
        var main = new Token(InputElements.Name(chord.Device, chord.ElementId, playStation), IsKey: true);
        if (chord.Modifier <= 0) return [main];
        var modifierDevice = chord.Device == InputDevice.Mouse ? InputDevice.Keyboard : chord.Device;
        return [new Token(InputElements.Name(modifierDevice, chord.Modifier, playStation), IsKey: true), new Token("+", IsKey: false), main];
    }
}

public abstract class ListRow : ObservableObject;

public sealed class HeaderRow(string title) : ListRow
{
    public string Title { get; } = title;

    public override string ToString() => Title;
}

public sealed partial class ActionRow(int actionId, string label) : ListRow
{
    public int ActionId { get; } = actionId;
    public string Label { get; } = label;

    [ObservableProperty]
    public partial IReadOnlyList<Token> Tokens { get; private set; } = [];

    [ObservableProperty]
    public partial bool IsChanged { get; private set; }

    [ObservableProperty]
    public partial string Note { get; private set; } = "";

    /// <summary>画面の読み上げが行の名前に使う。</summary>
    public override string ToString() => Label;

    public bool IsUnassigned => Tokens.Count == 0;

    public void Refresh(EditSession session, DeviceCategory device, IReadOnlySet<int> changedActions, bool playStation)
    {
        Tokens = Token.Of(session.Slots(session.ActiveSchemesOf(ActionId, device)[0], ActionId, device), playStation);
        OnPropertyChanged(nameof(IsUnassigned));
        IsChanged = changedActions.Contains(ActionId);
        List<string> notes = [];
        if (!session.IsSameInActiveSchemes(ActionId, device)) notes.Add(Localize("場面によって違う", "Varies by context"));
        if (!session.Catalog.IsEditable(ActionId, device)) notes.Add(Localize("ゲーム内では変更できない", "Cannot be changed in game"));
        else if (session.LinkedActions(ActionId, device) is [_, ..] linked) notes.Add(Linked(Descriptions.Names(linked.Select(id => Text(session, id)))));
        Note = string.Join(Localize("・", ". "), notes);
    }

    private static string Linked(string names) => Localize($"{names}と連動", $"Linked to {names}");

    private static string Text(EditSession session, int actionId) =>
        session.Catalog.ActionLabel(actionId, session.SchemesOf(actionId).FirstOrDefault());
}
