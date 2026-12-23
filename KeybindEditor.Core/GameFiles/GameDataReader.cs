using System.IO.Compression;
using System.Text;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core.GameFiles;

/// <summary>ゲームの既定のキー設定と、設定画面での操作の名前を、インストール先のファイルから読む。</summary>
internal static class GameDataReader
{
    /// <summary>アセットの名前とバンドルの番号の一覧を持つ項目。</summary>
    private const uint AssetCatalogKey = 64180359;

    private const string DefaultsAddress = "bin/input/inputdata";

    public static GameData Read(string containerDirectory) => Translate(() =>
    {
        var container = new GameContainer(containerDirectory);
        var defaults = ReadDefaults(container);
        return new GameData(defaults, ReadSettings(container));
    });

    private static byte[] ReadDefaults(GameContainer container)
    {
        var bundle = container.Read(FindBundle(container.Read(AssetCatalogKey), DefaultsAddress));
        var compressed = UnityBundle.ReadTextAsset(bundle, DefaultsAddress.Split('/')[^1]);
        using var brotli = new BrotliStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var output = new MemoryStream();
        brotli.CopyTo(output);
        return output.ToArray();
    }

    /// <summary><c>address:… ->>>> hash:… ->>>> bundleHash:…</c> の行から、バンドルの番号を取り出す。</summary>
    private static uint FindBundle(ReadOnlySpan<byte> catalog, string address)
    {
        var start = catalog.IndexOf(Encoding.UTF8.GetBytes($"address:{address} "));
        if (start < 0) throw new InvalidDataException(address);
        var line = catalog[start..];
        line = line[..line.IndexOfAny((byte)'\n', (byte)'\r', (byte)0)];
        var label = "bundleHash:"u8;
        var digits = line[(line.IndexOf(label) + label.Length)..];
        return uint.Parse(Encoding.ASCII.GetString(digits).Trim(), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <returns>表の形が変わっていて読めなければ null。名前が無くても割り当ては編集できるので、読み込みは続ける。</returns>
    private static IReadOnlyList<CatalogSetting>? ReadSettings(GameContainer container)
    {
        try
        {
            return Translate(() =>
            {
                var rows = KeySettingTable.Read(container);
                var keys = rows.Select(row => KeySettingTable.NameKey(row.Id)).ToHashSet();
                var japanese = GameTexts.Read(container, "japanese", keys);
                var english = GameTexts.Read(container, "english", keys);
                return rows.SelectMany(row => row.ActionIds, (row, actionId) => new CatalogSetting(
                    row.Id, actionId, row.SchemeId, row.Sort, row.Keyboard, row.Gamepad,
                    new LocalizedText(Text(japanese, row), Text(english, row)))).ToList();
            });
        }
        catch (GameDataException)
        {
            return null;
        }

        static string Text(Dictionary<uint, string> texts, KeySettingRow row) => texts.GetValueOrDefault(KeySettingTable.NameKey(row.Id), "");
    }

    private static T Translate<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception error) when (error is InvalidDataException or EndOfStreamException or ArgumentException or IndexOutOfRangeException
            or OverflowException or FormatException or SaveFormatException)
        {
            throw new GameDataException(Localize(
                $"ゲームのファイルの形式が、このアプリの知っているものと違う: {error.Message}",
                $"The game files have a format this app does not know: {error.Message}"));
        }
    }
}
