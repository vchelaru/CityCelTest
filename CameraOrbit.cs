using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// What the driving camera does over time beside buildings. Where they leave the eye too little room behind the car to show all of it, it goes around the car along the wall, no farther than that needs. High over the car it needs hardly any room, but under eaves it has to stay low. It takes the shorter way around and keeps to that side while the other
/// isn't much shorter. Where a corner comes between it and the car all at once, it moves in quickly instead of jumping, a little before the corner is there, and back out slowly. Far from buildings it does nothing. No graphics.
/// </summary>
public sealed class CameraOrbit
{
    const float Quickness = 7, In = 18;      // per second
    const float Least = 1, Low = .6f;        // m of room that it needs high over the car, and in lengths of the car low over it
    const float High = .5f, Flat = .35f;     // what is high and what is low: over the roof, in lengths of the car
    const float Stays = MathF.PI / 3;        // the other side has to be shorter by this
    const float Jump = .25f;                 // m in a frame that the wall may move the eye
    const float Ahead = .16f, Look = .025f;  // s that it looks ahead for a corner, in steps of so many
    const float Cut = .1f;                   // of its distance: what comes closer by more in one such step is a corner

    /// <summary>Radians to the left, of the way from the car to the eye.</summary>
    public float Angle { get; private set; }
    /// <summary>Meters over the car's ground that the eye stays below.</summary>
    public float Below => _low <= 0 ? float.MaxValue : _high - _low;
    /// <summary>How much farther out it still is than the walls leave free, as a share of its distance. Less than 0: closer.</summary>
    public float Late { get; private set; }
    readonly List<(Plot Walls, float Eaves)> _buildings = new();
    float _angleSpeed, _low, _lowSpeed, _high, _lateSpeed, _free = 1, _way;

    /// <summary>velocity: the car's. back: the way from the car to where the eye wants to be, aside: CameraSwing.Aside, and the more the view is to a side, the less it goes around the car. seconds: since the last time, or infinity after the car was put somewhere or the view was cut: then it is at once where it belongs, whatever was before.</summary>
    public void Turn(World near, Vector2 car, Vector2 velocity, Vector2 back, CarValues values, float seconds, float aside = 0)
    {
        float distance = values.CameraDistance;
        if (float.IsInfinity(seconds)) Angle = 0;
        // everything below asks only these, up to a hundred times
        near.Around(car, distance + Math.Max(World.Beside * 1.5f, World.NearEaves) + velocity.Length() * Ahead, _buildings);
        (Angle, _angleSpeed) = Spring(Angle, _angleSpeed, Around(near, car, back, values) * (1 - aside), Quickness, seconds);
        float free = Free(near, car, back, distance, Angle), moved = free - _free, most = Jump / distance;
        _free = free;
        // how fast the way to the eye turns
        float now = MathF.Atan2(back.Y, back.X) + Angle, turns = seconds > 0 && !float.IsInfinity(seconds) ? Math.Clamp(MathF.IEEERemainder(now - _way, MathF.Tau) / seconds, -9, 9) : 0;
        _way = now;
        float soon = 0, last = free;
        if (!float.IsInfinity(seconds) && (turns != 0 || velocity != Vector2.Zero))
            for (float t = Look; t < Ahead; t += Look)
            {
                float then = Free(near, car + velocity * t, back, distance, Angle + turns * t);
                if (last - then > Cut) soon = Math.Min(soon, then - free);
                last = then;
            }
        float late = Late - (moved - Math.Clamp(moved, -most, most));
        (Late, _lateSpeed) = Spring(late, _lateSpeed, soon, late > soon ? In : Quickness, seconds);
        var eye = car + Turned(back, Angle) * (distance * Math.Clamp(free + Late, 0, 1));
        // counted from the highest that the eye ever wants, so that it goes down and up again smoothly
        _high = values.CameraHeight + World.Rise;
        (_low, _lowSpeed) = Spring(_low, _lowSpeed, Math.Max(_high - Math.Max(near.Headroom(eye, _buildings), Math.Min(values.CameraHeight, values.RoofHeight + .4f)), 0), Quickness, seconds);
    }

    /// <summary>A critically damped spring, solved exactly, as in CameraSwing.</summary>
    internal static (float At, float Speed) Spring(float at, float speed, float target, float quickness, float seconds)
    {
        if (float.IsInfinity(seconds)) return (target, 0);
        float off = at - target, push = speed + quickness * off, left = MathF.Exp(-quickness * seconds);
        float now = (off + push * seconds) * left;
        speed = (speed - quickness * push * seconds) * left;
        return MathF.Abs(now) < 1e-4f && MathF.Abs(speed) < 1e-3f ? (target, 0) : (target + now, speed);
    }

    /// <summary>The share of the way to the eye that buildings leave free, as World.Eye asks for it.</summary>
    float Free(World near, Vector2 car, Vector2 back, float distance, float angle) => near.Sight(car, car + Turned(back, angle) * distance, World.Beside, _buildings);

    float Around(World near, Vector2 car, Vector2 back, CarValues values)
    {
        float distance = values.CameraDistance;
        if (Sees(0)) return 0;
        const float none = 9;
        float left = Side(1), right = Side(-1);
        if (left == none && right == none) return Angle;                                 // the car itself is in a wall
        bool toLeft = Angle > 0 ? left < right + Stays : Angle < 0 ? left + Stays < right : left <= right;
        return toLeft ? left : -right;

        // is the whole car in the picture from there?
        bool Sees(float angle)
        {
            float room = Free(near, car, back, distance, angle) * distance;
            if (room >= Low * values.Length) return true;
            if (room < Least) return false;
            float over = Math.Min(near.Headroom(car + Turned(back, angle) * room, _buildings), values.CameraHeight + World.Rise * (1 - room / distance)) - values.RoofHeight;
            return room >= Least + (Low * values.Length - Least) * Math.Clamp((High - over / values.Length) / (High - Flat), 0, 1);
        }

        // how far around it is on that side to where there is room
        float Side(int side)
        {
            const float step = MathF.PI / 36;
            for (int i = 1; i <= 36; i++)
            {
                if (!Sees(side * i * step)) continue;
                float no = (i - 1) * step, yes = i * step;
                for (int k = 0; k < 6; k++)
                {
                    float middle = (no + yes) / 2;
                    if (Sees(side * middle)) yes = middle; else no = middle;
                }
                return yes;
            }
            return none;
        }
    }

    public static Vector2 Turned(Vector2 way, float angle)
    {
        if (angle == 0) return way;
        var (sin, cos) = MathF.SinCos(angle);
        return new(way.X * cos - way.Y * sin, way.X * sin + way.Y * cos);
    }
}
