using System.Numerics;
using CarPhysics;

namespace Effects;

/// <summary>The numbers of lightning.txt.</summary>
public sealed class LightningSettings
{
    public float FromCloudy, PerMinute, InClouds, Near, Far, Lasts, Again, BoltWidth, BrightDay, BrightNight;

    public static LightningSettings Parse(string text) => TextFile.Parse<LightningSettings>(text, "lightning");
}

/// <summary>One line of a bolt: its corners from the top on, counted from Strike.Where, with their heights over the sea. Wide: in meters at its top; it gets thinner to its end.</summary>
public sealed record BoltLine(Vector3[] Points, float Wide, float EndsAt);

/// <summary>One lightning, in a bolt or only inside a cloud. All of it follows from its seed and from where it was put.</summary>
public sealed class Strike(int seed, double at, bool inside, bool asked, (double At, float Strong)[] flares, float lasts)
{
    const float Sound = 343;                                          // m/s
    const float Whole = .55f;                                         // share of its time that the bolt keeps its width

    public double At => at;
    /// <summary>It stays in the clouds.</summary>
    public bool Inside => inside;
    /// <summary>By the button.</summary>
    public bool Asked => asked;
    public (double At, float Strong)[] Flares => flares;
    public double Ends => flares[^1].At + lasts;

    /// <summary>The place in the world that its points count from: where it hits, or below the flash.</summary>
    public Vector2 Where { get; private set; }
    /// <summary>Where it is brightest, from Where, z over the sea.</summary>
    public Vector3 Heart { get; private set; }
    public BoltLine[] Bolt { get; private set; } = [];
    /// <summary>All of it follows from this number.</summary>
    public int Seed => seed;
    /// <summary>How high the end of the bolt is, over the sea.</summary>
    public float Ground { get; private set; }
    /// <summary>From whoever sees it, when it struck.</summary>
    public float Meters { get; private set; }
    /// <summary>When its thunder arrives, on the clock of Lightning.Time. The game has no sound yet: one begins here.</summary>
    public double ThunderAt => at + Meters / Sound;

    /// <summary>Numbers from 0 to 1 that are always the same for it.</summary>
    public Random Luck(int of) => new(seed * 31 + of);

    /// <summary>A bolt from the top, which counts from where, down to the ground.</summary>
    public void Put(Vector2 where, Vector3 top, float ground, float meters, float wide)
    {
        (Where, Heart, Meters, Ground) = (where, top, meters, ground);
        if (!inside) Bolt = Jagged(top, new(0, 0, ground), wide, Luck(1));
    }

    /// <summary>1 when it flashes, 0 when it is over.</summary>
    public float Light(double time)
    {
        float most = 0;
        foreach (var (from, strong) in flares)
            if (time >= from && time < from + lasts) most = Math.Max(most, strong * MathF.Pow(1 - (float)(time - from) / lasts, 2));
        return most;
    }

    /// <summary>How much of its width the bolt has. It gets thinner instead of fading, so that it stays flat white.</summary>
    public float Width(double time)
    {
        float most = 0;
        foreach (var (from, strong) in flares)
            if (time >= from && time < from + lasts) most = Math.Max(most, strong * Math.Min((1 - (float)(time - from) / lasts) / (1 - Whole), 1));
        return most;
    }

