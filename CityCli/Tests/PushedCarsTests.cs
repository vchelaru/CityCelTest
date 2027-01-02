using CarPhysics;
using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

/// <summary>How a parked car or a vending machine is drawn: with its area until it is hit, and by itself from then on.</summary>
public class PushedCarsTests
{
    static bool IsCar(Batch b) => b.Model.Name is "car" or "taxi" or "truck" or "vending_red" or "vending_blue" or "carbody" or "taxibody" or "truckbody" || CityGen.Catalog.IsLoose(b.Model.Name);
    static IEnumerable<(string Name, Vector4 Place, Vector4 Paint)> Shown(IEnumerable<Batch> batches) =>
        batches.Where(IsCar).SelectMany(b => b.Places.Select(c => c.By(new(b.From.X, b.From.Y, 0))).Where(c => c.Place.Z > -1000).Select(c => (b.Model.Name.Replace("body", ""), c.Place, c.Paint)));

    [Fact]
    public async Task A_parked_car_looks_the_same_before_and_after_it_becomes_a_thing_and_is_never_there_twice()
    {
        CityFiles.FindRoot();
        var source = new CitySource(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        var built = await source.Ask(0);
        var palette = new Palette(CityFiles.Materials);
        var things = new Movables([], Things.Kinds);
        // as many areas as have one of each kind: a step moves all that were touched, so the 3600 of the whole city took minutes
        var some = new List<int>();
        var kinds = new HashSet<string>();
        for (int i = 0; i <= built.Region.Hubs.Count; i++) if (WorldArea.Of(built, i).Parked.Count(s => kinds.Add(s.Kind)) > 0) some.Add(i);
        Batch[] Areas()
        {
            using var models = new PieceModels(null, palette);
            var scene = new SceneRegion(built, palette, models, null);
            // as Surroundings joins them
            return some.SelectMany(i => scene.Copies(i)).OfType<(string, Batch)>().GroupBy(c => c.Item1, c => c.Item2).Where(g => g.Key is "car" or "taxi" or "truck" or "vending_red" or "vending_blue" || CityGen.Catalog.IsLoose(g.Key)).Select(g => new Batch(g.ToArray(), new(1024, 0))).ToArray();
        }
        var areas = Areas();
        var before = Shown(areas).OrderBy(c => MathF.Round(c.Place.X)).ThenBy(c => c.Place.Y).ToArray();
        Assert.True(before.Length > 40, "more than one batch has room for at first");

        var world = new World(Enumerable.Range(0, built.Region.Hubs.Count + 1).Select(i => WorldArea.Of(built, i)));
        var pushed = new PushedCars(_ => { }, palette);
        var hit = Hit(things, palette).Cars;
        // each is touched from below its middle, so softly that it stays where it is
        var parked = some.SelectMany(i => WorldArea.Of(built, i).Parked).ToArray();
        Assert.Equal(before.Length, parked.Length);
        // where it was right after the touch: hundreds of steps for the others let it settle by millimeters, which is no matter of drawing
        var places = new Dictionary<int, Copy>();
        Copy At(int i)
        {
            if (places.TryGetValue(i, out var known)) return known;
            var (at, turn) = things.Place(i, default);
            var x = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, turn);
            var color = things.Begins(i).Color;
            return places[i] = new(new Vector4(at.X, at.Y, at.Z, MathF.Atan2(x.Y, x.X)), new Vector4(color == "-" ? 0 : palette.Number(color) + 1, 0, 0, 0));
        }
        void Same(IEnumerable<Batch> batches)
        {
            var now = Shown(batches).OrderBy(c => MathF.Round(c.Place.X)).ThenBy(c => c.Place.Y).ToArray();
            Assert.Equal(before.Length, now.Length);
            foreach (var (a, b) in before.Zip(now))
            {
                Assert.Equal(a.Name, b.Name);
                if (!a.Name.StartsWith("vending")) Assert.Equal(a.Paint, b.Paint);        // only a dented one has a color to choose
                Assert.True(Vector3.Distance(new(a.Place.X, a.Place.Y, a.Place.Z), new(b.Place.X, b.Place.Y, b.Place.Z)) < .002f, $"{a} and {b}");
                Assert.True(MathF.Abs(MathF.IEEERemainder(a.Place.W - b.Place.W, MathF.Tau)) < .002f, $"{a} and {b}");            // 1 mm at the corner of a machine
            }
        }
        int Wheels() => pushed.Batches.Where(b => b.Model.Name == "wheel").Sum(b => b.Places.Count(c => c.Place.Z > -1000));
        foreach (var s in parked)
        {
            var origin = Car.Near(new((float)s.X, (float)s.Y));
            var hitter = new Hitter { Solid = Things.Kinds["crate"].Solid, At = new((float)(s.X - origin.X), (float)(s.Y - origin.Y), s.Height + .5f), Turn = System.Numerics.Quaternion.Identity, Mass = 1, Inertia = 1 };
            int was = things.PushedCount;
            things.Step(1e-6f, world.From(origin), origin, ref hitter);
            Assert.Equal(was + 1, things.PushedCount);
            pushed.Take(things, areas);
            pushed.Follow(things, hit, false, default, 1, At);
            if (things.PushedCount is 1 or 33 or 40) Same(areas.Concat(pushed.Batches));
        }
        Same(areas.Concat(pushed.Batches));
        Assert.Empty(Shown(areas));
        Assert.Equal(4 * parked.Count(s => s.Kind is "car" or "taxi" or "truck"), Wheels());
        Assert.Contains(parked, s => s.Kind == "vending_red");
        Assert.All(CityGen.Catalog.Loose, kind => Assert.Contains(parked, s => s.Kind == kind));
        // the areas come anew, as after a long drive
        areas = Areas();
        pushed.Hide(things, areas);
        pushed.Follow(things, hit, true, default, 1, At);
        Assert.Empty(Shown(areas));
        Same(areas.Concat(pushed.Batches));
        // twice for the same areas, and then R
        pushed.Hide(things, areas);
        things.Reset();
        pushed.Back();
        Assert.Equal(0, Wheels());
        Same(areas.Concat(pushed.Batches));
        Same(areas);
    }

