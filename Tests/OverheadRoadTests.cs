using System.Numerics;
using System.Text.RegularExpressions;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

/// <summary>An elevated road along an avenue of a level town: once straight, and once with bends that cross another avenue.</summary>
public class OverheadRoadTests
{
    static string Text(string avenue, string deck) => $"""
        hub Alpha A at 0,0 seed=4
        road Showa avenue {avenue}
        road Chuo avenue 0,-110 -> 0,110
        road Nishi main -260,-110 -> -260,110
        road Higashi main 260,-110 -> 260,110
        road Kita street -260,110 -> 260,110
        road Minami street -260,-110 -> 260,-110
        road Naka street -110,-110 -> -110,110
        deck Kosoku 8.4 {deck}
        area shopping -260,-110 -> 260,110
        """;

    sealed class Town
    {
        public readonly Region Region;
        public readonly World Ground;
        public Layout Hub => Region.Hubs[0];
        public Deck Deck => Hub.Decks[0];
        public Road Avenue => Region.Plan.Hubs[0].Roads.First(r => r.Name == "Showa");
        public Town(string avenue, string deck) => Ground = new(Region = RegionBuilder.Build(RegionPlan.Parse(Text(avenue, deck))));
    }

    static readonly Dictionary<string, Lazy<Town>> Towns = new()
    {
        ["straight"] = new(() => new("-260,0 -> 260,0", "-254,52,0 -> -215,48,3 -> -165,14,7.5 -> -125,0,7.6 -> 0,0,7.6 -> 125,0,7.6 -> 165,14,7.5 -> 215,48,3 -> 254,52,0")),
        ["bent"] = new(() => new("-260,0 -> 0,0 -> 120,8 -> 260,40", "-254,52,0 -> -215,48,3 -> -165,14,7.5 -> -125,0,7.6 -> 0,0,7.6 -> 120,8,7.6 -> 150,20,7.5 -> 200,60,3.6 -> 254,66,0")),
    };
    static readonly string Straight = Text("-260,0 -> 260,0", "-254,52,0 -> -215,48,3 -> -165,14,7.5 -> -125,0,7.6 -> 0,0,7.6 -> 125,0,7.6 -> 165,14,7.5 -> 215,48,3 -> 254,52,0");
    static Town Of(string name) => Towns[name].Value;
    static readonly CarValues Kei = TinyTown.Read("kei");

    [Fact]
    public void It_is_drawn_on_a_level_town()
    {
        var town = Of("straight").Hub;
        Assert.Null(town.Relief);
        var works = Works.In(Of("straight").Region).Single();
        Assert.Contains(works.Faces, f => f.Color == "road" && f.A.Z > 7.5f);
        // a frame reaches from the ground to the deck
        var frame = town.Piers.First(p => p.Frame);
        foreach (var leg in frame.Legs) Assert.Contains(works.Faces, f => leg.Grow(.01).Contains(f.A.X + works.At.X, f.A.Y + works.At.Y) && f.A.Z < 0 && f.C.Z > 4.5f);
    }

    /// <summary>A face is drawn from its front only. What stands on the deck between the lanes and its outer edge, the curb and the inside of the wall, is seen from the lanes.</summary>
    [Theory]
    [InlineData("straight")]
    [InlineData("bent")]
    public void The_walls_of_the_deck_show_their_front_to_those_who_drive_on_it(string name)
    {
        var deck = Of(name).Deck;
        var works = Works.In(Of(name).Region).Single();
        var sides = new HashSet<int>();
        foreach (var f in works.Faces)
        {
            var (ux, uy, uz) = (f.C.X - f.A.X, f.C.Y - f.A.Y, f.C.Z - f.A.Z);
            var (vx, vy, vz) = (f.D.X - f.B.X, f.D.Y - f.B.Y, f.D.Z - f.B.Z);
            var (nx, ny, nz) = (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx);
            if (Math.Abs(nz) > .1 * Math.Sqrt(nx * nx + ny * ny + nz * nz)) continue;                  // not upright
            double x = (f.A.X + f.B.X + f.C.X + f.D.X) / 4 + works.At.X, y = (f.A.Y + f.B.Y + f.C.Y + f.D.Y) / 4 + works.At.Y, z = (f.A.Z + f.B.Z + f.C.Z + f.D.Z) / 4;
            if (!deck.Line.Locate(x, y, out double s, out double off) || Math.Abs(off) < 1 || Math.Abs(off) > deck.Edge - .01 || z < deck.At(s).Z) continue;
            var (ex, ey) = deck.Line.At(s);
            Assert.True(nx * (ex - x) + ny * (ey - y) > 0, $"the {f.Color} at {s:0}, {off:0.00} beside the middle, turns its back to the lanes");
            sides.Add(Math.Sign(off));
        }
        Assert.Equal(2, sides.Count);
    }

