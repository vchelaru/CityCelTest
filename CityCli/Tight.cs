using CarPhysics;
using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Traffic;
using Flat = System.Numerics.Vector2;

namespace CityCli;

/// <summary>How much room the real models leave a car in the middle of a road of one lane. Wares, pots and signs have no body that stops a car, and count here too.</summary>
sealed class Tight
{
    /// <summary>m that stay free on each side of a car, or people say that it can't get through.</summary>
    public const float Least = .35f;
    const float Low = .12f, High = 1.7f;                    // m over the ground, between which a car touches something
    const float Near = 14, Cell = 2, Step = .25f;            // m from the middle of the road that are looked at; a square of what is there; between two places of the car
    const double Inside = 3;                                // m at both ends of a road where a car already turns

    /// <summary>A place where a car has this many m left. Piece: what is closest there, "" when nothing is within reach. Into: the road that it turns into there, or null on the road itself.</summary>
    public sealed record Spot(Road Road, double U, float Left, string Piece, Flat At, string? Into)
    {
        public string Line(Plan hub) => FormattableString.Invariant($"  {(Left >= 2 ? "200 or more" : $"{Left * 100:0}")} at {hub.Name}.{Road.Name} at {U:0} of {Road.B - Road.A:0} ({At.X - hub.X:0},{At.Y - hub.Y:0}){(Into == null ? "" : $", around the corner into {Into}")}{(Piece != "" ? $": {Piece}" : Left == 0 ? ": no turn fits there" : "")}{(Left < Least ? "  TOO TIGHT" : "")}");
    }

    /// <summary>All narrow roads of a town, each with its tightest place first, and what has no model that could be measured.</summary>
    public sealed record Town(Plan Hub, List<(Road Road, List<Spot> Spots, string[] Missing)> Roads)
    {
        public static Town Of(Plan hub, Layout town, Shapes shapes)
        {
            var car = City.Car().Values;
            return new(hub, Tight.Roads(hub).Select(r =>
            {
                shapes.Missing.Clear();
                return (r, Worst(hub, town, r, shapes, car), shapes.Missing.ToArray());
            }).ToList());
        }

        public IEnumerable<string> Lines(string? section) => Roads.Where(r => section == null || r.Road.Section == section).Select(r => r.Spots[0].Line(Hub));

        /// <summary>What leaves less than a car needs, and models that aren't there to be measured.</summary>
        public IEnumerable<Mistake> Mistakes()
        {
            foreach (var (r, spots, missing) in Roads)
            {
                foreach (var s in spots.Where(s => s.Left < Least))
                    yield return new(r.Line, FormattableString.Invariant($"{(s.Piece == "" ? "a car finds no way" : $"a {s.Piece} leaves a car only {s.Left * 100:0} cm")}{(s.Into == null ? "" : $" around the corner into {s.Into}")} on {r.Name}, at {s.U:0} ({s.At.X - Hub.X:0},{s.At.Y - Hub.Y:0}) in {Hub.Name}, and it needs {Least * 100:0}: move it, or put something else there"));
                foreach (var name in missing) yield return new(r.Line, $"nobody knows how much room there is on {r.Name} in {Hub.Name}, because the model {name} isn't exported yet: \"shot\" and \"tight\" export it");
            }
        }
    }

    /// <summary>The tightest place of a road, and then all others with less room than a car needs, each thing once.</summary>
    public static List<Spot> Worst(Plan hub, Layout town, Road road, Shapes shapes, CarValues car)
    {
        var told = new List<Spot>();
        foreach (var s in Of(hub, town, road, shapes, car).OrderBy(s => s.Left))
            if (told.Count == 0 || s.Left < Least && !told.Exists(t => t.Piece == s.Piece && t.Into == s.Into && Flat.Distance(t.At, s.At) < 8)) told.Add(s);
        return told;
    }

    readonly Plan _hub;
    readonly CarValues _car;
    readonly Dictionary<(int, int), List<(Flat A, Flat B, string Piece)>> _cells = new();

    public static IEnumerable<Road> Roads(Plan hub) => hub.Roads.Where(r => r.Class == "narrow");

    Tight(Plan hub, Layout town, Road road, Shapes shapes, CarValues car)
    {
        (_hub, _car) = (hub, car);
        var line = Enumerable.Range(0, (int)(road.B - road.A) / 2 + 1).Select(i => road.At(road.A + i * 2, 0)).Append(road.At(road.B, 0)).ToArray();
        double Ground(double x, double y) => town.Relief?.At(x, y) ?? 0;
        foreach (var p in town.Pieces)
        {
            // a long wall can begin far from the road
            if (!shapes.Has(p.Name) && Distance(p.X - hub.X, p.Y - hub.Y) > Near) continue;
            var (half, middle) = shapes.Reach(p.Name);
            var (mx, my) = Piece.Rotate(middle.X, middle.Y, p.Turn);
            if (half == 0 || Distance(p.X - hub.X + mx, p.Y - hub.Y + my) > half + Near) continue;
            float up = (float)(p.Z + (p.Base is { } b ? b - Ground(p.X, p.Y) : 0));
            Flat Place(Vector3 c) => Piece.Rotate(c.X, c.Y, p.Turn) is var (x, y) ? new((float)(p.X - hub.X + x), (float)(p.Y - hub.Y + y)) : default;
            foreach (var (a, b2) in shapes.Between(p.Name, Low - up, High - up))
            {
                Flat from = Place(a), to = Place(b2);
                float length = Flat.Distance(from, to);
                int n = Math.Max((int)(length / Cell), 1);
                for (int i = 0; i < n; i++)
                {
                    Flat s = Flat.Lerp(from, to, i / (float)n), t = Flat.Lerp(from, to, (i + 1) / (float)n);
                    if (Distance((s.X + t.X) / 2, (s.Y + t.Y) / 2) > Near + Cell) continue;
                    var key = Key((s + t) / 2);
                    (_cells.TryGetValue(key, out var list) ? list : _cells[key] = new()).Add((s, t, p.Name));
                }
            }
        }
        double Distance(double x, double y) => line.Min(q => Math.Sqrt((q.X - x) * (q.X - x) + (q.Y - y) * (q.Y - y)));
    }