    static (HitCars Cars, Scene Scene) Hit(Movables things, Palette palette)
    {
        var scene = new Scene(_ => { }, palette, new(0, 0, 1, 1), [], things);
        return (new HitCars(_ => { }, things, scene, null!), scene);
    }

    [Fact]
    public void A_car_that_is_hit_hard_at_a_wheel_loses_the_cap_there_and_the_wheel_leans_in_at_the_top()
    {
        CityFiles.FindRoot();
        var things = new Movables(Things.InPlayground(), Things.Kinds);
        int car = Enumerable.Range(0, things.Count).First(i => things.Kind(i).Wheels.Length == 4);
        var (hit, scene) = Hit(things, new Palette(CityFiles.Materials));
        Copy Wheel(int i) => hit.Wheel(car, i, default, System.Numerics.Quaternion.Identity, System.Numerics.Quaternion.Identity, default);
        Copy[] Bare() => scene.BareWheels!.Places.Where(c => c.Place.Z > -1000).ToArray();

        for (int i = 0; i < 3; i++) things.Hurt!(car, new(new(1, -.74f, .5f), new(0, 1, 0), 10, 1.4f, .75f));
        hit.Follow(true);
        for (int i = 0; i < 4; i++) Assert.Equal(i == 1, Wheel(i).Place.Z < -1000);
        // the right wheel: its top goes left, where the car is
        Assert.True(Vector3.Transform(Vector3.UnitZ, Assert.Single(Bare()).Turn).Y > .05f);

        hit.Forget(car);
        Assert.Empty(Bare());
        Assert.Equal(0, Wheel(1).Lean);
    }
}
