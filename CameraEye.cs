using System.Numerics;
using CityGen;

namespace CityCelTest;

public sealed partial class World
{
    internal const float Beside = .45f, Rise = 1.2f;    // m that the eye keeps from walls; m that it is higher when it is close to the car
    const float Lift = 1.5f;                     // m that the ground may raise it over where it wants to be

    /// <summary>
    /// The eye of the driving camera. back: the way from the car to it. It wants to be this far away and this high over the car, whose height is given. In a tunnel it slides along the walls to behind the car and stays
    /// below the ceiling, a building or a steep slope brings it closer, and the closer it is, the higher. slope: how the ground rises toward the front. Moved: how far that is from where it wants to be, in meters from above.
    /// around, below, late: what CameraOrbit says for a car beside a building. aside: CameraSwing.Aside, and the more the view is to a side, the less the eye rises when it is closer.
    /// </summary>
    public (Vector3 Eye, float Moved) Eye(Vector2 car, float height, float heading, Vector2 back, float distance, float up, float slope, float around = 0, float below = float.MaxValue, float late = 0, float aside = 0)
    {
        var wants = car + back * distance;
        back = CameraOrbit.Turned(back, around);
        // never in a wall, not even beside one that the car touches. Only right over the car it would have no direction
        float seen = Math.Clamp(Sight(car, car + back * distance, Beside) + late, .05f / distance, 1);
        var eye = car + back * distance * seen;
        LandWays.Tube? tube = null;
        foreach (var area in Near(car)) tube ??= (area.Rough as LandWays)?.TubeAt((double)car.X + _origin.X, (double)car.Y + _origin.Y, height);
        if (tube is { } t)
        {
            var (x, y) = t.Inside((double)eye.X + _origin.X, (double)eye.Y + _origin.Y, heading, back, distance * .68, Beside);
            eye += new Vector2((float)(x - _origin.X - eye.X), (float)(y - _origin.Y - eye.Y));
        }
        var way = eye - car;
        float far = way.Length(), free = Free(car, way / Math.Max(far, 1e-3f), far, height + 1.2f, Wanted);
        eye = car + way * (free / Math.Max(far, 1e-3f));
        float z = Wanted(free);
        z = EyeAt(eye, z, z - up + 1.2f);                                            // never in a hill behind the car, or over a deck above it
        if (tube is { } low) z = Math.Min(z, (float)low.Ceiling((double)eye.X + _origin.X, (double)eye.Y + _origin.Y, height + 1.2, Beside) - Beside);
        return (new(eye, z), Vector2.Distance(eye, wants));

        float Wanted(float m) => height + Math.Min(up + (1 - m / distance) * Rise * (1 - aside), below) - slope * m;
    }

    /// <summary>
    /// How far from the car the eye can be before the ground is too high for it, up to far. A ridge on the way holds it back the more, the higher it is, and all of it where the eye would have to rise
    /// by Lift or not see the car's roof, so that nothing jumps when the car passes by.
    /// </summary>
    float Free(Vector2 car, Vector2 way, float far, float roof, Func<float, float> wanted)
    {
        const float step = .125f;
        float free = far, end = Math.Max(wanted(far), Ground(far) + .6f);
        for (float m = 0; m < free; m += step)
        {
            float ground = Ground(m + Beside), z = wanted(m);
            float high = (ground + .6f - z) / Lift, hides = (ground + .4f - roof - (end - roof) * m / far) / .8f;
            free = Math.Min(free, far + (m - far) * Math.Clamp(Math.Max(high, hides), 0, 1));
        }
        return Math.Max(free, Math.Min(far, .8f));                                    // never right over the car, where it has no direction

        float Ground(float m)
        {
            float z = wanted(Math.Min(m, far));
            var p = car + way * m;
            (float Top, float Bottom)? deck = null;
            foreach (var area in Near(p)) deck ??= area.Over(p, z - 1.3f, _origin);
            return GroundAt(p, Math.Min(z + 1, deck?.Top - .01f ?? float.MaxValue)).Height;
        }
    }
}

/// <summary>Where the driving camera looks. No graphics.</summary>
public static class CameraAim
{
    /// <summary>Half the width of the picture 1 m ahead: 70 degrees from left to right.</summary>
    public const float Lens = .70f;
    const float Widest = 1.75f, Edge = .94f;                                          // of the picture that the car may fill

    /// <summary>An eye that was moved looks at the car, and where that is too close to be seen whole, the picture gets wider. target: where the eye looks when it isn't moved. car: the middle of its floor.
    /// aside: CameraSwing.Aside. wants: where the eye would be with nothing in its way.</summary>
    public static (Vector3 Target, float Lens) At(Vector3 eye, Vector3 target, float moved, Vector3 car, float heading, float length, float width, float height, float aspect, float aside = 0, Vector3 wants = default)
    {
        // to a side it looks the way it would from where it wants to be, and not down at the car
        if (aside > 0) (target, moved) = (target + (eye - wants) * aside, moved * (1 - aside));
        if (moved <= 0) return (target, Lens);
        var (sin, cos) = MathF.SinCos(heading);
        Vector3 along = new(cos * length / 2, sin * length / 2, 0), side = new(-sin * width / 2, cos * width / 2, 0);
        float far = Smooth((new Vector2(eye.X - car.X, eye.Y - car.Y).Length() - 2) / 2.5f), all = Smooth(moved);
        // from farther away it still looks somewhat to where it would look otherwise, and from close up the car is in the very middle
        target = Vector3.Lerp(target, car + new Vector3(0, 0, height / 2), Smooth(moved / 3) * (1 - .5f * far));
        var (_, low, high) = Box(target);
        target += Vector3.Normalize(Vector3.Cross(Vector3.Cross(target - eye, Vector3.UnitZ), target - eye)) * ((low + high) / 2 * all * (1 - far) * Vector3.Distance(target, eye));
        var (wide, down, up) = Box(target);
        float need = Math.Clamp(Math.Max(wide, Math.Max(-down, up) * aspect) / Edge, Lens, Widest);
        return (target, Lens + (need - Lens) * all);

        // how far the car reaches from the middle of the picture, 1 m ahead
        (float Wide, float Low, float High) Box(Vector3 target)
        {
            Vector3 way = Vector3.Normalize(target - eye), right = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitZ)), up = Vector3.Cross(right, way);
            var (wide, low, high) = (0f, float.MaxValue, float.MinValue);
            for (int i = 0; i < 8; i++)
            {
                var p = car + along * (i % 2 * 2 - 1) + side * (i / 2 % 2 * 2 - 1) + new Vector3(0, 0, i / 4 * height) - eye;
                float deep = Math.Max(Vector3.Dot(p, way), .1f), y = Vector3.Dot(p, up) / deep;
                (wide, low, high) = (Math.Max(wide, MathF.Abs(Vector3.Dot(p, right)) / deep), Math.Min(low, y), Math.Max(high, y));
            }
            return (wide, low, high);
        }
    }

    static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
}

