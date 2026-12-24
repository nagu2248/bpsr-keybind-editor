namespace KeybindEditor.Core;

/// <summary>1 つの操作の枠を、デバイスごとに読み書きする。</summary>
public static class BindingSlots
{
    public static IReadOnlyList<IReadOnlyList<ProfileKey>> Read(ActionBindings action, DeviceCategory category) =>
        [.. Of(action, category).Select(group => (IReadOnlyList<ProfileKey>)[.. group.Bindings!.Select(ProfileKey.From)])];

    public static bool AreEqual(IReadOnlyList<IReadOnlyList<ProfileKey>> left, IReadOnlyList<IReadOnlyList<ProfileKey>> right) =>
        left.Count == right.Count && left.Zip(right).All(pair => pair.First.SequenceEqual(pair.Second));

    /// <summary>
    /// デバイスの枠を置き換える。<see cref="ActionBindings.PlaceholderFlag"/> は変えない — ゲームはその場面で使わせない操作に、割り当てを持たせたままフラグを立てている。
    /// ゲームは枠を番号で指すので、ある枠は番号を変えずに中身だけを替え、足りない分は末尾に足す。
    /// </summary>
    public static void Write(ActionBindings action, DeviceCategory category, IReadOnlyList<IReadOnlyList<ProfileKey>> slots)
    {
        var groups = action.BindingGroup ??= [];
        var existing = Of(action, category).ToList();
        for (var i = 0; i < slots.Count; i++)
        {
            List<Binding> bindings = [.. slots[i].Select(key => key.ToBinding())];
            if (i < existing.Count) existing[i].Bindings = bindings;
            else groups.Add(new BindingGroup { Bindings = bindings });
        }
        foreach (var surplus in existing.Skip(slots.Count).Reverse())
        {
            if (ReferenceEquals(groups[^1], surplus)) groups.RemoveAt(groups.Count - 1);
            else foreach (var binding in surplus.Bindings!) (binding.ElementId, binding.ModifierElementId) = (Binding.Unassigned, 0);
        }
    }

    private static IEnumerable<BindingGroup> Of(ActionBindings action, DeviceCategory category) =>
        (action.BindingGroup ?? []).Where(group => DeviceCategories.Of(group) == category);
}
