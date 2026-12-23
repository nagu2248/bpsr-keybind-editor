namespace KeybindEditor.Core;

/// <summary>操作の一覧の見出しと並び。</summary>
public static class ActionCategories
{
    private static readonly LocalizedText Other = new("その他", "Other");

    private static readonly (LocalizedText Name, int[] ActionIds)[] Categories =
    [
        (new("移動とアクション", "Movement and Actions"), [1, 3, 23, 4, 99, 2, 62, 5, 6, 186, 18, 38]),
        (new("戦闘", "Combat"), [7, 48, 8, 9, 10, 11, 47, 51, 49, 50, 120, 121, 122, 123, 17, 71, 119]),
        (new("カメラ", "Camera"), [25, 24]),
        (new("アイテム", "Items"), [13, 108, 109, 44, 19, 32, 187]),
        (new("クエストとマップ", "Quests and Map"), [26, 28, 22, 100, 106, 107]),
        (new("メニュー", "Menus"), [188, 36, 66, 30, 40, 85, 86, 87, 33, 84, 34, 61, 70, 35, 72, 21, 98, 185, 37, 189]),
        (new("チャットとパーティ", "Chat and Party"), [29, 69, 111, 112, 113, 114, 65, 67, 68]),
        (new("クイックホイール", "Quick Wheel"), [73, 74, 75, 76, 77, 78, 79, 80, 81, 82, 83]),
        (new("撮影", "Photo Mode"), [31, 56, 57, 58, 60, 63, 96, 97, 110]),
        (new("釣り", "Fishing"), [92, 88, 89, 90, 91, 93, 94, 95]),
        (new("演奏", "Performance"), [.. Enumerable.Range(124, 61)]),
        (new("コントローラーでのマウス操作", "Mouse Control with a Controller"), [115, 116, 117, 118]),
    ];

    /// <summary>その設定にある操作を見出しごとに並べる。どの見出しにも無い操作（更新で足されたもの）は最後の「その他」に入る。</summary>
    public static IReadOnlyList<(string Name, IReadOnlyList<int> ActionIds)> Of(InputConfiguration configuration)
    {
        var present = (configuration.ControlSchemes ?? [])
            .SelectMany(scheme => scheme.ActionBindings ?? [])
            .Select(action => action.ActionId)
            .Distinct()
            .ToList();
        var known = Categories.SelectMany(category => category.ActionIds).ToHashSet();
        return [.. Categories
            .Append((Other, [.. present.Where(id => !known.Contains(id))]))
            .Select(category => (category.Item1.Value, (IReadOnlyList<int>)[.. category.Item2.Where(present.Contains)]))
            .Where(category => category.Item2.Count > 0)];
    }
}
