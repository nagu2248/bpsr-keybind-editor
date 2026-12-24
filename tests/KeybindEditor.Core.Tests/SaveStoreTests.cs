using Xunit;

namespace KeybindEditor.Core.Tests;

public sealed class SaveStoreTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("keybind-editor-").FullName;
    private readonly string _file;
    private bool _running;

    public SaveStoreTests()
    {
        _file = Path.Combine(_root, "save", "StarASIA", "localsave", "Env1", "1_2", "localsave.bytes");
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        File.WriteAllBytes(_file, Fixture.LocalSaveWith(Fixture.ShippedDefault));
    }

    private SaveStore Store => new(Path.Combine(_root, "save"), Path.Combine(_root, "backup"), name => _running && name == "StarASIA");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void 書き込んでバックアップから戻すと元のファイルに一致する()
    {
        var original = File.ReadAllBytes(_file);
        var location = Assert.Single(Store.Discover());
        Store.Write(Store.Load(location), InputConfiguration.Parse(Fixture.EditedInGame));
        Assert.Equal(Fixture.EditedInGame, Store.Load(location).Configuration.ToBytes());

        Store.Restore(location, Assert.Single(Store.Backups(location)));
        Assert.Equal(original, File.ReadAllBytes(_file));
        Assert.Equal([_file], Directory.GetFiles(Path.GetDirectoryName(_file)!));
    }

    [Fact]
    public void ゲームが起動していれば書き込まない()
    {
        var loaded = Store.Load(Store.Discover()[0]);
        _running = true;
        AssertUntouched(() => Store.Write(loaded, loaded.Configuration));
    }

    [Fact]
    public void 読んだ後にファイルが変わっていれば書き込まない()
    {
        var loaded = Store.Load(Store.Discover()[0]);
        File.WriteAllBytes(_file, Fixture.LocalSaveWith(Fixture.EditedInGame));
        AssertUntouched(() => Store.Write(loaded, loaded.Configuration));
    }

    [Fact]
    public void 書き戻しが一致しない形式には書き込まない()
    {
        // 最初の欄の長さ 4 を 1 バイトでなく 2 バイトの形で書いた設定。読めるが、同じバイト列には戻らない
        var bytes = Fixture.ShippedDefault;
        Assert.Equal(4, bytes[1]);
        File.WriteAllBytes(_file, Fixture.LocalSaveWith([bytes[0], unchecked((byte)-124), 4, 0, .. bytes[2..]]));
        var loaded = Store.Load(Store.Discover()[0]);
        Assert.False(loaded.IsWritable);
        AssertUntouched(() => Store.Write(loaded, loaded.Configuration));
    }

    private void AssertUntouched(Action write)
    {
        var before = File.ReadAllBytes(_file);
        Assert.Throws<SaveRejectedException>(write);
        Assert.Equal(before, File.ReadAllBytes(_file));
    }
}
