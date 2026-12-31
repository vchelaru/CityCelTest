using System.Numerics;

namespace Effects;

/// <summary>A tree or a bush that can burn. X, Y: four times its place in the world, of the piece that it belongs to, and Trunk: which of the up to five of that piece. These three tell
/// it from all others, near and far. At: its foot, from the origin of the fire. High, Wide: its size, and half of it.</summary>
public readonly record struct Fuel(int X, int Y, int Trunk, Vector3 At, float High, float Wide);

/// <summary>A car that no fire may touch: its middle, half its size, and how it is turned.</summary>
public readonly record struct FireproofCar(Vector3 Middle, Vector3 Half, Quaternion Turn)
{
    /// <summary>m from a point to it.</summary>
    public float Apart(Vector3 point) => Vector3.Max(Vector3.Abs(Vector3.Transform(point - Middle, Quaternion.Conjugate(Turn))) - Half, Vector3.Zero).Length();
}

/// <summary>
/// All that a wildfire comes from, and what one computer has to tell another. X, Y: four times the place of the tree that burns first. Wind: when it began, in m/s.
/// Age: seconds since then. Rain: the age at which rain began to put it out, or infinite.
/// </summary>
public readonly record struct FireStart(int X, int Y, int Trunk, Vector2 Wind, float Age = 0, float Rain = float.PositiveInfinity);

/// <summary>
/// A fire that goes from tree to tree. Each time that it spreads, it gets less likely that it does so again, so it ends by itself. Which trees burn, and when, follows from its start
/// and the trees around it alone, so it is the same on every computer and can be worked out later, too. No graphics.
/// </summary>
public sealed class Wildfire(FireStart start, Vector2 origin)
{
    /// <summary>Of a tree. At: the age of the fire when it catches.</summary>
    public readonly record struct Burning(Fuel Fuel, float At, int Step);

    /// <summary>m from the first tree. No fire gets farther.</summary>
    public const float Reach = 120;
    /// <summary>How far a tree has burnt, in as many steps as three bits can tell.</summary>
    public const int Levels = 7;
    const float Bare = .6f;                                     // share of the time that it burns after which a tree is bare and black
    const float Soaked = 5;                                     // s from the first rain to the last flame
    const float Rises = 6, Falls = 12;                          // s until a tree is in full fire, and from there to the last flame

    public FireStart Start { get; private set; } = start;
    /// <summary>What the places of its trees count from.</summary>
    public Vector2 Origin { get; private set; } = origin;
    /// <summary>In the order in which they catch. Null: the trees around it aren't known yet.</summary>
    public Burning[]? Trees { get; private set; }

    public void Pass(float seconds, bool rains)
    {
        Start = Start with { Age = Start.Age + seconds };
        if (rains && Start.Rain > Start.Age) Start = Start with { Rain = Start.Age };
    }

    /// <summary>As its host tells it now.</summary>
    public void Follow(FireStart told) => Start = told;

    /// <summary>What it takes, as its host tells it.</summary>
    public void Take(Burning[] trees) => Trees = trees;

    /// <summary>fuels: all that can burn within Reach, in any order.</summary>
    public void Spread(IReadOnlyList<Fuel> fuels, EffectSettings s) => Trees = Spread(Start, fuels, s);

