using System.Diagnostics;
using KeybindEditor.Core;
using KeybindEditor.Core.GameFiles;

namespace KeybindEditor.Cli;

internal static class Commands
{
    public const string Usage = """
        使い方:
          keybind-editor show [--scene <番号>]                今の割り当て
          keybind-editor diff [--out <ファイル>] [--name <名前>]  既定との差と警告（--out でプロファイルに書き出す）
          keybind-editor apply <プロファイル> [--dry-run]       既定に戻してからプロファイルを適用する
          keybind-editor restore [<退避の名前>]                 退避の一覧・退避したファイルへ戻す
        共通:
          --account <番号>          対象のアカウント（省くと最後に使ったもの）
          --game <フォルダー>       ゲームのあるフォルダー（省くと最後に起動したゲームを使う）
          --playstation             ゲームパッドのボタンを PlayStation の表記で出す
          --keep-unknown-version    保存の版がインストールされているゲームの既定と違うときも適用する（プロファイルに無い項目は今のまま残る）
          --save-root / --backup-root <フォルダー>  保存と退避の置き場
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
            default: throw new UsageException(arguments.Command is null ? "コマンドが無い" : $"コマンド {arguments.Command} は無い");
        }
    }

    private static SaveStore Store(Arguments arguments) => (arguments["--save-root"], arguments["--backup-root"]) switch
    {
        (null, null) => SaveStore.ForCurrentUser(),
        ({ } save, { } backup) => new SaveStore(save, backup, name => Process.GetProcessesByName(name).Length > 0),
        _ => throw new UsageException("--save-root と --backup-root は両方を渡す"),
    };

    private static SaveLocation Location(SaveStore store, Arguments arguments)
    {
        var locations = store.Discover();
        var account = arguments["--account"];
        return locations.FirstOrDefault(location => account is null || location.Account == account)
            ?? throw new UsageException(locations.Count == 0
                ? "キー設定の保存が見つからない"
                : $"アカウント {account} が無い（ある: {string.Join(", ", locations.Select(location => location.Account))}）");
    }

    private static GameData Game(LoadedSave loaded, Arguments arguments)
    {
        var games = new InstalledGames(arguments["--save-root"] ?? SaveStore.CurrentUserSaveRoot);
        return games.Read(loaded.Location.Client, arguments["--game"])
            ?? throw new UsageException($"ゲーム（{loaded.Location.Client}）が見つからない。--game でフォルダーを渡す");
    }

    private static Descriptions Describe(GameData game, Arguments arguments) => new(game.Catalog, arguments.Has("--playstation"));

    private static void Show(LoadedSave loaded, Arguments arguments, TextWriter output)
    {
        var game = Game(loaded, arguments);
        var descriptions = Describe(game, arguments);
        WriteHeader(loaded, game.Defaults(), output);
        int? scene = arguments["--scene"] is not { } text ? null
            : int.TryParse(text, out var number) ? number
            : throw new UsageException($"--scene {text} は番号でない");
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
        var profile = Profile.Capture(arguments["--name"] ?? "書き出し", defaults, loaded.Configuration);
        WriteChanges(profile, defaults, descriptions, output);
        WriteFindings(defaults, loaded.Configuration, descriptions, output);
        if (arguments["--out"] is { } path)
        {
            File.WriteAllText(path, profile.ToJson());
            output.WriteLine($"\nプロファイルを {path} に書いた");
        }
    }

    private static void Apply(SaveStore store, Arguments arguments, TextWriter output)
    {
        var profile = Profile.FromJson(File.ReadAllText(arguments.Target ?? throw new UsageException("プロファイルのファイルを渡す")));
        var loaded = store.Load(Location(store, arguments));
        var game = Game(loaded, arguments);
        var descriptions = Describe(game, arguments);
        var defaults = game.Defaults();
        WriteHeader(loaded, defaults, output);

        var isKnownVersion = defaults.Version == loaded.Configuration.Version;
        if (!isKnownVersion && !arguments.Has("--keep-unknown-version"))
            throw new SaveRejectedException("保存の版がインストールされているゲームの既定と違う。更新の後なら、ゲームを一度起動して終了してから適用する。このまま続けるなら --keep-unknown-version を付ける");

        var applied = ProfileApplier.Apply(loaded.Configuration, isKnownVersion ? defaults : null, profile);
        output.WriteLine($"\n「{profile.Name}」を適用した後の、今の設定との差:");
        WriteChanges(Profile.Capture(profile.Name, loaded.Configuration, applied), loaded.Configuration, descriptions, output);
        WriteFindings(loaded.Configuration, applied, descriptions, output);
        if (arguments.Has("--dry-run")) return;

        output.WriteLine($"\n書き込んだ。元のファイルの退避: {store.Write(loaded, applied).Directory}");
    }

    private static void Restore(SaveStore store, Arguments arguments, TextWriter output)
    {
        var location = Location(store, arguments);
        var backups = store.Backups(location);
        if (arguments.Target is not { } name)
        {
            foreach (var backup in backups) output.WriteLine(Path.GetFileName(backup.Directory));
            if (backups.Count == 0) output.WriteLine("退避は無い");
            return;
        }
        var target = backups.FirstOrDefault(backup => Path.GetFileName(backup.Directory) == name) ?? throw new UsageException($"退避 {name} が無い");
        output.WriteLine($"{name} へ戻した。戻す前のファイルの退避: {store.Restore(location, target).Directory}");
    }

    private static void WriteHeader(LoadedSave loaded, InputConfiguration defaults, TextWriter output)
    {
        output.WriteLine($"{loaded.Location.Client} / {loaded.Location.Account}（設定の版 {loaded.Configuration.Version}）");
        if (loaded.Configuration.Version != defaults.Version) output.WriteLine($"注意: インストールされているゲームの既定は版 {defaults.Version}");
        if (!loaded.IsWritable) output.WriteLine("注意: 保存の形式がこのアプリの知っているものと違うので、書き込めない");
    }

    private static void WriteChanges(Profile changes, InputConfiguration before, Descriptions descriptions, TextWriter output)
    {
        var lines = descriptions.Changes(before, changes);
        foreach (var line in lines) output.WriteLine($"  {line}");
        if (lines.Count == 0) output.WriteLine("  差は無い");
    }

    private static void WriteFindings(InputConfiguration before, InputConfiguration after, Descriptions descriptions, TextWriter output)
    {
        foreach (var finding in ConfigurationCheck.NewFindings(before, after))
            output.WriteLine($"  警告 [{Descriptions.Scene(finding.SchemeId)}] {descriptions.Finding(finding)}");
    }
}
