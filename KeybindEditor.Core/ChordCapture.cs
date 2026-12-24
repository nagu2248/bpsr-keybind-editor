namespace KeybindEditor.Core;

/// <summary>「入力して設定」の入力から、補助キーと主のボタンを決める。最初に離した時点で、最後に押したボタンが主、最初に押したボタンが補助キーになる。</summary>
public sealed class ChordCapture
{
    private readonly List<(InputDevice Device, int ElementId)> _held = [];

    /// <summary>今押しているボタン。</summary>
    public Chord? Pressed => _held.Count switch
    {
        0 => null,
        1 => new Chord(_held[0].Device, _held[0].ElementId),
        _ => new Chord(_held[^1].Device, _held[^1].ElementId, _held[0].ElementId),
    };

    public void Press(InputDevice device, int elementId)
    {
        if (!_held.Contains((device, elementId))) _held.Add((device, elementId));
    }

    /// <returns>決まった組み合わせ。押していないボタンを離したときは null。</returns>
    public Chord? Release(InputDevice device, int elementId)
    {
        var result = _held.Contains((device, elementId)) ? Pressed : null;
        if (result is not null) _held.Clear();
        return result;
    }
}
