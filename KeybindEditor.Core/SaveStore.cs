using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using static KeybindEditor.Core.Localization;

namespace KeybindEditor.Core;

/// <summary>1 つのアカウントの保存の置き場。</summary>
/// <param name="Client">クライアントのフォルダー名（<c>StarASIA</c> など）。ゲームのプロセスの名前でもある。</param>
public sealed record SaveLocation(string Client, string Environment, string Account, string Path);

/// <summary>読み込んだ保存。</summary>
/// <param name="Sha256">読んだときのファイルのハッシュ。書き込みの前に、変わっていないことを照合する。</param>
/// <param name="IsWritable">書き戻しが元とバイト単位で一致したか。しなければ形式が変わっているので、表示だけにする。</param>
public sealed record LoadedSave(SaveLocation Location, LocalSave Save, InputConfiguration Configuration, string Sha256, bool IsWritable);

public sealed record Backup(string Directory, DateTime CreatedAt);

/// <summary>保存を書き込まなかった理由。</summary>
public sealed class SaveRejectedException(string message) : Exception(message);

/// <summary>保存の探索・読み込み・書き込み・復元。</summary>
/// <param name="saveRoot">ゲームの保存の親（<c>…\AppData\LocalLow\bokura</c>）</param>
/// <param name="backupRoot">退避の親</param>
/// <param name="isRunning">その名前のプロセスが動いているか</param>
public sealed class SaveStore(string saveRoot, string backupRoot, Func<string, bool> isRunning)
{
    private const string SaveFileName = "localsave.bytes";
    private const string BackupNameFormat = "yyyyMMdd-HHmmss-fff";

    private static string LocalApplicationData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    /// <summary>この PC の利用者の、ゲームの保存の親。</summary>
    public static string CurrentUserSaveRoot => Path.Combine(Path.GetDirectoryName(LocalApplicationData) ?? LocalApplicationData, "LocalLow", "bokura");

    /// <summary>この PC の利用者の保存と、このアプリの退避の置き場を使う。</summary>
    public static SaveStore ForCurrentUser() => new(
        CurrentUserSaveRoot,
        Path.Combine(LocalApplicationData, "BpsrKeybindEditor", "backups"),
        name => Process.GetProcessesByName(name).Length > 0);

    public bool IsGameRunning(SaveLocation location) => isRunning(location.Client);

    /// <summary>キー設定を持つ保存。最後に使ったものから順に並べる。</summary>
    public IReadOnlyList<SaveLocation> Discover()
    {
        if (!Directory.Exists(saveRoot)) return [];
        var locations =
            from client in Directory.EnumerateDirectories(saveRoot)
            let localSave = Path.Combine(client, "localsave")
            where Directory.Exists(localSave)
            from environment in Directory.EnumerateDirectories(localSave, "Env*")
            from account in Directory.EnumerateDirectories(environment)
            let file = Path.Combine(account, SaveFileName)
            where File.Exists(file) && HasConfiguration(file)
            orderby File.GetLastWriteTimeUtc(file) descending
            select new SaveLocation(Path.GetFileName(client), Path.GetFileName(environment), Path.GetFileName(account), file);
        return [.. locations];
    }

    public LoadedSave Load(SaveLocation location)
    {
        var file = File.ReadAllBytes(location.Path);
        var save = LocalSave.Parse(file) ?? throw new SaveFormatException(Localize("この保存にはキー設定が無い", "This save file has no key settings."));
        var configuration = InputConfiguration.Parse(save.ConfigurationBytes);
        var isWritable = configuration.ToBytes().AsSpan().SequenceEqual(save.ConfigurationBytes.Span);
        return new LoadedSave(location, save, configuration, Hash(file), isWritable);
    }

    /// <summary>元のファイルを退避してから、キー設定を差し替える。</summary>
    public Backup Write(LoadedSave loaded, InputConfiguration configuration)
    {
        if (!loaded.IsWritable) throw new SaveRejectedException(Localize("保存の形式がこのアプリの知っているものと違うので、書き込めない", "The save file has a format this app does not know, so it cannot be written."));
        var bytes = configuration.ToBytes();
        var file = loaded.Save.WithConfiguration(bytes);
        var written = LocalSave.Parse(file);
        if (written is null || !written.ConfigurationBytes.Span.SequenceEqual(bytes)) throw new SaveRejectedException(Localize("書き込む内容を読み直せない", "The data to be written could not be read back."));
        return Replace(loaded.Location, loaded.Sha256, file);
    }

    /// <summary>退避したファイルへ戻す。今のファイルも退避する。</summary>
    public Backup Restore(SaveLocation location, Backup backup) =>
        Replace(location, Hash(File.ReadAllBytes(location.Path)), File.ReadAllBytes(Path.Combine(backup.Directory, SaveFileName)));

    /// <summary>新しいものから順に並べる。</summary>
    public IReadOnlyList<Backup> Backups(SaveLocation location)
    {
        var directory = BackupDirectory(location);
        if (!Directory.Exists(directory)) return [];
        return [.. Directory.EnumerateDirectories(directory)
            .Where(path => File.Exists(Path.Combine(path, SaveFileName)))
            .Select(path => DateTime.TryParseExact(Path.GetFileName(path), BackupNameFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var createdAt)
                ? new Backup(path, createdAt)
                : null)
            .OfType<Backup>()
            .OrderByDescending(backup => backup.CreatedAt)];
    }

    private Backup Replace(SaveLocation location, string expectedHash, byte[] content)
    {
        if (isRunning(location.Client)) throw new SaveRejectedException(Localize("ゲームが起動している。終了してから適用する", "The game is running. Close it before applying."));
        var original = File.ReadAllBytes(location.Path);
        if (Hash(original) != expectedHash) throw new SaveRejectedException(Localize("保存が読み込んだ後に変わっている。読み込み直す", "The save file has changed since it was loaded. Load it again."));

        var backup = CreateBackup(location, original);
        var temporary = location.Path + ".keybind-editor.tmp";
        try
        {
            File.WriteAllBytes(temporary, content);
            if (Hash(File.ReadAllBytes(temporary)) != Hash(content)) throw new SaveRejectedException(Localize("一時ファイルの内容が一致しない", "The temporary file does not match the data written."));
            File.Move(temporary, location.Path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
        return backup;
    }

    private Backup CreateBackup(SaveLocation location, byte[] original)
    {
        var createdAt = DateTime.Now;
        var directory = Path.Combine(BackupDirectory(location), createdAt.ToString(BackupNameFormat, CultureInfo.InvariantCulture));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, SaveFileName);
        File.WriteAllBytes(path, original);
        if (Hash(File.ReadAllBytes(path)) != Hash(original)) throw new SaveRejectedException(Localize("退避したファイルの内容が一致しない", "The backup file does not match the original."));
        return new Backup(directory, createdAt);
    }

    private string BackupDirectory(SaveLocation location) =>
        Path.Combine(backupRoot, location.Client, location.Environment, location.Account);

    private static bool HasConfiguration(string path)
    {
        try
        {
            return LocalSave.Parse(File.ReadAllBytes(path)) is not null;
        }
        catch (Exception error) when (error is SaveFormatException or IOException)
        {
            return false;
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