public sealed partial class LandWays
{
    /// <summary>The tunnel that a car is in or close to, seen from its closest mouth. Deep: meters from the mouth into it. Off: the car's place to the side.</summary>
    public sealed record Tube(Freeway Road, double S, bool Ahead, double Deep, double Off)
    {
        const double Front = PortalBefore + .4;  // the wall around the mouth begins there, with some room before it
        const double Opens = .2;                 // and before it the room to the side grows this fast, so that the eye doesn't jump when it passes

        double DeepAt(double s) => (s - S) * (Ahead ? 1 : -1);

        /// <summary>How fast the room grows before the mouth. From within, the mouth hides what is beside it. room: from the car to the edge of the mouth.</summary>
        double Grows(double most, double room) => Deep > -Front ? Math.Min(most, Math.Max(room, 0) / (Deep + Front)) : most;

        /// <summary>
        /// The place in the tunnel or before it that is seen from the car and close to where the eye wants to be. Where a wall leaves it less than keep, it goes along the wall to behind the car,
        /// so that it sees the car from an angle. An eye that looks back goes to before the car. It changes sides between the ways that the arrow keys can hold.
        /// </summary>
        public (double X, double Y) Inside(double x, double y, float heading, Vector2 back, double keep, double margin)
        {
            if (!Road.Line.Locate(x, y, out double s, out double off)) return (x, y);
            double side = off < 0 ? -1 : 1, car = Off * side;
            var line = Road.Line.Way(s);
            double along = Math.Cos(heading) * line.X + Math.Sin(heading) * line.Y, behind = along > 0 ? -1 : 1, start = S + (Ahead ? Deep : -Deep);
            double gap = Math.Abs(Width(DeepAt(s)) - car), now = (s - start) * behind, least = Math.Clamp((keep - gap) * 1.5, 0, keep) * Math.Min(Math.Abs(along) / .6, 1);
            double ahead = Math.Clamp((back.X * Math.Cos(heading) + back.Y * Math.Sin(heading) - .17) / .4, 0, 1), far = Math.Max(now, least) * (1 - ahead) + Math.Min(now, -least) * ahead;
            double then = now + (far - now) * Math.Min(least / (keep * .3), 1);
            bool same = then == now;
            if (!same) s = start + then * behind;
            double deep = DeepAt(s), wide = Road.RailAt(s) - margin, a = Width(deep);
            if (Deep < -Front && deep > -Front)
            {
                // a car beside the mouth: the wall around it stands between them where the way to the eye passes its front
                double at = car + (a - car) * (-Front - Deep) / (deep - Deep), part = Math.Clamp((wide - at) / .4, 0, 1);
                if (part < 1) return Road.Line.At(S + (-Front + (deep + Front) * part) * (Ahead ? 1 : -1), side * (at + (a - at) * part));
            }
            return same && a == Math.Abs(off) ? (x, y) : Road.Line.At(s, side * a);

            double Width(double d) => Math.Min(Math.Abs(off), Road.RailAt(s) - margin + Math.Max(-Front - d, 0) * Grows(Opens, Road.RailAt(s) - margin - car));
        }

        /// <summary>The height of the ceiling over a place, or before the mouth the height up to which the car is seen from there. roof: the car's.</summary>
        public double Ceiling(double x, double y, double roof, double margin)
        {
            if (!Road.Line.Locate(x, y, out double s, out double off)) return double.MaxValue;
            double deep = DeepAt(s), inside = Math.Max(Road.RailAt(s) - Math.Abs(off), margin), before = Math.Max(-Front - deep, 0);
            // the bends of the ceiling as LandMesh draws them
            double z = Road.Z(s) + (inside < 1.6 ? 3.6 + inside * 1.125 : Math.Min(5.4 + (inside - 1.6) * .5, Landscape.Room - .1));
            return z + before * Grows(.3, z - roof);
        }
    }

    public Tube? TubeAt(double x, double y, float height)
    {
        const double around = 45;
        for (int k = 0; k < _roads.Length; k++)
        {
            var f = _roads[k];
            if (_portals[k].Length == 0 || !f.Line.Locate(x, y, out double s, out double off)) continue;
            var (at, ahead) = _portals[k].MinBy(p => Math.Abs(p.S - s));
            double deep = (s - at) * (ahead ? 1 : -1), z = f.Z(s);
            if (deep > -around && height > z - 2 && height < z + Landscape.Room) return new(f, at, ahead, deep, off);
        }
        return null;
    }
}
