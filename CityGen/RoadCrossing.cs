namespace CityGen;

/// <summary>
/// Where a road over the land runs over the rails at their own height, with the lamps and barriers that the trains of the line close. Reach: along the road, from the middle of the
/// crossing to where both edges of the road are past the bed. Along: the same along the rails, to where the bed is past both edges of the road.
/// </summary>
public sealed record RoadCrossing(RailMeet Meet, double Reach, double Along)
{
    /// <summary>From the rails' bed to the line where cars stop, as in a town.</summary>
    public const double Stop = 2;
    /// <summary>railsignal on the left of each driver and railgate on the right.</summary>
    public readonly List<Piece> Posts = new();

    /// <summary>Those of a line, in their order.</summary>
    internal static IEnumerable<RoadCrossing> Of(RailLine rail)
    {
        foreach (var m in rail.Meets.Where(m => m.How == "level"))
        {
            double sin = Math.Sin(m.Angle * Math.PI / 180), cos = Math.Cos(m.Angle * Math.PI / 180), bed = rail.Bed.HalfAt(m.S), road = m.Road.HalfAt(m.At);
            yield return new(m, (bed + road * cos) / sin, (road + bed * cos) / sin);
        }
    }

    /// <summary>For both ways on the road: the line where cars stop, a barrier on each side, and fences along the rails, so that the way over them is the road.</summary>
    internal void Place(Region region, RailLine rail, Layout.Section s)
    {
        const double behind = .7, fence = 4.7;
        var (line, half) = (Meet.Road.Line, Meet.Road.HalfAt(Meet.At));
        // all of it stands on the strip of grass beside the road or the bed
        void Put(string name, Freeway by, double at, double off, double turn)
        {
            var (x, y) = by.Line.At(at, off);
            double share = Math.Clamp((Math.Abs(off) - by.HalfAt(at)) / Landscape.Verge, 0, 1);
            s.Pieces.Add(new(name, x, y, 0, ((int)Math.Round(turn) % 360 + 360) % 360) { Base = by.Z(at) + share * region.Edge(by, at, off) });
        }
        // the first place, from the middle outward, that is so far beside the other one
        static double Out(Curve on, double from, double off, int dir, Func<double, double, double> beside)
        {
            double at = from;
            while (on.At(at, off) is var (x, y) && beside(x, y) < 0 && Math.Abs(at - from) < 60) at += dir * .05;
            return at;
        }
        double PastBed(double x, double y) => rail.Line.Locate(x, y, out double at, out double off) ? Math.Abs(off) - rail.Bed.HalfAt(at) - behind : 1;
        double PastRoad(double x, double y) => line.Locate(x, y, out double at, out double off) ? Math.Abs(off) - Meet.Road.HalfAt(at) - 1 : 1;
        foreach (int d in new[] { -1, 1 })
        {
            int left = -d;                                                  // of those who come from there
            double stop = Meet.At + d * (Reach + Stop - .35), a = Math.Min(stop, stop + d * .35), b = Math.Max(stop, stop + d * .35);
            double inner = left * .12, outer = left * (half - FreewayShape.Edge - .1);
            s.Strips.Add(new("line", line, a, b, Math.Min(inner, outer), Math.Max(inner, outer), Math.Min(inner, outer), Math.Max(inner, outer)));
            foreach (int side in new[] { left, -left })
            {
                // as close to the road as their boxes allow: the barriers are short, and no car should fit between them
                double off = side * (half + (side == left ? .65 : .28)), at = Out(line, Meet.At, off, d, PastBed);
                Put(side == left ? "railsignal" : "railgate", Meet.Road, at, off, line.Degrees(at) + (d < 0 ? 270 : 90));
                Posts.Add(s.Pieces[^1]);
            }
        }
        foreach (int e in new[] { -1, 1 })                                  // of the rails
            foreach (int d in new[] { -1, 1 })
            {
                double off = e * (rail.Bed.HalfAt(Meet.S) + .25), at = Out(rail.Line, Meet.S, off, d, PastRoad) + d * fence;
                Put("railfence", rail.Bed, at, e * (rail.Bed.HalfAt(at) + .25), rail.Line.Degrees(at));
            }
    }
}
