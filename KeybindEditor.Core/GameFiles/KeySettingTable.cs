namespace KeybindEditor.Core.GameFiles;

/// <summary>ゲームの設定画面の 1 行。</summary>
internal sealed record KeySettingRow(int Id, IReadOnlyList<int> ActionIds, int SchemeId, int Sort, SettingState Keyboard, SettingState Gamepad);

/// <summary>ゲームの設定画面の表（<c>SetKeyboardTable</c>）。</summary>
internal static class KeySettingTable
{
    private const string Name = "SetKeyboardTable";

    // 行の中の位置。表の列が増えると行の長さが変わるので、違えば読まない
    private const int RowSize = 52;
    private const int ActionIds = 4;
    private const int SchemeId = 8;
    private const int Sort = 28;
    private const int CanChange = 36;

    private const int IntegerPool = 1;

    public static IReadOnlyList<KeySettingRow> Read(GameContainer container)
    {
        var bytes = container.Read(GameContainer.Key($"{Name}.ctb"));
        using var reader = new BinaryReader(new MemoryStream(bytes));
        reader.ReadInt64();
        var count = reader.ReadInt32();
        var poolCount = reader.ReadInt32();
        if (reader.ReadInt32() != count * RowSize) throw new InvalidDataException(Name);
        var keys = Enumerable.Range(0, count).Select(_ => reader.ReadInt64()).ToList();
        var rows = Enumerable.Range(0, count).Select(_ => reader.ReadBytes(RowSize)).ToList();

        var pool = Array.Empty<byte>();
        for (; poolCount > 0; poolCount--)
        {
            var kind = reader.ReadInt32();
            var content = reader.ReadBytes(reader.ReadInt32());
            if (kind == IntegerPool) pool = content;
        }

        return [.. keys.Zip(rows, (key, row) =>
        {
            if (BitConverter.ToInt32(row) != key) throw new InvalidDataException(Name);
            var canChange = Integers(BitConverter.ToInt32(row, CanChange));
            return new KeySettingRow(
                (int)key,
                [.. Integers(BitConverter.ToInt32(row, ActionIds)).SelectMany(Integers)],
                BitConverter.ToInt32(row, SchemeId),
                BitConverter.ToInt32(row, Sort),
                (SettingState)canChange[0],
                (SettingState)canChange[1]);
        })];

        int[] Integers(int position) => position < 0 ? []
            : [.. Enumerable.Range(0, BitConverter.ToInt16(pool, position)).Select(i => BitConverter.ToInt32(pool, position + 2 + (4 * i)))];
    }

    /// <summary>行の名前の文のキー。</summary>
    public static uint NameKey(int rowId) => GameContainer.Key($"{Name}_SetDes_{rowId}") & int.MaxValue;
}
