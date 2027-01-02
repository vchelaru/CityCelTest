using System.Numerics;
using CarPhysics;

namespace CityCelTest;

/// <summary>What else than the ground keeps rain off. at: from origin.</summary>
public interface IRainHouses
{
    /// <summary>Asked before Top, for the houses around a place.</summary>
    void Around(Vector2 at, Vector2 origin);
    /// <summary>The height of the roof of a house there, or the lowest number.</summary>
    float Top(Vector2 at, Vector2 origin);
    /// <summary>As Top, but only roughly, and up to 300 m away: no lower than any house within 2 m.</summary>
    float Far(Vector2 at, Vector2 origin);
    /// <summary>The height of the highest of these.</summary>
    float Highest { get; }
    /// <summary>The highest bridge there, under which rain blows through.</summary>
    (float Top, float Bottom)? Deck(Vector2 at, Vector2 origin);
}

/// <summary>
/// Where rain gets to around the eye. Straight down it is stopped by the ground, or by the highest deck, bridge or mountain over a place. When it slants, it is looked up in blocks: for each one a walk
/// against the wind over what is high there finds between which heights it is dry. There are two kinds of rain: the one that the wind drives, and in the lee of houses the one that falls steeply. A block is found out once for each, and again only when that rain falls another way.
/// </summary>
public sealed class RainRoofs
{
    const int Many = 128;                              // squares of half a meter, 64 m: more than the cube of the drops and the longest one at both ends
    const int Blocks = 256, Finds = 200, Asks = 120, Tops = 400;       // blocks along each side, and how many may be found out for one picture, asked for their height, and squares too. What isn't known by then is guessed from cells of 4 m, see Guess
    const float Cell = 4;                              // m: the squares for houses farther away than Near
    const int Cells = 32;
    /// <summary>Rain blows along the land. So a hill keeps off only what it rises more than this per meter.</summary>
    const float Hills = .5f;
    const float Turns = .03f;                          // the way of the rain, 1 long, may change by so much before it is looked up again: 0.6 m in 20 m, less than Edge
    readonly (int X, int Y, int Of, float High, Vector2 Slope, bool Wet)[] _squares = new (int, int, int, float, Vector2, bool)[Many * Many], _guesses = new (int, int, int, float, Vector2, bool)[Cells * Cells];
    int _worlds = 1;                                   // how many there were. What is known of the one before (Of) holds until it has been looked up again, or all rain would be gone for a moment wherever a part of the land comes or goes
    /// <summary>Ground, Roof, Deck: the tops of the land and of the house there, and from where to where a bridge reaches. </summary>
    struct Block { public int X, Y, Of; public float Ground, Roof, DeckTop, DeckBottom; public Dryness Driven, Steep; }
    /// <summary>For the way of the rain that has the number Way (0: not known, -1: of the world before) houses keep it dry below Dry, and bridges over From up to To. Below High, behind a hill, so much of the rain comes through as Share says. Open: nothing of that.</summary>
    struct Dryness { public int Way; public float Dry, From, To, High, Share; public bool Open; }
    /// <summary>Near: up to how many m a house is looked up in the blocks. Steep rain in a lane needs to know exactly how wide that is. Way: of a kind of rain. Slants: of its way, 1 long, what is level. Cells: the heights below which houses farther away than Near keep it off.</summary>
    sealed class Kind(float near) { public readonly float Near = near; public int Way = 1; public Vector2 Slants; public readonly (int X, int Y, int Way, float Dry)[] Cells = new (int, int, int, float)[RainRoofs.Cells * RainRoofs.Cells]; }
    readonly Kind _driven = new(8), _steep = new(24);
    readonly Block[] _blocks = new Block[Blocks * Blocks];
    Block _none;
    readonly bool[] _known = new bool[Blocks * Blocks];
    IWorld _world = null!;
    IRainHouses? _houses;
    Vector2 _origin;
    object? _of;
    int _finds = int.MaxValue, _asks = int.MaxValue, _tops = int.MaxValue;
    float _size = 1, _far, _edge = 1;

    /// <summary>For the tests and PERFORMANCE-TRIED.md: how many blocks were found out so far.</summary>
    public int Found { get; private set; }

    /// <summary>world: counted from origin. of: when it is another one, the world has changed.</summary>
    public void Use(IWorld world, Vector2 origin, object of, IRainHouses? houses = null)
    {
        if (_of != of || _houses != houses)
        {
            _worlds++;
            Array.Clear(_driven.Cells);
            Array.Clear(_steep.Cells);
        }
        (_world, _origin, _of, _houses) = (world, origin, of, houses);
    }

    /// <summary>Before each picture. eye: from origin. all: find out everything at once, for a single picture.</summary>
    public void Around(Vector3 eye, bool all = false)
    {
        _houses?.Around(new(eye.X, eye.Y), _origin);
        (_finds, _asks, _tops) = all ? (int.MaxValue, int.MaxValue, int.MaxValue) : (Finds, Asks, Tops);
    }

