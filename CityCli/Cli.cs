using CityCli.Commands;

namespace CityCli;

/// <summary>To add a command: a file in Commands, a line here, its text in Help.cs, and a test.</summary>
static class Cli
{
    static readonly Dictionary<string, Func<string[], (string, int)>> Commands = new()
    {
        ["check"] = CheckCommand.Run,
        ["tight"] = TightCommand.Run,
        ["rails"] = RailsCommand.Run,
        ["review"] = ReviewCommand.Run,
        ["map"] = MapCommand.Run,
        ["shot"] = ShotCommand.Run,
        ["stage"] = StageCommand.Run,
        ["talk"] = TalkCommand.Run,
        ["state"] = StateCommand.Run,
        ["drive"] = DriveCommand.Run,
        ["compare"] = CompareCommand.Run,
        ["show"] = ShowCommand.Run,
        ["mark"] = MarkCommand.Run,
        ["flicker"] = FlickerCommand.Run,
        ["session"] = SessionCommand.Run,
        ["sketch"] = SketchCommand.Run,
        ["new-building"] = NewBuildingCommand.Run,
        ["new-quest"] = NewQuestCommand.Run,
        ["rtc"] = RtcCommand.Run,
        ["weather"] = WeatherCommand.Run,
    };
    /// <summary>Takes what a command knows long before the rest. Null: then nobody waits for it, and it only gives its whole answer.</summary>
    public static Action<string>? Early;
    public static IEnumerable<string> Names => Commands.Keys;

    /// <summary>Runs one command. Returns what it prints, and the exit code.</summary>
    public static (string Text, int Code) Run(params string[] argv)
    {
        var command = argv.FirstOrDefault();
        var args = argv.Skip(1).ToArray();
        if (command is null or "" or "--help" or "-h" || (command == "help" && args.Length == 0)) return (Help.Overview(), 0);
        var name = command == "help" ? args[0] : command;
        if (!Commands.TryGetValue(name, out var run)) throw new CliError($"unknown command: {name}\nCommands: {string.Join(", ", Names)}. \"--help\" says what they do.");
        if (command == "help" || args.Contains("--help") || args.Contains("-h")) return (Help.For(Help.Find(name)), 0);
        return run(args);
    }
}
