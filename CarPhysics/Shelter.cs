using System.Numerics;

namespace CarPhysics;

/// <summary>
/// The wind at one place. Open: what blows where nothing stands. Along: what the street there lets through of it, hardly any across it, before Shelter.Share.
/// Bare: 0 to 1, how little the houses on the side that the wind comes from keep off.
/// </summary>
public readonly record struct Lee(Vector2 Open, Vector2 Along, float Bare)
{
    /// <summary>What blows there, in m/s along x and y: the same for the car, for smoke, leaves and all loose things. Never more than Open.</summary>
    public Vector2 Wind => Bare >= 1 ? Open : Vector2.Lerp(Along * Shelter.Share, Open, Bare);
}

/// <summary>
/// The one answer to what the wind is at a place among houses, for everything that it moves. It follows from the place and the wind alone, so a recorded drive repeats,
/// and it changes evenly from place to place, so nothing is jerked at a corner. Places are found out in squares of 2 m, once: for each, 16 looks of 24 m for the next house.
/// </summary>
public sealed class Shelter
{
    /// <summary>How much is left of the wind along a street where houses keep all the rest off: `lee` in clouds.txt says the same for the rain.</summary>
    public const float Share = .35f;
    const int Ways = 8, Slots = 1 << 14, Tries = 4;
    const float Reach = 24, Cell = 2;
    static readonly Vector2[] Rays = [.. Enumerable.Range(0, 2 * Ways).Select(k => new Vector2(MathF.Cos(k * MathF.PI / Ways), MathF.Sin(k * MathF.PI / Ways)))];

    /// <summary>XX, XY, YY: how open it is along x and y, which add up to 1. Near, Far: how far it is to a house along each of the 16 ways, 255 for Reach or more.</summary>
    struct Spot { public int X, Y; public bool Known, Open; public float XX, XY, YY; public ulong Near, Far; }
    Spot[]? _spots;
    int _next;

    /// <summary>For the tests and PERFORMANCE-TRIED.md: how many squares were found out so far.</summary>
    public int Found { get; private set; }

    /// <summary>The world has other houses now.</summary>
    public void Clear()
    {
        if (_spots != null) Array.Clear(_spots);
    }

    /// <summary>near: the world counted from origin. p: from origin. open: the wind where nothing stands, in m/s along x and y.</summary>
    public Lee At(IWorld near, Vector2 origin, Vector2 p, Vector2 open)
    {
        float speed = open.Length();
        if (speed == 0) return new(open, default, 1);
        // between the middles of four squares, so that no edge of a square shows
        double u = ((double)p.X + origin.X) / Cell - .5, v = ((double)p.Y + origin.Y) / Cell - .5;
        int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
        float x = (float)(u - i), y = (float)(v - j), xx = 0, xy = 0, yy = 0, bare = 0;
        // how much each of the 16 ways points to where the wind comes from
        Span<float> toward = stackalloc float[2 * Ways];
        float sum = 0;
        for (int k = 0; k < 2 * Ways; k++) sum += toward[k] = Vector2.Dot(Rays[k], open) is < 0 and var d ? d * d : 0;
        bool all = true;
        for (int k = 0; k < 4; k++)
        {
            float share = ((k & 1) == 0 ? 1 - x : x) * (k < 2 ? 1 - y : y);
            ref readonly var s = ref Find(near, origin, i + (k & 1), j + (k >> 1));
            all &= s.Open;
            (xx, xy, yy) = (xx + share * s.XX, xy + share * s.XY, yy + share * s.YY);
            bare += share * (s.Open ? 1 : Bare(s, toward) / (sum * 255));
        }
        return all ? new(open, open * .5f, 1) : new(open, new(xx * open.X + xy * open.Y, xy * open.X + yy * open.Y), bare);
    }

    /// <summary>How free the side is that the wind comes from: each way counts by how much it points there.</summary>
    static float Bare(in Spot s, ReadOnlySpan<float> toward)
    {
        float free = 0;
        for (int k = 0; k < Ways; k++) free += toward[k] * (byte)(s.Near >> 8 * k) + toward[k + Ways] * (byte)(s.Far >> 8 * k);
        return free;
    }

    ref readonly Spot Find(IWorld near, Vector2 origin, int i, int j)
    {
        _spots ??= new Spot[Slots];
        // a few slots for each, so that two squares which are asked for in turns don't push each other out
        int first = (i * 73856093 ^ j * 19349663) & Slots - 1, at = -1;
        for (int k = 0; k < Tries; k++)
        {
            ref var known = ref _spots[first + k & Slots - 1];
            if (!known.Known) { if (at < 0) at = first + k & Slots - 1; }
            else if (known.X == i && known.Y == j) return ref known;
        }
        ref var s = ref _spots[at >= 0 ? at : first + (_next++ & Tries - 1) & Slots - 1];
        Found++;
        var middle = new Vector2((float)((i + .5) * Cell - origin.X), (float)((j + .5) * Cell - origin.Y));
        Span<float> free = stackalloc float[2 * Ways];
        near.Sights(middle, Rays, Reach, free);
        bool open = true;
        for (int k = 0; k < 2 * Ways; k++) open &= (free[k] = Math.Clamp(free[k], 0, 1)) == 1;
        s = new() { X = i, Y = j, Known = true, Open = open, XX = .5f, YY = .5f, Near = ulong.MaxValue, Far = ulong.MaxValue };
        if (open) return ref s;
        (s.XX, s.YY, s.Near, s.Far) = (0, 0, 0, 0);
        for (int k = 0; k < Ways; k++)
        {
            // a street is open both ways: what is free along it counts three times over
            float both = free[k] + free[k + Ways];
            both *= both * both;
            (s.XX, s.XY, s.YY) = (s.XX + both * Rays[k].X * Rays[k].X, s.XY + both * Rays[k].X * Rays[k].Y, s.YY + both * Rays[k].Y * Rays[k].Y);
            s.Near |= (ulong)MathF.Round(free[k] * 255) << 8 * k;
            s.Far |= (ulong)MathF.Round(free[k + Ways] * 255) << 8 * k;
        }
        // inside a house nothing blows
        if (s.XX + s.YY is > 0 and var sum) (s.XX, s.XY, s.YY) = (s.XX / sum, s.XY / sum, s.YY / sum);
        return ref s;
    }
}
