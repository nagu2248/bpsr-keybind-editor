using System.Text.Json.Serialization;

namespace KeybindEditor.Core;

[JsonConverter(typeof(JsonStringEnumConverter<Language>))]
public enum Language
{
    Japanese,
    English,
}

/// <summary>利用者へ見せる文の言語。文は使う場所に日本語と英語を並べて書く。</summary>
public static class Localization
{
    public static Language Current { get; set; } = Language.Japanese;

    public static string Localize(string japanese, string english) => Current == Language.English ? english : japanese;

    /// <summary>名前を引用符で囲む。</summary>
    public static string Quote(string name) => Localize($"「{name}」", $"“{name}”");

    /// <summary>名前に補足を添える。</summary>
    public static string WithNote(string name, string note) => Localize($"{name}（{note}）", $"{name} ({note})");
}

/// <summary>一覧に持っておく文。言語によらないものは文字列のまま書ける。</summary>
public readonly record struct LocalizedText(string Japanese, string English)
{
    public string Value => Localization.Localize(Japanese, English);

    public static implicit operator LocalizedText(string text) => new(text, text);
}