    [Theory]
    [InlineData("straight")]
    [InlineData("bent")]
    public void A_column_stands_every_22_to_34_m_and_none_in_a_lane(string name)
    {
        var (town, deck) = (Of(name).Hub, Of(name).Deck);
        var at = town.Piers.Select(p => deck.Line.Locate(p.X, p.Y, out double s, out _) ? s : double.NaN).ToList();
        for (double s = 0; s < deck.Line.Length; s++)
            if (deck.At(s).Z > Deck.Open + .1) Assert.True(at.Min(a => Math.Abs(a - s)) <= 34, $"nothing carries the deck near {s:0}");
        Assert.All(at.Zip(at.Skip(1)), p => Assert.InRange(p.Second - p.First, 21.9, 34.1));

        var ground = new GroundMap(town);
        Assert.True(town.Piers.Count(p => p.Frame) >= 6);
        foreach (var p in town.Piers)
            foreach (var leg in p.Legs)
            {
                Assert.DoesNotContain(leg.Corners.Append(leg.ToLand((leg.Box.X0 + leg.Box.X1) / 2, (leg.Box.Y0 + leg.Box.Y1) / 2)), c => ground.IsRoad(c.X, c.Y));
                if (p.Frame) Assert.All(leg.Corners, c => Assert.True(ground.IsWalk(c.X, c.Y)));
                Assert.DoesNotContain(town.Pieces, q => q.Solids().Any(o => o.Overlaps(leg)));
                Assert.DoesNotContain(town.Pieces, q => Catalog.Kind(q.Name) == "tree" && leg.Grow(2).Contains(q.X, q.Y));
            }
    }

    /// <summary>Drives a car through points at 40 km/h. The most it was beside and above or below them, whether it touches something solid, and whether it arrives.</summary>
    internal static (float Off, float High, bool Hits, bool Arrives) Drive(IWorld world, List<Vector3> p, float speed = 40 / 3.6f)
    {
        const float step = 1 / 60f;
        var car = new Car(Kei, world, TinyTown.Rules);
        car.Place(new(p[0].X, p[0].Y), MathF.Atan2(p[1].Y - p[0].Y, p[1].X - p[0].X), p[0].Z);
        float off = 0, high = 0;
        bool hits = false;
        int at = 1;
        for (float time = 0; time < 20 + p.Count * 3 / speed * 1.5f; time += step)
        {
            var here = car.State.InWorld;
            while (at < p.Count && Vector2.Dot(new Vector2(p[at].X, p[at].Y) - here, new(p[at].X - p[at - 1].X, p[at].Y - p[at - 1].Y)) < 0) at++;
            if (at >= p.Count) return (off, high, hits, true);
            Vector2 a = new(p[at - 1].X, p[at - 1].Y), b = new(p[at].X, p[at].Y), along = Vector2.Normalize(b - a);
            off = Math.Max(off, MathF.Abs(along.X * (here.Y - a.Y) - along.Y * (here.X - a.X)));
            high = Math.Max(high, MathF.Abs(car.State.Height - (p[at - 1].Z + (p[at].Z - p[at - 1].Z) * Vector2.Dot(here - a, along) / Vector2.Distance(a, b))));
            hits |= car.Scrape != null;
            var ahead = p[Math.Min(at + 2, p.Count - 1)];
            float turn = MathF.IEEERemainder(MathF.Atan2(ahead.Y - here.Y, ahead.X - here.X) - car.State.Heading, MathF.Tau);
            car.Advance(new(Math.Clamp((speed - car.State.Speed) * 2, -1, 1), Math.Clamp(turn * 3, -1, 1)), step);
        }
        return (off, high, hits, false);
    }

    static List<Vector3> Points(double from, double to, Func<double, (double X, double Y)> at, Func<double, double> height) =>
        Enumerable.Range(0, (int)(Math.Abs(to - from) / 3)).Select(i => from + Math.Sign(to - from) * i * 3).Select(s => at(s) is var (x, y) ? new Vector3((float)x, (float)y, (float)height(s)) : default).ToList();