    /// <summary>The ways that both kinds of rain fall now.</summary>
    public void Falls(Vector3 driven, Vector3 steep, RainPlan plan)
    {
        if (_size != plan.Block || _far != plan.Shelter) Array.Clear(_known);
        (_size, _far, _edge) = (plan.Block, plan.Shelter, plan.Edge);
        Turn(_driven, driven);
        Turn(_steep, steep);

        static void Turn(Kind kind, Vector3 speed)
        {
            var slants = new Vector2(speed.X, speed.Y) / speed.Length();
            if (Vector2.Distance(slants, kind.Slants) < Turns) return;
            kind.Slants = slants;
            kind.Way++;
        }
    }

    /// <summary>x, y: from origin.</summary>
    public float Top(float x, float y) => Top(x, y, out _, out _);

    /// <summary>What rain falls on there: the highest ground or bridge, or the surface of open water.</summary>
    (float High, Vector2 Slope, bool Wet) Lands(Vector2 p) => _world.WaterAt(p) is { } w ? (w.Height, w.Slope, true) : _world.GroundAt(p, float.MaxValue) is var g ? (g.Height, g.Slope, false) : default;

    /// <summary>slope: how much higher it is a meter on, along x and along y. wet: it is water.</summary>
    public float Top(float x, float y, out Vector2 slope, out bool wet)
    {
        double u = ((double)x + _origin.X) * 2, v = ((double)y + _origin.Y) * 2;
        int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
        ref var s = ref _squares[(j & Many - 1) * Many + (i & Many - 1)];
        bool known = s.Of != 0 && s.X == i && s.Y == j;
        // what is new goes first
        if (!known || s.Of != _worlds && _tops > Tops / 2)
        {
            if (_tops <= 0) return Guess(x, y, out slope, out wet);
            _tops--;
            var (high, tilts, water) = Lands(new Vector2((float)((i + .5) / 2 - _origin.X), (float)((j + .5) / 2 - _origin.Y)));
            s = (i, j, _worlds, high, tilts, water);
        }
        (slope, wet) = (s.Slope, s.Wet);
        return s.High + (float)(u - i - .5) / 2 * s.Slope.X + (float)(v - j - .5) / 2 * s.Slope.Y;
    }

    /// <summary>As Top, roughly, for what there was no time to look up: at 50 m/s and 30 pictures a second that is many squares. Few cells come in for a picture, so these are never short.</summary>
    float Guess(float x, float y, out Vector2 slope, out bool wet)
    {
        double u = ((double)x + _origin.X) / Cell, v = ((double)y + _origin.Y) / Cell;
        int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
        ref var s = ref _guesses[(j & Cells - 1) * Cells + (i & Cells - 1)];
        if (s.Of != _worlds || s.X != i || s.Y != j)
        {
            var (high, tilts, water) = Lands(new Vector2((float)((i + .5) * Cell - _origin.X), (float)((j + .5) * Cell - _origin.Y)));
            s = (i, j, _worlds, high, tilts, water);
        }
        (slope, wet) = (s.Slope, s.Wet);
        return s.High + (float)(u - i - .5) * Cell * s.Slope.X + (float)(v - j - .5) * Cell * s.Slope.Y;
    }

    /// <summary>How much of both kinds of rain gets to a place over the ground, 0 to 1. Driven: with the wind, if no house stands anywhere on its way. Steep: what falls there instead. p: from origin.</summary>
    public (float Driven, float Steep) Reaches(Vector3 p, bool steep = true)
    {
        if (_far == 0) return (1, 0);
        // between the middles of four blocks, so that no edge of a block shows
        double u = ((double)p.X + _origin.X) / _size - .5, v = ((double)p.Y + _origin.Y) / _size - .5;
        int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
        float x = (float)(u - i), y = (float)(v - j), driven = 0, falls = 0, known = 0;
        for (int k = 0; k < 4; k++)
        {
            float share = ((k & 1) == 0 ? 1 - x : x) * (k < 2 ? 1 - y : y);
            ref var b = ref At(i + (k & 1), j + (k >> 1));
            Know(ref b, ref b.Driven, _driven);
            if (b.Driven.Way == 0)
            {
                // not looked up yet: all of it comes down where no house stands
                if (_houses == null || p.Z > _houses.Far(new(p.X, p.Y), _origin)) driven += share;
                continue;
            }
            known += share;
            driven += share * Through(b.Driven, p.Z);
            if (!steep) continue;
            Know(ref b, ref b.Steep, _steep);
            if (b.Steep.Way != 0) falls += share * Through(b.Steep, p.Z);
        }
        // nothing where most of it is dry, or drops would come out of a wall
        driven = driven > .999f ? 1 : Math.Clamp(driven * 2 - 1, 0, 1);
        return (driven, Math.Clamp(falls * 2 - 1, 0, 1) * (1 - driven) * known);
    }

    void Know(ref Block b, ref Dryness d, Kind kind)
    {
        if (d.Way != kind.Way && _finds > 0 && _asks > 0) Find(ref b, ref d, kind);
    }

