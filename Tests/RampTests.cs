using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>
/// Ramps on the town of ramp_town.txt: Nobori leaves the side of the main road Iriguchi and joins the road overhead, Kosoku, beside its traffic, and Kudari leaves
/// that one and comes down beside the avenue Showa. Nothing crosses anything at either end.
/// </summary>
public class RampTests
{
    internal sealed class Town
    {
        public readonly Region Region = RegionBuilder.Build(RegionPlan.Parse(Text));
        public readonly World Ground;
        public Layout Hub => Region.Hubs[0];
        public Deck Kosoku => Hub.Decks.First(d => d.Name == "Kosoku");
        public Ramp Up => Hub.Ramps.First(r => r.Deck.Name == "Nobori");
        public Ramp Down => Hub.Ramps.First(r => r.Deck.Name == "Kudari");
        public Town() => Ground = new(Region);
    }
    internal static readonly string Text = Recording.Read("ramp_town.txt");
    static readonly Lazy<Town> Made = new(() => new());
    internal static Town Rampu => Made.Value;
    static readonly CarValues Kei = TinyTown.Read("kei");

    [Fact]
    public void A_ramp_lies_beside_the_road_that_it_leaves_and_beside_the_one_that_it_joins()
    {
        var (up, down, deck) = (Rampu.Up.Deck, Rampu.Down.Deck, Rampu.Kosoku);
        // 40 m beside the north side of Iriguchi, on the ground, and then 40 m beside the left side of the deck, at its height
        for (double s = 0; s <= Ramp.Lane; s += 5)
        {
            var (a, b) = (up.Line.At(s), up.Line.At(up.Line.Length - s));
            Assert.True(Math.Abs(a.X - (-230 + s)) < .05 && Math.Abs(a.Y - (6 + Deck.Parapet + Ramp.Half)) < .05 && Math.Abs(up.At(s).Z) < .01, $"{s} m after its beginning the ramp is at {a.X:0.00},{a.Y:0.00}, {up.At(s).Z:0.00} m high");
            Assert.True(deck.Line.Locate(b.X, b.Y, out double at, out double off) && Math.Abs(off - (deck.Half + Deck.Parapet + Ramp.Half)) < .05 && Math.Abs(at - (340 - s)) < .1, $"{s} m before its end the ramp is {off:0.00} m beside the deck, at {at:0.0}");
            Assert.Equal(deck.At(at).Z, up.At(up.Line.Length - s).Z, 2);
        }
        Assert.Equal(2, Rampu.Hub.Ramps.Count);
        Assert.Equal(("Kosoku", 370, 1), down.Name == "Kudari" ? Rampu.Down.From : default);
        Assert.Equal(("Showa", -300, -1), Rampu.Down.To);
        // a car can take both: no steeper than 1 in 8, and no bend tighter than 25 m
        foreach (var r in new[] { up, down })
        {
            Assert.True(Enumerable.Range(0, (int)r.Line.Length).Max(s => Math.Abs(r.At(s).Slope)) <= Ramp.Steepest);
            Assert.True(r.Line.Tightest().Radius >= Ramp.Tightest);
        }
    }

    /// <summary>The way of a car that changes from one line to another over some meters.</summary>
    static IEnumerable<Vector3> Change(Func<double, (double X, double Y, double Z)> from, Func<double, (double X, double Y, double Z)> to, double length)
    {
        for (double t = 0; t < length; t += 3)
        {
            double f = t / length, mix = f * f * (3 - 2 * f);
            var (a, b) = (from(t), to(t));
            yield return new((float)(a.X + (b.X - a.X) * mix), (float)(a.Y + (b.Y - a.Y) * mix), (float)(a.Z + (b.Z - a.Z) * mix));
        }
    }

