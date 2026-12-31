using System.Numerics;
using CityGen;

namespace Traffic;

/// <summary>How a car gets around the corner between a road without lanes and another road: it goes on straight until it can swing around, and uses the width of the other one.</summary>
public static class Mouth
{
    const double Step = .5, On = 12, Back = 10;             // m between two points; along the other road, over which it comes to its side of that; and of the first road that it begins in

    /// <summary>
    /// The way of the middle of the car, in the coordinates of the town, from Back before the corner. u: of the corner on r, which the car leaves toward larger u (way 1) or smaller ones (way -1). v, to: the same for the other road, and where it goes there.
    /// radius: of the turn. early: m before the edge of the other road where it begins. arrives: the car comes along the same line from the other road, so its own side there is the other one. Null: no such turn fits on the other road.
    /// </summary>
    public static List<Vector2>? Way(Road r, double u, int way, Road o, double v, int to, double radius, double early, bool arrives = false)
    {
        Vector2 At(Road road, double at, double off = 0) => road.At(at, off) is var (x, y) ? new((float)x, (float)y) : default;
        Vector2 Goes(Road road, double at, int side) => road.Way(at) is var (x, y) ? new Vector2((float)x, (float)y) * side : default;
        Vector2 n = Goes(r, u - way * 2, way), d = Goes(o, Math.Clamp(v + to * 2, o.A, o.B), to), corner = At(o, v);
        double turn = Math.Acos(Math.Clamp(Vector2.Dot(n, d), -1, 1)), sin = Math.Sin(turn);
        if (sin < .3) return null;
        double tangent = radius * Math.Tan(turn / 2);
        int side = Math.Sign(n.X * d.Y - n.Y * d.X);                              // 1: a turn to the left
        // beside the middle of the other road, + away from where it comes from. Its own side is the near one for a turn to the left
        double own = o.Half < 2 ? 0 : (arrives ? side : -side) * o.Half / 2, off = Math.Max(sin * (tangent - early) - o.Half, own);
        if (off > Math.Max(o.Half - 1, 0) + .01) return null;
        var across = new Vector2(-d.Y, d.X) * -side;                              // away from where it comes from
        var meets = corner + n * (float)(off / sin);
        Vector2 start = meets - n * (float)tangent, middle = start + new Vector2(-n.Y, n.X) * side * (float)radius;
        var line = new List<Vector2>();
        double before = Vector2.Dot(start - corner, n);                           // of the first road, up to there
        for (double s = -Back - o.Half; s < before; s += Step) if (u + way * s >= r.A && u + way * s <= r.B) line.Add(At(r, u + way * s));
        for (double a = 0; a < turn; a += Step / radius)
        {
            var (sa, ca) = Math.SinCos(a * side);
            var from = start - middle;
            line.Add(middle + new Vector2((float)(from.X * ca - from.Y * sa), (float)(from.X * sa + from.Y * ca)));
        }
        // where that ends along the other road
        double begins = Vector2.Dot(meets + d * (float)tangent - corner, d);
        for (double s = begins; s <= begins + On && v + to * s >= o.A && v + to * s <= o.B; s += Step)
        {
            double f = (s - begins) / On, beside = off + (own - off) * f * f * (3 - 2 * f);
            var left = o.Way(v + to * s) is var (x, y) ? new Vector2((float)-y, (float)x) : default;
            line.Add(At(o, v + to * s) + left * (Vector2.Dot(left, across) > 0 ? 1 : -1) * (float)beside);
        }
        return line;
    }
}
