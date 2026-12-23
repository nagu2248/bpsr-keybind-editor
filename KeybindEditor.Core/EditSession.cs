namespace KeybindEditor.Core;

/// <summary>1 つの保存の編集。変更はプロファイルにまとめ、保存への書き込みは呼び出し側が <see cref="SaveStore"/> で行う。</summary>
public sealed class EditSession
{
    private readonly InputConfiguration _shippedDefaults;
    private readonly InputConfiguration? _defaults;
    private Profile? _loaded;

    /// <param name="saved">ゲームの保存にある設定</param>
    /// <param name="game">インストールされているゲーム</param>
    public EditSession(InputConfiguration saved, GameData game)
    {
        Saved = saved;
        Catalog = game.Catalog;
        _shippedDefaults = game.Defaults();
        _defaults = saved.Version == _shippedDefaults.Version ? _shippedDefaults : null;
        Current = saved.Clone();
    }

    public KeybindCatalog Catalog { get; }
    public InputConfiguration Saved { get; }
    public InputConfiguration Current { get; private set; }

    /// <summary>ゲームの既定が保存と同じ版か。違えば、プロファイルに無い項目は今のまま残る。</summary>
    public bool IsKnownVersion => _defaults is not null;

    /// <summary>更新の後にゲームをまだ起動していないか。保存は次の起動でゲームが新しい版に直す。</summary>
    public bool IsBeforeMigration => Saved.Version < _shippedDefaults.Version;

    /// <summary>保存から変わるところ。</summary>
    public Profile Changes => Profile.Capture("", Saved, Current);

    public IReadOnlyList<Finding> NewFindings => ConfigurationCheck.NewFindings(Saved, Current);

    /// <summary>ゲームの既定では起きないこと。</summary>
    public IReadOnlyList<Finding> FindingsBeyondDefaults => ConfigurationCheck.NewFindings(_shippedDefaults, Current);

    /// <summary>その組み合わせを割り当てた操作。</summary>
    public IReadOnlyList<int> AssignedActions(int schemeId, Chord chord) =>
        [.. InputRules.ActiveBindings(Current, [schemeId])
            .Where(entry => new Chord(entry.Binding.Device, entry.Binding.ElementId, entry.Binding.ModifierElementId) == chord)
            .Select(entry => entry.ActionId)
            .Distinct()];

    /// <summary>その場面の割り当てで使っている修飾キー。</summary>
    public IReadOnlyList<int> UsedModifiers(int schemeId, DeviceCategory device) =>
        [.. InputRules.ActiveBindings(Current, [schemeId])
            .Where(entry => DeviceCategories.Of(entry.Binding.Device) == device && entry.Binding.ModifierElementId > 0)
            .Select(entry => entry.Binding.ModifierElementId)
            .Distinct()
            .OrderBy(InputElements.Buttons(device == DeviceCategory.Gamepad ? InputDevice.Gamepad : InputDevice.Keyboard).ToList().IndexOf)];

    public InputType TypeOf(int actionId) => (InputType)(Current.FindDefinition(actionId)?.InputType ?? 0);

    /// <summary>
    /// 今の設定をプロファイルにする。既定の版が分からないときに既定との差を取ると、ゲームが変えた既定まで利用者の変更になるので、
    /// 読み込んだプロファイルに保存からの変更を重ねる。
    /// </summary>
    public Profile ToProfile(string name) => IsKnownVersion
        ? Profile.Capture(name, _shippedDefaults, Current)
        : (_loaded ?? new Profile { Name = name, ConfigurationVersion = Saved.Version }).With(name, Changes);

    public void Load(Profile profile)
    {
        Current = ProfileApplier.Apply(Saved, _defaults, profile);
        _loaded = profile;
    }

    /// <summary>保存にある設定へ戻す。</summary>
    public void Revert()
    {
        Current = Saved.Clone();
        _loaded = null;
    }

    /// <summary>その操作がある場面。</summary>
    public IReadOnlyList<int> SchemesOf(int actionId) =>
        [.. (Current.ControlSchemes ?? []).Where(scheme => Current.FindBindings(scheme.Id, actionId) is not null).Select(scheme => scheme.Id)];

    /// <summary>その装置での操作が有効な場面。どの場面でも無効なら、操作があるすべての場面。</summary>
    public IReadOnlyList<int> ActiveSchemesOf(int actionId, DeviceCategory device)
    {
        var all = SchemesOf(actionId);
        List<int> active = [.. all.Where(scheme => (Current.FindBindings(scheme, actionId)!.PlaceholderFlag & (int)device) == 0)];
        return active.Count > 0 ? active : all;
    }

