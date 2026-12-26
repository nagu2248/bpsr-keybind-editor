using System.Buffers.Binary;
using System.Text;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary>保存の形式が、読める前提と違う。</summary>
public sealed class SaveFormatException(string message) : Exception(message);

/// <summary>
/// 版の違いを許す直列化のオブジェクト。欄の数と、知らない欄の中身を持ち、書き戻すときに同じ形へ戻す。
/// </summary>
public abstract class TolerantObject
{
    internal int? FieldCount { get; set; }
    internal List<byte[]> UnknownFields { get; } = [];

    /// <summary>知らない欄を持つか（ゲームの側で欄が足された）。</summary>
    public bool HasUnknownFields => UnknownFields.Count > 0;
}

/// <summary>文字列。ゲームは UTF-8 で書くが、UTF-16 の形もあるので、読んだ形を覚えて書き戻す。</summary>
public readonly record struct PackedString(string? Value, bool IsUtf16 = false)
{
    public static implicit operator PackedString(string? value) => new(value);
    public override string ToString() => Value ?? "";
}

/// <summary>MemoryPack の version tolerant の形を読む。</summary>
internal sealed class TolerantReader(ReadOnlyMemory<byte> source)
{
    private const byte NullObject = 255;

    // 可変長整数の頭の 1 バイト。-120 以上はそのまま値で、下は続く整数の型を表す
    private const sbyte VarIntMinSingle = -120;

    private int _position;

    public int Position => _position;

    public bool AtEnd => _position == source.Length;

    public byte ReadByte() => Take(1)[0];

    public bool ReadBool() => ReadByte() switch
    {
        0 => false,
        1 => true,
        var other => throw new SaveFormatException(Localize($"真偽値 {other} が不正です（位置 {_position - 1}）。", $"Invalid boolean value {other} (position {_position - 1}).")),
    };

    public int ReadInt32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    public float ReadSingle() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));

    public ReadOnlySpan<byte> ReadBytes(int length) => Take(length);

    public PackedString ReadString()
    {
        var length = ReadInt32();
        if (length == -1) return new PackedString(null);
        if (length >= 0) return new PackedString(Encoding.Unicode.GetString(Take(checked(length * 2))), IsUtf16: true);
        ReadInt32();
        return new PackedString(Encoding.UTF8.GetString(Take(~length)));
    }

    public List<T>? ReadList<T>(Func<T> readItem)
    {
        var count = ReadInt32();
        if (count == -1) return null;
        if (count < 0 || count > source.Length - _position) throw new SaveFormatException(Localize($"件数 {count} が不正です（位置 {_position - 4}）。", $"Invalid item count {count} (position {_position - 4})."));
        var items = new List<T>(count);
        for (var i = 0; i < count; i++) items.Add(readItem());
        return items;
    }

    /// <param name="fields">欄の並び順の読み方。保存の欄がこれより多ければ残りをバイト列のまま持ち、少なければ残りは初期値のまま。</param>
    public T? ReadObject<T>(params ReadOnlySpan<Action<T>> fields)
        where T : TolerantObject, new()
    {
        var count = ReadByte();
        if (count == NullObject) return null;
        var lengths = new int[count];
        for (var i = 0; i < count; i++) lengths[i] = ReadVarInt();

        var result = new T { FieldCount = count };
        for (var i = 0; i < count; i++)
        {
            var end = _position + lengths[i];
            if (i < fields.Length) fields[i](result);
            else result.UnknownFields.Add(Take(lengths[i]).ToArray());
            if (_position != end) throw new SaveFormatException(Localize($"{typeof(T).Name} の {i + 1} 番目のフィールドの長さが一致しません（位置 {_position}）。", $"Field {i + 1} of {typeof(T).Name} has a mismatched length (position {_position})."));
        }
        return result;
    }

    private int ReadVarInt()
    {
        var head = (sbyte)ReadByte();
        var value = head >= VarIntMinSingle
            ? head
            : head switch
            {
                -121 => Take(1)[0],
                -122 => (sbyte)Take(1)[0],
                -123 => BinaryPrimitives.ReadUInt16LittleEndian(Take(2)),
                -124 => BinaryPrimitives.ReadInt16LittleEndian(Take(2)),
                -125 => checked((int)BinaryPrimitives.ReadUInt32LittleEndian(Take(4))),
                -126 => BinaryPrimitives.ReadInt32LittleEndian(Take(4)),
                _ => throw new SaveFormatException(Localize($"フィールド長の形式 {head} には対応していません（位置 {_position - 1}）。", $"Unknown field length format {head} (position {_position - 1}).")),
            };
        return value >= 0 ? value : throw new SaveFormatException(Localize($"フィールド長 {value} が不正です（位置 {_position}）。", $"Invalid field length {value} (position {_position})."));
    }

    private ReadOnlySpan<byte> Take(int length)
    {
        if (length < 0 || length > source.Length - _position) throw new SaveFormatException(Localize($"データが途中で終わっています（位置 {_position}）。", $"Unexpected end of data (position {_position})."));
        var span = source.Span.Slice(_position, length);
        _position += length;
        return span;
    }
}
