using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary>プロファイルを保存のキー設定へ適用する。</summary>
public static class ProfileApplier
{
    /// <summary>
    /// 今の設定をプロファイルのとおりにした写しを返す。
    /// </summary>
    /// <param name="defaults">
    /// 今の設定と同じ版の既定。プロファイルに無い項目をここへ戻す。null なら、プロファイルに無い項目は今のまま残す
    /// （ゲームが更新され、保存がまだ新しい版に直されていないとき）。
    /// </param>
    public static InputConfiguration Apply(InputConfiguration current, InputConfiguration? defaults, Profile profile)
    {
        if (defaults is not null && defaults.Version != current.Version)
            throw new ArgumentException($"デフォルトのバージョン {defaults.Version} がセーブデータのバージョン {current.Version} と異なります", nameof(defaults));

        var result = current.Clone();
        // 既定の中の一覧をそのまま使い回して書き換えるので、写しを渡す
        if (defaults is not null) Reset(result, defaults.Clone());

        foreach (var entry in profile.Bindings)
        {
            var action = result.FindBindings(entry.SchemeId, entry.ActionId)
                ?? throw new SaveFormatException(Localize($"システム {entry.SchemeId} に操作 {entry.ActionId}（{entry.ActionName}）がありません。", $"Context {entry.SchemeId} has no action {entry.ActionId} ({entry.ActionName})."));
            var name = result.FindDefinition(entry.ActionId)?.ActionName.Value;
            if (entry.ActionName is not null && name != entry.ActionName)
                throw new SaveFormatException(Localize($"操作 {entry.ActionId} が {entry.ActionName} から {name} に変更されています。", $"Action {entry.ActionId} has changed from {entry.ActionName} to {name}."));
            BindingSlots.Write(action, entry.Device, entry.Slots);
        }

        foreach (var entry in profile.Modifiers)
        {
            var modifiers = result.SchemeGroups?.Find(group => group.Id == entry.SchemeGroupId)?.ModifierConfiguration
                ?? throw new SaveFormatException(Localize($"システムのグループ {entry.SchemeGroupId} がありません。", $"Context group {entry.SchemeGroupId} does not exist."));
            SetEnabled(modifiers, entry.Device, [.. entry.Enabled]);
        }

        result.ActionGroups?.RemoveAll(group => profile.UnlinkedGroups.Contains(group.Id));
        if (defaults is not null) result.PlayerBindingOverrides = Overrides(result, defaults);
        return result;
    }

    private static void Reset(InputConfiguration target, InputConfiguration defaults)
    {
        foreach (var scheme in target.ControlSchemes ?? [])
        {
            foreach (var action in scheme.ActionBindings ?? [])
            {
                if (defaults.FindBindings(scheme.Id, action.ActionId) is not { } source) continue;
                action.BindingGroup = source.BindingGroup;
                action.PlaceholderFlag = source.PlaceholderFlag;
            }
        }
        foreach (var group in target.SchemeGroups ?? [])
        {
            var source = defaults.SchemeGroups?.Find(candidate => candidate.Id == group.Id)?.ModifierConfiguration;
            if (source is null || group.ModifierConfiguration is not { } modifiers) continue;
            modifiers.KeyboardEnabled = source.KeyboardEnabled;
            modifiers.GamepadEnabled = source.GamepadEnabled;
        }
        target.ActionGroups = defaults.ActionGroups;
        target.BehaviorSettings = defaults.BehaviorSettings;
    }

    private static void SetEnabled(ModifierConfiguration modifiers, DeviceCategory device, List<int> enabled)
    {
        if (device == DeviceCategory.Gamepad) modifiers.GamepadEnabled = enabled;
        else modifiers.KeyboardEnabled = enabled;
    }

    /// <summary>ゲームの更新で移される枠の印。既定にある枠だけを指せるので、足した枠は含めない。</summary>
    private static List<BindingOverride>? Overrides(InputConfiguration configuration, InputConfiguration defaults)
    {
        List<BindingOverride> overrides = [];
        foreach (var scheme in configuration.ControlSchemes ?? [])
        {
            foreach (var action in scheme.ActionBindings ?? [])
            {
                var original = defaults.FindBindings(scheme.Id, action.ActionId)?.BindingGroup ?? [];
                foreach (var (groupIndex, (group, source)) in (action.BindingGroup ?? []).Zip(original).Index())
                {
                    foreach (var (bindingIndex, (binding, before)) in (group.Bindings ?? []).Zip(source.Bindings ?? []).Index())
                    {
                        if (ProfileKey.From(binding) == ProfileKey.From(before)) continue;
                        overrides.Add(new BindingOverride
                        {
                            SchemeId = scheme.Id,
                            ActionId = action.ActionId,
                            GroupIndex = groupIndex,
                            BindingIndex = bindingIndex,
                        });
                    }
                }
            }
        }
        return overrides.Count > 0 ? overrides : defaults.PlayerBindingOverrides;
    }
}
