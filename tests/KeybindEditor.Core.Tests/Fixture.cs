using System.IO.Compression;
using KeybindEditor.Core.GameFiles;

namespace KeybindEditor.Core.Tests;

/// <summary>
/// テストに使うゲームの既定と保存。環境変数 <c>BPSR_GAME_FOLDER</c> があれば、そこにあるゲーム（ASIA）の既定を使い、
/// 無ければ、テストが使う操作だけを持つ <see cref="SampleGame"/> を使う。
/// </summary>
internal static class Fixture
{
    public const string Client = "StarASIA";

    public static string? GameFolder { get; } = Environment.GetEnvironmentVariable("BPSR_GAME_FOLDER") is { Length: > 0 } folder ? folder : null;

    public static GameData Game { get; } = GameFolder is null
        ? SampleGame.Create()
        : new InstalledGames("").Read(Client, GameFolder) ?? throw new InvalidOperationException($"{GameFolder} にゲームが無い");

    public static byte[] ShippedDefault => Defaults().ToBytes();

    public static InputConfiguration Defaults() => Game.Defaults();

    /// <summary>ゲームの設定画面で 3 つの割り当てと有効な補助キーを変えた設定。</summary>
    public static byte[] EditedInGame
    {
        get
        {
            var edited = Defaults();
            edited.PlayerBindingOverrides = [];
            Change(1, 3, group: 0, binding => binding.ElementId = 'k');
            Change(1, 21, group: 1, binding => binding.ModifierElementId = 18);
            Change(2, 99, group: 0, binding => binding.ElementId = Binding.Unassigned);
            edited.SchemeGroups![0].ModifierConfiguration!.GamepadEnabled = [18, 17];
            return edited.ToBytes();

            void Change(int schemeId, int actionId, int group, Action<Binding> change)
            {
                change(edited.FindBindings(schemeId, actionId)!.BindingGroup![group].Bindings![0]);
                edited.PlayerBindingOverrides!.Add(new BindingOverride { SchemeId = schemeId, ActionId = actionId, GroupIndex = group });
            }
        }
    }

    /// <summary>キー設定のほかに 3 種類の項目を持つ保存。</summary>
    public static byte[] LocalSaveWith(byte[] configuration)
    {
        var writer = new TolerantWriter();
        writer.WriteByte(3);
        Entry("text", () => writer.WriteString("ほかの設定"));
        Entry("unit", () => writer.WriteBytes([1, 2, 3, 4, 5, 6, 7, 8]));
        writer.WriteInt32(2);
        Value("before", [9, 9, 9]);
        Value("BKRAccountInputConfigData", configuration);

        using var output = new MemoryStream();
        using (var brotli = new BrotliStream(output, CompressionLevel.Fastest)) brotli.Write(writer.ToArray());
        return output.ToArray();

        void Entry(string key, Action write)
        {
            writer.WriteInt32(1);
            Header(key);
            write();
        }

        void Value(string key, byte[] value)
        {
            Header(key);
            writer.WriteInt32(value.Length);
            writer.WriteBytes(value);
        }

        void Header(string key)
        {
            writer.WriteString(key);
            writer.WriteInt32(1);
            writer.WriteByte(2);
            writer.WriteInt32(0);
        }
    }
}
