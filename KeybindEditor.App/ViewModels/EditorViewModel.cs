using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KeybindEditor.Core;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.App.ViewModels;

/// <summary>選んだ操作の割り当ての編集。変更のたびに <see cref="MainViewModel"/> が作り直す。</summary>
public sealed partial class EditorViewModel : ObservableObject
{
    private readonly MainViewModel _owner;

    public EditorViewModel(MainViewModel owner, EditSession session, int actionId, DeviceCategory device, bool isSplit)
    {
        _owner = owner;
        Session = session;
        ActionId = actionId;
        Device = device;
        var schemes = session.ActiveSchemesOf(actionId, device);
        Title = session.Catalog.ActionLabel(actionId, session.SchemesOf(actionId)[0]);
        CanSplit = schemes.Count > 1;
        IsSplit = CanSplit && (isSplit || !session.IsSameInActiveSchemes(actionId, device));
        Note = KeybindCatalog.IsPerformanceKey(actionId) ? Localize("音域C3～B5での音名です。別の音域に切り替えると、同じキーで別のオクターブの音が鳴ります。", "This is the note in the register C3–B5. In another register, the same key plays a different octave.")
            : session.Catalog.IsEditable(actionId, device) ? null
            : Localize("ゲーム内の設定画面では変更できない操作ですが、ここで割り当てると使用できます。", "This action cannot be changed in the in-game settings, but a binding set here works.");
        Scenes = IsSplit
            ? [.. schemes.Select(scheme => new SceneEditor(this, Descriptions.Scene(scheme), [scheme], scheme))]
            : [new SceneEditor(this, null, session.SchemesOf(actionId), schemes[0])];
        Outcomes = Outcome.Of(this, schemes);
    }

    public EditSession Session { get; }
    public int ActionId { get; }
    public DeviceCategory Device { get; }
    public string Title { get; }
    public string? Note { get; }
    public bool CanSplit { get; }
    public bool IsSplit { get; }
    public IReadOnlyList<SceneEditor> Scenes { get; }
    public IReadOnlyList<Outcome> Outcomes { get; }
    public bool PlayStation => _owner.PlayStationLabels;

    [RelayCommand]
    private void Reset()
    {
        Session.ResetToDefault(ActionId, Device);
        _owner.OnEdited(isSplit: false);
    }

    /// <summary>場面ごとに分ける・まとめる。まとめるときは最初の場面の割り当てにそろえる。</summary>
    [RelayCommand]
    private void SetSplit(bool isSplit)
    {
        if (isSplit == IsSplit) return;
        if (!isSplit)
        {
            var first = Session.ActiveSchemesOf(ActionId, Device)[0];
            Session.SetSlots(Session.SchemesOf(ActionId), ActionId, Device, Session.Slots(first, ActionId, Device));
        }
        _owner.OnEdited(isSplit);
    }

    internal void Commit(IReadOnlyList<int> schemes, IReadOnlyList<IReadOnlyList<ProfileKey>> slots)
    {
        Session.SetSlots(schemes, ActionId, Device, slots);
        _owner.OnEdited(IsSplit);
    }

    internal void Listen(Action<Chord> assign) => _owner.Dialog = new CaptureDialog(_owner, Device, assign);

    internal void Unassign(Chord chord, IEnumerable<(int SchemeId, int ActionId)> targets)
    {
        foreach (var (schemeId, actionId) in targets) Session.Unassign(schemeId, actionId, chord);
        _owner.OnEdited(IsSplit);
    }
}

/// <summary>1 つの場面（まとめて変えるときは全場面）の枠。</summary>
public sealed partial class SceneEditor : ObservableObject
{
    private readonly EditorViewModel _editor;
    private readonly IReadOnlyList<int> _schemes;
    private readonly int _shown;

