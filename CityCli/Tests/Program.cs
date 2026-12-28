using System.Text.Json;
using CityCli;

// The game that all tests share, in a process of its own since graphics need the main thread. Folder.Draw starts it once.
// Every line that comes in is a folder and a command, and the answer is what the command prints and its exit code.
while (Console.ReadLine() is { } line)
{
    var order = JsonSerializer.Deserialize<string[]>(line)!;
    Directory.SetCurrentDirectory(order[0]);
    string text;
    int code;
    try { (text, code) = Cli.Run(order[1..]); }
    catch (Exception e) { (text, code) = (e is CliError ? e.Message : e.ToString(), 2); }
    Console.WriteLine(JsonSerializer.Serialize(new[] { text, code.ToString() }));
}