    public IReadOnlyList<IReadOnlyList<ProfileKey>> Slots(int schemeId, int actionId, DeviceCategory device) =>
        Current.FindBindings(schemeId, actionId) is { } action ? BindingSlots.Read(action, device) : [];

    public bool IsSameInActiveSchemes(int actionId, DeviceCategory device)
    {
        var all = ActiveSchemesOf(actionId, device).Select(scheme => Slots(scheme, actionId, device)).ToList();
        return all.Skip(1).All(slots => BindingSlots.AreEqual(slots, all[0]));
    }

    public void SetSlots(IEnumerable<int> schemeIds, int actionId, DeviceCategory device, IReadOnlyList<IReadOnlyList<ProfileKey>> slots) => Edit(configuration =>
    {
        foreach (var schemeId in schemeIds)
        {
            if (configuration.FindBindings(schemeId, actionId) is not { } action) continue;
            BindingSlots.Write(action, device, slots);
            EnableModifiers(configuration, schemeId, device, slots.SelectMany(slot => slot).Select(key => key.Modifier));
        }
    });

    public void ResetToDefault(int actionId, DeviceCategory device)
    {
        foreach (var schemeId in SchemesOf(actionId))
        {
            var original = _shippedDefaults.FindBindings(schemeId, actionId) is { } action ? BindingSlots.Read(action, device) : [];
            SetSlots([schemeId], actionId, device, original);
        }
    }

    /// <summary>操作から、そのボタンの割り当てだけを外す。</summary>
    public void Unassign(int schemeId, int actionId, Chord chord)
    {
        if (DeviceCategories.Of(chord.Device) is not { } device) return;
        SetSlots([schemeId], actionId, device, [.. Slots(schemeId, actionId, device).Select(slot => (IReadOnlyList<ProfileKey>)[.. slot.Select(key =>
            new Chord(key.Device, key.Element, key.Modifier) == chord ? key with { Element = Binding.Unassigned, Modifier = 0 } : key)])]);
    }

    public IReadOnlyList<ActionGroup> DefaultLinks => _shippedDefaults.ActionGroups ?? [];

    public bool IsLinked(int groupId) => Current.ActionGroups?.Exists(group => group.Id == groupId) == true;

    public void SetLinked(int groupId, bool linked) => Edit(configuration =>
    {
        var groups = configuration.ActionGroups ??= [];
        if (!linked) groups.RemoveAll(group => group.Id == groupId);
        else if (!groups.Exists(group => group.Id == groupId)) groups.Add(DefaultLinks.First(group => group.Id == groupId));
    });

    /// <summary>この設定画面で一緒に変わる操作。</summary>
    public IReadOnlyList<int> LinkedActions(int actionId, DeviceCategory device) =>
        [.. (Current.ActionGroups ?? [])
            .Where(group => group.Category == (device == DeviceCategory.Gamepad ? 2 : 1) && group.ActionIds?.Contains(actionId) == true)
            .SelectMany(group => group.ActionIds!)
            .Where(id => id != actionId)];

    // 差に直してから適用し直すと、既定と同じになった項目の PlayerBindingOverrides や連動の組の並びも既定へ戻る
    private void Edit(Action<InputConfiguration> change)
    {
        var edited = Current.Clone();
        change(edited);
        Current = _defaults is null ? edited : ProfileApplier.Apply(Saved, _defaults, Profile.Capture("", _defaults, edited));
    }

    /// <summary>使った修飾キーを有効にする。有効にするだけでは、ほかの割り当ての動きは変わらない。</summary>
    private static void EnableModifiers(InputConfiguration configuration, int schemeId, DeviceCategory device, IEnumerable<int> used)
    {
        var modifiers = configuration.SchemeGroups?.Find(group => group.SchemeIds?.Contains(schemeId) == true)?.ModifierConfiguration;
        if (modifiers is null) return;
        var enabled = modifiers.Enabled(device);
        var added = used.Where(element => element > 0 && !enabled.Contains(element)).Distinct().ToList();
        if (added.Count == 0) return;
        if (device == DeviceCategory.Gamepad) modifiers.GamepadEnabled = [.. enabled, .. added];
        else modifiers.KeyboardEnabled = [.. enabled, .. added];
    }
}
