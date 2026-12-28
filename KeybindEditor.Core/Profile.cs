using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary>
/// 利用者の設定の正。ゲームの既定との差だけを持つ。
/// ゲームは更新のときに重複・固定の枠・足した枠を落とすので、保存ファイルでなくこちらから適用し直す。
/// </summary>
public sealed record Profile
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public required string Name { get; init; }

    /// <summary>差を取った既定の <see cref="InputConfiguration.Version"/>。</summary>
    public required int ConfigurationVersion { get; init; }

    public IReadOnlyList<ProfileBinding> Bindings { get; init; } = [];
    public IReadOnlyList<ProfileModifiers> Modifiers { get; init; } = [];

    /// <summary>設定画面での連動を外した組（<see cref="ActionGroup.Id"/>）。</summary>
    public IReadOnlyList<int> UnlinkedGroups { get; init; } = [];

    /// <summary>既定と今の設定の差を取る。</summary>
    public static Profile Capture(string name, InputConfiguration defaults, InputConfiguration current)
    {
        var bindings =
            from scheme in current.ControlSchemes ?? []
            from action in scheme.ActionBindings ?? []
            from category in Enum.GetValues<DeviceCategory>()
            let slots = BindingSlots.Read(action, category)
            let original = defaults.FindBindings(scheme.Id, action.ActionId) is { } source ? BindingSlots.Read(source, category) : []
            where !BindingSlots.AreEqual(slots, original)
            select new ProfileBinding(scheme.Id, action.ActionId, current.FindDefinition(action.ActionId)?.ActionName.Value, category, slots);

        var modifiers =
            from schemeGroup in current.SchemeGroups ?? []
            from category in Enum.GetValues<DeviceCategory>()
            let enabled = schemeGroup.ModifierConfiguration?.Enabled(category) ?? []
            let original = defaults.SchemeGroups?.Find(candidate => candidate.Id == schemeGroup.Id)?.ModifierConfiguration?.Enabled(category) ?? []
            where !enabled.ToHashSet().SetEquals(original)
            select new ProfileModifiers(schemeGroup.Id, category, enabled);

        var currentGroups = (current.ActionGroups ?? []).Select(group => group.Id).ToHashSet();
        return new Profile
        {
            Name = name,
            ConfigurationVersion = current.Version,
            Bindings = [.. bindings],
            Modifiers = [.. modifiers],
            UnlinkedGroups = [.. (defaults.ActionGroups ?? []).Select(group => group.Id).Where(id => !currentGroups.Contains(id))],
        };
    }

    /// <summary>
    /// 既定が分からないときに、利用者が変えた項目の今の値を集める。項目は、<paramref name="customized"/> にあるもの・
    /// 保存に変えた印（<see cref="InputConfiguration.PlayerBindingOverrides"/>）があるもの・保存から変えたもの。
    /// </summary>
    internal static Profile CaptureCustomized(string name, InputConfiguration saved, InputConfiguration current, Profile? customized)
    {
        var changes = Capture(name, saved, current);
        var marked =
            from entry in saved.PlayerBindingOverrides ?? []
            let slot = saved.FindBindings(entry.SchemeId, entry.ActionId)?.BindingGroup?.ElementAtOrDefault(entry.GroupIndex)
            let category = slot is null ? null : DeviceCategories.Of(slot)
            where category is not null
            select (entry.SchemeId, entry.ActionId, Device: category.Value);
        var bindings =
            from item in (customized?.Bindings ?? []).Concat(changes.Bindings).Select(entry => (entry.SchemeId, entry.ActionId, entry.Device)).Union(marked)
            let action = current.FindBindings(item.SchemeId, item.ActionId)
            where action is not null
            select new ProfileBinding(item.SchemeId, item.ActionId, current.FindDefinition(item.ActionId)?.ActionName.Value, item.Device, BindingSlots.Read(action, item.Device));

        var modifiers =
            from schemeGroup in current.SchemeGroups ?? []
            from category in Enum.GetValues<DeviceCategory>()
            where schemeGroup.ModifierConfiguration?.IsCustomized(category) == true
                || (customized?.Modifiers ?? []).Concat(changes.Modifiers).Any(entry => entry.SchemeGroupId == schemeGroup.Id && entry.Device == category)
            select new ProfileModifiers(schemeGroup.Id, category, schemeGroup.ModifierConfiguration?.Enabled(category) ?? []);

        var currentGroups = (current.ActionGroups ?? []).Select(group => group.Id).ToHashSet();
        return new Profile
        {
            Name = name,
            ConfigurationVersion = customized?.ConfigurationVersion ?? saved.Version,
            Bindings = [.. bindings],
            Modifiers = [.. modifiers],
            UnlinkedGroups = [.. (customized?.UnlinkedGroups ?? []).Union(changes.UnlinkedGroups).Where(id => !currentGroups.Contains(id))],
        };
    }

    public static Profile FromJson(string json)
    {
        try
        {
            var profile = JsonSerializer.Deserialize<Profile>(json, Options) ?? throw new SaveFormatException(Localize("プロファイルが空です。", "The profile is empty."));
            return profile.SchemaVersion == CurrentSchemaVersion
                ? profile
                : throw new SaveFormatException(Localize($"プロファイル形式 {profile.SchemaVersion} には対応していません（対応: {CurrentSchemaVersion}）。", $"Profile format {profile.SchemaVersion} is not supported (supported: {CurrentSchemaVersion})."));
        }
        catch (JsonException error)
        {
            throw new SaveFormatException(Localize($"プロファイルを読み込めませんでした: {error.Message}", $"The profile could not be read: {error.Message}"));
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options);
}

/// <summary>1 つの場面・操作・デバイスの割り当ての全部（既定と違うものだけを持つ）。</summary>
/// <param name="ActionName">操作の内部名。番号の意味が版で変わったことに気付くために持つ。</param>
public sealed record ProfileBinding(
    int SchemeId, int ActionId, string? ActionName, DeviceCategory Device, IReadOnlyList<IReadOnlyList<ProfileKey>> Slots);

public sealed record ProfileModifiers(int SchemeGroupId, DeviceCategory Device, IReadOnlyList<int> Enabled);

/// <summary>割り当て 1 つ。番号の意味は <see cref="Binding"/> と同じ。</summary>
public sealed record ProfileKey(InputDevice Device, int Element, int Modifier = 0, int Axis = 0, int Direction = 0)
{
    public static ProfileKey From(Binding binding) =>
        new(binding.Device, binding.ElementId, binding.ModifierElementId, binding.AxisType, binding.Direction);

    public Binding ToBinding() => new()
    {
        DeviceType = (int)Device,
        ElementId = Element,
        ModifierElementId = Modifier,
        AxisType = Axis,
        Direction = Direction,
    };
}