    static BoltLine[] Jagged(Vector3 top, Vector3 end, float wide, Random luck)
    {
        float R(float a, float b) => a + (b - a) * luck.NextSingle();
        var all = new List<BoltLine>();
        var trunk = Broken(top, end, 32, .19f);
        all.Add(new(trunk, wide, .55f));
        float high = Vector3.Distance(top, end);
        int count = luck.Next(5, 9);
        for (int i = 0; i < count; i++)
        {
            // to both sides in turn, the longest ones high up
            int from = 3 + (int)((i + luck.NextSingle()) / count * 21);
            Grow(trunk[from], R(.2f, .42f) * high * (1 - from / 44f), wide * R(.35f, .5f), i % 2 == 0 ? 1 : -1, 8);
        }
        return all.ToArray();

        void Grow(Vector3 at, float length, float thick, float side, int corners)
        {
            float turn = R(-.7f, .7f) + (side < 0 ? MathF.PI : 0);
            var line = Broken(at, at + length * Vector3.Normalize(new(MathF.Cos(turn), MathF.Sin(turn), -R(.6f, 1.3f))), corners, .17f);
            all.Add(new(line, thick, .2f));
            if (corners > 4 && luck.NextSingle() < .7f) Grow(line[luck.Next(2, 6)], length * R(.35f, .55f), thick * .6f, -side, 4);
        }

        // a straight line, broken in its middle again and again, less each time
        Vector3[] Broken(Vector3 a, Vector3 b, int parts, float by)
        {
            var p = new Vector3[parts + 1];
            (p[0], p[parts]) = (a, b);
            float off = Vector3.Distance(a, b) * by;
            for (int step = parts; step > 1; step /= 2, off *= .56f)
                for (int k = step / 2; k < parts; k += step)
                {
                    // never a little: a middle that hardly moves would leave the line straight
                    float turn = R(0, MathF.Tau), far = off * R(.45f, 1);
                    p[k] = (p[k - step / 2] + p[k + step / 2]) / 2 + far * new Vector3(MathF.Cos(turn), MathF.Sin(turn), R(-.35f, .35f));
                }
            return p;
        }
    }
}

/// <summary>
/// When lightning strikes and how bright it is. All of it follows from the steps of the car, a seed and how cloudy it is, so a recorded drive has the same strikes.
/// Recordings name every strike, those of the button too, but a replay only makes the natural ones again. No graphics.
/// </summary>
public sealed class Lightning(LightningSettings settings, int seed = 7)
{
    // Fast flashing harms some people: no more than 3 flashes in a second, of all strikes and the streaks of the sun together. A little longer than a second, because pictures come unevenly
    const int Most = 3;
    const double Second = 1.1;
    const double Ahead = 1.2;                                         // seconds that a natural strike is known before, so that the streaks can be still by then
    const int Each = 120;                                             // steps, which is a second: one natural strike at most

    public LightningSettings Settings = settings;
    /// <summary>Somebody else says when it strikes, with Tell.</summary>
    public bool Told;
    readonly List<double> _flashes = new();                           // when it flashes, in order: the last ones, and those to come
    readonly List<Strike> _now = new();
    readonly Queue<(double At, int Of)> _due = new();
    long _steps;
    int _asked;

    /// <summary>Seconds of driving so far.</summary>
    public double Time => _steps * Car.Step;
    /// <summary>Those that still give light.</summary>
    public IReadOnlyList<Strike> Now => _now;

    /// <summary>When it last flashed, on the clock of Time. Null: not yet.</summary>
    public double? Last => _flashes.Where(t => t <= Time).Select(t => (double?)t).Max();

    /// <summary>Around a strike, from before it to a second after its last flash: nothing else may flash.</summary>
    public bool Near => _due.Count > 0 || _flashes.Count > 0 && Time - _flashes[^1] < Second;

    /// <summary>As at the start of the game.</summary>
    public void Begin()
    {
        (_steps, _asked) = (0, 0);
        _flashes.Clear();
        _now.Clear();
        _due.Clear();
    }

    /// <summary>How many there are in a minute. A downpour (rain 1) has twice as many as dry clouds.</summary>
    public float PerMinute(float cloudy, float rain)
    {
        float over = Math.Clamp((cloudy - Settings.FromCloudy) / Math.Max(1 - Settings.FromCloudy, .01f), 0, 1);
        return Settings.PerMinute * over * over * (1 + rain) / 2;
    }