    /// <param name="schemes">変更を書く場面</param>
    /// <param name="shown">今の割り当てを読む場面</param>
    public SceneEditor(EditorViewModel editor, string? name, IReadOnlyList<int> schemes, int shown)
    {
        _shown = shown;
        _editor = editor;
        _schemes = schemes;
        Name = name;
        var slots = Saved;
        Slots = [.. slots.Select((slot, index) => new SlotEditor(this, index, slot))];
        if (Slots.Count == 0) AddSlot();
        AddAxisLabel = editor.Session.TypeOf(editor.ActionId) switch
        {
            InputType.Button => null,
            _ when editor.Device == DeviceCategory.KeyboardMouse && slots.Any(slot => slot.Any(key => InputElements.IsAxis(key.Device, key.Element))) => null,
            _ when editor.Device == DeviceCategory.Gamepad => Localize("スティックの割り当てを追加", "Add a stick binding"),
            InputType.AxisVector2 => Localize("ホイールの割り当てを追加", "Add a mouse wheel binding"),
            _ => Localize("マウス移動の割り当てを追加", "Add a mouse movement binding"),
        };
    }

    public string? Name { get; }
    public EditorViewModel Editor => _editor;

    /// <summary>スティックやホイールの枠を足すボタンの文言。押す操作と、もうマウスの枠がある操作では null。</summary>
    public string? AddAxisLabel { get; }

    [ObservableProperty]
    public partial IReadOnlyList<SlotEditor> Slots { get; private set; }

    private IReadOnlyList<IReadOnlyList<ProfileKey>> Saved => _editor.Session.Slots(_shown, _editor.ActionId, _editor.Device);

    /// <summary>空の枠を出す。ボタンを決めるまでは設定に入れない。</summary>
    [RelayCommand]
    private void AddSlot() => ShowBlank(BlankButtons());

    [RelayCommand]
    private void AddAxisSlot()
    {
        if (_editor.Device == DeviceCategory.Gamepad) ShowBlank([new ProfileKey(InputDevice.Gamepad, Binding.Unassigned)]);
        else Replace(FreeSlot(), MouseAxes());
    }

    private void ShowBlank(IReadOnlyList<ProfileKey> keys)
    {
        var index = FreeSlot();
        Slots = [.. Slots.Take(index), new SlotEditor(this, index, keys), .. Slots.Take(Saved.Count).Skip(index + 1)];
    }

    /// <summary>次に使う枠。外した後に空のまま残っている枠があれば、それを使う。</summary>
    private int FreeSlot() => Saved.TakeWhile(slot => slot.Any(key => key.Element >= 0)).Count();

    internal void Replace(int index, IReadOnlyList<ProfileKey> keys)
    {
        List<IReadOnlyList<ProfileKey>> slots = [.. Saved];
        if (index < slots.Count) slots[index] = keys;
        else slots.Add(keys);
        _editor.Commit(_schemes, slots);
    }

    internal void Remove(int index)
    {
        List<IReadOnlyList<ProfileKey>> slots = [.. Saved];
        if (index < slots.Count) slots.RemoveAt(index);
        _editor.Commit(_schemes, slots);
    }

    /// <summary>向きのある操作（移動など）は向きごとに 1 つずつ置く。向きの番号はゲームの割り当てと同じ（軸 1 = 横・2 = 縦、向き ±1）。</summary>
    private IReadOnlyList<ProfileKey> BlankButtons()
    {
        var device = _editor.Device == DeviceCategory.Gamepad ? InputDevice.Gamepad : InputDevice.Keyboard;
        (int Axis, int Direction)[] directions = _editor.Session.TypeOf(_editor.ActionId) switch
        {
            InputType.Vector2 => [(2, 1), (2, -1), (1, -1), (1, 1)],
            InputType.AxisVector2 => [(2, 1), (2, -1)],
            _ => [(0, 0)],
        };
        return [.. directions.Select(entry => new ProfileKey(device, Binding.Unassigned, 0, entry.Axis, entry.Direction))];
    }

    /// <summary>ゲームの既定の「ズーム」（ホイール）と「視点の回転」（マウスの動き）と同じ形。</summary>
    private IReadOnlyList<ProfileKey> MouseAxes() => _editor.Session.TypeOf(_editor.ActionId) == InputType.AxisVector2
        ? [new ProfileKey(InputDevice.Mouse, InputElements.Wheel, Axis: 2)]
        : [new ProfileKey(InputDevice.Mouse, InputElements.MouseHorizontal, Axis: 1), new ProfileKey(InputDevice.Mouse, InputElements.MouseVertical, Axis: 2)];
}

