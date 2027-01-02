using System.Globalization;
using Daylight;
using Vector3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>What stars.txt says: the sky of the middle of the night. No graphics.</summary>
public sealed class StarPlan
{
    /// <summary>
    /// More: stars that come with the deep night, besides those of every night; InBand: the share of them in the band. Small, Large: their radius in pixels of a
    /// window 720 high. Few, FewSize: bright ones with a glint. Light: star light in the deep night, 1 as at its edges. Band: the glow of the band. Horizon: by how many
    /// of the sky's bands the horizon sinks to the darker ones above. Top: the brightness of the sky high up. Twinkle: 0 still. Town: star light left inside a town. GlowHigh, GlowLight: what is left in the deep night of the glow that a town far away puts on the horizon, of its height and of its light.
    /// </summary>
    public sealed class Look
    {
        public string Name = "now";
        public int More, Few;
        public float InBand, Small = .9f, Large = 2.5f, FewSize, Light = 1, Band, Horizon, Top = 1, Twinkle, Town = .45f, GlowHigh = 1, GlowLight = 1;
    }

    public static readonly StarPlan Now = new();
    public Look Use { get; private set; } = new();

    /// <summary>The band of stars is around this: it rises in the west-southwest and stands 58 degrees high in the north-northwest.</summary>
    public static readonly Vector3 Pole = Vector3.Normalize(new(.343f, -.772f, .535f));

    /// <summary>0 at dusk and dawn, 1 from midnight to 3:00.</summary>
    public static float Deep(double hour)
    {
        double late = hour < 12 ? hour + 24 : hour;
        float S(double from, double to) { float t = (float)Math.Clamp((late - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }
        return S(22, 24) * (1 - S(27, 28));
    }

    /// <summary>The colors of an hour with the sky of the deep night: the horizon takes the colors from further up, and the top gets darker. into: where to write them.</summary>
    public Daylight.Look Sky(Daylight.Look from, Daylight.Look into, double hour)
    {
        float deep = Deep(hour);
        if (deep <= 0 || Use.Horizon == 0 && Use.Top == 1) return from;
        (into.Light, into.Mid, into.Shadow, into.Clouds, into.Mountain, into.Ink, into.Sun, into.Outer, into.Inner) = (from.Light, from.Mid, from.Shadow, from.Clouds, from.Mountain, from.Ink, from.Sun, from.Outer, from.Inner);
        const int last = Daylight.Look.Bands - 1;
        for (int k = 0; k <= last; k++)
        {
            float up = k / (float)last, at = Math.Min(k + Use.Horizon * deep * (1 - up), last);
            int low = Math.Min((int)at, last - 1);
            into.Sky[k] = Vector3.Lerp(from.Sky[low], from.Sky[low + 1], at - low) * (1 + (Use.Top - 1) * deep * up);
        }
        return into;
    }

    public static StarPlan Parse(string text)
    {
        var plan = new StarPlan();
        var looks = new Dictionary<string, Look> { ["now"] = new() };
        Look? look = null;
        string use = "now";
        int number = 0;
        foreach (var line in text.Split('\n'))
        {
            number++;
            var w = line.Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) continue;
            float N(int i) => float.Parse(w[i], CultureInfo.InvariantCulture);
            try
            {
                if (w[0] == "use") { use = w[1]; continue; }
                if (w[0] == "look") { looks[w[1]] = look = new() { Name = w[1] }; continue; }
                if (look == null) throw new FormatException($"'{w[0]}' stands before the first look");
                switch (w[0])
                {
                    case "more": (look.More, look.InBand) = ((int)N(1), N(2)); break;
                    case "sizes": (look.Small, look.Large) = (N(1), N(2)); break;
                    case "few": (look.Few, look.FewSize) = ((int)N(1), N(2)); break;
                    case "light": look.Light = N(1); break;
                    case "band": look.Band = N(1); break;
                    case "horizon": look.Horizon = N(1); break;
                    case "top": look.Top = N(1); break;
                    case "twinkle": look.Twinkle = N(1); break;
                    case "town": look.Town = N(1); break;
                    case "glow": (look.GlowHigh, look.GlowLight) = (N(1), N(2)); break;
                    default: throw new FormatException($"'{w[0]}' is none of more, sizes, few, light, band, horizon, top, twinkle, town, glow");
                }
            }
            catch (Exception e) when (e is FormatException or IndexOutOfRangeException) { throw new FormatException($"stars.txt line {number}: {(e is IndexOutOfRangeException ? $"'{w[0]}' needs more numbers" : e.Message)}"); }
        }
        plan.Use = looks.TryGetValue(use, out var l) ? l : throw new FormatException($"stars.txt: use {use}, but there is only {string.Join(", ", looks.Keys)}");
        return plan;
    }
}
