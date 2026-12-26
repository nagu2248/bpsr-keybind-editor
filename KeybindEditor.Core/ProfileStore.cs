using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary>アカウントごとに覚えておくこと。</summary>
/// <param name="Profile">最後に使ったプロファイルの名前</param>
/// <param name="ConfigurationHash">最後に見たゲームの設定。変わっていれば、アプリの外（ゲームの更新か設定画面）で変わっている。</param>
public sealed record AccountState(string Profile, string ConfigurationHash);

public sealed record AppState
{
    /// <summary>選んでいなければ null（OS の表示言語に合わせる）。</summary>
    public Language? Language { get; init; }
    public bool PlayStationLabels { get; init; }
    public Dictionary<string, AccountState> Accounts { get; init; } = [];

    /// <summary>利用者が選んだゲームのフォルダー。キーは <see cref="SaveLocation.Client"/>。</summary>
    public Dictionary<string, string> GameFolders { get; init; } = [];
}

/// <summary>プロファイルとアプリの状態の置き場。</summary>
public sealed class ProfileStore(string root)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private string ProfileDirectory => Path.Combine(root, "profiles");
    private string StateFile => Path.Combine(root, "state.json");

    public static ProfileStore ForCurrentUser() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BpsrKeybindEditor"));

    public static string Hash(InputConfiguration configuration) => Convert.ToHexString(SHA256.HashData(configuration.ToBytes()));

    public IReadOnlyList<string> Names() => Directory.Exists(ProfileDirectory)
        ? [.. Directory.EnumerateFiles(ProfileDirectory, "*.json").Select(path => Path.GetFileNameWithoutExtension(path)).Order(StringComparer.CurrentCulture)]
        : [];

    public Profile Load(string name) => Profile.FromJson(File.ReadAllText(PathOf(name)));

    public void Save(Profile profile) => WriteAtomically(PathOf(profile.Name), profile.ToJson());

    public void Delete(string name) => File.Delete(PathOf(name));

    /// <summary>使っていない名前にする（「戦闘用」があれば「戦闘用 2」）。</summary>
    public string UnusedName(string name)
    {
        var used = Names().ToHashSet(StringComparer.OrdinalIgnoreCase);
        return used.Contains(name) ? Enumerable.Range(2, used.Count + 1).Select(i => $"{name} {i}").First(candidate => !used.Contains(candidate)) : name;
    }

    /// <summary>ファイルの名前に使えるか。</summary>
    public static bool IsValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name == name.Trim() && !name.EndsWith('.') && name.IndexOfAny(['\\', '/', ':', '*', '?', '"', '<', '>', '|']) < 0;

    public AppState LoadState()
    {
        try
        {
            return File.Exists(StateFile) ? JsonSerializer.Deserialize<AppState>(File.ReadAllText(StateFile), Options) ?? new AppState() : new AppState();
        }
        catch (JsonException)
        {
            // 失っても選び直せば済む内容なので、壊れていれば作り直す
            return new AppState();
        }
    }

    public void SaveState(AppState state) => WriteAtomically(StateFile, JsonSerializer.Serialize(state, Options));

    private string PathOf(string name) =>
        IsValidName(name) ? Path.Combine(ProfileDirectory, name + ".json") : throw new SaveFormatException(Localize($"「{name}」はプロファイル名に使用できません。別の名前を入力してください。", $"“{name}” cannot be used as a profile name. Enter another name."));

    private static void WriteAtomically(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, content);
        File.Move(temporary, path, overwrite: true);
    }
}
