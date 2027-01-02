using System.Globalization;
using System.Numerics;
using Effects;

namespace CityCelTest;

/// <summary>
/// The weather of one frame, for a mark, so that it can be drawn again and nobody has to guess it from colors. Sky: what the sliders say. Falls, Hail: how hard it rains and hails by now. Haze: of its own panel. Shown: the haze that the picture has, which in rain is thicker than that.
/// Damp, Washed: how much of the rain's haze is there, and of the clear air after it. Drifted: how far the clouds have moved. Last: seconds since it last flashed, null: not yet. No graphics.
/// </summary>
public sealed record MarkWeather(CloudSky Sky, float Falls, Haze Haze, float Damp, float Washed, Vector2 Ground, Vector2 Drifted, MarkWeather.Flash[] Flashes, double? Last, string Commit, float Hail = 0, Haze? Shown = null)
{
    /// <summary>A strike that glows. Light: as the clouds around it show it, 0 to 1.</summary>
    public readonly record struct Flash(float Light, float Meters, bool Inside, bool Asked);

    public static MarkWeather Of(CloudSkyNow sky, float falls, HazeNow haze, Vector2 ground, Lightning lightning, float hail = 0) => new(sky.Now, falls, haze.Now, haze.Air.Damp, haze.Air.Washed, ground, sky.Drifted,
        lightning.Now.Select(s => new Flash(s.Light(lightning.Time), s.Meters, s.Inside, s.Asked)).Where(f => f.Light > 0).ToArray(), lightning.Time - lightning.Last, SessionLog.Commit, hail, haze.Shown);

    static string Text(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
    static string Text(Vector2 v) => Text($"{v.X:0.###},{v.Y:0.###}");

    /// <summary>For the recording of a session.</summary>
    public static string Text(CloudSky s) => Text($"cloudy={s.Much:0.####} foot={s.Foot:0.#} wind={Text(s.Wind)} rain={s.Rain:0.####} kind={(s.Hail ? "hail" : "rain")}");
    public static string Text(Haze h) => Text($"most={h.Most:0.####} begins={h.Begins:0.#} deep={h.Deep:0.#}");
    /// <summary>flashes: when, in seconds from the first one.</summary>
    public static string Text(Strike s) => Text($"by={By(s.Asked)} in={In(s.Inside)} meters={s.Meters:0} at={s.Where.X:0},{s.Where.Y:0} flashes={string.Join(',', s.Flares.Select(f => Text($"{f.At - s.At:0.##}")))}");

    static string By(bool asked) => asked ? "button" : "storm";
    static string In(bool inside) => inside ? "cloud" : "open";

    public override string ToString() => $"{Text(Sky)} falls={Text($"{Falls:0.####}")} hail={Text($"{Hail:0.####}")} {Text(Haze)} damp={Text($"{Damp:0.####},{Washed:0.####}")}{(Shown is { } h ? Text($" shown={h.Most:0.####},{h.Begins:0.#},{h.Deep:0.#}") : "")} ground={Text(Ground)} drifted={Text(Drifted)} "
        + $"flash={(Flashes.Length == 0 ? "none" : string.Join(';', Flashes.Select(f => Text($"{f.Light:0.##},{f.Meters:0}m,{In(f.Inside)},{By(f.Asked)}"))))} last={(Last is { } l ? Text($"{l:0.##}") : "never")} commit={Commit}";

    /// <summary>What ToString wrote, also before there was hail. A FormatException when it isn't that.</summary>
    public static MarkWeather Parse(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Split('=', 2)).ToDictionary(w => w[0], w => w[^1]);
        string Word(string name) => words.TryGetValue(name, out var w) ? w : throw new FormatException($"'{name}' is missing");
        static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        float[] Numbers(string name, int count) => Array.ConvertAll(Word(name).Split(','), N) is var n && n.Length == count ? n : throw new FormatException($"'{name}' needs {count} numbers");
        float One(string name) => Numbers(name, 1)[0];
        Vector2 Two(string name) => Numbers(name, 2) is var n ? new(n[0], n[1]) : default;
        var damp = Two("damp");
        return new(new(One("cloudy"), One("foot"), Two("wind"), One("rain"), words.GetValueOrDefault("kind") == "hail"), One("falls"), new(One("begins"), One("deep"), One("most")), damp.X, damp.Y, Two("ground"), Two("drifted"),
            Word("flash") == "none" ? [] : Array.ConvertAll(Word("flash").Split(';'), f => f.Split(',') is [var light, var meters, var inside, var by] ? new Flash(N(light), N(meters.TrimEnd('m')), inside == "cloud", by == "button") : throw new FormatException($"'{f}' is no flash")),
            Word("last") == "never" ? null : N(Word("last")), Word("commit"), words.ContainsKey("hail") ? One("hail") : 0, words.ContainsKey("shown") && Numbers("shown", 3) is var h ? new Haze(h[1], h[2], h[0]) : null);
    }
}
