namespace KeybindEditor.Cli;

internal sealed class UsageException(string message) : Exception(message);

internal sealed class Arguments
{
    private static readonly HashSet<string> Flags = ["--dry-run", "--playstation", "--keep-unknown-version"];
    private static readonly HashSet<string> Options = ["--account", "--scene", "--out", "--name", "--game", "--save-root", "--backup-root"];

    private readonly List<string> _positional = [];
    private readonly Dictionary<string, string> _options = [];

    public string? Command => _positional.ElementAtOrDefault(0);
    public string? Target => _positional.ElementAtOrDefault(1);

    public string? this[string option] => _options.GetValueOrDefault(option);

    public bool Has(string flag) => _options.ContainsKey(flag);

    public static Arguments Parse(string[] args)
    {
        var parsed = new Arguments();
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) parsed._positional.Add(args[i]);
            else if (Flags.Contains(args[i])) parsed._options[args[i]] = "";
            else if (Options.Contains(args[i]) && i + 1 < args.Length) parsed._options[args[i]] = args[++i];
            else throw new UsageException($"不明な引数です: {args[i]}");
        }
        if (parsed._positional.Count > 2) throw new UsageException($"余分な引数です: {parsed._positional[2]}");
        return parsed;
    }
}
