using Xunit;

namespace KeybindEditor.Core.Tests;

/// <summary>期待値はゲームで確かめた結果（GAME-BEHAVIOR.md）。</summary>
public sealed class InputRulesTests
{
    private const int Play = 1;
    private const int Jump = 3;
    private const int Dash = 4;
    private const int ComAttack = 7;
    private const int HideUI = 21;
    private const int EnableMap = 26;
    private const int LeftCtrl = 306;

    private readonly InputConfiguration _configuration = Fixture.Defaults();

    [Fact]
    public void 同じキーの操作はすべて発動する()
    {
        Add(Jump, '-');
        Add(HideUI, '-');
        Assert.Equal([Jump, HideUI], Press('-'));
    }

    [Fact]
    public void 候補に無いキーも補助キーにでき_同じキーの単独の操作は抑止される()
    {
        EnableModifiers(LeftCtrl, '8');
        Add(EnableMap, '7', '8');
        Add(Dash, '7');
        Add(Jump, '8');
        Assert.Equal([EnableMap], Press('7', '8'));
        Assert.Equal([Dash], Press('7'));
        Assert.Equal([Jump], Press('8'));
    }

    [Fact]
    public void 有効にしていない補助キーの組み合わせは発動しない()
    {
        Add(EnableMap, '7', '8');
        Add(Dash, '7');
        Assert.Equal([Dash], Press('7', '8'));
    }

    [Fact]
    public void 組み合わせの無いボタンは補助キーを押していても発動する() => Assert.Equal([Jump], Press(' ', LeftCtrl));

    [Fact]
    public void 通常攻撃はキーボードのキーで発動しない()
    {
        Add(ComAttack, '7');
        Assert.Empty(Press('7'));
        Assert.Contains(ComAttack, InputRules.Triggered(_configuration, [Play], new Chord(InputDevice.Mouse, 0)).Select(action => action.ActionId));
    }

    [Fact]
    public void 一覧に無いキーでは発動しない()
    {
        const int insert = 277;
        Add(Jump, insert);
        Assert.Empty(Press(insert));
        Assert.Equal([new DeadBinding(Play, Jump, new Chord(InputDevice.Keyboard, insert), BindingProblem.UnreadableElement)],
            ConfigurationCheck.NewFindings(Fixture.Defaults(), _configuration));
    }

    [Fact]
    public void デバイスのフラグが立った操作は飛ばされる()
    {
        Add(Jump, '-');
        _configuration.FindBindings(Play, Jump)!.PlaceholderFlag = (int)DeviceCategory.KeyboardMouse;
        Assert.Empty(Press('-'));
    }

    [Fact]
    public void 警告は既定に無いものだけを出す()
    {
        Assert.Empty(ConfigurationCheck.NewFindings(Fixture.Defaults(), Fixture.Defaults()));

        Add(HideUI, ' ');
        EnableModifiers(LeftCtrl, 'g');
        Add(EnableMap, 'x', 'g');
        var findings = ConfigurationCheck.NewFindings(Fixture.Defaults(), _configuration);
        Assert.Contains(new SharedButton(Play, new Chord(InputDevice.Keyboard, ' '), [Jump, HideUI]), findings);
        Assert.Contains(new ModifierAlsoActs(Play, new Chord(InputDevice.Keyboard, 'g'), 62), findings);
        Assert.Equal(2, findings.Count);
    }

    [Fact]
    public void 既定で同じボタンの操作は_ボタンを変えても警告しない()
    {
        foreach (var actionId in new[] { 22, 100 })
            _configuration.FindBindings(Play, actionId)!.BindingGroup!.Find(group => DeviceCategories.Of(group) == DeviceCategory.Gamepad)!.Bindings![0].ElementId = 16;
        Assert.Empty(ConfigurationCheck.NewFindings(Fixture.Defaults(), _configuration));
    }

    [Fact]
    public void 閉じる操作がどこからも押せなければ知らせる()
    {
        foreach (var binding in _configuration.FindBindings(2, 36)!.BindingGroup!.SelectMany(group => group.Bindings!)) binding.ElementId = Binding.Unassigned;
        Assert.Contains(new NoWayOut(2, 36), ConfigurationCheck.NewFindings(Fixture.Defaults(), _configuration));
    }

    private IEnumerable<int> Press(int key, int modifier = 0) =>
        InputRules.Triggered(_configuration, [Play], new Chord(InputDevice.Keyboard, key, modifier)).Select(action => action.ActionId);

    private void Add(int actionId, int key, int modifier = 0) => _configuration.FindBindings(Play, actionId)!.BindingGroup!.Add(
        new BindingGroup { Bindings = [new Binding { DeviceType = (int)InputDevice.Keyboard, ElementId = key, ModifierElementId = modifier }] });

    private void EnableModifiers(params int[] keys) =>
        _configuration.SchemeGroups!.Find(group => group.SchemeIds!.Contains(Play))!.ModifierConfiguration!.KeyboardEnabled = [.. keys];
}