    public static Burning[] Spread(in FireStart start, IReadOnlyList<Fuel> fuels, EffectSettings s)
    {
        var (x, y, trunk) = (start.X, start.Y, start.Trunk);
        var all = fuels.ToArray();
        int first = Array.FindIndex(all, f => f.X == x && f.Y == y && f.Trunk == trunk);
        if (first < 0) return [];
        var burnt = new List<Burning>();
        var taken = new bool[all.Length];
        var next = new PriorityQueue<(int Tree, int Step), (float At, int Tree)>();
        next.Enqueue((first, 0), (0, first));
        float blows = start.Wind.Length();
        var way = blows > 0 ? start.Wind / blows : default;
        float leans = Math.Min(blows / s.WildfireWind, 1);      // 0: all sides alike, 1: hardly against the wind
        while (burnt.Count < (int)s.WildfireLargest && next.TryDequeue(out var here, out var when))
        {
            if (taken[here.Tree]) continue;
            taken[here.Tree] = true;
            var from = all[here.Tree];
            burnt.Add(new(from, when.At, here.Step));
            float chance = s.WildfireSpread * MathF.Pow(s.WildfireFades, here.Step);
            for (int i = 0; i < all.Length; i++)
            {
                if (taken[i]) continue;
                var to = new Vector2(all[i].At.X - from.At.X, all[i].At.Y - from.At.Y);
                float far = to.Length();
                if (far > s.WildfireReach) continue;
                float along = far > .01f ? Vector2.Dot(to, way) / far : 0;
                if (Turn(all[i], from, 1) >= chance * (1 + leans * along) * (1 - .5f * far / s.WildfireReach)) continue;
                next.Enqueue((i, here.Step + 1), (when.At + s.WildfireCatch * (.6f + .8f * Turn(all[i], from, 2)) * (1 - .4f * leans * along), i));
            }
        }
        return burnt.ToArray();
    }

    /// <summary>From 0 to 1, by chance, but always the same for the same two trees.</summary>
    static float Turn(in Fuel a, in Fuel b, uint which)
    {
        uint h = which * 0x9E3779B9;
        foreach (int v in (ReadOnlySpan<int>)[a.X, a.Y, a.Trunk, b.X, b.Y, b.Trunk])
        {
            h = (h ^ (uint)v) * 0x85EBCA6B;
            h ^= h >> 15;
        }
        h *= 0xC2B2AE35;
        return (h >> 8) / (float)(1 << 24);
    }

    bool Caught(in Burning b) => b.At <= Start.Age && b.At <= Start.Rain;

    /// <summary>0: whole, to Levels: all burnt.</summary>
    public int Level(in Burning b, EffectSettings s) =>
        !Caught(b) ? 0 : (int)Math.Clamp((Math.Min(Start.Age, Start.Rain + Soaked) - b.At) / (s.WildfireBurns * Bare) * Levels, 0, Levels);

    /// <summary>How hard it burns, 0 to 1.</summary>
    public float Flames(in Burning b, EffectSettings s)
    {
        if (!Caught(b)) return 0;
        float t = Start.Age - b.At, wet = Math.Clamp(1 - (Start.Age - Start.Rain) / Soaked, 0, 1);
        return Math.Clamp(Math.Min(t / Rises, (s.WildfireBurns + Falls - t) / Falls), 0, 1) * wet;
    }

    /// <summary>How much a tree smokes once its fire is out, 0 to 1.</summary>
    public float Smokes(in Burning b, EffectSettings s)
    {
        if (!Caught(b) || s.WildfireSmoke <= 0) return 0;
        float last = Math.Min(b.At + s.WildfireBurns + Falls, Start.Rain + Soaked);
        return Start.Age < last - Falls / 2 ? 0 : Math.Clamp(Math.Min((Start.Age - last) / Falls + .5f, 1 - (Start.Age - last) / s.WildfireSmoke), 0, 1);
    }

    /// <summary>Nothing of it burns or smokes any more, and nothing will.</summary>
    public bool Over(EffectSettings s) => Trees is { } trees && (trees.Length == 0 || Start.Age > Math.Min(trees[^1].At, Start.Rain) + s.WildfireBurns + Falls + s.WildfireSmoke);

    // ------------------------------------------------------------ what it looks like: for each tree one rolling column of a few large balls, as the fire of a wreck, see CarEffects.Burn
    const int Still = 2, Rising = 6;
    public const int Balls = Still + Rising;
    /// <summary>m that stay free between a ball and a car, whoever is in it and wherever it goes.</summary>
    public const float FromCars = .3f;
    const float Apart = .95f;                                   // from one ball of the column to the next, in radii: they overlap