    /// <summary>Every step of the car. rain: 0 none, 1 a downpour. A new strike has to be put somewhere at once.</summary>
    public Strike? Step(float cloudy, float rain)
    {
        _steps++;
        if (_now.Count > 0) _now.RemoveAll(s => s.Ends <= Time);
        uint second = (uint)(_steps / Each);
        if (!Told && cloudy > Settings.FromCloudy && _steps % Each == Mixed(second, 1) % Each && Mixed(second, 2) / (double)uint.MaxValue < PerMinute(cloudy, rain) / 60) _due.Enqueue((Time + Ahead, (int)Mixed(second, 3)));
        return _due.Count > 0 && Time >= _due.Peek().At ? Flash(_due.Dequeue().Of, false, 0) : null;
    }

    /// <summary>The same for a weather that says how many there are: that share of the file's flashes in a minute, however cloudy it is.</summary>
    public Strike? Step(float share)
    {
        _steps++;
        if (_now.Count > 0) _now.RemoveAll(s => s.Ends <= Time);
        uint second = (uint)(_steps / Each);
        if (!Told && share > 0 && _steps % Each == Mixed(second, 1) % Each && Mixed(second, 2) / (double)uint.MaxValue < Settings.PerMinute * share / 60) _due.Enqueue((Time + Ahead, (int)Mixed(second, 3)));
        return _due.Count > 0 && Time >= _due.Peek().At ? Flash(_due.Dequeue().Of, false, 0) : null;
    }

    /// <summary>The button: one bolt now. Null when that would flash too often. others: how often something else flashed in the last second.</summary>
    public Strike? Ask(int others) => Flash((int)Mixed((uint)++_asked, 4), true, others);

    /// <summary>One that strikes on another computer. Null when that would flash too often here.</summary>
    public Strike? Tell(int of, bool asked, int others) => Flash(of, asked, others);

    Strike? Flash(int of, bool asked, int others)
    {
        var luck = new Random(of);
        bool inside = luck.NextSingle() < Settings.InClouds && !asked;
        var flares = new List<(double, float)>();
        if (May(Time, others)) flares.Add((Time, 1));
        else return null;
        double again = Time + Settings.Lasts * (.45 + .3 * luck.NextDouble());
        if (luck.NextSingle() < Settings.Again && May(again, others)) flares.Add((again, .8f));
        var strike = new Strike(of, Time, inside, asked, flares.ToArray(), Settings.Lasts);
        _now.Add(strike);
        return strike;
    }

    /// <summary>Whether it may flash then, and if so, it will.</summary>
    bool May(double time, int others)
    {
        _flashes.RemoveAll(t => t < Time - 2 * Second);
        var all = _flashes.Append(time).Concat(Enumerable.Repeat(Time, others)).Order().ToArray();
        for (int i = 0; i + Most < all.Length; i++)
            if (all[i + Most] - all[i] < Second) return false;
        _flashes.Add(time);
        _flashes.Sort();
        return true;
    }

    /// <summary>What one gives to everything around: less from far away, and from inside of a cloud. 0 to 1.</summary>
    public float Light(Strike s) => s.Light(Time) * (s.Inside ? .45f : 1) / (1 + Math.Max(s.Meters - Settings.Near, 0) / 1800);

    /// <summary>The light of the brightest one, 0 to 1. dark: 0 by day, 1 at night.</summary>
    public float Light(float dark)
    {
        float most = 0;
        foreach (var s in _now) most = Math.Max(most, Light(s));
        return most * float.Lerp(Settings.BrightDay, Settings.BrightNight, dark);
    }

    uint Mixed(uint a, uint b)
    {
        uint h = (uint)seed * 0x9E3779B1 ^ a * 0x85EBCA77 ^ b * 0xC2B2AE3D;
        h = (h ^ h >> 15) * 0x2C1B3C6D;
        h = (h ^ h >> 12) * 0x297A2D39;
        return h ^ h >> 15;
    }
}
