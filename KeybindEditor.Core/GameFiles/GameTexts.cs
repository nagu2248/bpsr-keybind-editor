using System.Text;

namespace KeybindEditor.Core.GameFiles;

/// <summary>ゲームの各言語の文。</summary>
internal static class GameTexts
{
    /// <returns>その言語をゲームが持たなければ空。文の無いキーは入れない。</returns>
    public static Dictionary<uint, string> Read(GameContainer container, string language, IReadOnlySet<uint> keys)
    {
        var texts = container.TryRead(GameContainer.Key($"{language}.bytes")) is { } table ? ReadTable(table, keys) : [];
        // PC では、こちらにある文が優先される
        if (container.TryRead(GameContainer.Key($"config_{language}_pc.bytes")) is { } overrides) Overlay(texts, overrides, keys);
        return texts;
    }

    /// <summary>キーと番号の表の後に、番号の順の文が続く。</summary>
    private static Dictionary<uint, string> ReadTable(byte[] bytes, IReadOnlySet<uint> keys)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        var indices = new Dictionary<int, List<uint>>();
        for (var count = reader.ReadInt32(); count > 0; count--)
        {
            var key = reader.ReadUInt32();
            var index = reader.ReadInt32();
            if (!keys.Contains(key)) continue;
            if (!indices.TryGetValue(index, out var same)) indices[index] = same = [];
            same.Add(key);
        }

        var texts = new Dictionary<uint, string>();
        var strings = reader.ReadInt32();
        for (var index = 0; index < strings && indices.Count > 0; index++)
        {
            var length = reader.Read7BitEncodedInt();
            if (!indices.Remove(index, out var found))
            {
                reader.BaseStream.Position += length;
                continue;
            }
            var text = Encoding.UTF8.GetString(reader.ReadBytes(length)).Trim();
            if (text.Length == 0) continue;
            foreach (var key in found) texts[key] = text;
        }
        return texts;
    }

    private static void Overlay(Dictionary<uint, string> texts, byte[] bytes, IReadOnlySet<uint> keys)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        for (var count = reader.ReadInt32(); count > 0; count--)
        {
            var key = reader.ReadUInt32();
            var text = reader.ReadBytes(reader.ReadUInt16());
            if (keys.Contains(key)) texts[key] = Encoding.UTF8.GetString(text).Trim();
        }
    }
}
