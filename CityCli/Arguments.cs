namespace CityCli;

/// <summary>A command's arguments, checked against the options it takes. An option takes a value, unless its name in the list ends with a question mark.</summary>
class Arguments
{
    readonly Dictionary<string, string> _options = new();
    readonly string _usage;
    public List<string> Positional { get; } = new();

    public Arguments(string command, string[] args, int least, int most, params string[] options)
    {
        _usage = $"\nUsage: {Help.Find(command).Usage}\n\"{command} --help\" has the details.";
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--", StringComparison.Ordinal)) { Positional.Add(args[i]); continue; }
            var name = args[i][2..];
            if (options.Contains(name + "?")) { _options[name] = ""; continue; }
            if (!options.Contains(name)) throw Wrong($"unknown option {args[i]}");
            if (i + 1 == args.Length) throw Wrong($"{args[i]} needs a value");
            if (!_options.TryAdd(name, args[++i])) throw Wrong($"--{name} was given more than once");
        }
        if (Positional.Count < least) throw Wrong("something is missing");
        if (Positional.Count > most) throw Wrong($"too much: {string.Join(' ', Positional.Skip(most))}");
    }

    public string? Get(string option) => _options.GetValueOrDefault(option);
    public CliError Wrong(string message) => new(message + _usage);
}
