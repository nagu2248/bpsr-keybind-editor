using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary>利用者へ見せる文。</summary>
/// <param name="catalog">操作の名前</param>
/// <param name="playStation">ゲームパッドのボタンを PlayStation の表記で書くか</param>
public sealed class Descriptions(KeybindCatalog catalog, bool playStation = false)
{
    public string Action(int actionId, int schemeId) => catalog.ActionLabel(actionId, schemeId);

    /// <summary>場面の名前。1・3・4・5 はゲーム内のキー設定画面の「個別キー」の見出し。ほかはゲームに名前が無いので、使われる画面で呼ぶ。</summary>
    public static string Scene(int schemeId) => schemeId switch
    {
        1 => Localize("基本", "Basic"),
        2 => Localize("メニュー画面", "Menus"),
        3 => Localize("撮影", "Photo Mode"),
        4 => Localize("クイックホイール", "Quick Wheel"),
        5 => Localize("釣り", "Fishing"),
        6 => Localize("共通", "Common"),
        7 => Localize("演奏", "Performance"),
        8 => Localize("タワーディフェンス", "Tower Defense"),
        _ => Localize($"システム {schemeId}", $"Context {schemeId}"),
    };

    public static string None => Localize("なし", "None");

    public static string Unassigned => Localize("未割り当て", "Unassigned");

    public static string Device(DeviceCategory device) => device == DeviceCategory.Gamepad
        ? Localize("ゲームパッド", "Controller")
        : Localize("キーボード・マウス", "Keyboard & mouse");

    public string Chord(Chord chord) =>
        InputElements.Describe(new Binding { DeviceType = (int)chord.Device, ElementId = chord.ElementId, ModifierElementId = chord.Modifier }, playStation);

    /// <summary>「Space / LB + X」の形。割り当てが無ければ <see cref="Unassigned"/>。</summary>
    public string Slots(IReadOnlyList<IReadOnlyList<ProfileKey>> slots)
    {
        var assigned = slots
            .Select(slot => string.Join(" ", slot.Where(key => key.Element >= 0).Select(key => InputElements.Describe(key.ToBinding(), playStation))))
            .Where(text => text.Length > 0)
            .ToList();
        return assigned.Count > 0 ? string.Join(" / ", assigned) : Unassigned;
    }

    /// <summary>
    /// <paramref name="before"/> からの変更点を 1 行ずつ書く。その操作があるすべての場面で同じ変更なら 1 行にまとめる。
    /// </summary>
    public IReadOnlyList<string> Changes(InputConfiguration before, Profile changes)
    {
        List<string> lines = [];
        foreach (var action in changes.Bindings.GroupBy(entry => (entry.ActionId, entry.Device)))
        {
            var schemes = (before.ControlSchemes ?? []).Count(scheme => before.FindBindings(scheme.Id, action.Key.ActionId) is not null);
            var texts = action.Select(entry => (entry.SchemeId, Text: $"{SlotsBefore(entry)} → {Slots(entry.Slots)}")).ToList();
            var isSame = texts.Count == schemes && texts.Select(entry => entry.Text).Distinct().Count() == 1;
            var label = WithNote(Action(action.Key.ActionId, texts[0].SchemeId), Device(action.Key.Device));
            if (isSame) lines.Add($"{label}: {texts[0].Text}");
            else lines.AddRange(texts.Select(entry => $"{label}{Localize($"［{Scene(entry.SchemeId)}］", $" [{Scene(entry.SchemeId)}]")}: {entry.Text}"));
        }
        foreach (var entry in changes.Modifiers)
        {
            var device = entry.Device == DeviceCategory.Gamepad ? InputDevice.Gamepad : InputDevice.Keyboard;
            var keys = entry.Enabled.Select(element => Chord(new Chord(device, element)));
            lines.Add($"{WithNote(Localize("補助キー", "Modifiers"), Device(entry.Device))}: {string.Join(Localize("・", ", "), keys)}");
        }
        lines.AddRange(changes.UnlinkedGroups.Select(id => $"{Localize("連動を解除", "Unlink")}: {Link(before.ActionGroups!.Find(group => group.Id == id)!)}"));
        return lines;

        string SlotsBefore(ProfileBinding entry) =>
            Slots(before.FindBindings(entry.SchemeId, entry.ActionId) is { } action ? BindingSlots.Read(action, entry.Device) : []);
    }

    public string Link(ActionGroup group) => Join(group.ActionIds ?? [], 1);

    public string Finding(Finding finding) => finding switch
    {
        SharedButton shared => Localize(
            $"{Chord(shared.Chord)} を押すと{Join(shared.ActionIds, shared.SchemeId)}が同時に発動します。",
            $"{Chord(shared.Chord)} triggers {Join(shared.ActionIds, shared.SchemeId)} at the same time."),
        ModifierAlsoActs modifier => Localize(
            $"{Chord(modifier.Chord)} と組み合わせた操作のたびに「{Action(modifier.ActionId, modifier.SchemeId)}」も発動します。",
            $"Every combination with {Chord(modifier.Chord)} also triggers “{Action(modifier.ActionId, modifier.SchemeId)}”."),
        DeadBinding dead => Localize(
            $"「{Action(dead.ActionId, dead.SchemeId)}」の {Chord(dead.Chord)} は使用できません。{Reason(dead.Problem)}",
            $"{Chord(dead.Chord)} does not work for “{Action(dead.ActionId, dead.SchemeId)}”. {Reason(dead.Problem)}"),
        NoWayOut exit => Localize(
            $"「{Action(exit.ActionId, exit.SchemeId)}」に割り当てられたボタンがありません。",
            $"No button is assigned to “{Action(exit.ActionId, exit.SchemeId)}”."),
        _ => throw new ArgumentOutOfRangeException(nameof(finding)),
    };

    /// <summary>操作の名前を並べる（「ジャンプ」「アクション」）。</summary>
    private static string Names(IEnumerable<string> names) => string.Join(Localize("", " and "), names.Select(Quote));

    private string Join(IReadOnlyList<int> actionIds, int schemeId) =>
        Names(actionIds.Select(actionId => Action(actionId, schemeId)));

    private static string Reason(BindingProblem problem) => problem switch
    {
        BindingProblem.UnreadableElement => Localize("ゲームが対応していないキーです。", "The game does not support this key."),
        BindingProblem.AxisOnButtonAction => Localize("この操作にはスティックやホイールを割り当てられません。", "Sticks and wheels cannot be assigned to this action."),
        BindingProblem.DeviceNotAccepted => Localize("この操作は、このデバイスからの入力に対応していません。", "This action does not accept input from this device."),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };
}