    [Theory]
    [InlineData("straight")]
    [InlineData("bent")]
    public void A_car_drives_over_it_and_below_it_without_hitting_anything(string name)
    {
        var town = Of(name);
        var (deck, avenue) = (town.Deck, town.Avenue);
        double length = deck.Line.Length;
        void Smooth(string what, List<Vector3> way)
        {
            var (off, high, hits, arrives) = Drive(town.Ground, way);
            Assert.True(arrives && off < 1 && high < .12f && !hits, $"{what}: {off:0.00} m beside its lane, {high:0.00} m above or below it, {(hits ? "hits something" : "hits nothing")}, {(arrives ? "arrives" : "doesn't arrive")}");
        }
        foreach (int way in new[] { 1, -1 })
        {
            Smooth($"over it {way}", Points(way > 0 ? 3 : length - 3, way > 0 ? length - 3 : 3, s => deck.Line.At(s, way * 2.1), s => deck.At(s).Z));
            // the lane beside the curb is the closest to the columns
            foreach (double lane in new[] { 1.8, 8.8 }) Smooth($"below it {way}, {lane} m from the middle", Points(way > 0 ? avenue.A + 15 : avenue.B - 15, way > 0 ? avenue.B - 15 : avenue.A + 15, u => avenue.At(u, way * lane), _ => 0));
        }
    }

    [Theory]
    [InlineData("straight")]
    [InlineData("bent")]
    public void A_car_on_the_sidewalk_is_stopped_by_a_column(string name)
    {
        var town = Of(name);
        int hit = 0;
        foreach (var pier in town.Hub.Piers.Where(p => p.Frame))
            foreach (double across in new[] { -pier.Right, pier.Left })
            {
                var (sin, cos) = Math.SinCos(pier.Degrees * Math.PI / 180);
                Vector2 way = new((float)cos, (float)sin), column = new((float)(pier.X - sin * across), (float)(pier.Y + cos * across));
                var path = Plot.At(new(-7, across - 1, -1, across + 1), pier.X, pier.Y, pier.Degrees);
                if (town.Hub.Pieces.Any(p => p.Solids().Any(s => s.Overlaps(path)))) continue;       // a tree or a traffic light comes first
                var car = new Car(Kei, town.Ground, TinyTown.Rules);
                car.Place(column - way * 5, (float)(pier.Degrees * Math.PI / 180), GroundMap.Curb);
                float nearest = 5;
                bool hits = false;
                for (int i = 0; i < 120; i++)
                {
                    car.Advance(new(1, 0), 1 / 60.0);
                    nearest = Math.Min(nearest, Vector2.Distance(car.State.InWorld, column));
                    hits |= car.Scrape != null;
                }
                Assert.True(hits && nearest is > 1.6f and < 3.5f, $"the car came as close as {nearest:0.0} m to the middle of the column at {column} and {(hits ? "hit" : "didn't hit")} it");
                hit++;
            }
        Assert.InRange(hit, 6, 100);
    }

    /// <summary>The first meters of its ramps are as low as the road that they leave, and the lanes there are where a car stands.</summary>
    [Theory]
    [InlineData("straight")]
    [InlineData("bent")]
    public void Its_lanes_lie_on_the_road_from_one_end_to_the_other(string name)
    {
        var town = Of(name);
        Assert.Empty(CityChecks.Uneven(town.Region, new RoadMap(town.Region), town.Ground).Select(m => m.Message));
    }

    /// <summary>The way over it lies right above the lanes of the avenue, and some of the lights there are red when it comes.</summary>
    [Fact]
    public void The_driver_on_it_does_not_stop_for_the_lights_below()
    {
        var town = Of("straight");
        var (x, y) = town.Deck.Line.At(60, 2.1);
        var way = town.Deck.Line.Way(60);
        var traffic = Regex.Replace(Recording.Read("traffic.txt"), @"(?m)^(cars|\w+_each)(\s+)\S+", m => $"{m.Groups[1]}{m.Groups[2]}{(m.Groups[1].Value == "cars" ? 1 : 0)}");
        string folder = Path.Combine(Path.GetTempPath(), $"drive_{Guid.NewGuid():N}");
        try
        {
            using var run = new DriveRun(folder, _ => town.Ground);
            run.Begin([("handling.txt", Recording.Read("handling.txt")), ("cars/kei.txt", Recording.Read("cars", "kei.txt"))], [("city.txt", Straight)],
                Things.InGame(new(5000, 5000), 0, TrafficSettings.Parse(traffic)), traffic, new((float)x, (float)y), MathF.Atan2((float)way.Y, (float)way.X), _ => (float)town.Deck.At(60).Z);
            var driver = new Driver(new RoadMap(town.Region), run.Traffic, new(260, 90), 50 / 3.6f, run.Car);
            float slowest = 99;
            while (run.Car.Latest.InWorld.X < 150 && run.Steps.Count < 120 * 90)
            {
                run.Go(driver.Next(run.Car));
                if (run.Car.Latest.InWorld.X > -120) slowest = Math.Min(slowest, run.Car.Latest.Speed * 3.6f);
            }
            Assert.InRange(run.Car.Latest.Height, 7, 8);
            Assert.InRange(slowest, 40, 55);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void An_avenue_that_bends_may_cross_another_one_at_an_angle_and_none_may_run_beside_it()
    {
        static string Wrong(string more) => Record.Exception(() => CityBuilder.Build(Plan.Parse($"hub A あ at 0,0\nroad Showa avenue -160,0 -> 160,0\nroad Chuo avenue {more}\n")))?.Message ?? "";
        Assert.Empty(Wrong("-20,-150 -> 0,0 -> 10,150"));
        Assert.Empty(Wrong("-110,-120 -> 0,0 -> 130,110"));
        Assert.Contains("runs too close beside Showa", Wrong("-20,-150 -> 0,0 -> 30,60 -> 90,60 -> 160,28"));
    }
}