public sealed partial class SlotEditor
{
    private readonly SceneEditor _scene;
    private readonly int _index;
    private readonly ProfileKey[] _keys;

    public SlotEditor(SceneEditor scene, int index, IReadOnlyList<ProfileKey> keys)
    {
        _scene = scene;
        _index = index;
        _keys = [.. keys];
        Keys = [.. keys.Select((_, position) => new KeyEditor(this, position))];
    }

    public IReadOnlyList<KeyEditor> Keys { get; }
    public bool IsAssigned => _keys.Any(key => key.Element >= 0);
    public EditorViewModel Editor => _scene.Editor;

    internal ProfileKey this[int position]
    {
        get => _keys[position];
        set
        {
            var isDecided = value.Element >= 0 || _keys[position].Element >= 0;
            _keys[position] = value;
            // 補助キーだけを先に選んだ間は、ボタンが決まるまで設定に入れない
            if (isDecided) _scene.Replace(_index, [.. _keys]);
        }
    }

    [RelayCommand]
    private void Remove() => _scene.Remove(_index);
}

/// <param name="Element">0 は補助キー無し、−1 は割り当て無し。</param>
public sealed record KeyOption(InputDevice Device, int Element, string Name);

public sealed partial class KeyEditor
{
    private readonly SlotEditor _slot;
    private readonly int _position;

    public KeyEditor(SlotEditor slot, int position)
    {
        _slot = slot;
        _position = position;
        var key = slot[position];
        var isGamepad = slot.Editor.Device == DeviceCategory.Gamepad;
        InputDevice[] devices = isGamepad ? [InputDevice.Gamepad] : [InputDevice.Keyboard, InputDevice.Mouse];
        var modifierDevice = isGamepad ? InputDevice.Gamepad : InputDevice.Keyboard;
        // 向きの付いた割り当てと押す操作はボタン、向きの無い軸の割り当てはスティックやホイールから選ぶ
        IsButton = key.Direction != 0 || slot.Editor.Session.TypeOf(slot.Editor.ActionId) == InputType.Button;

        Modifiers = [new KeyOption(modifierDevice, 0, Descriptions.None), .. InputElements.Buttons(modifierDevice).Select(element => Option(modifierDevice, element))];
        Elements = WithCurrent(
            [new KeyOption(devices[0], Binding.Unassigned, Descriptions.Unassigned), .. devices.SelectMany(device => (IsButton ? InputElements.Buttons(device) : InputElements.Axes(device)).Select(element => Option(device, element)))],
            key);
        DirectionLabel = (key.Axis, key.Direction) switch
        {
            (2, > 0) => Localize("上", "Up"),
            (2, < 0) => Localize("下", "Down"),
            (1, < 0) => Localize("左", "Left"),
            (1, > 0) => Localize("右", "Right"),
            _ => null,
        };
    }

    public bool IsButton { get; }
    public string InputLabel =>
        !IsButton ? Localize("入力", "Input")
        : _slot.Editor.Device == DeviceCategory.Gamepad ? Localize("ボタン", "Button")
        : Localize("キー", "Key");
    public string? DirectionLabel { get; }
    public IReadOnlyList<KeyOption> Modifiers { get; }
    public IReadOnlyList<KeyOption> Elements { get; }

    public KeyOption? Modifier
    {
        get => Modifiers.FirstOrDefault(option => option.Element == _slot[_position].Modifier);
        set
        {
            if (value is not null && value.Element != _slot[_position].Modifier) _slot[_position] = _slot[_position] with { Modifier = value.Element };
        }
    }

    public KeyOption? Element
    {
        get => _slot[_position] is { Element: >= 0 } key
            ? Elements.FirstOrDefault(option => option.Device == key.Device && option.Element == key.Element)
            : Elements[0];
        set
        {
            if (value is null || value == Element) return;
            var key = _slot[_position] with { Device = value.Device, Element = value.Element };
            _slot[_position] = value.Element < 0 ? key with { Modifier = 0 } : key;
        }
    }