    /// <summary>Writes the balls that show and returns how many. origin: what they are to count from. All of it follows from the age, so nothing is kept.</summary>
    /// <param name="wind">Now, in m/s: it takes the smoke along.</param>
    /// <param name="cars">From the same origin. Close to one a ball is smaller.</param>
    /// <param name="sees">Whether anything of a ball around this point is in the picture.</param>
    public int Write(Span<PuffCopy> copies, Vector2 origin, Vector2 wind, Vector3 eye, EffectSettings s, List<FireproofCar> cars, Func<Vector3, float, bool> sees)
    {
        if (Trees == null || Over(s)) return 0;
        int n = 0;
        var shift = new Vector3(Origin - origin, 0);
        var leans = wind / (wind.Length() + 4);                 // the wind bends the column, from the fire on
        foreach (ref readonly var b in Trees.AsSpan())
        {
            if (b.At > Start.Age) break;
            float burns = Flames(b, s), smokes = Smokes(b, s);
            if (burns <= 0 && smokes <= 0) continue;
            var foot = b.Fuel.At + shift;
            float high = b.Fuel.High, wide = b.Fuel.Wide;
            if (!sees(foot + new Vector3(0, 0, high), high * 2 + 4)) continue;
            if (n + Balls > copies.Length) return n;
            float own = Turn(b.Fuel, b.Fuel, 3) * 9, t = Start.Age + own;
            float full = Math.Clamp(wide * .62f, high * .12f, high * .3f);
            // while it goes out, the column cools down and moves up to the top of the crown
            float cold = Start.Age > Math.Min(b.At + s.WildfireBurns, Start.Rain) ? 1 - burns : 0;
            // all of it grows and shrinks as one, so that it never comes apart
            float r = full * Math.Max(burns > 0 ? .15f + .85f * burns * burns : 0, .4f * MathF.Sqrt(smokes)), scale = Math.Max(r * 2, .55f);
            var foot0 = foot + new Vector3(0, 0, high * (.42f + .4f * cold));
            float from = foot0.Z - r * .3f - cold * scale * 1.5f, up = r * Apart * Rising;
            float every = full * Apart * Rising / (1.5f * MathF.Sqrt(full));           // s that a ball lives: a larger fire looks slower
            if (burns > 0)
                for (int i = -1; i <= 1; i += 2)
                {
                    var (y, x) = MathF.SinCos(own);
                    Put(copies, ref n, cars, foot0 + new Vector3(x * i, y * i, .05f * MathF.Sin(t * 3 + i)) * (r * .5f), r * (.85f + .06f * i) * (1 + .06f * MathF.Sin(t * 3.7f + 1.2f * i)), scale, from, eye);
                }
            for (int i = 0; i < Rising; i++)
            {
                float round = t / every + (float)i / Rising, age = round - MathF.Floor(round), gone = Math.Max(age - .72f, 0) / .28f;
                // left and right in turns, and turned a little each time
                int turn = (int)MathF.Floor(round) * Rising + (Rising - i);
                var (y, x) = MathF.SinCos(turn * MathF.PI + turn % 7 * .4f);
                var at = foot0 + new Vector3(new Vector2(x, y) * (r * .3f) + leans * (up * age), up * age);
                Put(copies, ref n, cars, at, r * Math.Min(.6f + age * 3, 1) * (.8f + .4f * age) * (1 - gone * gone), scale, from, eye);
            }
        }
        return n;
    }

    static void Put(Span<PuffCopy> copies, ref int n, List<FireproofCar> cars, Vector3 at, float radius, float scale, float from, Vector3 eye)
    {
        radius *= Steam.NearEye(at, eye, radius);
        foreach (var car in cars) radius = Math.Min(radius, car.Apart(at) - FromCars);
        if (radius > .01f) copies[n++] = new() { Place = new(at, radius), Info = new((float)PuffKind.Fire - 1 + scale, from) };
    }

    /// <summary>Adds its light on the ground, one for each tree that burns: the place, and how strong it is.</summary>
    public void Shine(List<Vector4> fires, Vector2 origin, EffectSettings s)
    {
        if (Trees == null || Over(s)) return;
        foreach (ref readonly var b in Trees.AsSpan())
        {
            if (b.At > Start.Age) break;
            float burns = Flames(b, s), t = Start.Age + b.At * 7;
            if (burns > 0) fires.Add(new(b.Fuel.At + new Vector3(Origin - origin, 0), burns * (1.5f + .1f * MathF.Sin(t * 9) + .07f * MathF.Sin(t * 23))));
        }
    }
}
