using System.Globalization;
using System.Numerics;
using Daylight;

namespace CityCelTest;

/// <summary>What clouds.txt says. No graphics.</summary>
public sealed class CloudPlan
{
    /// <summary>Large: null for a model from a file.</summary>
    public sealed record Model(string Name, CloudShape.Ball[]? Large, int Lumps = 0, int Small = 0);
    public sealed record Size(string Name, int Count, (float From, float To) Half, (float From, float To) Foot, float Room, float Apart, float Quiet, float In, (float From, float To) From, float Beside, int[] Models);

    public CloudSky Sky;
    /// <summary>What a quest can name: how many clouds, how hard it rains and how fast the wind is, all by the sky of the start. Lightning: its share of lightning.txt's flashes, or null for as many as that file says.</summary>
    public readonly Dictionary<string, (float Much, float Rain, float Wind, float? Lightning)> Weathers = new();
    public CloudSky Under(string weather) => Weathers[weather] is var (much, rain, wind, _) ? (Sky with { Much = much, Rain = rain, Hail = false }).Blowing(wind) : Sky;
    /// <summary>The lines that the weather which changes by itself is made of, in the order of WeatherState.</summary>
    public static readonly string[] Free = ["bright", "clear", "cloudy", "overcast", "wind", "light rain", "rain", "thunderstorm"];
    /// <summary>The weather that changes by itself, from those lines.</summary>
    public WeatherPlan Changing() => new(Free.Select(name => Weathers.TryGetValue(name, out var w) ? new WeatherNow(w.Much, w.Wind, w.Rain, w.Lightning ?? 0) : throw new FormatException($"clouds.txt has no weather '{name}'")).ToArray(), new(Ground, Storm.From, Storm.To));
    /// <summary>The share of the wind that blows at the ground, while the clouds are no faster than Storm.From. From there it grows, to all of it at Storm.To.</summary>
    public float Ground;
    public (float From, float To) Storm;
    /// <summary>How wires swing in it, see Sway: from how many m/s across them on, and how much for each more, in radians.</summary>
    public (float From, float Swings) Wires;
    /// <summary>How plants bend in it, see Sway: for each m/s at the ground, how much of that they swing, how much more low ones bend, and how many meters from the eye it ends for a lean of 1.</summary>
    public (float Leans, float Swings, float Low, float Seen) Sway;
    public readonly RainPlan Rain = new();
    public readonly HailPlan Hail = new();
    public int Seed;
    public (float From, float To) Groups, Rows;
    public float RowsCount;
    public readonly List<Model> Models = new();
    public readonly List<Size> Sizes = new();
    /// <summary>The light side, the step between, the dark side and the line: of a fair day, and of a storm.</summary>
    public readonly Vector3[] Colors = new Vector3[4], StormColors = new Vector3[4];
    public Vector2 Steps;
    public float StormFrom, MistFrom, MistFull, Shadow, NoShadow;
    /// <summary>How clouds climb over mountains, see CloudLift: over how many meters of their way, and the meters that stay free under them.</summary>
    public (float Way, float Gap) Land;

    /// <summary>Mark 148, a proposal: two hazes. The looks of the "distant" lines by name, and the one in use. Near: the share of the usual haze that stays. Far: the second one, as Haze, from Begins on over Deep up to Most.</summary>
    public readonly Dictionary<string, (float Near, Haze Far)> Distants = new() { ["now"] = (1, new(0, 1, 0)) };
    public string Distant = "now";
    public (float Near, Haze Far) Distance => Distants[Distant];

