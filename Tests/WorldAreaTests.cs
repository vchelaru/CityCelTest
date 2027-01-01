using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The collision world in areas, of which only those around the car have to be there.</summary>
public class WorldAreaTests
{
    static readonly Playground Pad = new(Playground.InCity);
    static readonly Countryside Valley = new(Countryside.InCity);
    static readonly Region Region = Valley.AddTo(Pad.AddTo(RegionTests.Copy()));
    static readonly WorldArea[] Areas = WorldArea.In(Region, Pad, Valley).ToArray();

    [Fact]
    public void A_spot_feels_the_same_when_only_the_areas_that_reach_it_are_there()
    {
        var all = new World(Areas);
        var random = new Random(3);
        int pushed = 0;
        for (int n = 0; n < 15000; n++)
        {
            // mostly around the ends of the towns, where areas meet
            var e = Region.Hubs[n % Region.Hubs.Count].Bounds.Grow(random.NextSingle() * 14);
            var p = new Vector2((float)(e.X0 + (e.X1 - e.X0) * random.NextDouble()), (float)(e.Y0 + (e.Y1 - e.Y0) * random.NextDouble()));
            if (n % 4 != 0) p = random.Next(2) == 0 ? p with { X = (float)(random.Next(2) == 0 ? e.X0 : e.X1) } : p with { Y = (float)(random.Next(2) == 0 ? e.Y0 : e.Y1) };
            var few = new World(Areas.Where(a => a.Reach.Contains(p.X, p.Y)));
            float height = random.NextSingle() * (n % 3 == 0 ? 14 : 1);
            var push = all.PushOut(p, .85f, height);
            if (push != Vector2.Zero) pushed++;
            Assert.Equal(all.GroundAt(p, height), few.GroundAt(p, height));
            Assert.Equal(push, few.PushOut(p, .85f, height));
        }
        Assert.InRange(pushed, 250, 15000);
    }

    /// <summary>
    /// A player's headlights left the side wall of a house dark (mark 103). The light ended at the box that stops a car, which reaches .9 m beside the walls for the
    /// block wall of the garden, and that wall ends 1.85 m behind the front.
    /// </summary>
    [Fact]
    public void Headlights_reach_the_side_of_a_house_behind_the_end_of_its_garden_wall()
    {
        var world = new World(Areas);
        // from 6 m beside the wall of a house, straight at it, so far behind its front
        float Free(Piece house, double behind)
        {
            var place = Plot.At(default, house.X, house.Y, house.Turn);
            var (x, y) = place.ToLand(Catalog.Width(house.Name) / 2 + 6, behind);
            var lamp = new Vector2((float)x, (float)y);
            float heading = MathF.Atan2(-(float)place.Sin, -(float)place.Cos);
            var shade = new HeadlightShade();
            shade.Begin(lamp, heading);
            world.Shade(shade, lamp, world.GroundAt(lamp, 50).Height + .66f, new(MathF.Cos(heading), MathF.Sin(heading)), 20);
            return shade.Free[HeadlightShade.Columns / 2] - HeadlightShade.Behind;
        }
        // most houses of a row have a neighbor or a hedge closer than that
        var houses = Region.All.SelectMany(l => l.Pieces).Where(p => Catalog.Kind(p.Name) == "house").ToArray();
        Assert.Contains(houses, h => Free(h, 4) is > 5.95f and < 6.05f);            // the wall of the house
        Assert.Contains(houses, h => Free(h, 0) is > 5.06f and < 5.16f);            // the wall of its garden
        Assert.DoesNotContain(houses, h => Free(h, 4) is > 5.06f and < 5.16f);      // and that one ends
    }
}
