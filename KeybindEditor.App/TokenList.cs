using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace KeybindEditor.App;

/// <summary>割り当て（「LB + X / A」）を折り返しながら横に並べる。</summary>
public sealed class TokenList : ItemsControl
{
    private static readonly FuncTemplate<Panel?> Panel = new(() => new WrapPanel { ItemSpacing = 3, LineSpacing = 3 });

    public TokenList() => ItemsPanel = Panel;

    protected override Type StyleKeyOverride => typeof(ItemsControl);
}
