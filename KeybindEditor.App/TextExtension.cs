using Avalonia.Data;
using Avalonia.Data.Converters;
using CommunityToolkit.Mvvm.ComponentModel;
using KeybindEditor.Core;

namespace KeybindEditor.App;

/// <summary>画面に言語の切り替えを知らせる。</summary>
public sealed class DisplayLanguage : ObservableObject
{
    public static DisplayLanguage Instance { get; } = new();

    public Language Current
    {
        get => Localization.Current;
        set
        {
            Localization.Current = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>AXAML に書く文（<c>{app:Text '閉じる', 'Close'}</c>）。言語を切り替えると表示も変わる。</summary>
public sealed class TextExtension(string japanese, string english)
{
    public BindingBase ProvideValue(IServiceProvider _) => new Avalonia.Data.Binding(nameof(DisplayLanguage.Current))
    {
        Source = DisplayLanguage.Instance,
        Converter = new FuncValueConverter<Language, string>(_ => Localization.Localize(japanese, english)),
    };
}