    float Through(in Dryness d, float z)
    {
        if (d.Open) return 1;
        float over = Math.Min(Math.Clamp((z - d.Dry) / _edge, 0, 1), Math.Max(Math.Clamp((z - d.High) / _edge + 1, 0, 1), d.Share));
        return d.To > d.From ? over * Math.Clamp(Math.Max(z - d.To, d.From - z) / _edge, 0, 1) : over;
    }

    /// <summary>now: not as it was in the world before, as long as there may be asked.</summary>
    ref Block At(int i, int j, bool now = false)
    {
        int at = (j & Blocks - 1) * Blocks + (i & Blocks - 1);
        ref var b = ref _blocks[at];
        bool known = _known[at] && b.X == i && b.Y == j;
        if (known && (b.Of == _worlds || _asks <= (now ? 0 : Asks / 2))) return ref b;
        if (_asks <= 0)
        {
            _none = default;
            return ref _none;
        }
        _asks--;
        _known[at] = true;
        var middle = new Vector2((float)((i + .5) * _size - _origin.X), (float)((j + .5) * _size - _origin.Y));
        var (driven, steep) = known ? (b.Driven, b.Steep) : default;
        if (driven.Way != 0) driven.Way = -1;
        if (steep.Way != 0) steep.Way = -1;
        b = new() { X = i, Y = j, Of = _worlds, Driven = driven, Steep = steep, Ground = Lands(middle).High, Roof = _houses?.Top(middle, _origin) ?? float.MinValue, DeckTop = float.MinValue };
        if (_houses?.Deck(middle, _origin) is { } d) (b.DeckTop, b.DeckBottom, b.Ground) = (d.Top, d.Bottom, _world.GroundAt(middle, d.Bottom).Height);
        return ref b;
    }

    void Find(ref Block b, ref Dryness d, Kind kind)
    {
        _finds--;
        float level = kind.Slants.Length(), dry = b.Roof, from = float.MaxValue, to = float.MinValue, high = float.MinValue, share = 1;
        if (level > Turns)
        {
            var back = -kind.Slants / level;
            float rises = MathF.Sqrt(1 - level * level) / level;
            for (float s = _size; s <= Math.Max(_far, kind.Near); s += _size)
            {
                ref var o = ref At((int)Math.Floor(b.X + .5 + back.X * s / _size), (int)Math.Floor(b.Y + .5 + back.Y * s / _size), true);
                if (_asks <= 0) return;                    // the rest at the next picture
                dry = Math.Max(dry, o.Roof - rises * s);
                if (s > _far) continue;
                float hill = o.Ground - (rises + Hills) * s;
                if (hill > b.Ground) (high, share) = (Math.Max(high, hill), Math.Min(share, Math.Max(s / _far * 2 - 1, 0)));
                // rain blows on under a bridge, so half as far behind it there is all of it again
                if (o.DeckTop == float.MinValue || s > _far / 2) continue;
                from = Math.Min(from, o.DeckBottom - rises * s);
                to = Math.Max(to, o.DeckTop - rises * s);
            }
            if (_houses != null) dry = Math.Max(dry, Farther(b, kind, back, rises));
        }
        Found++;
        d = new() { Way = kind.Way, Dry = dry, From = from, To = to, High = high, Share = share, Open = dry + _edge <= b.Ground && high <= b.Ground && to < from };
    }

    /// <summary>Below which height houses beyond Near keep the rain off a block.</summary>
    float Farther(in Block b, Kind kind, Vector2 back, float rises)
    {
        double u = (b.X + .5) * _size / Cell - .5, v = (b.Y + .5) * _size / Cell - .5;
        int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
        float x = (float)(u - i), y = (float)(v - j), low = b.Ground - 2 * _edge;
        return (Of(i, j) * (1 - x) + Of(i + 1, j) * x) * (1 - y) + (Of(i, j + 1) * (1 - x) + Of(i + 1, j + 1) * x) * y;

        float Of(int i, int j)
        {
            ref var c = ref kind.Cells[(j & Cells - 1) * Cells + (i & Cells - 1)];
            if (c.Way != kind.Way || c.X != i || c.Y != j)
            {
                var middle = new Vector2((float)((i + .5) * Cell - _origin.X), (float)((j + .5) * Cell - _origin.Y));
                float dry = float.MinValue, highest = _houses!.Highest;
                for (float s = kind.Near; highest - rises * s > Math.Max(dry, low) && s < 300; s += Cell) dry = Math.Max(dry, _houses.Far(middle + back * s, _origin) - rises * s);
                c = (i, j, kind.Way, dry);
            }
            return Math.Max(c.Dry, low);
        }
    }

    /// <summary>How many meters ahead the roof over a place ends, up to most, or 0 where there is none. p: from origin. ahead: level, 1 long.</summary>
    public static float Covered(IWorld world, Vector3 p, Vector2 ahead, float most)
    {
        const float step = 4;
        bool Under(float s) => world.GroundAt(new Vector2(p.X, p.Y) + ahead * s, float.MaxValue).Height > p.Z;
        if (!Under(0)) return 0;
        for (float s = step; s < most; s += step) if (!Under(s)) return s;
        return most;
    }
}
