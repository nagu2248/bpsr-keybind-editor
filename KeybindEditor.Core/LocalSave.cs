using System.IO.Compression;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary>
/// ゲームのアカウントごとの保存（<c>localsave.bytes</c>）。キー設定だけを取り出し、差し替える。
/// ほかの項目はバイト列のまま持ち、書き戻しで変えない。
/// </summary>
/// <remarks>
/// 全体が brotli。中身は、先頭の 1 バイト（辞書の数 3）と、文字列・単位・バイト列の 3 つの辞書
/// （キー → 値の並び。値は [2][版 int32][中身]）。
/// </remarks>
public sealed class LocalSave
{
    private const string InputConfigurationKey = "BKRAccountInputConfigData";
    private const byte DictionaryCount = 3;
    private const byte EntryFieldCount = 2;
    private const int UnitSize = 8;

    private readonly byte[] _body;
    private readonly Range _configuration;

    private LocalSave(byte[] body, Range configuration)
    {
        _body = body;
        _configuration = configuration;
    }

    public ReadOnlyMemory<byte> ConfigurationBytes => _body.AsMemory(_configuration);

    /// <returns>キー設定を持たない保存（設定を 1 度も変えていないアカウントなど）は null。</returns>
    public static LocalSave? Parse(byte[] file)
    {
        var body = Decompress(file);
        var reader = new TolerantReader(body);
        if (reader.ReadByte() != DictionaryCount) throw new SaveFormatException(Localize("セーブデータのヘッダーが対応していない形式です。", "The save file header has an unsupported format."));

        Range? configuration = null;
        ReadEntries(_ => reader.ReadString());
        ReadEntries(_ => reader.ReadBytes(UnitSize));
        ReadEntries(key =>
        {
            var length = Math.Max(reader.ReadInt32(), 0);
            if (key == InputConfigurationKey && length > 0)
            {
                if (configuration is not null) throw new SaveFormatException(Localize("セーブデータにキー設定が 2 つ含まれています。", "The save file contains two sets of key settings."));
                configuration = reader.Position..(reader.Position + length);
            }
            reader.ReadBytes(length);
        });
        if (!reader.AtEnd) throw new SaveFormatException(Localize("セーブデータの末尾に余分なデータがあります。", "There is extra data at the end of the save file."));
        return configuration is { } range ? new LocalSave(body, range) : null;

        void ReadEntries(Action<string?> readValue)
        {
            for (var keys = reader.ReadInt32(); keys > 0; keys--)
            {
                var key = reader.ReadString().Value;
                for (var entries = reader.ReadInt32(); entries > 0; entries--)
                {
                    if (reader.ReadByte() != EntryFieldCount) throw new SaveFormatException(Localize($"セーブデータの項目 {key} が対応していない形式です。", $"Save entry {key} has an unsupported format."));
                    reader.ReadInt32();
                    readValue(key);
                }
            }
        }
    }

    /// <summary>キー設定だけを差し替えたファイルの中身。</summary>
    public byte[] WithConfiguration(ReadOnlySpan<byte> configuration)
    {
        var start = _configuration.Start.Value;
        var writer = new TolerantWriter();
        writer.WriteBytes(_body.AsSpan(0, start - 4));
        writer.WriteInt32(configuration.Length);
        writer.WriteBytes(configuration);
        writer.WriteBytes(_body.AsSpan(_configuration.End.Value));
        return Compress(writer.ToArray());
    }

    private static byte[] Decompress(byte[] file)
    {
        using var output = new MemoryStream();
        try
        {
            using var brotli = new BrotliStream(new MemoryStream(file), CompressionMode.Decompress);
            brotli.CopyTo(output);
        }
        catch (InvalidDataException error)
        {
            throw new SaveFormatException(Localize($"セーブデータを展開できませんでした: {error.Message}", $"The save file could not be decompressed: {error.Message}"));
        }
        return output.Length > 0 ? output.ToArray() : throw new SaveFormatException(Localize("セーブデータが空です。", "The save file is empty."));
    }

    private static byte[] Compress(byte[] body)
    {
        using var output = new MemoryStream();
        using (var brotli = new BrotliStream(output, CompressionLevel.Optimal)) brotli.Write(body);
        return output.ToArray();
    }
}
