using System.Numerics;
using CarPhysics;

namespace PlanePhysics;

/// <summary>
/// Whether the plane is about to hit something hard. It flies a copy of the plane on for some tenths of a second with the stick as it is, so what counts is the way that it will take:
/// a turn that just passes a house is none, and neither is a landing, because the pilot rounds out there too.
/// </summary>
public sealed class PlaneAhead(PlaneValues values)
{
    /// <summary>m/s into something from which on it is a crash. Slower, it bumps and stops.</summary>
    public const float Hard = 4.5f;
    /// <summary>m that a wheel may be below the water.</summary>
    const float Wades = .4f;
    const int Every = 2;                         // steps of the copy from one look at the world to the next: 1 m at full speed

    /// <summary>Circles that cover it from above, each with its height, from the center of mass.</summary>
    public static readonly (Vector3 At, float Radius)[] Covers =
    [
        (new(1.6f, 0, -.1f), .5f), (new(.3f, 0, -.2f), .6f), (new(-1.2f, 0, .1f), .6f), (new(-2.6f, 0, .1f), .4f), (new(-4, 0, .1f), .4f), (new(-5.2f, 0, .6f), .5f), (new(-5.2f, 1.1f, .15f), .6f), (new(-5.2f, -1.1f, .15f), .6f),
        (new(.2f, 1.7f, .75f), .75f), (new(.2f, 3.2f, .75f), .75f), (new(.2f, 4.7f, .75f), .75f), (new(.2f, -1.7f, .75f), .75f), (new(.2f, -3.2f, .75f), .75f), (new(.2f, -4.7f, .75f), .75f),
    ];
    const float Reach = 6.3f;

    sealed class Nothing : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float Height, Surface Surface) GroundAt(Vector2 point) => (-1e6f, Surface.Road);
        public IWorld From(Vector2 origin) => this;
    }
    /// <summary>What the last hard hit was: a part that hit the ground, "water", a place of it that hit something solid, or "vehicle". For the recording.</summary>
    public string What { get; private set; } = "";
    readonly Airplane _copy = new(values, new Nothing());

    /// <summary>The seconds until a hard hit, or null: none within so many seconds. near: the world, counted from the plane's origin. meets: whether it is in a vehicle there.</summary>
    public float? Hits(Airplane plane, EasyPilot pilot, Stick stick, IWorld near, float seconds, Func<PlaneState, bool>? meets = null)
    {
        var s = plane.Latest;
        var ground = plane.Below;
        bool rolls = plane.Wheels[1].Load + plane.Wheels[2].Load > 0;
        if (!rolls)
        {
            _copy.Wind = plane.Wind;
            _copy.Place(s);
        }
        float turns = rolls ? Turns(s) : 0;
        for (int i = 1; i <= seconds / Airplane.Step; i++)
        {
            bool looks = i % Every == 0;
            if (!rolls)
            {
                _copy.Next(pilot.Fly(_copy, stick, ground, (float)Airplane.Step));
                s = _copy.Latest;
                if (looks)
                {
                    s = s with { Position = s.Position + (s.Origin - plane.Latest.Origin), Origin = plane.Latest.Origin };
                    ground = near.GroundAt(s.Position, s.Height + .5f);
                    if (s.Height - plane.Stands < ground.Height)
                    {
                        if (Into(s.Velocity, ground) > Hard) { What = "wheels"; return i * (float)Airplane.Step; }
                        (rolls, turns) = (true, 0);                     // it lands, and rolls on
                    }
                }
            }
            else
            {
                var (sin, cos) = MathF.SinCos(turns * (float)Airplane.Step);
                var v = s.Velocity;
                v = new(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos, v.Z);
                s = s with { Velocity = v, Position = s.Position + new Vector2(v.X, v.Y) * (float)Airplane.Step, Attitude = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, turns * (float)Airplane.Step) * s.Attitude) };
                if (looks && near.GroundAt(s.Position, s.Height + .5f) is var under && MathF.Abs(under.Height + plane.Stands - s.Height) < 1.5f) s = s with { Height = under.Height + plane.Stands };
            }
            if (looks && Hit(s, near, out _) is { } into && into > Hard) return i * (float)Airplane.Step;
            if (looks && i % 8 == 0 && meets?.Invoke(s) == true) { What = "vehicle"; return i * (float)Airplane.Step; }
        }
        return null;
    }

    static float Turns(PlaneState s) => Vector3.Transform(s.Turning, s.Attitude).Z;
    static float Into(Vector3 velocity, in GroundPoint ground) => -Vector3.Dot(velocity, Vector3.Normalize(new(-ground.Slope.X, -ground.Slope.Y, 1)));

    /// <summary>How fast it goes into what it touches at this moment, in m/s, or null when it touches nothing but ground that it rolls or slides on. In water: as fast as can be. aside: the way out of walls.</summary>
    public float? Hit(PlaneState s, IWorld near, out Vector2 aside)
    {
        aside = default;
        float? worst = null;
        var v = new Vector2(s.Velocity.X, s.Velocity.Y);
        foreach (var (part, at) in values.Parts)
        {
            var p = Vector3.Transform(at, s.Attitude) + new Vector3(s.Position, s.Height);
            var ground = near.GroundAt(new(p.X, p.Y), Math.Max(p.Z, s.Height) + .5f);
            if (ground.Height > p.Z && Into(s.Velocity, ground) is var into && into > (worst ?? -1)) (worst, What) = (Math.Max(into, 0), part);
        }
        float low = s.Height + values.Wheels.Min(w => w.Z);
        if (near.WaterAt(s.Position) is { } water && water.Height > low + Wades && near.GroundAt(s.Position, s.Height + .5f).Height < water.Height)
        {
            What = "water";
            return float.MaxValue;
        }
        if (near.PushOutFlying(s.Position, Reach, s.Height - .3f) == Vector2.Zero) return worst;
        foreach (var (at, radius) in Covers)
        {
            var p = Vector3.Transform(at, s.Attitude) + new Vector3(s.Position, s.Height);
            var out_ = near.PushOutFlying(new(p.X, p.Y), radius, p.Z);
            if (out_ == Vector2.Zero) continue;
            if (-Vector2.Dot(v, Vector2.Normalize(out_)) is var into && into > (worst ?? -1)) (worst, What) = (Math.Max(into, 0), FormattableString.Invariant($"solid at {at.X:F1},{at.Y:F1}"));
            if (out_.LengthSquared() > aside.LengthSquared()) aside = out_;
        }
        return worst;
    }
}