    public static CloudPlan Parse(string text)
    {
        var plan = new CloudPlan();
        var missing = new List<string> { "sky", "rain", "drops", "splashes", "streaks", "shelter", "lee", "hits", "rides", "hail", "grains", "bounces", "oncar", "light", "dampness", "washed", "wind", "ground", "sway", "seed", "groups", "rows", "colors", "steps", "storm", "blanket", "gloom", "veil", "cover", "mist", "land", "shadow", "model", "size" };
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
        if (!plan.Distants.ContainsKey(plan.Distant)) throw new FormatException($"clouds.txt: distant {plan.Distant}, but there is only {string.Join(", ", plan.Distants.Keys)}");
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
                Sky = (Sky with { Wind = to }).Blowing(N(w[2]));
                break;
            case "ground":
                (Ground, Storm) = (N(w[1]), Range(w[2]));
                if (Storm.To <= Storm.From) throw new FormatException($"'{w[2]}' is no way up such as 12-90");
                break;
            case "sway":
                Sway = (N(w[1]), N(w[2]), N(w[3]), N(w[4]));
                break;
            case "wires": Wires = (N(w[1]), N(w[2])); break;
            case "weather":
                // a name of one or two words
                int n = w.Length > 2 && !float.TryParse(w[2], NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? 3 : 2;
                Weathers[string.Join(' ', w[1..n])] = (N(w[n]), Math.Clamp(N(w[n + 1]), 0, 1), N(w[n + 2]), w.Length > n + 3 ? Math.Clamp(N(w[n + 3]), 0, 1) : null);
                break;
            case "rain": Sky = Sky with { Rain = Math.Clamp(N(w[1]), 0, 1) }; break;
            case "drops":
                (Rain.Drops, Rain.Reach, Rain.Fall, Rain.Long, Rain.Wide, Rain.Color, Rain.Strength) = ((int)N(w[1]), N(w[2]), Range(w[3]), Range(w[4]), N(w[5]), Hex(w[6]), N(w[7]));
                if (Rain.Drops is < 0 or > 20000 || Rain.Reach is < 4 or > 36 || Rain.Fall.From <= 0) throw new FormatException("there can be 0 to 20000 drops, over 4 to 36 m, and they must fall");
                break;
            case "splashes":
                (Rain.Splashes, Rain.SplashTime, Rain.SplashHigh) = ((int)N(w[1]), N(w[2]), N(w[3]));
                if (Rain.Splashes is < 0 or > 4000 || Rain.SplashTime <= 0) throw new FormatException("there can be 0 to 4000 splashes, and they need some time");
                break;
            case "streaks":
                (Rain.Streaks, Rain.StreakLong, Rain.StreakSlides) = (Range(w[1]), N(w[2]), N(w[3]));
                if (Rain.Streaks.From < 0 || Rain.Streaks.To <= Rain.Streaks.From) throw new FormatException("the wind of the whole streaks must be stronger than that of the first");
                break;
            case "shelter":
                (Rain.Block, Rain.Shelter, Rain.Edge) = (N(w[1]), N(w[2]), N(w[3]));
                if (Rain.Block is < .5f or > 4 || Rain.Shelter is < 0 or > 40 || Rain.Edge <= 0) throw new FormatException("blocks have 0.5 to 4 m, walls shelter 0 to 40 m behind them, and the edge needs some width");
                break;
            case "hits":
                (Rain.Hits, Rain.HitTime, Rain.HitHigh, Rain.HitSpeed) = ((int)N(w[1]), N(w[2]), N(w[3]), N(w[4]));
                if (Rain.Hits is < 0 or > 2000 || Rain.HitTime <= 0 || Rain.HitSpeed <= 0) throw new FormatException("there can be 0 to 2000 splashes on the car, and their seconds and the speed must be above 0");
                break;
            case "rides": Rain.Rides = N(w[1]) is >= 0 and <= 1 and var rides ? rides : throw new FormatException("it is a number from 0 to 1"); break;
            case "hail":
                (Hail.Grains, Hail.Falls, Hail.Large, Hail.Long, Hail.Haze) = ((int)N(w[1]), N(w[2]), N(w[3]), N(w[4]), N(w[5]));
                if (Hail.Grains is < 0 or > 20000 || Hail.Falls <= 0 || Hail.Large <= 0) throw new FormatException("there can be 0 to 20000 grains, and they must fall and have a size");
                break;
            case "grains":
                Hail.Sizes.Clear();
                foreach (var size in w[1..].Select(x => x.Split(',').Select(N).ToArray()))
                    Hail.Sizes.Add(size is [> 0, > 0, >= 0 and < 1] ? (size[0], size[1], size[2]) : throw new FormatException("a size is 'cm,how many,from', such as 2,0.2,0.4"));
                if (Hail.Sizes.Count == 0 || Hail.Sizes[0].From != 0) throw new FormatException("the first size must be there from 0 on");
                break;
            case "bounces":
                (Hail.Lies, Hail.Stays, Hail.Jumps) = ((int)N(w[1]), N(w[2]), N(w[3]));
                if (Hail.Lies is < 0 or > 10000 || Hail.Stays is < 2 or > 12) throw new FormatException("there can be 0 to 10000 grains on the ground, for 2 to 12 seconds");
                break;
            case "oncar":
                (Hail.OnCar, Hail.CarStays) = ((int)N(w[1]), N(w[2]));
                if (Hail.OnCar is < 0 or > 2000 || Hail.CarStays is < 2 or > 12) throw new FormatException("there can be 0 to 2000 grains on the car, for 2 to 12 seconds");
                break;
            case "lee":
                (Rain.LeeDrops, Rain.LeeWide, Rain.LeeWind) = (N(w[1]), N(w[2]), N(w[3]));
                if (Rain.LeeDrops is < 0 or > 1 || Rain.LeeWide <= 0 || Rain.LeeWind is < 0 or > 1) throw new FormatException("the share of the drops and of the wind goes from 0 to 1, and drops need some width");
                break;
            case "light": Rain.Light = N(w[1]) is > 0 and <= 1 and var early ? early : throw new FormatException("it is a number above 0, up to 1"); break;
            case "dampness":
                (Rain.Haze, Rain.Gray, Rain.Comes) = (new(N(w[1]), N(w[2]), N(w[3])), N(w[4]), N(w[5]));
                if (Rain.Haze.Deep <= 0 || Rain.Comes <= 0) throw new FormatException("the meters until the haze is thick and the seconds must be above 0");
                break;
            case "washed":
                (Rain.Clears, Rain.Stays) = (N(w[1]), N(w[2]));
                if (Rain.Stays <= 0) throw new FormatException("the seconds must be above 0");
                break;
            case "seed": Seed = (int)N(w[1]); break;
            case "groups": Groups = Range(w[1]); break;
            case "rows": (Rows, RowsCount) = (Range(w[1]), N(w[2])); break;
            case "colors": for (int i = 0; i < 4; i++) Colors[i] = Hex(w[i + 1]); break;
            case "steps": Steps = new(N(w[1]), N(w[2])); break;
            case "storm":
                StormFrom = N(w[1]);
                for (int i = 0; i < 4; i++) StormColors[i] = Hex(w[i + 2]);
                break;
            case "blanket": Blanket = (N(w[1]), N(w[2]), N(w[3])); break;
            case "gloom": Gloom = (N(w[1]), N(w[2])); break;
            case "distant":
                if (w.Length == 2) Distant = w[1];
                else Distants[w[1]] = (N(w[2]), new(N(w[3]), N(w[4]), N(w[5])));
                if (w.Length > 2 && N(w[4]) <= 0) throw new FormatException("the meters until the far haze is thick must be above 0");
                break;
            case "veil": (Veil, SkyVeil, Overhead, Low) = (N(w[1]), N(w[2]), w.Length > 3 ? N(w[3]) : 1, w.Length > 5 ? (N(w[4]), N(w[5])) : (20, 60)); break;
            case "cover": Cover = (N(w[1]), N(w[2]), N(w[3]), N(w[4])); break;
            case "land": Land = (N(w[1]), N(w[2])); break;
            case "mist": (MistFrom, MistFull) = (N(w[1]), N(w[2])); break;
            case "shadow": (Shadow, NoShadow) = (N(w[1]), N(w[2])); break;
            case "model":
                if (Models.Exists(m => m.Name == w[1])) throw new FormatException($"there are two models '{w[1]}'");
                Models.Add(w[2] == "mesh" ? new(w[1], null) : new(w[1], After("balls").Select(Ball).ToArray(), (int)Of("lumps"), (int)Of("small")));
                break;
            case "size":
                Sizes.Add(new(w[1], (int)Of("count"), Range(Word("half")), Range(Word("foot")), Of("room", 0), Of("apart", 0), Of("quiet", 0), Of("in", 1), Range(w.Contains("beside") ? "0" : Word("from")), Of("beside", 0),
                    After("models").Select(n => Models.FindIndex(m => m.Name == n) is >= 0 and var i ? i : throw new FormatException($"no model line above has the name '{n}'")).ToArray()));
                break;
            default: throw new FormatException($"'{w[0]}' is not known here");
        }

        string[] After(string name) => Array.IndexOf(w, name) is > 0 and var i && i < w.Length - 1 ? w[(i + 1)..] : throw new FormatException($"'{name}' and what follows are missing");
        string Word(string name) => Array.IndexOf(w, name) is > 0 and var i ? w[i + 1] : throw new FormatException($"'{name}' is missing");
        float Of(string name, float? without = null) => without is { } o && !w.Contains(name) ? o : N(Word(name));
    }

