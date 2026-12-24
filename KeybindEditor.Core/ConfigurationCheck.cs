namespace KeybindEditor.Core;

/// <summary>適用の前に利用者へ知らせること。</summary>
public abstract record Finding(int SchemeId);

/// <summary>1 つのボタンが複数の操作を発動する。</summary>
public sealed record SharedButton(int SchemeId, Chord Chord, IReadOnlyList<int> ActionIds) : Finding(SchemeId)
{
    public bool Equals(SharedButton? other) =>
        other is not null && SchemeId == other.SchemeId && Chord == other.Chord && ActionIds.SequenceEqual(other.ActionIds);

    public override int GetHashCode() => HashCode.Combine(SchemeId, Chord, ActionIds.Count);
}

/// <summary>補助キーに単独の操作もある。組み合わせを使うたびにその操作も発動する。</summary>
public sealed record ModifierAlsoActs(int SchemeId, Chord Chord, int ActionId) : Finding(SchemeId);

/// <summary>割り当てても発動しない。</summary>
public sealed record DeadBinding(int SchemeId, int ActionId, Chord Chord, BindingProblem Problem) : Finding(SchemeId);

/// <summary>画面を閉じる・メインメニューを開く操作が、どのデバイスからも押せない。</summary>
public sealed record NoWayOut(int SchemeId, int ActionId) : Finding(SchemeId);

public static class ConfigurationCheck
{
    /// <summary>「UIを閉じる」（ExitUI）と「メインメニュー」（ExitUINew）</summary>
    private static readonly int[] ExitActions = [36, 188];

    /// <summary>変更の前には無く、後で起きること。</summary>
    public static IReadOnlyList<Finding> NewFindings(InputConfiguration before, InputConfiguration after)
    {
        var known = All(before).ToList();
        return [.. All(after).Where(finding => !known.Exists(old => Covers(old, finding)))];
    }

    /// <summary>
    /// 前からある状態か。ボタンの共有は、前からどこかのボタンを共有していた操作どうしなら、共有するボタンが変わっても新しいことではない
    /// （ゲームが同じボタンに揃える「クエスト目標を追跡」と「長押しで追跡」など）。
    /// </summary>
    private static bool Covers(Finding old, Finding finding) => (old, finding) switch
    {
        (SharedButton before, SharedButton after) => before.SchemeId == after.SchemeId && after.ActionIds.All(before.ActionIds.Contains),
        _ => old == finding,
    };

    public static IEnumerable<Finding> All(InputConfiguration configuration) =>
        (configuration.ControlSchemes ?? []).SelectMany(scheme => InScheme(configuration, scheme.Id));

    private static IEnumerable<Finding> InScheme(InputConfiguration configuration, int schemeId)
    {
        var bindings = InputRules.ActiveBindings(configuration, [schemeId]).ToList();

        foreach (var entry in bindings)
        {
            if (InputRules.FindProblem(configuration.FindDefinition(entry.ActionId), entry.ActionId, entry.Binding) is { } problem)
                yield return new DeadBinding(schemeId, entry.ActionId, ChordOf(entry.Binding), problem);
        }

        var chords = bindings
            .Where(entry => !InputElements.IsAxis(entry.Binding.Device, entry.Binding.ElementId))
            .Where(entry => entry.Binding.ModifierElementId == 0 || entry.ModifierEnabled)
            .Select(entry => ChordOf(entry.Binding))
            .Distinct();
        foreach (var chord in chords)
        {
            var triggered = InputRules.Triggered(configuration, [schemeId], chord);
            if (triggered.Count > 1) yield return new SharedButton(schemeId, chord, [.. triggered.Select(action => action.ActionId)]);

            if (chord.Modifier == 0) continue;
            var modifierDevice = chord.Device == InputDevice.Mouse ? InputDevice.Keyboard : chord.Device;
            foreach (var solo in InputRules.Triggered(configuration, [schemeId], new Chord(modifierDevice, chord.Modifier)))
                yield return new ModifierAlsoActs(schemeId, new Chord(modifierDevice, chord.Modifier), solo.ActionId);
        }

        foreach (var exit in ExitActions)
        {
            if (configuration.FindBindings(schemeId, exit) is null) continue;
            if (!bindings.Any(entry => entry.ActionId == exit && (entry.Binding.ModifierElementId == 0 || entry.ModifierEnabled)))
                yield return new NoWayOut(schemeId, exit);
        }
    }

    private static Chord ChordOf(Binding binding) => new(binding.Device, binding.ElementId, binding.ModifierElementId);
}