    static (int, int) Key(Flat p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));

    /// <summary>All places along a road, and for each way around a corner at its crossings the one with the least room, on the best line for it.</summary>
    public static List<Spot> Of(Plan hub, Layout town, Road road, Shapes shapes, CarValues car)
    {
        var tight = new Tight(hub, town, road, shapes, car);
        var found = new List<Spot>();
        for (double u = road.A + Inside; u <= road.B - Inside; u += Step)
        {
            var (left, piece) = tight.Room(road.At(u, 0), road.Way(u));
            found.Add(new(road, u, left, piece, World(road.At(u, 0)), null));
        }
        foreach (var c in new Crossings(hub)[road])
            foreach (int way in new[] { 1, -1 })
            {
                if (way > 0 ? c.U < road.A + 5 : c.U > road.B - 5) continue;                       // the road doesn't come from there
                foreach (int to in new[] { 1, -1 })
                {
                    if (to > 0 ? c.V > c.Other.B - 5 : c.V < c.Other.A + 5) continue;
                    Spot? best = null;
                    foreach (double radius in new[] { 4.0, 3.2, 5, 6 })
                        foreach (double early in new[] { 0, 1, 2, 3 })
                            if (Mouth.Way(road, c.U, way, c.Other, c.V, to, radius, early) is { } line && tight.Along(road, line, c.Other.Name) is { } spot && spot.Left > (best?.Left ?? -1)) best = spot;
                    found.Add(best ?? new(road, c.U, 0, "", World(road.At(c.U, 0)), c.Other.Name));
                }
            }
        return found;
        Flat World((double X, double Y) p) => new((float)(p.X + hub.X), (float)(p.Y + hub.Y));
    }

    Spot? Along(Road road, List<Flat> line, string into)
    {
        Spot? least = null;
        for (int i = 2; i + 2 < line.Count; i++)
        {
            var way = Flat.Normalize(line[i + 2] - line[i - 2]);
            var (left, piece) = Room((line[i].X, line[i].Y), (way.X, way.Y));
            if (left < (least?.Left ?? float.MaxValue)) least = new(road, road.Locate(line[i].X, line[i].Y, out double u, out _) ? u : 0, left, piece, new((float)(line[i].X + _hub.X), (float)(line[i].Y + _hub.Y)), into);
        }
        return least;
    }

    /// <summary>m from the body of a car that stands there to what is closest, up to 2.</summary>
    (float Left, string Piece) Room((double X, double Y) at, (double X, double Y) way)
    {
        Flat p = new((float)at.X, (float)at.Y), ahead = new((float)way.X, (float)way.Y);
        float length = _car.Length / 2, half = _car.Width / 2;
        var (least, piece) = (2f, "");
        var (x, y) = Key(p);
        int reach = (int)((length + 2 + Cell) / Cell) + 1;
        for (int i = x - reach; i <= x + reach; i++)
            for (int k = y - reach; k <= y + reach; k++)
                if (_cells.TryGetValue((i, k), out var list))
                    foreach (var s in list)
                        if (Distance(Seen(s.A), Seen(s.B), length, half) is var d && d < least) (least, piece) = (d, s.Piece);
        return (least, piece);
        Flat Seen(Flat q) => q - p is var d ? new(Flat.Dot(d, ahead), d.Y * ahead.X - d.X * ahead.Y) : default;
    }

    /// <summary>From a line to a box around 0,0. 0 when they touch.</summary>
    static float Distance(Flat a, Flat b, float x, float y)
    {
        var d = b - a;
        // the part of the line that is inside
        float from = 0, to = 1;
        bool Cut(float at, float goes, float half)
        {
            if (MathF.Abs(goes) < 1e-9f) return MathF.Abs(at) <= half;
            float s = (-half - at) / goes, t = (half - at) / goes;
            (from, to) = (MathF.Max(from, MathF.Min(s, t)), MathF.Min(to, MathF.Max(s, t)));
            return from <= to;
        }
        if (Cut(a.X, d.X, x) && Cut(a.Y, d.Y, y)) return 0;
        float Box(Flat p) => new Flat(MathF.Max(MathF.Abs(p.X) - x, 0), MathF.Max(MathF.Abs(p.Y) - y, 0)).Length();
        float least = MathF.Min(Box(a), Box(b));
        foreach (var c in new Flat[] { new(x, y), new(x, -y), new(-x, y), new(-x, -y) })
            least = MathF.Min(least, Flat.Distance(c, a + d * Math.Clamp(Flat.Dot(c - a, d) / MathF.Max(d.LengthSquared(), 1e-9f), 0, 1)));
        return least;
    }
}
