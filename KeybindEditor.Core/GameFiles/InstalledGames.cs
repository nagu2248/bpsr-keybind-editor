using System.Text.RegularExpressions;

namespace KeybindEditor.Core.GameFiles;

public interface IGameSource
{
    /// <param name="client">クライアントのフォルダー名（<c>StarASIA</c> など）</param>
    /// <param name="folder">ゲームのあるフォルダー。null なら、最後に起動したゲームを使う。</param>
    /// <returns>ゲームが見つからなければ null。</returns>
    GameData? Read(string client, string? folder);
}

/// <summary>この PC にインストールされているゲーム。</summary>
/// <param name="saveRoot">ゲームの保存の親（<c>…\AppData\LocalLow\bokura</c>）。ゲームのログも同じ場所に書かれる。</param>
public sealed class InstalledGames(string saveRoot) : IGameSource
{
    private const int LogLines = 100;
    private const int SearchDepth = 4;

    public GameData? Read(string client, string? folder) =>
        (folder is null ? FindInLog(client) : FindInFolder(client, folder)) is { } container ? GameDataReader.Read(container) : null;

    /// <summary>Unity は起動のたびに、インストール先のパスをログの先頭に書く。</summary>
    private string? FindInLog(string client)
    {
        var pattern = new Regex($@"\bat path (.+[\\/]{Regex.Escape(client)}_Data)[\\/]", RegexOptions.IgnoreCase);
        return new[] { "Player.log", "Player-prev.log" }
            .Select(name => Path.Combine(saveRoot, client, name))
            .Where(File.Exists)
            .SelectMany(ReadHead)
            .Select(line => pattern.Match(line))
            .Where(match => match.Success)
            .Select(match => ContainerOf(match.Groups[1].Value))
            .FirstOrDefault(container => container is not null);
    }

    private static string? FindInFolder(string client, string folder)
    {
        if (!Directory.Exists(folder)) return null;
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = SearchDepth, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive };
        return Directory.EnumerateDirectories(folder, $"{client}_Data", options)
            .Prepend(folder)
            .Select(ContainerOf)
            .FirstOrDefault(container => container is not null);
    }

    private static string? ContainerOf(string dataDirectory)
    {
        var container = Path.GetFullPath(Path.Combine(dataDirectory, "StreamingAssets", "container"));
        return File.Exists(Path.Combine(container, GameContainer.IndexFileName)) ? container : null;
    }

    private static List<string> ReadHead(string path)
    {
        try
        {
            using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            List<string> lines = [];
            while (lines.Count < LogLines && reader.ReadLine() is { } line) lines.Add(line);
            return lines;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
