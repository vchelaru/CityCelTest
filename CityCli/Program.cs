using CityCli;
using CityCelTest;

try
{
    Cli.Early = Console.WriteLine;
    var (text, code) = Cli.Run(args);
    Console.WriteLine(text);
    return code;
}
catch (Exception e) when (e is CliError or IOException or UnauthorizedAccessException or FormatException)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}
finally { Took.Tell(); }
