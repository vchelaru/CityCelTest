using System.Numerics;

namespace CityCelTest;

/// <summary>What the clouds are like now, see CloudSkyNow. Much: 0 none, 1 all that are in clouds.txt. Foot: meters over the sea where most of them begin. Wind: m/s to the east and to the north. Rain: 0 none, 1 a downpour. Hail: that much of it instead of rain.</summary>
public readonly record struct CloudSky(float Much, float Foot, Vector2 Wind, float Rain = 0, bool Hail = false)
{
    /// <summary>Rain brings more clouds, and the hardest one all of them. falls: as hard as it rains now.</summary>
    public CloudSky Under(float falls) => this with { Much = float.Lerp(Much, 1, falls), Dry = Much, Stormy = 1 - (1 - falls) * (1 - falls) };

    /// <summary>How dark the rain alone makes the clouds and the light, 0 to 1. A light rain already does much of it.</summary>
    internal float Stormy { get; init; }

    /// <summary>Much without what the rain adds. Null: no rain does.</summary>
    internal float? Dry { get; init; }

    /// <summary>As fast as that, the same way. Never quite still, so that the way isn't lost.</summary>
    public CloudSky Blowing(float speed) => this with { Wind = Vector2.Normalize(Wind) * Math.Max(speed, .001f) };

    /// <summary>As fast as now, that way. way: any length but 0.</summary>
    public CloudSky Toward(Vector2 way) => this with { Wind = Vector2.Normalize(way) * Wind.Length() };

    public static CloudSky Between(CloudSky a, CloudSky b, float share) => new(float.Lerp(a.Much, b.Much, share), float.Lerp(a.Foot, b.Foot, share), Vector2.Lerp(a.Wind, b.Wind, share), float.Lerp(a.Rain, b.Rain, share), b.Hail);
}

/// <summary>The clouds that the running game shows, for anything that wants others: at once, or gliding there. As HazeNow.</summary>
public sealed class CloudSkyNow
{
    CloudSky _from, _to;
    float _passed, _seconds;
    double _east, _north;
    readonly double[] _swung = new double[3];
    double _gustsEast, _gustsNorth;

    /// <summary>How far the wind has moved all clouds, in meters. They repeat after CloudField.Tile.</summary>
    public Vector2 Drifted => new((float)_east, (float)_north);

    public CloudSky Now { get; private set; }

    /// <summary>As at the start of the game, or after the clouds have moved so far.</summary>
    public void Begin(CloudSky sky, Vector2 drifted = default) { Set(sky); (_east, _north) = (drifted.X, drifted.Y); Array.Clear(_swung); (_gustsEast, _gustsNorth) = (0, 0); }

    /// <summary>What swings in the wind: three angles that only grow, faster in more wind. So nothing jumps when the wind changes. See Sway.</summary>
    public Vector3 Swung => new((float)_swung[0], (float)_swung[1], (float)_swung[2]);

    /// <summary>How far the gusts have run over the land, in meters. They repeat after Sway.Tile.</summary>
    public Vector2 Gusts => new((float)_gustsEast, (float)_gustsNorth);

    /// <summary>Where a glide goes, or else what is there now.</summary>
    public CloudSky To => _to;

    /// <summary>The clouds should have moved so far: a little closer to it, or there at once when that is a long way.</summary>
    public void Near(Vector2 drifted)
    {
        double Off(double from, double to) => Math.IEEERemainder(to - from, CloudField.Tile);
        var (east, north) = (Off(_east, drifted.X), Off(_north, drifted.Y));
        double share = Math.Abs(east) + Math.Abs(north) > 200 ? 1 : .1;
        (_east, _north) = ((_east + share * east) % CloudField.Tile, (_north + share * north) % CloudField.Tile);
    }

    public void Set(CloudSky sky) => (Now, _to, _seconds) = (sky, sky, 0);

    /// <summary>From what shows now, also in the middle of another glide.</summary>
    public void Glide(CloudSky sky, float seconds) => (_from, _to, _passed, _seconds) = (Now, sky, 0, seconds);