    [RelayCommand]
    private void Listen() => _slot.Editor.Listen(chord =>
        _slot[_position] = _slot[_position] with { Device = chord.Device, Element = chord.ElementId, Modifier = chord.Modifier });

    private KeyOption Option(InputDevice device, int element) => new(device, element, InputElements.Name(device, element, _slot.Editor.PlayStation));

    /// <summary>一覧に無いキーが保存に入っていても、選択が空にならないようにする。</summary>
    private IReadOnlyList<KeyOption> WithCurrent(List<KeyOption> options, ProfileKey key)
    {
        if (key.Element >= 0 && !options.Exists(option => option.Device == key.Device && option.Element == key.Element)) options.Add(Option(key.Device, key.Element));
        return options;
    }
}

/// <summary>割り当てたボタンを押すと起きること。</summary>
public sealed record Outcome(IReadOnlyList<Token> Tokens, IReadOnlyList<string> Actions, IReadOnlyList<string> Warnings, IReadOnlyList<ActionLink> Removals)
{
    internal static IReadOnlyList<Outcome> Of(EditorViewModel editor, IReadOnlyList<int> schemes)
    {
        var session = editor.Session;
        var descriptions = new Descriptions(session.Catalog, editor.PlayStation);
        var findings = session.FindingsBeyondDefaults;
        var chords = schemes
            .SelectMany(scheme => session.Slots(scheme, editor.ActionId, editor.Device))
            .SelectMany(slot => slot)
            .Where(key => key.Element >= 0 && !InputElements.IsAxis(key.Device, key.Element))
            .Select(key => new Chord(key.Device, key.Element, key.Modifier))
            .Distinct();
        var outcomes = chords.Select(Create);
        // 向きごとのキーが並ぶ操作では、知らせることのあるキーだけを出す
        return [.. session.TypeOf(editor.ActionId) == InputType.Button ? outcomes : outcomes.Where(outcome => outcome.Actions.Count > 1 || outcome.Warnings.Count > 0)];

        Outcome Create(Chord chord)
        {
            var using_ = schemes.Where(scheme => session.AssignedActions(scheme, chord).Contains(editor.ActionId)).ToList();
            var triggered = using_
                .SelectMany(scheme => InputRules.Triggered(session.Current, [scheme], chord).Select(action => (SchemeId: scheme, action.ActionId)))
                .GroupBy(entry => entry.ActionId)
                .OrderByDescending(group => group.Key == editor.ActionId)
                .ToList();
            var warnings = findings
                .Where(finding => using_.Contains(finding.SchemeId) && Concerns(finding, chord, editor.ActionId))
                .Select(descriptions.Finding)
                .Distinct();
            return new Outcome(
                Token.Of(chord, editor.PlayStation),
                [.. triggered.Select(group => Label(group.Key, [.. group.Select(entry => entry.SchemeId)], using_.Count))],
                [.. warnings],
                [.. triggered.Where(group => group.Key != editor.ActionId).Select(group => new ActionLink(
                    RemovalLabel(descriptions.Action(group.Key, group.First().SchemeId), descriptions.Chord(chord)),
                    new RelayCommand(() => editor.Unassign(chord, group.ToList()))))]);
        }

        static string RemovalLabel(string action, string chord) =>
            Localize($"「{action}」の {chord} の割り当てを解除", $"Unassign {chord} from “{action}”");

        string Label(int actionId, IReadOnlyList<int> schemeIds, int total)
        {
            var name = session.Catalog.ActionLabel(actionId, schemeIds[0]);
            return schemeIds.Count == total ? name : WithNote(name, string.Join(Localize("・", ", "), schemeIds.Select(Descriptions.Scene)));
        }
    }

    private static bool Concerns(Finding finding, Chord chord, int actionId) => finding switch
    {
        SharedButton shared => shared.Chord == chord,
        ModifierAlsoActs modifier => modifier.Chord.ElementId == chord.Modifier || (modifier.ActionId == actionId && modifier.Chord == chord),
        DeadBinding dead => dead.ActionId == actionId && dead.Chord == chord,
        NoWayOut exit => exit.ActionId == actionId,
        _ => false,
    };
}
