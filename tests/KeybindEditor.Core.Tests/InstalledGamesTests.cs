using KeybindEditor.Core.GameFiles;
using Xunit;

namespace KeybindEditor.Core.Tests;

/// <summary>実際のゲームのファイルを読む。環境変数 <c>BPSR_GAME_FOLDER</c> が無ければ飛ばす。</summary>
public sealed class InstalledGamesTests
{
    private sealed class GameFactAttribute : FactAttribute
    {
        public GameFactAttribute()
        {
            if (Fixture.GameFolder is null) Skip = "BPSR_GAME_FOLDER が無い";
        }
    }

    [GameFact]
    public void 操作の名前を日本語と英語で読む()
    {
        Assert.True(Fixture.Game.Catalog.HasSettings);
        Assert.Equal(("ジャンプ", "Jump"), Label(3));
        Assert.Equal(("パーティボイス切替", "Team Voice Chat Switch"), Label(65));
        Assert.Equal(("鍵盤 C3", "Note C3"), Label(124));
        Assert.Equal(("鍵盤 B5", "Note B5"), Label(159));

        static (string, string) Label(int actionId)
        {
            var japanese = Fixture.Game.Catalog.ActionLabel(actionId, 1);
            Localization.Current = Language.English;
            var english = Fixture.Game.Catalog.ActionLabel(actionId, 1);
            Localization.Current = Language.Japanese;
            return (japanese, english);
        }
    }

    [GameFact]
    public void 演奏の操作に内部名が残らず_固定の操作だけが変更できない扱いになる()
    {
        var catalog = Fixture.Game.Catalog;
        var actions = Fixture.Defaults().ControlSchemes!.Single(scheme => scheme.Id == 7).ActionBindings!.Select(action => action.ActionId).ToList();
        Assert.All(actions, id => Assert.Matches(@"\p{IsHiragana}|\p{IsKatakana}|\p{IsCJKUnifiedIdeographs}", catalog.ActionLabel(id, 7)));
        Assert.Equal([164, 168, 169, 172, 173, 174, 177], actions.Where(id => id >= 124 && !catalog.IsEditable(id, DeviceCategory.KeyboardMouse)).Order());
    }

    [GameFact]
    public void ゲームのログからインストール先を見つける()
    {
        var root = Directory.CreateTempSubdirectory("keybind-editor-").FullName;
        try
        {
            var data = Directory.EnumerateDirectories(Fixture.GameFolder!, $"{Fixture.Client}_Data", SearchOption.AllDirectories).First();
            Directory.CreateDirectory(Path.Combine(root, Fixture.Client));
            File.WriteAllText(Path.Combine(root, Fixture.Client, "Player.log"), $"Mono path\n[Subsystems] Discovering subsystems at path {data}/UnitySubsystems\n");
            Assert.NotNull(new InstalledGames(root).Read(Fixture.Client, folder: null));
            Assert.Null(new InstalledGames(root).Read("StarSEA", folder: null));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
