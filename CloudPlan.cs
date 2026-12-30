using System.Globalization;
using System.Numerics;
using Daylight;

namespace CityCelTest;

/// <summary>What clouds.txt says. No graphics.</summary>
public sealed class CloudPlan
{
    /// <summary>Balls: null for a model from a file.</summary>
    public sealed record Model(string Name, Balls? Balls);
    public sealed record Balls(int Large, float Tall, float Wide, int Lumps, int Small, float Gaps);
    public sealed record Size(string Name, int Count, (float From, float To) Half, (float From, float To) Tall, (float From, float To) Foot, float Room, float Chance, float Beside, bool Thin, int[] Models);

    public CloudSky Sky;
    public int Seed;
    public (float From, float To) Groups, Rows;
    public float RowsCount;
    public readonly List<Model> Models = new();
    public readonly List<Size> Sizes = new();
    public readonly Vector3[] Colors = new Vector3[4];
    public Vector2 Steps;
    public float Shadow;

    public static CloudPlan Parse(string text)
    {
        var plan = new CloudPlan();
        var missing = new List<string> { "sky", "wind", "seed", "groups", "rows", "colors", "steps", "shadow", "model", "size" };
        int number = 0;
        foreach (var line in text.Split('\n'))
        {
            number++;
            var comment = System.Text.RegularExpressions.Regex.Match(line, @"(^|\s)#(\s|$|-)");
            var w = (comment.Success ? line[..comment.Index] : line).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) continue;
            try { plan.Take(w); }
            catch (Exception e) when (e is FormatException or IndexOutOfRangeException) { throw new FormatException($"clouds.txt line {number}: {(e is FormatException ? e.Message : $"'{w[0]}' needs more after it")}"); }
            missing.Remove(w[0]);
        }
        if (missing.Count > 0) throw new FormatException($"clouds.txt has no {string.Join(", ", missing)}");
        return plan;
    }

    void Take(string[] w)
    {
        switch (w[0])
        {
            case "sky": Sky = Sky with { Much = N(w[1]), Foot = N(w[2]) }; break;
            case "wind":
                var way = w[1].Split(',');
                var to = new Vector2(N(way[0]), N(way[1]));
                if (to == Vector2.Zero) throw new FormatException("the wind needs a way that isn't 0,0");
                Sky = Sky with { Wind = Vector2.Normalize(to) * Math.Max(N(w[2]), .001f) };       // it keeps its way without any wind
                break;
            case "seed": Seed = (int)N(w[1]); break;
            case "groups": Groups = Range(w[1]); break;
            case "rows": (Rows, RowsCount) = (Range(w[1]), N(w[2])); break;
            case "colors": for (int i = 0; i < 4; i++) Colors[i] = w[i + 1].Length == 7 && w[i + 1][0] == '#' ? Look.Color(w[i + 1]) : throw new FormatException($"'{w[i + 1]}' is no color such as #FFFFFF"); break;
            case "steps": Steps = new(N(w[1]), N(w[2])); break;
            case "shadow": Shadow = N(w[1]); break;
            case "model":
                if (Models.Exists(m => m.Name == w[1])) throw new FormatException($"there are two models '{w[1]}'");
                Models.Add(new(w[1], w[2] == "mesh" ? null : new(Math.Max((int)Of("large"), 1), Of("tall"), Of("wide"), (int)Of("lumps"), (int)Of("small"), Of("gaps", 0))));
                break;
            case "size":
                int at = Array.IndexOf(w, "models");
                if (at < 0 || at == w.Length - 1) throw new FormatException("a size needs models");
                Sizes.Add(new(w[1], (int)Of("count"), Range(Word("half")), Range(Word("tall")), Range(Word("foot")), Of("room", 0), Of("chance", 0), Of("beside", 0), w.Contains("thin"),
                    w[(at + 1)..].Select(n => Models.FindIndex(m => m.Name == n) is >= 0 and var i ? i : throw new FormatException($"no model line above has the name '{n}'")).ToArray()));
                break;
            default: throw new FormatException($"'{w[0]}' is not known here");
        }

        string Word(string name) => Array.IndexOf(w, name) is > 0 and var i ? w[i + 1] : throw new FormatException($"'{name}' is missing");
        float Of(string name, float? without = null) => without is { } o && !w.Contains(name) ? o : N(Word(name));
    }

    static float N(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : throw new FormatException($"'{s}' is no number");

    /// <summary>As 100-220 or -25-45.</summary>
    static (float, float) Range(string s) => s.IndexOf('-', 1) is > 0 and var i ? (N(s[..i]), N(s[(i + 1)..])) : (N(s), N(s));
}