    /// <summary>Every step of the car. ground: the wind there, in m/s, for what swings in it.</summary>
    public void Step(float seconds, Vector2 ground = default)
    {
        float speed = ground.Length();
        // in a storm slower than the wind, or a field would flicker
        _gustsEast = (_gustsEast + ground.X / (1 + speed / 30) * seconds) % Sway.Tile;
        _gustsNorth = (_gustsNorth + ground.Y / (1 + speed / 30) * seconds) % Sway.Tile;
        _east = (_east + Now.Wind.X * seconds) % CloudField.Tile;
        _north = (_north + Now.Wind.Y * seconds) % CloudField.Tile;
        double rate = 1.1 + 3 * speed / (speed + 30);
        for (int i = 0; i < 3; i++) _swung[i] = (_swung[i] + rate * (i == 0 ? 1 : i == 1 ? 1.62 : .37) * seconds) % Math.Tau;
        if (Now == _to) return;
        _passed += seconds;
        float t = _passed / _seconds;
        Now = t >= 1 ? _to : CloudSky.Between(_from, _to, t * t * (3 - 2 * t));
    }
}

/// <summary>
/// Where the clouds of a plan stand: a square of Tile meters that repeats. They keep to dense places, with open sky between them.
/// Every cloud has a number, and is there when Much is above it. So more of them come, and none moves. Always the same for a plan. No graphics.
/// </summary>
public sealed class CloudField
{
    public const float Tile = 24576;
    /// <summary>How much Much rises from the first bit of a cloud to all of it.</summary>
    public const float Grows = .06f;
    /// <summary>Clouds that need more than Added sink into the closed layer from Sinks on, and at 1 none of them is left, see CloudCover.</summary>
    public const float Added = .5f, Sinks = .75f;

    /// <summary>At: in the square, its height counts from the foot of all. Size: half its length, half its width, and its height for a model that is 1 high, in meters. Shade: it throws one. Quiet: meters around it without smaller ones.</summary>
    public readonly record struct Cloud(Vector3 At, Vector3 Size, float Turn, int Model, float Needs, bool Shade, float Quiet)
    {
        public float Reach => Math.Max(Size.X, Size.Y);
        /// <summary>How much of its size it has. One that comes only with many clouds goes into the closed layer again as that closes. Rain closes it within a second, and would only let it swell up and go: it doesn't bring any of those.</summary>
        public float Grown(CloudSky sky)
        {
            static float Smooth(float t) => Math.Clamp(t, 0, 1) is var s ? s * s * (3 - 2 * s) : 0;
            float closed = Math.Max(sky.Much - Sinks, 0) / (1 - Sinks);                   // slowly first, or it would leave a gap before the layer is there
            return Needs < Added ? Smooth((sky.Much - Needs) / Grows) : Smooth((Math.Min(sky.Dry ?? sky.Much, Sinks) - Needs) / Grows) * (1 - Smooth(closed * closed));
        }
    }

    public Cloud[] Clouds { get; }

