using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>The materials of materials.txt.</summary>
public sealed class Palette
{
    /// <summary>In the alpha of the shadow color: the reflections on glass, and what is see-through by itself (Batch.Sheer). At 0 it has stripes that move, see IsGlint in Cel.fx.</summary>
    const byte Glint = 130;
    readonly Dictionary<string, int> _number = new();
    readonly List<(Color Light, Color Mid, Color Shade)> _colors = new();

    /// <summary>What it was read from.</summary>
    public string Text { get; }

    public Palette(string path)
    {
        int line = 0;
        foreach (var raw in (Text = File.ReadAllText(path)).Split('\n'))
        {
            line++;
            int comment = raw.IndexOf("# ", StringComparison.Ordinal);
            var w = (comment >= 0 ? raw[..comment] : raw.TrimEnd().EndsWith('#') ? "" : raw).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) continue;
            Exception Bad(string what) => new FormatException($"materials.txt, line {line}: {what}");
            if (w.Length is not (2 or 4) || !w[1..].All(IsColor)) throw Bad("write a name and one or three colors as #RRGGBB");
            if (!_number.TryAdd(w[0], _number.Count)) throw Bad($"'{w[0]}' is there twice");
            var own = Of(w[1..]);
            if (w[0] == "towerglass") own.Light.A = 0;                       // the sky is mirrored in it
            if (w[0] == "glint" || w[0].StartsWith("blur", StringComparison.Ordinal)) own.Shade.A = Glint;
            if (w[0] == "turning") own.Shade.A = 0;
            _colors.Add(own);
        }
    }

    /// <summary>The first material with this middle color, or the color itself.</summary>
    public string NameOf(Color mid)
    {
        foreach (var (name, i) in _number) if (_colors[i].Mid is var m && (m.R, m.G, m.B) == (mid.R, mid.G, mid.B)) return name;
        return $"#{mid.R:X2}{mid.G:X2}{mid.B:X2}";
    }

    static bool IsColor(string w) => w.Length == 7 && w[0] == '#' && w[1..].All(char.IsAsciiHexDigit);

    /// <summary>One color, or three, as #RRGGBB.</summary>
    internal static (Color Light, Color Mid, Color Shade) Of(string[] colors)
    {
        Color One(int i) => new(Convert.ToInt32(colors[i][1..3], 16), Convert.ToInt32(colors[i][3..5], 16), Convert.ToInt32(colors[i][5..7], 16));
        return colors.Length == 1 ? (One(0), One(0), One(0)) : (One(0), One(1), One(2));
    }

    /// <summary>As IsGlint in Cel.fx.</summary>
    internal static bool IsReflection(in SolidVertex v) => v.Shade.A <= Glint;

    public Vector4[] Paints => _colors.Take(CityFiles.Paintable).SelectMany(c => new[] { c.Light, c.Mid, c.Shade }).Select(c => c.ToVector4()).ToArray();
    /// <summary>Of a paint of a copy.</summary>
    public int Number(string name) => Find(name) is var n && n < CityFiles.Paintable ? n : throw new InvalidDataException($"'{name}' cannot be the paint of a copy: only the first {CityFiles.Paintable} of materials.txt can");
    int Find(string name) => _number.TryGetValue(name, out int n) ? n : throw new InvalidDataException($"materials.txt has no material '{name}'");
    public (Color Light, Color Mid, Color Shade) this[string name] => _colors[Find(name)];
}
