namespace KeybindEditor.Core.Tests;

/// <summary>ゲームと同じ形の、小さな既定のキー設定と操作の名前。操作と場面の番号はゲームと同じ。</summary>
internal static class SampleGame
{
    private const int Play = 1;
    private const int UI = 2;
    private const int Photo = 3;
    private const int Fishing = 5;
    private const int Performance = 7;
    private const int LeftCtrl = 306;
    private const int LB = 17;
    private const int RB = 18;
    private const int LT = 5;

    public static GameData Create() => new(Configuration().ToBytes(), Settings());

    private static InputConfiguration Configuration() => new()
    {
        Version = 10,
        ControlSchemes =
        [
            Scheme(Play, "Play",
                Action(1, Move, Pad(21)),
                Action(3, Key(' '), Pad(8)),
                Action(4, Key(304), Mouse(1), Pad(7)),
                Action(7, Mouse(0), Pad(10)),
                Action(21, Key('\\', LeftCtrl), Pad(13, LB)),
                Action(22, Key('v'), Pad(24, RB)),
                Action(26, Key('m'), Pad(13)),
                Action(29, Key('j'), Pad(13)),
                Action(62, Key('g'), Pad(19, RB)),
                Action(65, Key('i', LeftCtrl)),
                Action(99, Key('=')),
                Action(100, Key('v'), Pad(24, RB))),
            Scheme(UI, "UI",
                Disabled(Action(1, Move, Pad(21))),
                Disabled(Action(3, Key(' '), Pad(8))),
                Disabled(Action(29, Key('j'), Pad(13))),
                Action(36, Key(27), Pad(7)),
                Action(65, Key('i', LeftCtrl)),
                Action(99, Key('='))),
            Scheme(Photo, "TakePhotoCommon", Action(63, Zoom, Pad(22, RB))),
            Scheme(Fishing, "Fishing", Action(29, Key('j'), Pad(13))),
            Scheme(Performance, "BandPerformance", Action(29, Key('/'))),
        ],
        BehaviorSettings = new BehaviorSettings { Name = "Default", LongPressThreshold = 0.5f },
        ActionDefines =
        [
            Define(1, "Move", InputType.Vector2), Define(3, "Jump"), Define(4, "Dash"), Define(7, "ComAttack"), Define(21, "HideUI"),
            Define(22, "TrackQuest"), Define(26, "EnableMap"), Define(29, "Chat"), Define(36, "ExitUI"), Define(62, "Mounts"),
            Define(63, "TakePhotoZoom", InputType.AxisVector2),
            Define(65, "TeamVoice"), Define(99, "AutoRun"), Define(100, "PathFinding"),
        ],
        ActionGroups =
        [
            new ActionGroup { Id = 1, Category = 2, ActionIds = [26, 29] },
            new ActionGroup { Id = 8, Category = 1, ActionIds = [22, 100] },
        ],
        SchemeGroups =
        [
            Group(1, [Play, UI, Photo, Fishing], [LeftCtrl], [LB, RB, LT]),
            Group(3, [Performance], [], []),
        ],
    };

    private static List<CatalogSetting> Settings() =>
    [
        Setting(2, 1, "移動", "Move", gamepad: SettingState.ReadOnly),
        Setting(7, 3, "ジャンプ", "Jump"),
        Setting(8, 4, "ダッシュ", "Sprint"),
        Setting(11, 7, "通常攻撃", "Basic Attack", keyboard: SettingState.ReadOnly),
        Setting(143, 21, "UI非表示", "Hide UI"),
        Setting(27, 22, "目標を追跡", "Track Target"),
        Setting(101, 26, "マップ", "Map", gamepad: SettingState.ReadOnly),
        Setting(102, 29, "ソーシャルモード", "Chat", gamepad: SettingState.ReadOnly),
        // ゲームの英語では、前の役割の名前のまま残っている
        Setting(108, 36, "UIを閉じる", "Main Menu", SettingState.Hidden, SettingState.Hidden),
        Setting(131, 62, "乗り物", "Mount"),
        Setting(303, 63, "カメラのズームイン/アウト", "Camera Zoom", scheme: Photo),
        // 画面に出ない行にも同じ操作の別の名前がある
        Setting(31, 65, "別の名前", "Another Name", SettingState.Hidden, SettingState.Hidden),
        Setting(132, 65, "パーティボイス切替", "Team Voice Chat Switch", gamepad: SettingState.Hidden),
        Setting(137, 99, "オートラン", "Auto Run", gamepad: SettingState.Hidden),
        Setting(154, 100, "長押しで追跡", "Hold to Navigate", SettingState.Hidden, SettingState.Hidden),
    ];

    private static CatalogSetting Setting(
        int id, int actionId, string japanese, string english, SettingState keyboard = SettingState.Editable, SettingState gamepad = SettingState.Editable, int scheme = Play) =>
        new(id, actionId, scheme, id, keyboard, gamepad, new LocalizedText(japanese, english));

    private static BindingGroup Move => new()
    {
        Bindings = [Direction('w', 2, 1), Direction('s', 2, -1), Direction('a', 1, -1), Direction('d', 1, 1)],
    };

    private static BindingGroup Zoom => new() { Bindings = [Direction('u', 2, -1), Direction('o', 2, 1)] };

    private static Binding Direction(int key, int axis, int direction) =>
        new() { DeviceType = (int)InputDevice.Keyboard, ElementId = key, AxisType = axis, Direction = direction };

    private static BindingGroup Key(int key, int modifier = 0) => Slot(InputDevice.Keyboard, key, modifier);
    private static BindingGroup Mouse(int button) => Slot(InputDevice.Mouse, button, 0);
    private static BindingGroup Pad(int button, int modifier = 0) => Slot(InputDevice.Gamepad, button, modifier);

    private static BindingGroup Slot(InputDevice device, int element, int modifier) =>
        new() { Bindings = [new Binding { DeviceType = (int)device, ElementId = element, ModifierElementId = modifier }] };

    private static ActionBindings Action(int id, params BindingGroup[] slots) => new() { ActionId = id, BindingGroup = [.. slots] };

    private static ActionBindings Disabled(ActionBindings action)
    {
        action.PlaceholderFlag = (int)DeviceCategory.Gamepad;
        return action;
    }

    private static ControlScheme Scheme(int id, string name, params ActionBindings[] actions) => new() { Id = id, Name = name, ActionBindings = [.. actions] };

    private static ActionDefinition Define(int id, string name, InputType type = InputType.Button) => new() { ActionId = id, ActionName = name, InputType = (int)type };

    private static SchemeGroup Group(int id, List<int> schemes, List<int> keyboard, List<int> gamepad) => new()
    {
        Id = id,
        SchemeIds = schemes,
        ModifierConfiguration = new ModifierConfiguration { KeyboardDefaultEnabled = keyboard, GamepadDefaultEnabled = gamepad },
    };
}
