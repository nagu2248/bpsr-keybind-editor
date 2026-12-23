using System.Buffers.Binary;
using System.Text;

namespace KeybindEditor.Core.GameFiles;

/// <summary>Unity 2022 のアセットバンドルから TextAsset の中身を取り出す。</summary>
internal static class UnityBundle
{
    private const string Signature = "UnityFS";
    private const int CompressionMask = 0x3F;
    private const int BlocksInfoAtEnd = 0x80;
    private const int PaddingBeforeBlocks = 0x200;

    /// <summary>オブジェクトの表の形がこの版で変わった（Unity 2020 以降）。</summary>
    private const int SerializedFileVersion = 22;
    private const int MonoBehaviour = 114;
    private const int TextAsset = 49;
    private const int TypeTreeNodeSize = 32;

    public static byte[] ReadTextAsset(byte[] bundle, string name) => ReadTextAssets(Unpack(bundle))
        .Where(asset => asset.Name == name)
        .Select(asset => asset.Content)
        .FirstOrDefault() ?? throw new InvalidDataException($"TextAsset {name}");

    /// <summary>バンドルの最初のファイル（直列化されたオブジェクトを持つもの）。</summary>
    private static byte[] Unpack(byte[] bundle)
    {
        using var reader = new BinaryReader(new MemoryStream(bundle));
        if (ReadText(reader) != Signature) throw new InvalidDataException(Signature);
        var version = ReadBigInt32(reader);
        ReadText(reader);
        ReadText(reader);
        ReadBigInt64(reader);
        var compressedSize = ReadBigInt32(reader);
        var size = ReadBigInt32(reader);
        var flags = ReadBigInt32(reader);
        if (version >= 7) Align(reader, 16);
        if ((flags & BlocksInfoAtEnd) != 0) throw new InvalidDataException("blocks info at end");
        using var info = new BinaryReader(new MemoryStream(Decompress(reader.ReadBytes(compressedSize), size, flags)));
        if ((flags & PaddingBeforeBlocks) != 0) Align(reader, 16);

        info.ReadBytes(16);
        using var data = new MemoryStream();
        for (var count = ReadBigInt32(info); count > 0; count--)
        {
            var blockSize = ReadBigInt32(info);
            var stored = ReadBigInt32(info);
            data.Write(Decompress(reader.ReadBytes(stored), blockSize, BinaryPrimitives.ReverseEndianness(info.ReadUInt16())));
        }

        ReadBigInt32(info);
        var offset = checked((int)ReadBigInt64(info));
        var length = checked((int)ReadBigInt64(info));
        return data.ToArray()[offset..(offset + length)];
    }

    private static byte[] Decompress(byte[] stored, int size, int flags) => (flags & CompressionMask) switch
    {
        0 => stored,
        2 or 3 => Lz4.Decompress(stored, size),
        var other => throw new InvalidDataException($"compression {other}"),
    };

    private static IEnumerable<(string Name, byte[] Content)> ReadTextAssets(byte[] file)
    {
        using var reader = new BinaryReader(new MemoryStream(file));
        reader.ReadBytes(8);
        var version = ReadBigInt32(reader);
        if (version < SerializedFileVersion) throw new InvalidDataException($"serialized file {version}");
        reader.ReadBytes(4);
        if (reader.ReadInt32() != 0) throw new InvalidDataException("big endian");
        reader.ReadBytes(12);
        var dataOffset = ReadBigInt64(reader);
        reader.ReadBytes(8);

        ReadText(reader);
        reader.ReadInt32();
        var hasTypeTree = reader.ReadBoolean();
        var types = new int[reader.ReadInt32()];
        for (var i = 0; i < types.Length; i++) types[i] = ReadType(reader, hasTypeTree);

        for (var count = reader.ReadInt32(); count > 0; count--)
        {
            Align(reader, 4);
            reader.ReadInt64();
            var start = checked((int)(dataOffset + reader.ReadInt64()));
            var size = reader.ReadInt32();
            if (types[reader.ReadInt32()] != TextAsset) continue;
            using var asset = new BinaryReader(new MemoryStream(file, start, size));
            var name = Encoding.UTF8.GetString(asset.ReadBytes(asset.ReadInt32()));
            Align(asset, 4);
            yield return (name, asset.ReadBytes(asset.ReadInt32()));
        }
    }

    private static int ReadType(BinaryReader reader, bool hasTypeTree)
    {
        var classId = reader.ReadInt32();
        reader.ReadBytes(3);
        if (classId == MonoBehaviour) reader.ReadBytes(16);
        reader.ReadBytes(16);
        if (!hasTypeTree) return classId;
        var nodes = reader.ReadInt32();
        var strings = reader.ReadInt32();
        reader.ReadBytes((nodes * TypeTreeNodeSize) + strings);
        reader.ReadBytes(4 * reader.ReadInt32());
        return classId;
    }

    private static string ReadText(BinaryReader reader)
    {
        var text = new StringBuilder();
        for (var letter = reader.ReadByte(); letter != 0; letter = reader.ReadByte()) text.Append((char)letter);
        return text.ToString();
    }

    private static int ReadBigInt32(BinaryReader reader) => BinaryPrimitives.ReverseEndianness(reader.ReadInt32());
    private static long ReadBigInt64(BinaryReader reader) => BinaryPrimitives.ReverseEndianness(reader.ReadInt64());

    private static void Align(BinaryReader reader, int size) => reader.BaseStream.Position = (reader.BaseStream.Position + size - 1) / size * size;
}
