using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Xunit;
using Xunit.Abstractions;

/// <summary>Another car takes the place of the driven one: on its wheels, in nothing solid, and in the recording.</summary>
public sealed class CarSwapTests(ITestOutputHelper output) : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("swaps").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    static CarValues Read(string name) => CarValues.Parse(Recording.Read("cars", name + ".txt"));
    static readonly string[] Names = ["kei", "offroad", "sports", "van", "storm", "super", "oldhatch"];
    static readonly string RulesText = Recording.Read("handling.txt");
    static readonly Handling Rules = Handling.Parse(RulesText);
    static readonly Playground Place = new(Vector2.Zero);
    static readonly World Ground = new(Place.AddTo(new Region { Plan = new RegionPlan(), Land = new Layout { Bounds = default } }), Place);

    static Car On(string name, Vector2 at, float heading, float height = 0, IWorld? world = null)
    {
        var car = new Car(Read(name), world ?? Ground, Rules) { Things = new(Things.InPlayground(), Things.Kinds) };
        car.Place(at, heading, height);
        return car;
    }

    /// <summary>Wherever a drive ended, tipped over, against a wall, among crates or on a deck, every other car stands well and drives off.</summary>
    [Fact]
    public void Every_car_can_take_the_place_of_every_other_anywhere()
    {
        var dice = new Random(3);
        var bad = new List<string>();
        int swaps = 0, here = 0;
        for (int run = 0; run < 120; run++)
        {
            var at = new Vector2(dice.Next(-65, 150), dice.Next(-85, 145));
            var car = On(Names[run % Names.Length], at, dice.NextSingle() * MathF.Tau, Ground.GroundAt(at, 100).Height);
            if (car.Blocked()) continue;
            float gas = dice.NextSingle() < .8f ? 1 : -1, steer = 0;
            for (int i = 0; i < 120 * 6; i++)
            {
                if (i % 100 == 0) steer = dice.NextSingle() < .5f ? dice.NextSingle() * 2 - 1 : 0;
                car.Advance(new(gas, steer), Car.Step);
            }
            foreach (var name in Names)
            {
                var from = car.Latest;
                string where = $"run {run}, {Names[run % Names.Length]} to {name}, from {from.Position} {from.Height:0.0} roll {from.Roll:0.0}";
                if (CarSwap.Spot(car, Read(name)) is not { } spot) { bad.Add($"no spot: {where}"); continue; }
                swaps++;
                if (spot.Position == from.InWorld) here++;
                var next = new Car(Read(name), Ground, Rules) { Things = car.Things };
                next.Place(spot.Position, spot.Heading, spot.Height);
                if (next.Blocked() || next.InThings()) bad.Add($"stands in something: {where}");
                var first = next.Latest;
                for (int i = 0; i < 120; i++) next.Advance(default, Car.Step);
                // it may roll down a hill, but it doesn't jump, drop or fall over
                float drop = MathF.Abs(next.Latest.Height - first.Height), rolled = Vector2.Distance(next.Latest.Position, first.Position);
                if (MathF.Abs(next.Latest.Roll) > .6f || MathF.Abs(next.Latest.Pitch) > .6f || drop > .25f + rolled * .7f) bad.Add($"falls {drop:0.00} m, roll {next.Latest.Roll:0.0}: {where} at {spot}");
            }
        }
        output.WriteLine($"{swaps} swaps, {here} of them on the spot");
        Assert.True(swaps > 300 && here > swaps / 2);
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    sealed class Wall : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => c.Y + r > 0 && c.Y - r < .2f ? new(0, c.Y < .1f ? -c.Y - r : .2f + r - c.Y) : default;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    [Fact]
    public void A_wider_one_beside_a_wall_stands_on_the_same_side_of_it()
    {
        var kei = Read("kei");
        var car = On("kei", new(200, -kei.Width / 2 - .01f), 0, world: new Wall());
        var spot = CarSwap.Spot(car, Read("sports"))!.Value;
        Assert.InRange(spot.Position.Y, -3, -Read("sports").Width / 2 + .1f);
    }

    /// <summary>Between two walls that are too close for a wide car.</summary>
    sealed class Alley : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => new[] { Wall(c, r, .81f), Wall(c, r, -.81f) }.MaxBy(p => p.Length());
        static Vector2 Wall(Vector2 c, float r, float y) => c.Y + r > y - .1f && c.Y - r < y + .1f ? new(0, c.Y < y ? y - .1f - r - c.Y : y + .1f + r - c.Y) : default;
        public (float, Surface) GroundAt(Vector2 p) => (0, Surface.Road);
    }

    [Fact]
    public void It_does_not_get_through_a_wall()
    {
        var car = On("kei", new(200, 0), 0, world: new Alley());
        Assert.Null(CarSwap.Spot(car, Read("van")));
    }

    [Fact]
    public void A_longer_one_does_not_stand_in_a_crate()
    {
        var crate = Things.InPlayground().First(p => p.Kind == "crate" && p.Height == 0);
        // the small one with its nose just before it
        var car = On("kei", crate.Position - new Vector2(Read("kei").Length / 2 + .75f, 0), 0);
        Assert.False(car.InThings());
        var van = On("van", car.Latest.Position, 0);
        Assert.True(van.InThings(), "the van would be in it on the same spot");
        var spot = CarSwap.Spot(car, Read("van"))!.Value;
        van.Place(spot.Position, spot.Heading, spot.Height);
        Assert.False(van.InThings());
    }

    /// <summary>What hangs over the roof of one is inside the next.</summary>
    [Theory]
    [InlineData("sports", 1.3f, false)]
    [InlineData("super", 1.2f, false)]
    [InlineData("super", 1.05f, true)]
    [InlineData("oldhatch", 1.45f, false)]
    [InlineData("oldhatch", 1.2f, true)]
    [InlineData("kei", 1.3f, true)]
    [InlineData("kei", 1.7f, false)]
    [InlineData("van", 1.7f, true)]
    [InlineData("offroad", 1.7f, true)]
    [InlineData("storm", 1.7f, true)]
    public void Each_is_solid_up_to_its_own_roof(string name, float height, bool inside)
    {
        var car = new Car(Read(name), new Wall(), Rules) { Things = new([new Placed("crate", new(199.6f, -20), height, 0)], Things.Kinds) };
        car.Place(new(200, -20), 0);
        Assert.Equal(inside, car.InThings());
    }

    /// <summary>From one car to another on a deck, 10 m up.</summary>
    [Fact]
    public void A_recording_says_which_car_was_driven_and_repeats_exactly()
    {
        var steps = new List<SessionStep>();
        string path;
        using (var log = new SessionLog(_folder))
        {
            path = log.Path;
            var car = new Car(Read("kei"), Ground, Rules);
            car.Stepped = c => { log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); };
            void Uses(string name) => log.Uses("car", [("handling.txt", RulesText), ($"cars/{name}.txt", Recording.Read("cars", name + ".txt"))]);
            void Put(Vector2 at, float heading, float height) { log.Placed("test", at, heading, height); car.Place(at, heading, height); }
            void Go(float gas) { log.Input = new(gas, 0); for (int i = 0; i < 200; i++) car.Advance(log.Input, Car.Step); }
            Uses("kei");
            log.Uses("city", [("city.txt", "")]);
            Put(new(20, 134), 0, 10.2f);
            Go(1);
            foreach (var name in new[] { "van", "sports", "offroad" })
            {
                var spot = CarSwap.Spot(car, Read(name))!.Value;
                Uses(name);
                car.Values = Read(name);
                Put(spot.Position, spot.Heading, spot.Height);
                Go(1);
            }
        }
        Assert.True(steps.Min(s => s.Height) > 9, "it should stay on the deck");
        var read = Session.Read(path);
        Assert.Equal(["cars/kei.txt", "cars/van.txt", "cars/sports.txt", "cars/offroad.txt"], read.Events.Where(e => e.Kind == "car").Select(e => e.Files[1].Name));
        Assert.Equal([1, 201, 401, 601], read.Events.Where(e => e.Kind == "car").Select(e => e.Step));
        Assert.Equal(steps, read.Replay(_ => Ground));
        Assert.Empty(SessionMoments.Find(steps, read.Events));
    }
}
