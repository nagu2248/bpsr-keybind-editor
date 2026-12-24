using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary>演奏の操作の表示名。ゲームの設定画面の表に無く、名前も付いていないので、演奏画面の表示に合わせてここで付ける。</summary>
internal static class PerformanceActions
{
    private const int FirstKey = 124;
    private const int LastKey = 159;

    private static readonly string[] Notes = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    private static readonly Dictionary<int, LocalizedText> Others = new()
    {
        [160] = new("奏法1", "Technique 1"),
        [161] = new("奏法2", "Technique 2"),
        [162] = new("奏法3", "Technique 3"),
        [163] = new("奏法4", "Technique 4"),
        [164] = new("奏法5", "Technique 5"),
        [165] = new("音色1", "Tone 1"),
        [166] = new("音色2", "Tone 2"),
        [167] = new("音色3", "Tone 3"),
        [168] = new("音色4", "Tone 4"),
        [169] = new("サステインペダル", "Sustain Pedal"),
        [170] = new("左のエリアに切り替え", "Switch to Left Register"),
        [171] = new("右のエリアに切り替え", "Switch to Right Register"),
        [172] = new("音域C0～B2に切り替え", "Switch to Register C0–B2"),
        [173] = new("音域C3～B5に切り替え", "Switch to Register C3–B5"),
        [174] = new("音域C6～B8に切り替え", "Switch to Register C6–B8"),
        [177] = new("演奏の設定", "Performance Settings"),
        [181] = new("1オクターブ上げる", "High Octave"),
        [182] = new("1オクターブ下げる", "Low Octave"),
    };

    public static bool IsKey(int actionId) => actionId is >= FirstKey and <= LastKey;

    public static bool Contains(int actionId) => IsKey(actionId) || Others.ContainsKey(actionId);

    /// <summary>
    /// 鍵の名前は、鍵盤に出る音名（C3 など）。同じ鍵の音は選んでいる音域で変わるので、多くの楽器で最初に選ばれる C3～B5 の音名にする。
    /// </summary>
    public static string? Label(int actionId)
    {
        if (!IsKey(actionId)) return Others.TryGetValue(actionId, out var name) ? Localize(name.Japanese, name.English) : null;
        var (octave, note) = Math.DivRem(actionId - FirstKey, Notes.Length);
        return Localize("鍵盤 ", "Note ") + Notes[note] + (octave + 3);
    }
}
