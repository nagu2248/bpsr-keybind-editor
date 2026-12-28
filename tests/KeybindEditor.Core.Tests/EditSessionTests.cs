using Xunit;

namespace KeybindEditor.Core.Tests;

public sealed class EditSessionTests
{
    private const int Play = 1;
    private const int Jump = 3;
    private const int AutoRun = 99;

    private readonly EditSession _session = new(InputConfiguration.Parse(Fixture.EditedInGame), Fixture.Game);

    [Fact]
    public void 変えてから元に戻すと保存と同じ内容になる()
    {
        Assert.Empty(_session.Changes.Bindings);
        var original = _session.Slots(Play, Jump, DeviceCategory.Gamepad);
        _session.SetSlots(_session.SchemesOf(Jump), Jump, DeviceCategory.Gamepad, [[new ProfileKey(InputDevice.Gamepad, 6)]]);
        Assert.Equal(_session.SchemesOf(Jump).Count, _session.Changes.Bindings.Count);

        _session.SetSlots(_session.SchemesOf(Jump), Jump, DeviceCategory.Gamepad, original);
        Assert.Empty(_session.Changes.Bindings);
    }

    [Fact]
    public void 新しい補助キーを使うと有効になり_押すと発動する()
    {
        const int l3 = 19;
        _session.SetSlots([Play], AutoRun, DeviceCategory.Gamepad, [[new ProfileKey(InputDevice.Gamepad, 16, Modifier: l3)]]);
        Assert.Equal([AutoRun], InputRules.Triggered(_session.Current, [Play], new Chord(InputDevice.Gamepad, 16, l3)).Select(action => action.ActionId));
    }

    [Fact]
    public void 版の違う保存でも編集でき_ほかの項目は残る()
    {
        var saved = InputConfiguration.Parse(Fixture.EditedInGame);
        saved.Version++;
        var session = new EditSession(saved, Fixture.Game);
        session.SetSlots([Play], Jump, DeviceCategory.Gamepad, [[new ProfileKey(InputDevice.Gamepad, 6)]]);
        Assert.False(session.IsKnownVersion);
        Assert.Equal(Jump, Assert.Single(session.Changes.Bindings).ActionId);
    }

    [Fact]
    public void 版の違う保存で変更を破棄しても_プロファイルから利用者の変更が消えない()
    {
        var saved = InputConfiguration.Parse(Fixture.EditedInGame);
        var original = Profile.Capture("元", Fixture.Defaults(), saved);
        saved.Version--;
        var session = new EditSession(saved, Fixture.Game);
        session.Load(original);
        session.SetSlots([Play], Jump, DeviceCategory.KeyboardMouse, [[new ProfileKey(InputDevice.Keyboard, 'l')]]);
        session.Revert();

        var profile = session.ToProfile("後");
        Assert.Equal(original.Bindings.Select(Item).Order(), profile.Bindings.Select(Item).Order());
        Assert.Equal('k', profile.Bindings.Single(entry => entry is { SchemeId: Play, ActionId: Jump }).Slots[0][0].Element);
        Assert.Equal(original.Modifiers.Single().Enabled, profile.Modifiers.Single().Enabled);
    }

    [Fact]
    public void 版の違う保存で_プロファイルの値を保存と同じ値へ戻した編集が残る()
    {
        var saved = InputConfiguration.Parse(Fixture.EditedInGame);
        saved.Version--;
        var session = new EditSession(saved, Fixture.Game);
        var before = session.Slots(Play, Jump, DeviceCategory.Gamepad);
        session.Load(new Profile
        {
            Name = "未適用",
            ConfigurationVersion = saved.Version,
            Bindings = [new ProfileBinding(Play, Jump, "Jump", DeviceCategory.Gamepad, [[new ProfileKey(InputDevice.Gamepad, 6)]])],
        });
        session.SetSlots([Play], Jump, DeviceCategory.Gamepad, before);

        var reloaded = new EditSession(saved, Fixture.Game);
        reloaded.Load(session.ToProfile("保存後"));
        Assert.Equal(before[0], reloaded.Slots(Play, Jump, DeviceCategory.Gamepad)[0]);
    }

    private static (int, int, DeviceCategory) Item(ProfileBinding entry) => (entry.SchemeId, entry.ActionId, entry.Device);

    [Fact]
    public void マウスのボタンを先に押しても補助キーにならない()
    {
        var capture = new ChordCapture();
        capture.Press(InputDevice.Mouse, 3);
        capture.Press(InputDevice.Keyboard, 'k');
        Assert.Equal(new Chord(InputDevice.Keyboard, 'k'), capture.Release(InputDevice.Keyboard, 'k'));
    }

    [Fact]
    public void 押して設定は先に押したボタンを補助キーにする()
    {
        var capture = new ChordCapture();
        capture.Press(InputDevice.Gamepad, 17);
        capture.Press(InputDevice.Gamepad, 19);
        Assert.Equal(new Chord(InputDevice.Gamepad, 19, 17), capture.Release(InputDevice.Gamepad, 17));
        Assert.Null(capture.Release(InputDevice.Gamepad, 19));
    }
}
