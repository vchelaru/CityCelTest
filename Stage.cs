using System.Globalization;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// For pictures of people before the game has any: models put anywhere, and cameras with a lens of their own. Read from a file:
/// "size w,h", "put mesh x,y,z degrees" (or person*picture, as in the street), and "shot name eye x,y,z to x,y,z lens [lines n]" (lens: half the picture's width at 1 m; the game's is .70)
/// or "shot name car x,y degrees [plain]" from the driving camera. A # begins a comment.
/// </summary>
public sealed class Stage
{
    public static Stage? Now { get; private set; }
    public readonly List<(string Model, Vector4 Place)> Put = new();
    public readonly List<CityRuns.Shot> Shots = new();
    readonly Dictionary<string, (float Lens, float Lines, bool Plain)> _how = new();
    public Point Size = new(1280, 720);
    string _shot = "";

    public static Stage Read(string file)
    {
        var stage = new Stage();
        var folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
        foreach (var line in File.ReadLines(file).Select(l => l.Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Where(w => w.Length > 0))
        {
            float[] N(int i) => Array.ConvertAll(line[i].Split(','), s => float.Parse(s, CultureInfo.InvariantCulture));
            int lines = Array.IndexOf(line, "lines");
            switch (line[0])
            {
                case "size": stage.Size = new((int)N(1)[0], (int)N(1)[1]); break;
                case "put":
                    var p = N(2);
                    stage.Put.Add((line[1].Contains('*') ? line[1] : Path.Combine(folder, line[1] + ".mesh"), new(p[0], p[1], p[2], MathHelper.ToRadians(N(3)[0]))));
                    break;
                case "shot" when line[2] == "eye":
                    var (e, t) = (N(3), N(5));
                    stage.Shots.Add(new(line[1], "", 0, 0, 0, Eye: new(e[0], e[1], e[2]), Target: new(t[0], t[1], t[2])));
                    stage._how[line[1]] = (N(6)[0], lines > 0 ? N(lines + 1)[0] : 1, true);
                    break;
                case "shot" when line[2] == "car":
                    stage.Shots.Add(new(line[1], "", N(3)[0], N(3)[1], N(4)[0]));
                    stage._how[line[1]] = (.70f, 1, line.Contains("plain"));
                    break;
                default: throw new FormatException(string.Join(' ', line));
            }
        }
        return Now = stage;
    }

    /// <summary>Which picture is being taken.</summary>
    public void Take(string? shot) => _shot = shot ?? "";
    (float Lens, float Lines, bool Plain) How => _how.GetValueOrDefault(_shot, (.70f, 1, false));
    public float Lens => How.Lens;
    public float Lines => How.Lines;
    /// <summary>Without the dials and the map.</summary>
    public bool Plain => How.Plain;

    /// <summary>A file, or a person*picture as in the street.</summary>
    static CelModel Model(ToGraphics graphics, string name, Palette palette) => name.Split('*') is [var who, var picture] ? Folk.Read(graphics, Folk.File(who)).First(p => p.Picture == picture).Near : new(graphics, name, palette);

    public IEnumerable<Batch> Batches(ToGraphics graphics, Palette palette) => Put.GroupBy(p => p.Model).Select(g => new Batch(Model(graphics, g.Key, palette), g.Select(p => new Copy(p.Place)).ToArray(), true, moves: true) { GlintStrength = 1 });
}
