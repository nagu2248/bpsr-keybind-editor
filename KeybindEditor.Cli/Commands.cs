using System.Diagnostics;
using KeybindEditor.Core;
using KeybindEditor.Core.GameFiles;

namespace KeybindEditor.Cli;

internal static class Commands
{
    public const string Usage = """
        使い方:
          keybind-editor show [--scene <番号>]                現在の割り当てを表示
          keybind-editor diff [--out <ファイル>] [--name <名前>]  デフォルトとの差分と警告を表示（--out でプロファイルにエクスポート）
          keybind-editor apply <プロファイル> [--dry-run]       デフォルトに戻してからプロファイルを適用
          keybind-editor restore [<バックアップ名>]              バックアップの一覧を表示、または復元
        共通:
          --account <番号>          対象のアカウント（省略時は最後に使用したもの）
          --game <フォルダー>       ゲームのフォルダー（省略時は最後に起動したゲーム）
          --playstation             ゲームパッドのボタンを PlayStation のボタン名で表示
          --keep-unknown-version    セーブデータのバージョンがインストールされているゲームと異なる場合も適用（プロファイルに含まれない項目は変更しない）
          --save-root / --backup-root <フォルダー>  セーブデータとバックアップの保存先
        """;

    public static int Run(Arguments arguments, TextWriter output)
    {
        var store = Store(arguments);
        switch (arguments.Command)
        {
            case "show": Show(store.Load(Location(store, arguments)), arguments, output); return 0;
            case "diff": Diff(store.Load(Location(store, arguments)), arguments, output); return 0;
            case "apply": Apply(store, arguments, output); return 0;
            case "restore": Restore(store, arguments, output); return 0;
            default: throw new UsageException(arguments.Command is null ? "コマンドを指定してください" : $"不明なコマンドです: {arguments.Command}");
        }
    }

    private static SaveStore Store(Arguments arguments) => (arguments["--save-root"], arguments["--backup-root"]) switch
    {
        (null, null) => SaveStore.ForCurrentUser(),
        ({ } save, { } backup) => new SaveStore(save, backup, name => Process.GetProcessesByName(name).Length > 0),
        _ => throw new UsageException("--save-root と --backup-root は両方指定してください"),
    };

    private static SaveLocation Location(SaveStore store, Arguments arguments)
    {
        var locations = store.Discover();
        var account = arguments["--account"];
        return locations.FirstOrDefault(location => account is null || location.Account == account)
            ?? throw new UsageException(locations.Count == 0
                ? "キー設定のセーブデータが見つかりません"
                : $"アカウント {account} が見つかりません（候補: {string.Join(", ", locations.Select(location => location.Account))}）");
    }

    private static GameData Game(LoadedSave loaded, Arguments arguments)
    {
        var games = new InstalledGames(arguments["--save-root"] ?? SaveStore.CurrentUserSaveRoot);
        return games.Read(loaded.Location.Client, arguments["--game"])
            ?? throw new UsageException($"ゲーム（{loaded.Location.Client}）が見つかりません。--game でフォルダーを指定してください");
    }

    private static Descriptions Describe(GameData game, Arguments arguments) => new(game.Catalog, arguments.Has("--playstation"));

    private static void Show(LoadedSave loaded, Arguments arguments, TextWriter output)
    {
        var game = Game(loaded, arguments);
        var descriptions = Describe(game, arguments);
        WriteHeader(loaded, game.Defaults(), output);
        int? scene = arguments["--scene"] is not { } text ? null
            : int.TryParse(text, out var number) ? number
            : throw new UsageException($"--scene には番号を指定してください: {text}");
        foreach (var scheme in (loaded.Configuration.ControlSchemes ?? []).Where(scheme => scene is null || scheme.Id == scene))
        {
            output.WriteLine($"\n[{scheme.Id}] {Descriptions.Scene(scheme.Id)}");
            foreach (var action in scheme.ActionBindings ?? [])
            {
                output.WriteLine($"  {action.ActionId,3} {descriptions.Action(action.ActionId, scheme.Id)}: " +
                    string.Join(" ｜ ", Enum.GetValues<DeviceCategory>().Select(device => descriptions.Slots(BindingSlots.Read(action, device)))));
            }
        }
    }

