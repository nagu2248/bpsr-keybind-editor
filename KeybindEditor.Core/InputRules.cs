namespace KeybindEditor.Core;

/// <summary>押すボタン。<paramref name="Modifier"/> は先に押しておくもの（0 は無し）。</summary>
public readonly record struct Chord(InputDevice Device, int ElementId, int Modifier = 0);

/// <summary>
/// ゲームが押されたボタンから発動する操作を選ぶ規則。
/// 規則と確認の方法は GAME-BEHAVIOR.md
/// </summary>
public static class InputRules
{
    private const int ComAttack = 7;
    private const int MouseShowJoystick = 189;

    /// <summary>この割り当てが発動しうるか。発動しないなら理由。</summary>
    public static BindingProblem? FindProblem(ActionDefinition? definition, int actionId, Binding binding)
    {
        if (binding.ElementId < 0) return null;
        if (!InputElements.IsReadable(binding.Device, binding.ElementId)) return BindingProblem.UnreadableElement;
        if ((InputType)(definition?.InputType ?? 0) == InputType.Button && InputElements.IsAxis(binding.Device, binding.ElementId))
            return BindingProblem.AxisOnButtonAction;
        return actionId switch
        {
            ComAttack when binding.Device == InputDevice.Keyboard => BindingProblem.DeviceNotAccepted,
            MouseShowJoystick when binding.Device != InputDevice.Gamepad => BindingProblem.DeviceNotAccepted,
            _ => null,
        };
    }

    /// <summary>
    /// 有効な場面でボタンを押したときに発動する操作。優先度の高い順。
    /// 高い優先度で <c>IsBlocking</c> の操作が実際に使える状態なら、それより下は止まる（使えるかはゲームの状況による）。
    /// </summary>
    public static IReadOnlyList<TriggeredAction> Triggered(InputConfiguration configuration, IReadOnlyCollection<int> activeSchemes, Chord chord)
    {
        var bindings = ActiveBindings(configuration, activeSchemes)
            .Where(entry => entry.Binding.Device == chord.Device && entry.Binding.ElementId == chord.ElementId)
            .ToList();

        // 修飾なしの割り当ては、同じボタンに、押している補助キーの割り当てが同じ場面の組の中にあるときだけ抑止される
        var suppressedGroups = bindings
            .Where(entry => entry.Binding.ModifierElementId > 0 && entry.Binding.ModifierElementId == chord.Modifier && entry.ModifierEnabled)
            .Select(entry => entry.SchemeGroupId)
            .ToHashSet();

        return [.. bindings
            .Where(entry => entry.Binding.ModifierElementId > 0
                ? entry.Binding.ModifierElementId == chord.Modifier && entry.ModifierEnabled
                : !suppressedGroups.Contains(entry.SchemeGroupId))
            .Where(entry => FindProblem(configuration.FindDefinition(entry.ActionId), entry.ActionId, entry.Binding) is null)
            .GroupBy(entry => entry.ActionId)
            .Select(group => new TriggeredAction(group.Key, [.. group.Select(entry => entry.SchemeId).Distinct()], configuration.FindDefinition(group.Key)?.Priority ?? 0))
            .OrderByDescending(action => action.Priority)
            .ThenBy(action => action.ActionId)];
    }

    /// <summary>有効な場面の割り当てのうち、ゲームが登録するもの。</summary>
    internal static IEnumerable<ActiveBinding> ActiveBindings(InputConfiguration configuration, IReadOnlyCollection<int> activeSchemes)
    {
        foreach (var scheme in configuration.ControlSchemes ?? [])
        {
            if (!activeSchemes.Contains(scheme.Id)) continue;
            var group = configuration.SchemeGroups?.Find(candidate => candidate.SchemeIds?.Contains(scheme.Id) == true);
            foreach (var action in scheme.ActionBindings ?? [])
            {
                foreach (var binding in (action.BindingGroup ?? []).SelectMany(slot => slot.Bindings ?? []))
                {
                    if (DeviceCategories.Of(binding.Device) is not { } category || binding.ElementId < 0) continue;
                    if ((action.PlaceholderFlag & (int)category) != 0) continue;
                    var enabled = group?.ModifierConfiguration?.Enabled(category).Contains(binding.ModifierElementId) == true;
                    yield return new ActiveBinding(scheme.Id, group?.Id ?? 0, action.ActionId, binding, enabled);
                }
            }
        }
    }

    internal readonly record struct ActiveBinding(int SchemeId, int SchemeGroupId, int ActionId, Binding Binding, bool ModifierEnabled);
}

public sealed record TriggeredAction(int ActionId, IReadOnlyList<int> SchemeIds, int Priority);

public enum BindingProblem
{
    /// <summary>ゲームが読み取らないキー（Insert・Delete・Home など）。</summary>
    UnreadableElement,

    /// <summary>押す操作にスティックやホイールを割り当てた。</summary>
    AxisOnButtonAction,

    /// <summary>操作がそのデバイスからの入力を受け付けない（通常攻撃はマウスとゲームパッドだけ）。</summary>
    DeviceNotAccepted,
}
