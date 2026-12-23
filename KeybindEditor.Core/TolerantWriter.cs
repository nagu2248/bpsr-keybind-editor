using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace KeybindEditor.Core;

/// <summary>MemoryPack の version tolerant の形を、ゲームと同じバイト列で書く。</summary>
internal sealed class TolerantWriter
{
    private readonly ArrayBufferWriter<byte> _buffer = new();

    public byte[] ToArray() => _buffer.WrittenSpan.ToArray();

    public void WriteByte(byte value) => _buffer.Write([value]);

    public void WriteBool(bool value) => WriteByte(value ? (byte)1 : (byte)0);

    public void WriteInt32(int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(_buffer.GetSpan(4), value);
        _buffer.Advance(4);
    }

    public void WriteSingle(float value)
    {
        BinaryPrimitives.WriteSingleLittleEndian(_buffer.GetSpan(4), value);
        _buffer.Advance(4);
    }

    public void WriteBytes(ReadOnlySpan<byte> value) => _buffer.Write(value);

    public void WriteString(PackedString text)
    {
        if (text.Value is not { } value)
        {
            WriteInt32(-1);
            return;
        }
        if (text.IsUtf16)
        {
            WriteInt32(value.Length);
            _buffer.Write(Encoding.Unicode.GetBytes(value));
            return;
        }
        var bytes = Encoding.UTF8.GetBytes(value);
        WriteInt32(~bytes.Length);
        WriteInt32(value.Length);
        _buffer.Write(bytes);
    }

    public void WriteList<T>(List<T>? items, Action<T> writeItem)
    {
        if (items is null)
        {
            WriteInt32(-1);
            return;
        }
        WriteInt32(items.Count);
        foreach (var item in items) writeItem(item);
    }

    public void WriteObject<T>(T? value, params ReadOnlySpan<Action<TolerantWriter, T>> fields)
        where T : TolerantObject
    {
        if (value is null)
        {
            WriteByte(255);
            return;
        }
        var parts = new List<byte[]>();
        foreach (var field in fields[..Math.Min(fields.Length, value.FieldCount ?? fields.Length)])
        {
            var part = new TolerantWriter();
            field(part, value);
            parts.Add(part.ToArray());
        }
        parts.AddRange(value.UnknownFields);

        WriteByte(checked((byte)parts.Count));
        foreach (var part in parts) WriteLength(part.Length);
        foreach (var part in parts) WriteBytes(part);
    }

    // ゲームは長さを符号付きの型で書くので、128〜255 も 1 バイトの形（-121）でなく 2 バイトの形になる
    private void WriteLength(int length)
    {
        if (length <= sbyte.MaxValue)
        {
            WriteByte((byte)length);
        }
        else if (length <= short.MaxValue)
        {
            WriteByte(unchecked((byte)-124));
            BinaryPrimitives.WriteInt16LittleEndian(_buffer.GetSpan(2), (short)length);
            _buffer.Advance(2);
        }
        else
        {
            WriteByte(unchecked((byte)-126));
            WriteInt32(length);
        }
    }
}
