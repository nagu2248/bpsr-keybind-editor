using Xunit;

namespace KeybindEditor.Core.Tests;

public sealed class FormatTests
{
    [Fact]
    public void ゲームが足した欄を保ったまま書き換える()
    {
        // 末尾の欄（長さ 3）を足した BindingGroup を持つ設定。欄の数と長さの表も変わる
        var extended = InputConfiguration.Parse(Fixture.ShippedDefault);
        var group = extended.ControlSchemes![0].ActionBindings![0].BindingGroup![0];
        group.UnknownFields.Add([7, 8, 9]);
        var bytes = extended.ToBytes();

        var reread = InputConfiguration.Parse(bytes);
        var same = reread.ControlSchemes![0].ActionBindings![0].BindingGroup![0];
        Assert.Equal([7, 8, 9], Assert.Single(same.UnknownFields));
        Assert.Equal(bytes, reread.ToBytes());
    }

    [Theory]
    [InlineData(100)]
    [InlineData(1000)]
    public void 途中で切れたキー設定は読まない(int length) =>
        Assert.Throws<SaveFormatException>(() => InputConfiguration.Parse(Fixture.ShippedDefault.AsMemory(0, length)));

    [Fact]
    public void 欄の長さが中身と合わなければ読まない()
    {
        var bytes = Fixture.ShippedDefault;
        bytes[1]++;
        Assert.Throws<SaveFormatException>(() => InputConfiguration.Parse(bytes));
    }

    [Fact]
    public void キー設定だけを差し替えてほかの項目を変えない()
    {
        var original = Fixture.LocalSaveWith(Fixture.ShippedDefault);
        var replaced = LocalSave.Parse(original)!.WithConfiguration(Fixture.EditedInGame);
        Assert.Equal(Fixture.EditedInGame, LocalSave.Parse(replaced)!.ConfigurationBytes.ToArray());

        var restored = LocalSave.Parse(replaced)!.WithConfiguration(Fixture.ShippedDefault);
        Assert.Equal(LocalSave.Parse(original)!.WithConfiguration(Fixture.ShippedDefault), restored);
    }

    [Fact]
    public void 保存でないファイルは読まない() => Assert.Throws<SaveFormatException>(() => LocalSave.Parse([1, 2, 3, 4, 5]));
}
