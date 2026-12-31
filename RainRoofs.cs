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
    /// <summary>The highest bridge there, under which rain blows through.</summary>
    (float Top, float Bottom)? Deck(Vector2 at, Vector2 origin);
}

/// <summary>
/// Where rain gets to around the eye. Straight down it is stopped by the ground, or by the highest deck, bridge or mountain over a place. When it slants, it is looked up in blocks: for each one a walk
/// against the wind over what is high there finds between which heights it is dry. A block is found out once, and again only when the rain falls another way.
/// </summary>
public sealed class RainRoofs
{
    const int Many = 128;                              // squares of half a meter, 64 m: more than the cube of the drops and the longest one at both ends
    const int Blocks = 256, Finds = 200, Asks = 120, Tops = 400;       // blocks along each side, and how many may be found out for one picture, asked for their height, and squares too. What isn't known yet is dry
    /// <summary>Rain blows along the land. So a hill keeps off only what it rises more than this per meter.</summary>
    const float Hills = .5f;
    const float Turns = .03f;                          // the way of the rain, 1 long, may change by so much before it is looked up again: 0.6 m in 20 m, less than Edge
    readonly (int X, int Y, bool Known, float High, Vector2 Slope)[] _squares = new (int, int, bool, float, Vector2)[Many * Many];
    /// <summary>Ground, Roof, Deck: the tops of the land and of the house there, and from where to where a bridge reaches. Way: for the way of the rain that has this number it is dry below Dry, and over From up to To. Below High so much of the rain comes through as Share says. Open: nothing of that.</summary>
    struct Block { public int X, Y, Way; public float Ground, Roof, DeckTop, DeckBottom, Dry, From, To, High, Share; public bool Open; }
    readonly Block[] _blocks = new Block[Blocks * Blocks];
    Block _none;
    readonly bool[] _known = new bool[Blocks * Blocks];
    IWorld _world = null!;
    IRainHouses? _houses;
    Vector2 _origin;
    object? _of;
    Vector2 _slants;                                   // of the rain's way, 1 long: what is level
    int _way = 1, _finds = int.MaxValue, _asks = int.MaxValue, _tops = int.MaxValue;
    float _size = 1, _far, _edge = 1;

    /// <summary>For the tests and PERFORMANCE.md: how many blocks were found out so far.</summary>
    public int Found { get; private set; }

    /// <summary>world: counted from origin. of: when it is another one, the world has changed.</summary>
    public void Use(IWorld world, Vector2 origin, object of, IRainHouses? houses = null)
    {
        if (_of != of || _houses != houses)
        {
            Array.Clear(_squares);
            Array.Clear(_known);
        }
        (_world, _origin, _of, _houses) = (world, origin, of, houses);
    }

    /// <summary>Before each picture. eye: from origin. all: find out everything at once, for a single picture.</summary>
    public void Around(Vector3 eye, bool all = false)
    {
        _houses?.Around(new(eye.X, eye.Y), _origin);
        (_finds, _asks, _tops) = all ? (int.MaxValue, int.MaxValue, int.MaxValue) : (Finds, Asks, Tops);
    }

    /// <summary>The way that the rain falls now.</summary>
    public void Falls(Vector3 speed, RainPlan plan)
    {
        var slants = new Vector2(speed.X, speed.Y) / speed.Length();
        if (_size != plan.Block || _far != plan.Shelter) Array.Clear(_known);
        else if (Vector2.Distance(slants, _slants) < Turns) return;
        (_slants, _size, _far) = (slants, plan.Block, plan.Shelter);
        _edge = plan.Edge;
        _way++;
    }

    /// <summary>x, y: from origin.</summary>
    public float Top(float x, float y) => Top(x, y, out _);

