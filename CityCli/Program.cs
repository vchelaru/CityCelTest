using CityCli;
using CityCelTest;

if (OpenGame.Serve(args) is { } ended) return ended;
try
{
    Cli.Early = Console.WriteLine;
    var (text, code) = OpenGame.Ask(args, Console.Error.WriteLine) ?? Cli.Run(args);
    Console.WriteLine(text);
    return code;
}
catch (Exception e) when (e is CliError or IOException or UnauthorizedAccessException or FormatException)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}
finally { Took.Tell(); }
