namespace KeybindEditor.Core.GameFiles;

/// <summary>LZ4 のブロック形式（枠の無いもの）の展開。</summary>
internal static class Lz4
{
    private const int MinMatch = 4;

    public static byte[] Decompress(ReadOnlySpan<byte> source, int length)
    {
        var output = new byte[length];
        int read = 0, written = 0;
        while (read < source.Length)
        {
            var token = source[read++];
            var literals = Extend(source, token >> 4, ref read);
            source.Slice(read, literals).CopyTo(output.AsSpan(written));
            read += literals;
            written += literals;
            if (read == source.Length) break;

            var distance = source[read] | (source[read + 1] << 8);
            read += 2;
            var match = Extend(source, token & 0xF, ref read) + MinMatch;
            if (distance == 0 || distance > written || match > length - written) throw new InvalidDataException("LZ4");
            // 写す元と先が重なる（同じ並びの繰り返し）ことがあるので、1 バイトずつ写す
            for (var i = 0; i < match; i++, written++) output[written] = output[written - distance];
        }
        return written == length ? output : throw new InvalidDataException("LZ4");
    }

    private static int Extend(ReadOnlySpan<byte> source, int length, ref int read)
    {
        if (length != 0xF) return length;
        byte next;
        do
        {
            next = source[read++];
            length += next;
        }
        while (next == byte.MaxValue);
        return length;
    }
}
