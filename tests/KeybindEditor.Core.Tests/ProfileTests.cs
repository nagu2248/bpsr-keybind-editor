using Xunit;

namespace KeybindEditor.Core.Tests;

public sealed class ProfileTests
{
    private const int Play = 1;
    private const int Jump = 3;
    private const int AutoRun = 99;

    [Fact]
    public void ゲームで変えた設定を取り出して既定へ適用すると同じ割り当てになる()
    {
        var edited = InputConfiguration.Parse(Fixture.EditedInGame);
        var profile = Profile.FromJson(Profile.Capture("テスト", Fixture.Defaults(), edited).ToJson());
        Assert.NotEmpty(profile.Bindings);

        var applied = ProfileApplier.Apply(Fixture.Defaults(), Fixture.Defaults(), profile);
        foreach (var scheme in edited.ControlSchemes!)
        {
            foreach (var action in scheme.ActionBindings!)
            {
                foreach (var category in Enum.GetValues<DeviceCategory>())
                {
                    Assert.True(BindingSlots.AreEqual(
                        BindingSlots.Read(action, category),
                        BindingSlots.Read(applied.FindBindings(scheme.Id, action.ActionId)!, category)), $"{scheme.Id}/{action.ActionId}/{category}");
                }
            }
        }
        Assert.Equal(Keys(edited), Keys(applied));
        Assert.Equal(edited.SchemeGroups![0].ModifierConfiguration!.GamepadEnabled!.Order(), applied.SchemeGroups![0].ModifierConfiguration!.GamepadEnabled!.Order());

        static IEnumerable<(int, int, int, int)> Keys(InputConfiguration configuration) =>
            configuration.PlayerBindingOverrides!.Select(item => (item.SchemeId, item.ActionId, item.GroupIndex, item.BindingIndex)).Order();
    }

    [Fact]
    public void 足した枠は末尾に置き_プロファイルから消すと既定へ戻る()
    {
        IReadOnlyList<IReadOnlyList<ProfileKey>> slot = [[new ProfileKey(InputDevice.Gamepad, 6, Modifier: 17)]];
        var profile = Empty() with { Bindings = [new ProfileBinding(Play, AutoRun, "AutoRun", DeviceCategory.Gamepad, slot)], UnlinkedGroups = [1] };

        var applied = ProfileApplier.Apply(Fixture.Defaults(), Fixture.Defaults(), profile);
        var groups = applied.FindBindings(Play, AutoRun)!.BindingGroup!;
        Assert.Equal(InputDevice.Keyboard, groups[0].Bindings![0].Device);
        Assert.Equal("LB + RT", InputElements.Describe(groups[1].Bindings![0]));
        Assert.Null(applied.PlayerBindingOverrides);
        Assert.DoesNotContain(applied.ActionGroups!, group => group.Id == 1);

        Assert.Equal(Fixture.Defaults().ToBytes(), ProfileApplier.Apply(applied, Fixture.Defaults(), Empty()).ToBytes());
    }

    /// <summary>ゲームはメニュー画面のジャンプなどに、割り当てを持たせたまま無効のフラグを立てている。</summary>
    [Fact]
    public void ゲームが無効にした場面の操作を有効にしない()
    {
        const int ui = 2;
        const int a = 7;
        IReadOnlyList<IReadOnlyList<ProfileKey>> slot = [[new ProfileKey(InputDevice.Gamepad, a)]];
        var profile = Empty() with { Bindings = [new ProfileBinding(ui, Jump, "Jump", DeviceCategory.Gamepad, slot)] };
        var applied = ProfileApplier.Apply(Fixture.Defaults(), Fixture.Defaults(), profile);
        Assert.DoesNotContain(Jump, InputRules.Triggered(applied, [ui], new Chord(InputDevice.Gamepad, a)).Select(action => action.ActionId));
    }

    [Fact]
    public void ゲームが書いた設定に同じ内容のプロファイルを適用しても変わらない()
    {
        var edited = InputConfiguration.Parse(Fixture.EditedInGame);
        var applied = ProfileApplier.Apply(edited, Fixture.Defaults(), Profile.Capture("テスト", Fixture.Defaults(), edited));
        applied.PlayerBindingOverrides = edited.PlayerBindingOverrides;
        Assert.Equal(edited.ToBytes(), applied.ToBytes());
    }

    [Fact]
    public void 既定の版が分からないときはプロファイルに無い変更を残す()
    {
        var edited = InputConfiguration.Parse(Fixture.EditedInGame);
        edited.Version++;
        Assert.Throws<ArgumentException>(() => ProfileApplier.Apply(edited, Fixture.Defaults(), Empty()));
        Assert.Equal(edited.ToBytes(), ProfileApplier.Apply(edited, null, Empty()).ToBytes());
    }

    [Fact]
    public void 操作の番号の意味が変わっていたら適用しない()
    {
        var profile = Empty() with { Bindings = [new ProfileBinding(Play, Jump, "Fly", DeviceCategory.Gamepad, [])] };
        Assert.Throws<SaveFormatException>(() => ProfileApplier.Apply(Fixture.Defaults(), Fixture.Defaults(), profile));
    }

    private static Profile Empty() => new() { Name = "空", ConfigurationVersion = Fixture.Defaults().Version };
}