    /// <summary>From the outer lane of Iriguchi up Nobori, along the deck, down Kudari and into the outer lane of Showa.</summary>
    internal static List<Vector3> Way(Town town)
    {
        var (up, down, deck) = (town.Up.Deck, town.Down.Deck, town.Kosoku);
        (double, double, double) On(Deck d, double s, double off = 0) => d.Line.At(s, off) is var (x, y) ? (x, y, d.At(s).Z) : default;
        var way = new List<Vector3>();
        for (double x = -290; x < -230; x += 3) way.Add(new((float)x, 4.4f, 0));
        way.AddRange(Change(t => (-230 + t, 4.4, 0), t => On(up, t), Ramp.Lane));
        for (double s = Ramp.Lane; s < up.Line.Length - Ramp.Lane; s += 3) way.Add(On(up, s) is var (x, y, z) ? new((float)x, (float)y, (float)z) : default);
        way.AddRange(Change(t => On(up, up.Line.Length - Ramp.Lane + t), t => On(deck, 300 + t, 2.1), Ramp.Lane));
        for (double s = 340; s < 370; s += 3) way.Add(On(deck, s, 2.1) is var (x, y, z) ? new((float)x, (float)y, (float)z) : default);
        way.AddRange(Change(t => On(deck, 370 + t, 2.1), t => On(down, t), Ramp.Lane));
        for (double s = Ramp.Lane; s < down.Line.Length - Ramp.Lane; s += 3) way.Add(On(down, s) is var (x, y, z) ? new((float)x, (float)y, (float)z) : default);
        way.AddRange(Change(t => On(down, down.Line.Length - Ramp.Lane + t), t => (-260 - t, 380 - 8.7, 0), Ramp.Lane));
        for (double x = -300; x > -340; x -= 3) way.Add(new((float)x, 380 - 8.7f, 0));
        return way;
    }

    [Fact]
    public void A_car_drives_up_one_ramp_and_down_the_other_at_60_without_touching_anything()
    {
        var (off, high, hits, arrives) = OverheadRoadTests.Drive(Rampu.Ground, Way(Rampu), 60 / 3.6f);
        Assert.True(arrives && off < 1 && high < .12f && !hits, $"{off:0.00} m beside its way, {high:0.00} m above or below it, {(hits ? "hits something" : "hits nothing")}, {(arrives ? "arrives" : "doesn't arrive")}");
    }

    /// <summary>Where the two lie side by side there is one road: no wall, and the wall of each begins where they part.</summary>
    [Fact]
    public void No_wall_stands_between_a_ramp_and_the_road_beside_it()
    {
        var works = Works.In(Rampu.Region).First();
        var (up, deck) = (Rampu.Up.Deck, Rampu.Kosoku);
        // upright faces over the line between the two, seen along the deck
        int Walls(double from, double to) => works.Faces.Count(f => f.Color == "concrete" && Math.Abs(f.A.Z - f.C.Z) > .5f && new[] { f.A, f.C }.All(p =>
            deck.Line.Locate(p.X + works.At.X, p.Y + works.At.Y, out double s, out double off) && s > from && s < to && off > deck.Half - .1 && off < deck.Edge + .1 && p.Z > deck.At(s).Z - .1));
        Assert.Equal(0, Walls(302, 338));
        Assert.True(Walls(250, 290) > 10);
        // and the road is whole from the middle of the deck to the far edge of the ramp
        for (double off = 0; off < deck.Edge + 2 * Ramp.Half - .1; off += .5)
            Assert.Contains(works.Faces, f => f.Color == "road" && deck.Line.At(320, off) is var (x, y) && Inside(f, new((float)(x - works.At.X), (float)(y - works.At.Y))));
        static bool Inside(Playground.Face f, Vector2 p)
        {
            Vector2[] c = [new(f.A.X, f.A.Y), new(f.B.X, f.B.Y), new(f.C.X, f.C.Y), new(f.D.X, f.D.Y)];
            return Enumerable.Range(0, 4).All(i => (c[(i + 1) % 4].X - c[i].X) * (p.Y - c[i].Y) - (c[(i + 1) % 4].Y - c[i].Y) * (p.X - c[i].X) >= -1e-3f) || Enumerable.Range(0, 4).All(i => (c[(i + 1) % 4].X - c[i].X) * (p.Y - c[i].Y) - (c[(i + 1) % 4].Y - c[i].Y) * (p.X - c[i].X) <= 1e-3f);
        }
    }
}