    /// <summary>slope: how much higher it is a meter on, along x and along y.</summary>
    public float Top(float x, float y, out Vector2 slope)
    {
        double u = ((double)x + _origin.X) * 2, v = ((double)y + _origin.Y) * 2;
        int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
        ref var s = ref _squares[(j & Many - 1) * Many + (i & Many - 1)];
        if (!s.Known || s.X != i || s.Y != j)
        {
            if (_tops-- <= 0)
            {
                (slope, _tops) = (default, 0);
                return float.PositiveInfinity;
            }
            var g = _world.GroundAt(new Vector2((float)((i + .5) / 2 - _origin.X), (float)((j + .5) / 2 - _origin.Y)), float.MaxValue);
            s = (i, j, true, g.Height, g.Slope);
        }
        slope = s.Slope;
        return s.High + (float)(u - i - .5) / 2 * s.Slope.X + (float)(v - j - .5) / 2 * s.Slope.Y;
    }

    /// <summary>How much of the rain gets to a place over the ground, 0 to 1, past what stands on the side that it comes from. p: from origin.</summary>
    public float Reaches(Vector3 p)
    {
        if (_far == 0) return 1;
        // between the middles of four blocks, so that no edge of a block shows
        double u = ((double)p.X + _origin.X) / _size - .5, v = ((double)p.Y + _origin.Y) / _size - .5;
        int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
        float x = (float)(u - i), y = (float)(v - j);
        return (Through(i, j, p.Z) * (1 - x) + Through(i + 1, j, p.Z) * x) * (1 - y) + (Through(i, j + 1, p.Z) * (1 - x) + Through(i + 1, j + 1, p.Z) * x) * y;
    }

    float Through(int i, int j, float z)
    {
        ref var b = ref At(i, j);
        if (b.Way != _way && _finds > 0 && _asks > 0) Find(i, j, ref b);
        if (b.Way == 0) return 0;
        if (b.Open) return 1;
        float over = Math.Min(Over(b.Dry), Math.Max(Over(b.High), b.Share));
        return b.To > b.From ? over * Math.Clamp(Math.Max(z - b.To, b.From - z) / _edge, 0, 1) : over;

        float Over(float high) => Math.Clamp((z - high) / _edge + 1, 0, 1);
    }

    ref Block At(int i, int j)
    {
        int at = (j & Blocks - 1) * Blocks + (i & Blocks - 1);
        ref var b = ref _blocks[at];
        if (_known[at] && b.X == i && b.Y == j) return ref b;
        if (_asks <= 0)
        {
            _none = default;
            return ref _none;
        }
        _asks--;
        _known[at] = true;
        var middle = new Vector2((float)((i + .5) * _size - _origin.X), (float)((j + .5) * _size - _origin.Y));
        b = new() { X = i, Y = j, Ground = _world.GroundAt(middle, float.MaxValue).Height, Roof = _houses?.Top(middle, _origin) ?? float.MinValue, DeckTop = float.MinValue };
        if (_houses?.Deck(middle, _origin) is { } d) (b.DeckTop, b.DeckBottom, b.Ground) = (d.Top, d.Bottom, _world.GroundAt(middle, d.Bottom).Height);
        return ref b;
    }

    void Find(int i, int j, ref Block b)
    {
        _finds--;
        float level = _slants.Length(), dry = b.Roof, from = float.MaxValue, to = float.MinValue, high = float.MinValue, share = 1;
        if (level > Turns)
        {
            var back = -_slants / level;
            float rises = MathF.Sqrt(1 - level * level) / level;
            for (float s = _size; s <= _far; s += _size)
            {
                ref var o = ref At((int)Math.Floor(i + .5 + back.X * s / _size), (int)Math.Floor(j + .5 + back.Y * s / _size));
                if (_asks <= 0) return;                    // the rest at the next picture
                float top = Math.Max(o.Roof - rises * s, o.Ground - (rises + Hills) * s);
                if (s <= _far / 2) dry = Math.Max(dry, top);
                else if (top > b.Ground) (high, share) = (Math.Max(high, top), Math.Min(share, s / _far * 2 - 1));
                // rain blows on under a bridge, so half as far behind it there is all of it again
                if (o.DeckTop == float.MinValue || s > _far / 2) continue;
                from = Math.Min(from, o.DeckBottom - rises * s);
                to = Math.Max(to, o.DeckTop - rises * s);
            }
        }
        Found++;
        (b.Way, b.Dry, b.From, b.To, b.High, b.Share, b.Open) = (_way, dry, from, to, high, share, dry <= b.Ground && high <= b.Ground && to < from);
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