    public CloudField(CloudPlan plan)
    {
        var rnd = new Random(plan.Seed);
        float R(float a, float b) => a + (b - a) * rnd.NextSingle();
        float In((float From, float To) r) => R(r.From, r.To);
        var wind = Vector2.Normalize(plan.Sky.Wind);
        var clear = Clear(plan, wind, R);
        var all = new List<Cloud>();
        foreach (var size in plan.Sizes)
        {
            var parents = all.Where(c => size.Beside > 0 && c.Reach * 2 > size.Beside).ToArray();
            var sides = Array.ConvertAll(parents, _ => R(0, MathF.Tau));
            int first = all.Count;
            for (int tries = 0; all.Count - first < size.Count && tries < size.Count * 60; tries++)
            {
                Vector2 at;
                float needs, half = size.Half.From * MathF.Pow(size.Half.To / size.Half.From, rnd.NextSingle() * rnd.NextSingle());
                if (size.Beside > 0)
                {
                    int i = rnd.Next(parents.Length);
                    var by = parents[i];
                    var (y, x) = MathF.SinCos(sides[i] + R(-.8f, .8f));
                    at = new Vector2(by.At.X, by.At.Y) + new Vector2(x, y) * (by.Reach * .7f + half + 600 * rnd.NextSingle() * rnd.NextSingle());
                    needs = by.Needs + .02f;
                }
                else
                {
                    at = new(R(0, Tile), R(0, Tile));
                    float place = clear(at);
                    if (place > size.In) continue;
                    needs = float.Lerp(size.From.From, size.From.To - Grows, place / size.In);
                }
                bool Close(int from, Func<Cloud, float> room) { for (int k = from; k < all.Count; k++) if (Away(all[k], at) < room(all[k])) return true; return false; }
                if (Close(0, c => (c.Reach + half) * size.Room) || Close(first, _ => size.Apart) || size.Beside == 0 && Close(0, c => c.Quiet)) continue;
                int model = 0;
                float turn = 0;
                for (int k = 0; k < 12; k++)
                {
                    (model, turn) = (size.Models[rnd.Next(size.Models.Length)], MathF.Atan2(wind.Y, wind.X) + (rnd.Next(2) == 0 ? MathF.PI : 0) + R(-.7f, .7f));
                    if (!all.Exists(c => c.Model == model && MathF.Abs(MathF.IEEERemainder(c.Turn - turn, MathF.Tau)) < .5f && Away(c, at) < 2500)) break;
                }
                all.Add(new(new(Wrap(at.X), Wrap(at.Y), In(size.Foot)), new Vector3(half, half * R(.8f, 1.1f), half * R(.9f, 1.15f)), turn, model, needs, half * 2 >= plan.NoShadow, size.Quiet));
            }
        }
        Clouds = all.ToArray();
    }

    /// <summary>For each place 0 where the sky is densest, to 1 where it is clearest, evenly: waves whose lengths go into the square a whole number of times.</summary>
    static Func<Vector2, float> Clear(CloudPlan plan, Vector2 wind, Func<float, float, float> r)
    {
        var waves = new List<(float X, float Y, float Phase, float High)>();
        for (int i = 0; i < 16; i++)
        {
            var (y, x) = MathF.SinCos(r(0, MathF.Tau));
            float n = r(Tile / plan.Groups.To, Tile / plan.Groups.From);
            waves.Add((MathF.Round(n * x), MathF.Round(n * y), r(0, MathF.Tau), 1));
        }
        for (int i = 0; i < 6; i++)
        {
            float n = r(Tile / plan.Rows.To, Tile / plan.Rows.From), aside = r(-.25f, .25f);
            waves.Add((MathF.Round(n * (aside * wind.X - wind.Y)), MathF.Round(n * (aside * wind.Y + wind.X)), r(0, MathF.Tau), plan.RowsCount));
        }
        float Dense(Vector2 p)
        {
            float all = 0;
            foreach (var w in waves) all += w.High * MathF.Sin((w.X * p.X + w.Y * p.Y) / Tile * MathF.Tau + w.Phase);
            return all;
        }
        const int n1 = 96;
        var levels = Enumerable.Range(0, n1 * n1).Select(i => Dense(new Vector2(i % n1, i / n1) * Tile / n1)).Order().ToArray();
        return p => { int k = Array.BinarySearch(levels, Dense(p)); return 1 - (k < 0 ? ~k : k) / (float)levels.Length; };
    }

    static float Away(in Cloud c, Vector2 at) => new Vector2(Closest(c.At.X - at.X), Closest(c.At.Y - at.Y)).Length();

    /// <summary>Into the square.</summary>
    public static float Wrap(float x) => x - MathF.Floor(x / Tile) * Tile;
    /// <summary>From -Tile / 2 to Tile / 2.</summary>
    public static float Closest(float x) => x - MathF.Round(x / Tile) * Tile;

    public static Vector3 Turned(Vector3 v, float turn) { var (s, c) = MathF.SinCos(turn); return new(v.X * c - v.Y * s, v.X * s + v.Y * c, v.Z); }
}