    /// <summary>The closed layer, see CloudCover: from how much sky on it grows, how many meters over the foot of the clouds it is, and how steep it is where it is no longer dark, and where it is light.</summary>
    public (float From, float High, float Mid, float Light) Cover;

    /// <summary>How far such a sky is closed: 0 up to a fair day, 1 without a gap.</summary>
    public float Closed(float much) => Math.Clamp((much - Cover.From) / (1 - Cover.From), 0, 1);

    /// <summary>As cloudy as the light and the colors are: by the clouds or by the rain, whichever is more.</summary>
    public float Dark(CloudSky sky) => Math.Max(sky.Much, StormFrom + (1 - StormFrom) * sky.Stormy);

    /// <summary>From where on clouds have no side toward the sun, and how much of their contrast is left without one.</summary>
    public (float From, float Contrast, float Night) Blanket;

    /// <summary>How much the light on the clouds comes from everywhere, 0 to 1.</summary>
    public float Even(float much)
    {
        float t = Math.Clamp((much - Blanket.From) / (1 - Blanket.From), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>The light on the land under a closed sky: how much is left, and how gray it is.</summary>
    public (float Left, float Gray) Gloom;

    /// <summary>The least of the rain's haze that a cloud has, which is close: Clouds.Kept counts on it. How much one really has comes from its distance, as on the land.</summary>
    public float Veil;
    /// <summary>The same for the open sky.</summary>
    public float SkyVeil;
    /// <summary>The share of the rain's haze that clouds high overhead have for an eye near the ground, so that their shapes stay. 1: as much as the land at that distance.</summary>
    public float Overhead = 1;
    /// <summary>Up to how many meters over the ground the eye has that share, and from how many on clouds have all of the haze, as from a plane.</summary>
    public (float Full, float None) Low = (20, 60);

    /// <summary>The share of the rain's haze on clouds high overhead, for an eye so many meters over the ground under it.</summary>
    public float OverheadAt(float above) => float.Lerp(Overhead, 1, float.Clamp((above - Low.Full) / Math.Max(Low.None - Low.Full, .001f), 0, 1) is var t ? t * t * (3 - 2 * t) : 0);

    /// <summary>What the light does to a color, see Look, in so much of that gloom, 0 to 1.</summary>
    public Vector4 Gloomy(Vector4 turn, float share)
    {
        float left = float.Lerp(1, Gloom.Left, share), gray = Gloom.Gray * share, own = 1 - turn.W;
        var light = new Vector3(turn.X, turn.Y, turn.Z);
        // the gray is that of the rain's sky
        light = light * (1 - gray) + new Vector3(.93f, .98f, 1.06f) * gray * (own + light.X * .299f + light.Y * .587f + light.Z * .114f);
        return new(light * left, 1 - own * left * (1 - gray));
    }

    /// <summary>One of Colors, as it is when the sky is so cloudy.</summary>
    public Vector3 Color(int i, float much) => Vector3.Lerp(Colors[i], StormColors[i], Math.Clamp((much - StormFrom) / (1 - StormFrom), 0, 1));

    /// <summary>The wind at the ground under clouds that move like this: never more than theirs, and always more when they are faster.</summary>
    public Vector2 AtGround(Vector2 clouds) => clouds * new GroundWind(Ground, Storm.From, Storm.To).Of(clouds.Length());

    /// <summary>How fast the clouds are over such a wind at the ground, in m/s.</summary>
    public float Over(float ground) => new GroundWind(Ground, Storm.From, Storm.To).Over(ground);

    static CloudShape.Ball Ball(string s) => s.Split(',') is [var x, var y, var z, var r] ? new(new(N(x), N(y), N(z)), N(r)) : throw new FormatException($"'{s}' is no ball: x,y,z,radius");

    static Vector3 Hex(string s) => s.Length == 7 && s[0] == '#' ? Look.Color(s) : throw new FormatException($"'{s}' is no color such as #FFFFFF");

    static float N(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : throw new FormatException($"'{s}' is no number");

    /// <summary>As 100-220 or -25-45.</summary>
    static (float, float) Range(string s) => s.IndexOf('-', 1) is > 0 and var i ? (N(s[..i]), N(s[(i + 1)..])) : (N(s), N(s));
}
