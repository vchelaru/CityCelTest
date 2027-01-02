using System.Numerics;
using CarPhysics;

namespace PlanePhysics;

/// <summary>
/// Whether the plane is about to hit something hard. It flies a copy of the plane on for a moment with the stick as it is, so what counts is the way that it will take:
/// a turn that just passes a house is none, and neither is a landing, because the pilot rounds out there too. Then it tries what the player could still do, and only what none of that avoids ends the flight.
/// </summary>
public sealed class PlaneAhead(PlaneValues values)
{
    /// <summary>m/s into something from which on it is a crash. Slower, it bumps and stops.</summary>
    public const float Hard = 4.5f;
    /// <summary>m that a wheel may be below the water.</summary>
    const float Wades = .4f;
    const int Every = 1, EveryCar = 4;           // steps of the copy from one look at the world, and at the vehicles, to the next. At every second step it missed a wing tip that only grazes a corner, which is in it for less than a meter
    /// <summary>s before a hit that the flight ends: 13 m at 65 m/s and 8 m at 40. The picture needs them to get dark in no fewer than four pictures at 30 a second, see CityPlane.Crash.</summary>
    public const float Darkens = .2f;
    const float Late = .13f;                     // s before a hit from which on no hand moves the stick in time, and the picture still gets dark in more than one step
    const float Free = .25f;                     // s that the way out has to be free for, longer than the way into the hit

    /// <summary>Circles that cover it from above, each with its height, from the center of mass.</summary>
    public static readonly (Vector3 At, float Radius)[] Covers =
    [
        (new(1.6f, 0, -.1f), .5f), (new(.3f, 0, -.2f), .6f), (new(-1.2f, 0, .1f), .6f), (new(-2.6f, 0, .1f), .4f), (new(-4, 0, .1f), .4f), (new(-5.2f, 0, .6f), .5f), (new(-5.2f, 1.1f, .15f), .6f), (new(-5.2f, -1.1f, .15f), .6f),
        (new(.2f, 1.7f, .75f), .75f), (new(.2f, 3.2f, .75f), .75f), (new(.2f, 4.7f, .75f), .75f), (new(.2f, -1.7f, .75f), .75f), (new(.2f, -3.2f, .75f), .75f), (new(.2f, -4.7f, .75f), .75f),
    ];

    /// <summary>What the player could still do: pull, and turn to a side with it, or go under something.</summary>
    static readonly (string Name, float Climb, float Turn)[] Escapes = [("left", 1, 1), ("right", 1, -1), ("up", 1, 0), ("down", -1, 0)];

    /// <summary>A hit that nothing avoids any more. Left: s until then, or a little less. Far: m that the plane flies until then. Stick: with which it gets there. Best: the way out that came the farthest, or "late" or "rolls" when
    /// none was tried. Gains: s later that it hits there. Short: m that it is in the solid or the ground there at the deepest.</summary>
    public readonly record struct Coming(float Left, float Far, Stick Stick, string What, string Best, float Gains, float Short);

    sealed class Nothing : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float Height, Surface Surface) GroundAt(Vector2 point) => (-1e6f, Surface.Road);
        public IWorld From(Vector2 origin) => this;
    }
    /// <summary>What the last hard hit was: a part that hit the ground, "water", a place of it that hit something solid, or "vehicle". For the recording.</summary>
    public string What { get; private set; } = "";
    readonly Airplane _copy = new(values, new Nothing());

    /// <summary>The hit with which the flight ends now, or null: nothing comes within Darkens, or the player can still avoid it. near: the world, counted from the plane's origin. meets: whether it is in a vehicle there.</summary>
    public Coming? Crash(Airplane plane, EasyPilot pilot, Stick stick, IWorld near, Func<PlaneState, bool>? meets = null)
    {
        if (Flown(plane, pilot, stick, near, Darkens, meets, false) is not { Left: { } left } hit) return null;
        string what = What;
        if (Rolls(plane)) return new(left, hit.Far, stick, what, "rolls", 0, 0);
        if (left < Late) return new(left, hit.Far, stick, what, "late", 0, 0);
        var best = new Coming(left, hit.Far, stick, what, "", float.MinValue, 0);
        foreach (var (name, climb, turn) in Escapes)
        {
            var way = Flown(plane, pilot, stick with { Climb = climb, Turn = turn }, near, left + Free, meets, true);
            if (way.Left is not { } then) { What = what; return null; }
            if (then - left > best.Gains || then - left == best.Gains && way.Deep < best.Short) best = best with { Best = name, Gains = then - left, Short = way.Deep };
        }
        What = what;
        return best;
    }

    static bool Rolls(Airplane plane) => plane.Wheels[1].Load + plane.Wheels[2].Load > 0;

    /// <summary>Left: the seconds until a hard hit, as they were at the last look before it, or null: none within so many seconds. Far: the meters until then. through: it flies on after it, and Deep is the most m that it is in something.</summary>
    (float? Left, float Far, float Deep) Flown(Airplane plane, EasyPilot pilot, Stick stick, IWorld near, float seconds, Func<PlaneState, bool>? meets, bool through)
    {
        var s = plane.Latest;
        var ground = plane.Below;
        bool rolls = Rolls(plane);
        if (!rolls)
        {
            _copy.Wind = plane.Wind;
            _copy.Place(s);
        }
        float turns = rolls ? Turns(s) : 0;
        (float? left, float far, float deep) = (null, 0, 0);
        void Hits(int i, int every)
        {
            if (left != null) return;
            left = Math.Max(i - every, 0) * (float)Airplane.Step;
            far = Vector3.Distance(new(s.Position, s.Height), new(plane.Latest.Position, plane.Latest.Height));
        }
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
                    // each wheel: up a hill the nose wheel is there first
                    float sunk = -1;
                    foreach (var wheel in values.Wheels)
                    {
                        var p = Vector3.Transform(wheel, s.Attitude) + new Vector3(s.Position, s.Height);
                        var under = near.GroundAt(new(p.X, p.Y), Math.Max(p.Z, s.Height) + .5f);
                        if (under.Height > p.Z && Into(s.Velocity, under) > Hard) sunk = Math.Max(sunk, under.Height - p.Z);
                    }
                    if (sunk > 0)
                    {
                        What = "wheels";
                        Hits(i, Every);
                        deep = Math.Max(deep, sunk);
                    }
                    else if (left == null && s.Height - plane.Stands < ground.Height) (rolls, turns) = (true, 0);       // it lands, and rolls on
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
            if (looks && Hit(s, near, out var aside) is { } into && into > Hard)
            {
                Hits(i, Every);
                deep = Math.Max(deep, aside.Length());
            }
            if (left == null && i % EveryCar == 0 && meets?.Invoke(s) == true) { What = "vehicle"; Hits(i, EveryCar); }
            if (left != null && !through) break;
        }
        return (left, far, deep);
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
        // each circle by itself: a world looks no farther than 1.5 m around a place, so one wide circle first missed a wall at the wing tip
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
