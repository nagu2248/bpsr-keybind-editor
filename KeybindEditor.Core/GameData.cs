using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary>インストールされているゲームの、既定のキー設定と操作の名前。</summary>
public sealed class GameData
{
    private readonly byte[] _defaults;

    /// <param name="defaults">既定のキー設定</param>
    /// <param name="settings">設定画面の行。読めなければ null</param>
    public GameData(byte[] defaults, IReadOnlyList<CatalogSetting>? settings)
    {
        _defaults = defaults;
        var configuration = Defaults();
        // 演奏の操作は演奏画面の設定で変更でき、変更できないものは既定の割り当てが固定（Lock）になっている
        var editable = (configuration.ControlSchemes ?? [])
            .SelectMany(scheme => scheme.ActionBindings ?? [])
            .Where(action => PerformanceActions.Contains(action.ActionId) && (action.BindingGroup ?? []).Exists(group => !group.Lock))
            .Select(action => action.ActionId)
            .ToHashSet();
        Catalog = new KeybindCatalog(
            (configuration.ActionDefines ?? []).ToDictionary(define => define.ActionId, define => define.ActionName.Value ?? ""),
            settings,
            editable);
    }

    public KeybindCatalog Catalog { get; }

    /// <summary>既定のキー設定。呼ぶたびに新しい写しを返す。</summary>
    public InputConfiguration Defaults() => InputConfiguration.Parse(_defaults);
}

/// <summary>操作の名前と、ゲームの設定画面での扱い。</summary>
public sealed class KeybindCatalog(IReadOnlyDictionary<int, string> internalNames, IReadOnlyList<CatalogSetting>? settings, IReadOnlySet<int> editablePerformance)
{
    /// <summary>「メインメニュー」から「UIを閉じる」に変わった設定に、ゲームの英語では前の役割のまま残っている名前。</summary>
    private const string OutdatedEnglishName = "Main Menu";

    /// <summary>ゲームに正しい英語名が無い設定の英語名。キーは <see cref="CatalogSetting.Id"/>。</summary>
    private static readonly Dictionary<int, string> EnglishNames = new()
    {
        [108] = "Close UI",
        [294] = "Rotate Camera",
        [295] = "Main Menu",
        [296] = "Cutscene QTE",
        [297] = "Chat Channel - Previous",
        [298] = "Chat Channel - Next",
        [299] = "Show/Hide Cursor",
        [300] = "Left Click with Controller",
        [301] = "Vertical Scroll with Controller",
        [302] = "Move Mouse Cursor with Controller",
        [303] = "Camera Zoom In/Out",
        [304] = "Show/Hide Cursor",
    };

    private readonly ILookup<int, CatalogSetting> _settings = (settings ?? []).ToLookup(setting => setting.ActionId);

    /// <summary>設定画面の表を読めたか。読めなければ、名前は内部名になる。</summary>
    public bool HasSettings { get; } = settings is not null;

    /// <summary>場面と言語に合う名前。ゲームに名前の無い操作は内部名。</summary>
    public string ActionLabel(int actionId, int schemeId)
    {
        // 同じ操作に、画面に出る名前と釣りなど別の場面の名前がある（通常攻撃とキャスト/フッキング）。出るものを優先する
        var setting = _settings[actionId]
            .OrderByDescending(row => row.SchemeId == schemeId)
            .ThenBy(row => row is { Keyboard: SettingState.Hidden, Gamepad: SettingState.Hidden })
            .ThenBy(row => row.Sort)
            .FirstOrDefault();
        string?[] names = [setting is null ? null : Label(setting), PerformanceActions.Label(actionId), internalNames.GetValueOrDefault(actionId)];
        return names.FirstOrDefault(name => !string.IsNullOrEmpty(name)) ?? Localize($"操作 {actionId}", $"Action {actionId}");
    }

    /// <summary>ゲームの設定画面で割り当てを変えられるか。</summary>
    public bool IsEditable(int actionId, DeviceCategory device) =>
        !HasSettings
        || (device == DeviceCategory.KeyboardMouse && editablePerformance.Contains(actionId))
        || _settings[actionId].Any(row => (device == DeviceCategory.Gamepad ? row.Gamepad : row.Keyboard) == SettingState.Editable);

    /// <summary>演奏の鍵盤の鍵か。鳴る音は選んでいる音域で変わる。</summary>
    public static bool IsPerformanceKey(int actionId) => PerformanceActions.IsKey(actionId);

    private static string Label(CatalogSetting setting)
    {
        var (japanese, english) = setting.Label;
        if (english is "" or OutdatedEnglishName) english = EnglishNames.GetValueOrDefault(setting.Id, english);
        return Localize(japanese.Length > 0 ? japanese : english, english.Length > 0 ? english : japanese);
    }
}

/// <summary>設定画面の 1 行にある操作。</summary>
public sealed record CatalogSetting(int Id, int ActionId, int SchemeId, int Sort, SettingState Keyboard, SettingState Gamepad, LocalizedText Label);

/// <summary>ゲームの設定画面での扱い。値はゲームの表と同じ。</summary>
public enum SettingState
{
    Editable,
    ReadOnly,
    Hidden,
}
