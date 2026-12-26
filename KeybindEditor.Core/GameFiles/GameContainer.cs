using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core.GameFiles;

/// <summary>
/// ゲームのデータの入れ物（<c>*_Data/StreamingAssets/container</c>）。<c>meta.pkg</c> が、項目ごとに <c>m0.pkg</c> などの中の位置を持つ。
/// 更新で変わった項目は <c>Patch/&lt;番号&gt;.*</c> に丸ごと置かれ、そちらが優先される。
/// </summary>
internal sealed class GameContainer
{
    public const string IndexFileName = "meta.pkg";

    private readonly string _directory;
    private readonly Dictionary<uint, (ushort Package, uint Offset, int Length)> _entries;

    public GameContainer(string directory)
    {
        _directory = directory;
        _entries = ReadIndex(Path.Combine(directory, IndexFileName));
    }

    /// <summary>名前から項目の番号を求める。</summary>
    public static uint Key(string name)
    {
        var hash = 5381u;
        foreach (var letter in name) hash = unchecked((hash * 33) + letter);
        return hash;
    }

    public byte[]? TryRead(uint key)
    {
        if (PatchFile(key) is { } patch)
        {
            using var file = Open(patch);
            return ReadExactly(file, checked((int)file.Length));
        }
        if (!_entries.TryGetValue(key, out var entry)) return null;
        using var package = Open(Path.Combine(_directory, $"m{entry.Package}.pkg"));
        package.Position = entry.Offset;
        return ReadExactly(package, entry.Length);
    }

    public byte[] Read(uint key) => TryRead(key)
        ?? throw new GameDataException(Localize($"ゲームデータに項目 {key} がありません。", $"The game data has no entry {key}."));

    private string? PatchFile(uint key)
    {
        var directory = Path.Combine(_directory, "Patch");
        return Directory.Exists(directory) ? Directory.EnumerateFiles(directory, $"{key}.*").FirstOrDefault() : null;
    }

    private static Dictionary<uint, (ushort Package, uint Offset, int Length)> ReadIndex(string path)
    {
        using var file = Open(path);
        using var reader = new BinaryReader(new BufferedStream(file, 1 << 16));
        reader.ReadBytes(24);
        reader.ReadBytes(16 * reader.ReadUInt16());

        var entries = new Dictionary<uint, (ushort, uint, int)>();
        for (var section = 0; section < 2; section++)
        {
            for (var count = reader.ReadInt32(); count > 0; count--)
            {
                var key = reader.ReadUInt32();
                reader.ReadByte();
                entries[key] = (reader.ReadUInt16(), reader.ReadUInt32(), reader.ReadInt32());
            }
        }
        return entries;
    }

    // ゲームやランチャーが開いているファイルも読めるようにする
    private static FileStream Open(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static byte[] ReadExactly(Stream stream, int length)
    {
        var bytes = new byte[length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
