using System.Numerics;
using CarPhysics;
using PlanePhysics;

namespace CityCelTest;

/// <summary>Where the plane has room to stand. No graphics.</summary>
public static class PlaneSpot
{
    const float Farthest = 60, Apart = 3;        // m
    const float Fields = 700, FieldsApart = 20;  // m: where there is no way to take off so close, it stands on the next field
    const float Room = .4f;                      // m around it
    /// <summary>m ahead that are worth looking at: with them it gets over the trees at their end.</summary>
    public const float Runs = 400;
    const float Little = 60, Far = 5;            // m ahead that are better than no plane; and from one look to the next
    const float Uneven = .3f, Steep = .18f;      // m between its wheels' ground and a plane through them, and the most slope
    const float Bend = .1f, WingHigh = 2;        // the most change of slope: 3 m/s into the ground at 30 m/s; and m
    const float Vehicle = 150;                   // kg from which on a thing is a crash, and nothing that the plane pushes aside
    static readonly Solid Body = Solid.Box(7.6f, 1.4f, 2.2f), Wing = Solid.Box(1.7f, 11, .6f);

    /// <summary>The closest place to a car where the plane stands on level ground, in nothing solid, in no vehicle and under no roof. It looks along the heading, or where more of the way ahead is free.
    /// near, and all places: counted from origin. Null: no room. others: of other players, who count as vehicles.</summary>
    public static (Vector2 Position, float Heading, float Height)? Find(IWorld near, Movables? things, Vector2 origin, Vector2 at, float heading, float height, PlaneValues plane, IReadOnlyList<Vector2>? others = null)
    {
        (float Runs, Vector2 Position, float Heading, float Height)? best = null;
        foreach (var (step, from, to) in new[] { (Apart, 0f, Farthest), (FieldsApart, Farthest + FieldsApart, Fields) })
            for (float far = from; far <= to; far += step)
            {
                int ways = far == 0 ? 1 : (int)Math.Clamp(far * (from == 0 ? 1.5f : MathF.Tau / FieldsApart), 8, 200);
                for (int i = 0; i < ways; i++)
                {
                    float way = heading + i * MathF.Tau / ways;
                    var on = at + far * new Vector2(MathF.Cos(way), MathF.Sin(way));
                    if (from == 0 && far > 0 && !near.Sees(at, on) || others?.Any(o => Vector2.Distance(o, on) < 12) == true) continue;
                    float ground = from == 0 ? height : near.GroundAt(on, height + 200).Height;
                    for (int k = 0; k < 16; k++)
                    {
                        float looks = heading + (k % 2 == 0 ? k / 2 : -(k + 1) / 2) * MathF.Tau / 16;
                        if (from > 0 && Free(near, on, looks, ground) < Math.Max(best?.Runs * 1.3f ?? 0, Little) || Stands(near, things, origin, on, looks, ground, plane) is not { } stands) continue;
                        float runs = Free(near, on, looks, stands);
                        if (runs >= Runs) return (on, looks, stands);
                        if (runs > Little && (best == null || runs > best.Value.Runs * (from == 0 ? 1 : 1.3f))) best = (runs, on, looks, stands);
                    }
                }
            }
        return best is { } b ? (b.Position, b.Heading, b.Height) : null;
    }

    /// <summary>The height of the ground that it stands on, or null when it can't stand there. height: about that of the ground.</summary>
    public static float? Stands(IWorld near, Movables? things, Vector2 origin, Vector2 at, float heading, float height, PlaneValues plane)
    {
        var (sin, cos) = MathF.SinCos(heading);
        Vector2 On(Vector3 p) => at + new Vector2(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos);
        float low = float.MaxValue, high = float.MinValue;
        foreach (var wheel in plane.Wheels)
        {
            var g = near.GroundAt(On(wheel), height + 1.5f);
            if (g.Slope.Length() > Steep || near.WaterAt(On(wheel)) is { } water && water.Height > g.Height) return null;
            (low, high) = (Math.Min(low, g.Height), Math.Max(high, g.Height));
        }
        if (high - low > Uneven || MathF.Abs(low - height) > 4) return null;
        float middle = (low + high) / 2, up = middle + plane.Wheels.Max(w => -w.Z);
        foreach (var (p, radius) in PlaneAhead.Covers)
        {
            var on = On(p);
            if (near.PushOutFlying(on, radius + Room, up + p.Z - .2f) != Vector2.Zero) return null;
            if (near.GroundAt(on, up + 6).Height > up + p.Z - .5f) return null;              // a bank beside it, or a deck or a roof over it
        }
        if (things == null) return middle;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, heading);
        foreach (var (solid, ahead, z) in new[] { (Body, -1.7f, .1f), (Wing, 0, 1.7f) })
        {
            var hitter = new Hitter { Solid = solid, At = new(On(new(ahead, 0, 0)), middle + z), Turn = turn, Mass = plane.Mass, Inertia = 2 };
            hitter.At += Vector3.Transform(solid.Center, turn);
            if (things.Holds(hitter, origin, 2)) return null;
        }
        return middle;
    }

    /// <summary>m ahead without anything solid in the way of its body or wings, and without water, a step or a bend of the ground that is a hard hit.</summary>
    public static float Free(IWorld near, Vector2 at, float heading, float height)
    {
        var way = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
        float slope = 0;
        for (float m = Far; m < Runs; m += Far)
        {
            var p = at + way * m;
            var g = near.GroundAt(p, height + 1.5f);
            float rises = (g.Height - height) / Far;
            if (MathF.Abs(rises) > Steep || MathF.Abs(rises - slope) > Bend || near.WaterAt(p) is { } water && water.Height > g.Height || !Passes(near, p - way * Far / 2, way, (g.Height + height) / 2)) return m - Far;
            (height, slope) = (g.Height, rises);
        }
        return Runs;
    }

    /// <summary>Whether the plane gets through the piece of Far m around p. One wide look first: mostly there is nothing at all.</summary>
    static bool Passes(IWorld near, Vector2 p, Vector2 way, float ground)
    {
        bool Clear(Vector2 on, float radius, float z) => near.PushOutFlying(on, radius, ground + z) == Vector2.Zero;
        if (Clear(p, 7, 1) && Clear(p, 7, WingHigh)) return true;
        var side = new Vector2(-way.Y, way.X);
        for (float along = -Far / 2; along <= Far / 2; along += Far / 4)
        {
            if (!Clear(p + way * along, 1.3f, 1)) return false;
            for (float y = -5; y <= 5; y += 2)
                if (!Clear(p + way * along + side * y, 1.3f, WingHigh)) return false;
        }
        return true;
    }

    /// <summary>Whether the plane is in a vehicle or another thing that moves. s: counted from its origin.</summary>
    public static bool Meets(Movables things, in PlaneState s, PlaneValues plane)
    {
        float z = -plane.Wheels.Max(w => -w.Z);
        foreach (var (solid, at) in new[] { (Body, new Vector3(-1.7f, 0, z + .3f)), (Wing, new Vector3(0, 0, .45f)) })
            if (things.Holds(new Hitter { Solid = solid, At = new Vector3(s.Position, s.Height) + Vector3.Transform(at + solid.Center, s.Attitude), Turn = s.Attitude, Mass = plane.Mass, Inertia = 2 }, s.Origin, least: Vehicle)) return true;
        return false;
    }
}
