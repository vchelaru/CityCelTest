using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;

/// <summary>The trains of rail_world.txt as the car meets them: solid where they are drawn, and with the crossings of the towns shut for them. One of them is a long freight train.</summary>
public class RailTrainsTests
{
    static string Text(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Tests", file));
    static readonly Lazy<Region> World = new(() => PlanCheck.Run(Text("rail_world.txt"), null, out var region, land: new Landscape(new Land(Text("rail_world_land.txt")))) is { Count: 0 } ? region! : throw new InvalidOperationException());
    static RailLine Loop => World.Value.Rails.Single();
    static RailTimes Times => Loop.Times!;

    /// <summary>At four places of the line, for as long as a train and the next one take to pass there.</summary>
    [Fact]
    public void Every_car_near_the_player_is_solid_where_it_is_drawn()
    {
        var things = new Movables([.. TrainBodies.For([World.Value.Plan])], Things.Kinds);
        var bodies = new TrainBodies(things);
        bodies.Use(World.Value);
        int met = 0, most = 0;
        // open land, a grade, a double part and a town
        foreach (double s in new[] { Loop.Length * .1, Loop.Length * .35, (Loop.Doubles[1].From + Loop.Doubles[1].To) / 2, (Loop.Towns[1].From + Loop.Towns[1].To) / 2 })
        {
            var (x, y, _) = Loop.At(s, 0);
            for (double t = 0; t < Times.Period; t += 1.7)
            {
                bodies.Move(t, x, y);
                var near = Enumerable.Range(0, Times.Trains.Count).SelectMany(n => Times.Trains[n].Kind.Cars.Select((c, i) => (Car: c, At: Times.Car(n, i, t)))).Where(c => Math.Abs(c.At.X - x) + Math.Abs(c.At.Y - y) < 40).ToList();
                var solid = Enumerable.Range(0, things.Count).Where(i => things.Kind(i) != TrainBodies.Barrier && things.Place(i, default).At.Z > -100).ToList();
                foreach (var (car, at) in near)
                {
                    var middle = new Vector3((float)at.X, (float)at.Y, (float)(at.Z + Railway.Stands));
                    int body = Assert.Single(solid, i => Vector3.Distance(things.Place(i, default).At, middle) < .05f);
                    Assert.InRange(things.Kind(body).Solid.Corners.Max(p => p.X) * 2, 2 * car.Half - 1, 2 * car.Half);
                    // its nose, at -X, looks along the rails, up a climb too
                    var nose = Vector3.Transform(-Vector3.UnitX, things.Place(body, default).Turn);
                    Assert.True(Vector3.Distance(nose, new((float)at.WayX, (float)at.WayY, (float)at.WayZ)) < .001f, $"{nose} for {at}");
                }
                met += near.Count;
                most = Math.Max(most, near.Count);
            }
        }
        Assert.True(met > 50 && most >= 4, $"{met} cars, {most} at once");
    }

    /// <summary>Beside the line, while trains pass, and with the crossings of a town around the car.</summary>
    [Fact]
    public void A_step_with_trains_near_leaves_nothing_for_the_collector()
    {
        var bodies = new TrainBodies(new Movables([.. TrainBodies.For([World.Value.Plan])], Things.Kinds));
        bodies.Use(World.Value);
        foreach (double s in new[] { Loop.Length * .1, (Loop.Towns[1].From + Loop.Towns[1].To) / 2 })
        {
            var (x, y, _) = Loop.At(s, 0);
            void Round() { for (double t = 0; t < Times.Period; t += .9) bodies.Move(t, x, y); }
            Round();
            long before = GC.GetAllocatedBytesForCurrentThread();
            Round();
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }

    [Fact]
    public void A_towns_crossings_are_shut_while_a_train_of_the_line_is_on_them_and_open_between()
    {
        int seen = 0;
        foreach (var town in Loop.Towns)
        {
            var (way, hub) = (World.Value.Hubs[town.Hub].Railways[0], World.Value.Plan.Hubs[town.Hub]);
            Assert.NotNull(way.Through);
            for (int c = 0; c < way.Crossings.Count; c++)
            {
                var (x, y) = way.Line.At(way.Crossings[c].V, 0);
                double down = -1, open = 0;                          // since when it is down
                for (double t = -30; t < Times.Period; t += .5)
                {
                    var now = way.Warns.At(c, t);
                    if (now.Down < 1) down = -1; else if (down < 0) down = t;
                    if (now == default) open += .5;
                    bool on = Enumerable.Range(0, Times.Trains.Count).Any(n => Times.Trains[n].Kind.Cars.Select((k, i) => (k.Half, At: Times.Car(n, i, t))).Any(k => Math.Sqrt(Math.Pow(k.At.X - x - hub.X, 2) + Math.Pow(k.At.Y - y - hub.Y, 2)) < k.Half + 2));
                    if (!on || t < 0) continue;
                    seen++;
                    Assert.True(now.Down == 1 && now.Lit > 0, $"{hub.Name}, crossing {c} at {t:0.0} s: {now}");
                }
                Assert.InRange(open / Times.Period, .4, .99);
            }
        }
        Assert.True(seen > 100);
    }

    /// <summary>The town's own train would meet them on the same rails.</summary>
    [Fact]
    public void A_town_on_the_line_has_no_train_of_its_own()
    {
        var things = new Movables([.. TrainBodies.For([World.Value.Plan])], Things.Kinds);
        var bodies = new TrainBodies(things);
        bodies.Use(World.Value);
        var (way, hub) = (World.Value.Hubs[0].Railways[0], World.Value.Plan.Hubs[0]);
        for (double t = 0; t < 2 * way.Times.Period; t += 3)
        {
            if (way.Times.Car(0, t) is not { } own) continue;
            var (x, y) = (own.X + hub.X, own.Y + hub.Y);
            bodies.Move(t, x, y);
            foreach (int i in Enumerable.Range(0, things.Count).Where(i => things.Kind(i) != TrainBodies.Barrier && things.Place(i, default).At is { Z: > -100 } at && Math.Abs(at.X - x) + Math.Abs(at.Y - y) < 1))
                Assert.Contains(Enumerable.Range(0, Times.Trains.Count).SelectMany(n => Times.Trains[n].Kind.Cars.Select((_, k) => Times.Car(n, k, t))), c => Math.Abs(c.X - x) + Math.Abs(c.Y - y) < 1.5);
        }
    }

    /// <summary>Land trains stand on the town's own rails.</summary>
    [Fact]
    public void The_line_keeps_to_the_rails_of_a_town()
    {
        foreach (var t in Loop.Towns)
        {
            var (way, hub) = (World.Value.Hubs[t.Hub].Railways[0], World.Value.Plan.Hubs[t.Hub]);
            for (double s = t.From + 1; s < t.To - 1; s += 3)
            {
                var (x, y) = Loop.Line.At(s);
                Assert.True(way.Line.Locate(x - hub.X, y - hub.Y, out _, out double off) && Math.Abs(off) < .05, $"{off:0.00} m beside them at {s:0} m");
            }
        }
    }
}
