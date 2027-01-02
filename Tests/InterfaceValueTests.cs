using System.Text.RegularExpressions;
using Xunit;

/// <summary>The colors, text sizes and corners of the interface are in Panels.cs, under the names of UI-STYLE.md, and nowhere else.</summary>
public class InterfaceValueTests
{
    /// <summary>What may stay: a file, a part of its line, and why in the comment.</summary>
    static readonly (string File, string Line)[] Allowed =
    [
        ("HealthBars.cs", "Full = new(70, 225, 95)"),                    // lamp colors of an instrument
        ("Dashboard.cs", "WorldMap.Arrow(_device, new Color("),          // the arrow for a turn, a lamp
        ("Dashboard.cs", "map.Draw(car, middle"),                        // the light on the small map, worked out from the hour
        ("DarkCover.cs", "new Color(0, 0, 0, alpha)"),                   // black that fades
    ];

    static readonly (string What, Regex Is)[] Values =
    [
        ("a color", new(@"new Color\(|\bColor\b[^;=(]*=\s*new\(")),
        ("a text size", new(@"(?<![\w.])Text\(\s*\d|Panels\.Text\(\s*\d|FontSize\s*=\s*\d|FontSize\)\s*=\s*\([^;]*,\s*\d+\)|\(\w+\.FontSize,[^=]*=\s*\(\d|\bSay\((?:[^,()]+,){3}\s*\d|\bTab\((?:[^,()]+,){3}\s*\d|\bPlate\([^,()]+,\s*\d")),
        ("a corner", new(@"CornerRadius\s*=\s*[1-9]|(?<![\w.])Fill\([^,()]+,[^,]+,\s*[1-9]|\bPanel\([^,()]+,\s*\d")),
    ];

    static string Folder([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetDirectoryName(Path.GetDirectoryName(here))!;

    [Fact]
    public void Only_Panels_writes_a_color_a_text_size_or_a_corner()
    {
        var found = new List<string>();
        foreach (string file in Directory.GetFiles(Folder(), "*.cs").Where(f => Path.GetFileName(f) != "Panels.cs"))
        {
            string[] lines = File.ReadAllLines(file);
            if (!lines.Any(l => l.StartsWith("using Gum") || l.StartsWith("using static CityCelTest.Panels") || l.Contains("Panels."))) continue;       // not of the interface
            string name = Path.GetFileName(file);
            for (int i = 0; i < lines.Length; i++)
            {
                string code = Regex.Replace(lines[i], @"//.*", "");
                if (Allowed.Any(a => a.File == name && code.Contains(a.Line))) continue;
                foreach (var (what, value) in Values)
                    if (value.IsMatch(code)) found.Add($"{name}:{i + 1} {what}: {code.Trim()[..Math.Min(code.Trim().Length, 90)]}");
            }
        }
        Assert.True(found.Count == 0, "These belong in Panels.cs, under a name of UI-STYLE.md:\n" + string.Join("\n", found));
    }
}
