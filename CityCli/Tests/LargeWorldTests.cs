using CarPhysics;
using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCli.Tests;

public class LargeWorldTests
{
    static readonly Playground Ramps = new(new Flat(-80, 864));
    static readonly Countryside Valley = new(new Flat(370, 850));

    /// <summary>The small level plan that never changes, once or as two regions.</summary>
    static CitySource Level(params Flat[] at) => new([("city.txt", File.ReadAllText(Path.Combine(Folder.Real, "Tests", "plan.txt"))), .. CityFiles.CityTexts().Where(x => x.Name.StartsWith("buildings/"))], Ramps, Valley, at);

    /// <summary>
    /// A drive over two regions with traffic, faster than any car, and a jump back. slow: the areas get on only while the car stands and waits for them, so that they come as late as they can.
    /// everything: with the whole world there from the start. A crate falls onto a hill of Yatsuda, while the car leaves so far that the hill would be let go.
    /// </summary>
    static List<string> Trip(bool slow, bool everything)
    {
        CityFiles.FindRoot();
        string Text(string file) => File.ReadAllText(Path.Combine(CityFiles.Root, file));
        var source = Level(Flat.Zero, new(4600, 0));
        Flat start = new(-636.8f, 153.5f), crate = new(247, 909);
        var set = Traffic.TrafficSettings.Parse(Text("traffic.txt"));
        var things = new Movables(Traffic.Cars.Bodies(set).Prepend(new Placed("crate", crate, 160, 0)), Things.Kinds);
        var handling = Handling.Parse(Text("handling.txt"));
        Car car = null!;
        Traffic.Cars? traffic = null;
        World world = null!;
        void Show(World now)
        {
            world = now;
            if (car != null) car.World = now;
            if (traffic != null) traffic.World = now;
        }
        using var late = new ManualResetEventSlim(!slow);
        using var around = everything ? null : new Surroundings(source, new Palette(CityFiles.Materials), true, null, things, a => Show(a.World), slow ? late.Wait : null);
        using var end = new End(late.Set);                          // or around would wait for them forever
        if (everything) Show(new World(Enumerable.Range(0, 2).Select(i => source.Ask(i).Result).SelectMany(b => Enumerable.Range(0, b.Region.Hubs.Count + 1).Select(i => WorldArea.Of(b, i))).ToArray()));
        void Need(Flat at)
        {
            if (slow) late.Set();
            around?.Need(new(at, 0), new(at, 0), false);
            if (slow) late.Reset();
        }
        Need(start);
        car = new Car(CarValues.Parse(Text($"cars/{handling.Car}.txt")), world, handling) { Things = things };
        traffic = new Traffic.Cars(new Traffic.RoadMap(source.Regions, source.AskRegion), set, things) { World = world };
        car.Stepped = c => traffic.Move(Traffic.Player.Of(c));
        var steps = new List<string>();
        void Drive(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var at = car.Latest.InWorld;
                around?.Follow(new(at, 0), new(at, 0));
                Need(at);
                car.Advance(new(1, .1f), Car.Step);
                steps.Add(FormattableString.Invariant($"{steps.Count}: {car.Latest.InWorld} {car.Latest.Height} crate {things.Place(0, default).At} traffic {traffic.All.Sum(c => c.X + c.Y + c.Height)}"));
            }
        }
        void Jump(Flat to)
        {
            Need(to);
            car.Place(to, 1.6f);
        }
        Jump(start);
        things.WakeAll();
        Drive(120);
        for (float x = 100; x < 4600; x += 100) { Jump(start + new Flat(x, 0)); Drive(12); }
        Jump(start + new Flat(4600, 0));
        Drive(240);
        Jump(start);
        Drive(240);
        Assert.InRange(things.Place(0, default).At.Z, 5, 25);
        return steps;
    }

    sealed class End(Action what) : IDisposable { public void Dispose() => what(); }

    [Fact]
    public async Task A_drive_is_the_same_however_slowly_the_world_loads()
    {
        var all = Trip(false, true);
        foreach (bool slow in new[] { false, true })
            foreach (var (expected, step) in all.Zip(Trip(slow, false))) Assert.Equal(expected, step);
        // and as in a browser, where one thread does it all
        foreach (var (expected, step) in all.Zip(await Alone.Run(() => Trip(false, false)))) Assert.Equal(expected, step);
    }

    [Fact]
    public void The_closest_region_stays_when_the_car_leaves_the_land()
    {
        CityFiles.FindRoot();
        var source = Level(Flat.Zero, new(4600, 0));
        using var around = new Surroundings(source, new Palette(CityFiles.Materials), true, null, null, _ => { });
        foreach (var (x, region) in new[] { (-600, 0), (-20000, 0), (30000, 1) })
        {
            around.Need(new(x, 150, 0), new(x, 150, 0), true);
            Assert.Contains(region, around.Now!.Regions.Select(r => r.Index));
        }
    }

    /// <summary>In a browser the roads of the traffic were only made when all the ground was, and by then the game had stood still for them.</summary>
    [Fact]
    public async Task In_a_browser_other_work_takes_turns_with_the_ground()
    {
        CityFiles.FindRoot();
        var source = Level(Flat.Zero, new(4600, 0));
        await Alone.Run(() =>
        {
            using var around = new Surroundings(source, new Palette(CityFiles.Materials), true, null, null, _ => { });
            var at = new Flat3(300, 150, 0);
            Task? other = null;
            int turns = 0;
            foreach (var _ in around.Load(at, 0))
            {
                if (other == null && around.Made > 0) other = Beside.Do(Enumerable.Range(1, 10).Select(i => i.ToString()));   // the ground has begun
                if (other?.IsCompleted == true) break;
                if (other != null) turns++;
            }
            Assert.InRange(turns, 1, 40);
            return 0;
        });
    }

    /// <summary>In a browser a camera 800 m up filled the memory, which ends at 2 GB there, and the game stopped.</summary>
    [Fact]
    public async Task In_a_browser_a_camera_high_up_completes_no_more_land_than_one_at_100_m()
    {
        CityFiles.FindRoot();
        var source = new CitySource(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        int Complete(float height)
        {
            using var around = new Surroundings(source, new Palette(CityFiles.Materials), true, null, null, _ => { });
            var at = new Flat(900, 2150);
            around.Need(new(at, 0), new(at, height + (float)source.Regions.Max(r => r.Plan.Land!.Land.Height(at.X, at.Y))), true);
            return around.Now!.Regions.Sum(r => r.Complete.Count(c => c));
        }
        var (low, middle, high) = await Alone.Run(() => (Complete(2), Complete(100), Complete(400)));
        Assert.True(low < middle && middle == high, $"{low}, {middle}, {high}");
        Assert.True(Complete(200) > middle);
    }

    /// <summary>After a jump the simple trees of land that was far away are gone at once: they could fill a tunnel that the car is in. While someone drives they fade.</summary>
    [Fact]
    public void Far_trees_fade_on_a_drive_and_are_gone_after_a_jump()
    {
        CityFiles.FindRoot();
        var source = new CitySource(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        using var around = new Surroundings(source, new Palette(CityFiles.Materials), true, null, null, _ => { });
        Batch[] Going() => around.Now!.Batches.Where(b => b.Going).ToArray();
        void Go(Flat at, bool all) => around.Need(new(at, 0), new(at, 0), all);

        var line = source.Ask(0).Result.Region.Freeways.Find(f => f.Plan.Name == "Aozora")!.Line;
        Flat On(double s) => line.At(s) is var (x, y) ? new((float)x, (float)y) : default;
        Go(On(2353 + 1000), true);
        // as in the game: only what the physics needs is there at first, and the rest comes in the next frames
        Go(On(2353), false);
        Assert.All(Going(), b => Assert.Equal(0, b.Left));
        Go(On(2353), true);
        var gone = Going();
        Assert.NotEmpty(gone);
        Assert.All(gone, b => Assert.Equal(0, b.Left));
        double s = 2353;
        while (Going().All(gone.Contains)) Go(On(s -= 40), true);
        Assert.All(Going().Except(gone), b => Assert.Equal(1, b.Left));
        // one that still fades when the car jumps, to land that is there already
        Go(On(s + 400), false);
        Assert.All(Going(), b => Assert.Equal(0, b.Left));
    }

    [Fact]
    public async Task What_all_processors_make_at_once_is_what_one_makes_in_steps()
    {
        CityFiles.FindRoot();
        string[] Made()
        {
            var source = new CitySource(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
            using var around = new Surroundings(source, new Palette(CityFiles.Materials), true, null, null, _ => { });
            around.Need(new(-600, 150, 0), new(-600, 150, 0), true);
            Assert.Equal(2, around.Now!.Regions[0].Complete.Distinct().Count());          // only what is near
            return around.Now.Batches.Select(b =>
            {
                var hash = new HashCode();
                hash.AddBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(b.Places.AsSpan()));
                hash.AddBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(b.Model.Corners.AsSpan()));
                return $"{b.Model.Name}, {b.Places.Length} of {b.Model.Triangles} triangles, {b.From}, {hash.ToHashCode()}";
            }).ToArray();
        }
        Assert.Equal(await Alone.Run(Made), Made());
    }

    [Fact]
    public void The_camera_finds_every_building_in_its_way()
    {
        using var f = new Folder();
        City.Open();
        var region = City.Build();
        var world = new World(region);
        var walls = region.All.SelectMany(l => l.Pieces).Where(p => Catalog.IsBuilding(p.Name)).Select(p => p.ToWorld(Catalog.Walls(p.Name))).ToArray();
        var random = new Random(1);
        int stopped = 0;
        for (int n = 0; n < 2000; n++)
        {
            var by = walls[random.Next(walls.Length)];
            var a = new Flat((float)by.X0 + random.Next(-30, 30), (float)by.Y0 + random.Next(-30, 30));
            var b = a + new Flat(random.Next(-90, 90), random.Next(-90, 90));
            float sight = world.Sight(a, b, .45f), all = walls.Min(w => Until(a, b, w.Grow(.45)));
            Assert.True(MathF.Abs(sight - all) < .001f, $"line {n}: {sight}, and {all} with every building");
            if (sight is > 0 and < 1) stopped++;
        }
        Assert.InRange(stopped, 500, 2000);
    }

    /// <summary>The share of the way from a to b that is outside a building.</summary>
    static float Until(Flat a, Flat b, Rect r)
    {
        double from = 0, to = 1;
        foreach (var (p, v, low, high) in new[] { (a.X, b.X - a.X, r.X0, r.X1), (a.Y, b.Y - a.Y, r.Y0, r.Y1) })
        {
            if (v == 0) { if (p <= low || p >= high) return 1; continue; }
            double s = (low - p) / v, t = (high - p) / v;
            (from, to) = (Math.Max(from, Math.Min(s, t)), Math.Min(to, Math.Max(s, t)));
        }
        return from < to ? (float)from : 1;
    }

    [Fact]
    public void A_square_that_is_passed_over_holds_nothing_outside_its_ball()
    {
        var random = new Random(1);
        var model = new CelModel(null, Path.Combine(Folder.Real, "Content", "Models", "City", "zakkyo_56x5.mesh"), Folder.Materials);
        var batch = new Batch(model, Enumerable.Range(0, 3000).Select(_ => new Vector4(random.Next(-3000, 3000), random.Next(-3000, 3000), random.Next(50), random.NextSingle() * 6)).ToArray(), true);
        Assert.InRange(batch.Blocks.Length, 40, 81);
        Holds(batch);
    }

    static void Holds(Batch batch)
    {
        int next = 0;
        foreach (var block in batch.Blocks)
        {
            Assert.Equal(next, block.Start);
            next += block.Count;
            foreach (var group in batch.Groups[block.Start..next])
                for (int i = group.Start; i < group.Start + group.Count; i++)
                    Assert.True(Vector3.Distance(batch.Centers[i], block.Center) + batch.Radius <= block.Radius + .01f);
        }
        Assert.Equal(batch.Groups.Length, next);
        Assert.Equal(batch.Places.Length, batch.Groups.Sum(g => g.Count));
    }

    [Fact]
    public void A_batch_made_from_those_of_two_areas_has_all_their_copies_where_they_were()
    {
        var random = new Random(2);
        var model = new CelModel(null, Path.Combine(Folder.Real, "Content", "Models", "City", "zakkyo_56x5.mesh"), Folder.Materials);
        Batch Part(Flat from, int count) => new(model, Enumerable.Range(0, count).Select(_ => new Copy(new Vector4(random.Next(-900, 900), random.Next(-900, 900), 0, random.NextSingle() * 6))).ToArray(), true, part: true) { From = from };
        Batch near = Part(new(4096, 0), 300), far = Part(new(12288, -8192), 5), all = new(new[] { near, far }, near.From);
        Holds(all);
        Assert.Equal(305, all.Places.Length);
        Assert.Equal(near.Places.Concat(far.Places.Select(c => c.By(new(8192, -8192, 0)))), all.Places);
    }
}