    private static void Diff(LoadedSave loaded, Arguments arguments, TextWriter output)
    {
        var game = Game(loaded, arguments);
        var descriptions = Describe(game, arguments);
        var defaults = game.Defaults();
        WriteHeader(loaded, defaults, output);
        var profile = Profile.Capture(arguments["--name"] ?? "エクスポート", defaults, loaded.Configuration);
        WriteChanges(profile, defaults, descriptions, output);
        WriteFindings(defaults, loaded.Configuration, descriptions, output);
        if (arguments["--out"] is { } path)
        {
            File.WriteAllText(path, profile.ToJson());
            output.WriteLine($"\nプロファイルを {path} にエクスポートしました");
        }
    }

    private static void Apply(SaveStore store, Arguments arguments, TextWriter output)
    {
        var profile = Profile.FromJson(File.ReadAllText(arguments.Target ?? throw new UsageException("プロファイルのファイルを指定してください")));
        var loaded = store.Load(Location(store, arguments));
        var game = Game(loaded, arguments);
        var descriptions = Describe(game, arguments);
        var defaults = game.Defaults();
        WriteHeader(loaded, defaults, output);

        var isKnownVersion = defaults.Version == loaded.Configuration.Version;
        if (!isKnownVersion && !arguments.Has("--keep-unknown-version"))
            throw new SaveRejectedException("セーブデータのバージョンが、インストールされているゲームと異なります。アップデート後の場合は、ゲームを一度起動して終了してから適用してください。このまま続ける場合は --keep-unknown-version を指定してください");

        var applied = ProfileApplier.Apply(loaded.Configuration, isKnownVersion ? defaults : null, profile);
        output.WriteLine($"\n「{profile.Name}」の適用による変更点:");
        WriteChanges(Profile.Capture(profile.Name, loaded.Configuration, applied), loaded.Configuration, descriptions, output);
        WriteFindings(loaded.Configuration, applied, descriptions, output);
        if (arguments.Has("--dry-run")) return;

        output.WriteLine($"\n適用しました。元のファイルのバックアップ: {store.Write(loaded, applied).Directory}");
    }

    private static void Restore(SaveStore store, Arguments arguments, TextWriter output)
    {
        var location = Location(store, arguments);
        var backups = store.Backups(location);
        if (arguments.Target is not { } name)
        {
            foreach (var backup in backups) output.WriteLine(Path.GetFileName(backup.Directory));
            if (backups.Count == 0) output.WriteLine("バックアップはありません");
            return;
        }
        var target = backups.FirstOrDefault(backup => Path.GetFileName(backup.Directory) == name) ?? throw new UsageException($"バックアップ {name} が見つかりません");
        output.WriteLine($"{name} を復元しました。復元前のファイルのバックアップ: {store.Restore(location, target).Directory}");
    }

    private static void WriteHeader(LoadedSave loaded, InputConfiguration defaults, TextWriter output)
    {
        output.WriteLine($"{loaded.Location.Client} / {loaded.Location.Account}（設定のバージョン {loaded.Configuration.Version}）");
        if (loaded.Configuration.Version != defaults.Version) output.WriteLine($"注意: インストールされているゲームのバージョンは {defaults.Version} です");
        if (!loaded.IsWritable) output.WriteLine("注意: セーブデータがこのアプリの対応していない形式のため、書き込めません");
    }

    private static void WriteChanges(Profile changes, InputConfiguration before, Descriptions descriptions, TextWriter output)
    {
        var lines = descriptions.Changes(before, changes);
        foreach (var line in lines) output.WriteLine($"  {line}");
        if (lines.Count == 0) output.WriteLine("  変更点はありません");
    }

    private static void WriteFindings(InputConfiguration before, InputConfiguration after, Descriptions descriptions, TextWriter output)
    {
        foreach (var finding in ConfigurationCheck.NewFindings(before, after))
            output.WriteLine($"  警告 [{Descriptions.Scene(finding.SchemeId)}] {descriptions.Finding(finding)}");
    }
}
