using CarPhysics;
using CityCelTest;
using Damage;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace CityCli.Tests;

/// <summary>The boxes on a truck, which fly off when it is hit hard.</summary>
public class TruckBoxTests
{
    sealed class Level : IWorld
    {
        public Flat PushOut(Flat c, float r) => default;
        public (float, Surface) GroundAt(Flat point) => (0, Surface.Road);
    }

    static readonly Palette Colors = Load();
    static Palette Load() { CityFiles.FindRoot(); return new(CityFiles.Materials); }
    static readonly BentCar Truck = new(CityFiles.Model("truckbody"), Array.Find(Traffic.CarKind.All, k => k.Model == "truckbody")!, Colors);

    /// <summary>A truck at 12, 0, with everything that the game has for hits.</summary>
    sealed class Stand
    {
        public readonly Movables Things;
        public readonly Scene Scene;
        public readonly HitCars Hit;
        public readonly List<Movables.Thrown> Thrown = [];
        public readonly int Truck = Placed.Length - 1;
        public float Hardest;
        static readonly Placed[] Placed = [.. CityCelTest.Things.Parts, new("truck", new(12, 0), 0, 0)];

        public Stand(float heading = 0)
        {
            Things = new([.. Placed[..^1], Placed[^1] with { Heading = heading }], CityCelTest.Things.Kinds);
            Scene = new(_ => { }, Colors, new(0, 0, 1, 1), [], Things);
            Hit = new(_ => { }, Things, Scene, new(_ => { }, Things, Scene)) { Dropped = Thrown.Add };
            var hurt = Things.Hurt!;
            Things.Hurt = (i, b) => { if (i == Truck) Hardest = Math.Max(Hardest, b.Speed); hurt(i, b); };
        }

        public Batch Bent => Assert.Single(Scene.Bent, b => b.Model.Name == "damaged car");
        public Movables.Thrown[] Boxes => Thrown.Where(t => MathF.Abs(t.Size.X - t.Size.Z) < .02f && MathF.Abs(t.Size.X - t.Size.Y) < .02f).ToArray();

        /// <summary>A car that brakes after the hit drives into it from the west, at so many km/h. own: how fast the truck drives until then.</summary>
        public Stand Ram(float speed, float own = 0)
        {
            var hitter = new Hitter { Solid = CityCelTest.Things.Kinds["car"].Solid, At = new(4, 0, .5f), Turn = Quaternion.Identity, Mass = 700, Inertia = 1.2f, Velocity = new(speed / 3.6f, 0, 0) };
            var turn = Things.Place(Truck, default).Turn;
            var ahead = Flat3.Transform(Flat3.UnitX, turn);
            for (int i = 0; i < 960; i++)
            {
                if (own > 0 && !Things.IsAwake(Truck) && Hardest == 0) Things.Drive(Truck, default, Things.Place(Truck, default).At + ahead * (own / 3.6f / 120), turn, ahead * (own / 3.6f));
                if (Things.Step(1 / 120f, new Level(), default, ref hitter) || Things.IsAwake(Truck)) hitter.Velocity *= .985f;
                hitter.At += hitter.Velocity / 120;
                Hit.Follow(true);
            }
            return this;
        }

        /// <summary>None of them hangs over the bed or lies in it: each is on the road, or on another one.</summary>
        public void AllLieOnTheRoad()
        {
            foreach (var b in Boxes)
            {
                var (at, turn) = Things.Place(b.Body, default);
                float middle = (at + Flat3.Transform(new(0, 0, b.Size.Z / 2), turn)).Z;
                Assert.InRange(middle, b.Size.Z / 2 - .02f, b.Size.Z / 2 + .02f);
            }
        }
    }

    [Fact]
    public void A_harder_hit_loosens_more_boxes_and_a_light_one_none_on_a_parked_and_on_a_driving_truck()
    {
        foreach (float heading in new[] { 0, MathF.PI / 2, MathF.PI })
        {
            var hits = Array.ConvertAll(new[] { 20f, 30, 50, 80 }, v => new Stand(heading).Ram(v));
            int[] boxes = Array.ConvertAll(hits, h => h.Boxes.Length);
            Assert.True(boxes[0] == 0 && boxes[1] == 0 && boxes[2] is > 0 and < 4 && boxes[3] == 4, $"{heading}: {string.Join(", ", boxes)}");
            foreach (var h in hits) h.AllLieOnTheRoad();
        }
        // a truck that is stopped by a car doesn't stop its boxes: they fly on ahead, to the west
        var met = new Stand(MathF.PI).Ram(40, 40);
        Assert.Equal(4, met.Boxes.Length);
        Assert.All(met.Boxes, b => Assert.True(b.Velocity.X < -5, $"{b}"));
        met.AllLieOnTheRoad();
    }

    /// <summary>A wall across the way of the wind, 4 m behind the truck.</summary>
    sealed class Walled : IWorld
    {
        public Flat PushOut(Flat c, float r) => new(Math.Min(16 - r - c.X, 0), 0);
        public (float, Surface) GroundAt(Flat point) => (0, Surface.Road);
    }

    /// <summary>Three seconds of this wind from the west. Where the truck is then.</summary>
    static (Stand Stand, float At) Blown(float wind, IWorld world, float heading = 0)
    {
        var stand = new Stand(heading);
        (stand.Things.Wind, stand.Things.Air, stand.Things.Unloads) = (new(wind, 0), Rules.WindThings, Rules.WindBoxes);
        for (int i = 0; i < 360; i++)
        {
            stand.Things.Step(1 / 120f, world);
            stand.Hit.Follow(true);
        }
        return (stand, stand.Things.Place(stand.Truck, default).At.X);
    }

    static readonly Handling Rules = Handling.Parse(File.ReadAllText(Path.Combine(Folder.Real, "handling.txt")));

    [Fact]
    public void A_truck_that_the_wind_carries_off_loses_its_boxes_when_it_hits_something_or_at_once_in_more_wind()
    {
        const float turned = .5f;                                            // so that less wind moves it
        float less = Rules.WindBoxes - 3, more = Rules.WindBoxes + 1;
        var (held, stays) = Blown(less, new Level(), MathF.PI / 2);          // across the wind it stands, with all of them
        Assert.Equal((12, 0), (stays, held.Boxes.Length));
        var (rolls, far) = Blown(less, new Level(), turned);
        Assert.True(far > 14);
        Assert.Empty(rolls.Boxes);
        Assert.Equal(4, Blown(less, new Walled(), turned).Stand.Boxes.Length);
        var (blown, _) = Blown(more, new Level(), turned);
        Assert.Equal(4, blown.Boxes.Length);
        Assert.All(blown.Boxes, b => Assert.True(blown.Things.Place(b.Body, default).At.X > 20, "the wind takes them along"));
        // it is drawn once, without them, and as a whole one when another truck takes its place
        blown.Scene.Things.Single(t => t.Batch.Model.Name == "truckbody").Batch.Move(0, blown.Hit.Put(blown.Truck, default, Quaternion.Identity, new(default), default), default);
        Assert.Single(blown.Scene.Pushed!.Empty.Places, p => p.Place.Z > -1000);
        Assert.True(blown.Scene.Things.Single(t => t.Batch.Model.Name == "truckbody").Batch.Places[0].Place.Z < -1000);
        Assert.NotSame(blown.Scene.Pushed.Whole("truckbody"), blown.Scene.Pushed.Empty.Model);
        var car = new CarDamage(Truck.Body);
        car.Unload();
        Assert.Equal((4, 100), (car.Off.Count(CarDamage.IsBox), car.Condition));
        Assert.True(Truck.Model(null, car).Corners.Where(k => k.Position.X < .2f).Max(k => k.Position.Z) < 1.15f, "the gates of the bed are the highest now");
        blown.Hit.Forget(blown.Truck);
        Assert.DoesNotContain(blown.Scene.Pushed.Empty.Places, p => p.Place.Z > -1000);
        Assert.Equal(0, blown.Hit.Put(blown.Truck, default, Quaternion.Identity, new(default), default).Place.Z);
    }

    /// <summary>There is room for the boxes of six trucks. Those of a seventh far away take none from around the car.</summary>
    [Fact]
    public void Boxes_far_away_take_no_place_from_close_ones()
    {
        var trucks = Enumerable.Range(0, 8).Select(i => new Placed("truck", new(i == 0 ? 300 : 20 * i, 0), 0, .5f)).ToArray();
        var things = new Movables([.. Things.Parts, .. trucks], Things.Kinds) { Wind = new(45, 0), Air = Rules.WindThings, Unloads = Rules.WindBoxes };
        var scene = new Scene(_ => { }, Colors, new(0, 0, 1, 1), [], things);
        var hit = new HitCars(_ => { }, things, scene, new(_ => { }, things, scene)) { Dropped = t => things.Throw(t) };
        for (int i = 0; i < 60; i++)
        {
            var car = new Hitter { Solid = Things.Kinds["cone"].Solid, At = new(0, 50, .5f), Turn = Quaternion.Identity, Mass = 700, Inertia = 1 };
            things.Step(1 / 120f, new Level(), default, ref car);
            hit.Follow(true);
        }
        Assert.All(Enumerable.Range(0, 24), i => Assert.InRange(things.Place(i, default).At.X, 15, 160));
    }

    /// <summary>To the physics a truck has no bed, but a slope from its cab to its tail, on which a box hung in the air.</summary>
    [Fact]
    public void No_box_stays_on_a_truck_that_stands_still()
    {
        foreach (var (x, y) in new[] { (-1.2f, -.3f), (-1.15f, .34f), (-.55f, .05f), (.02f, -.3f) })
        {
            var stand = new Stand();
            var none = new Hitter();
            stand.Things.Throw(new(0, new(.5f), 5, default, new(12 + x, y, 1.6f), Quaternion.Identity, default, default));
            for (int i = 0; i < 600; i++) stand.Things.Step(1 / 120f, new Level(), default, ref none);
            Assert.True(stand.Things.Place(0, default).At.Z < .55f, $"{x}, {y}: {stand.Things.Place(0, default)}");
        }
    }

    [Fact]
    public void A_box_that_has_left_is_gone_from_every_picture_of_the_truck_until_it_is_whole_again()
    {
        static int Of(CelModel m, string color) => m.Corners.Count(c => c.Mid.PackedValue == Colors[color].Item2.PackedValue);
        var whole = new CelModel(null, CityFiles.Model("truckbody"), Colors);
        Assert.True(Of(whole, "wood") > 0 && Of(whole, "orange") > 0);
        var some = new Stand().Ram(30);
        Assert.Equal(4, Truck.Body.PartOf.Where(p => CarDamage.IsBox((int)p)).Distinct().Count());

        var car = new CarDamage(Truck.Body);
        float High(CarDamage c) => Truck.Model(null, c).Corners.Where(k => k.Position.X < .2f).Max(k => k.Position.Z);
        Assert.True(High(car) > 1.3f);
        car.Take(new(new(-1.65f, 0, .5f), Flat3.UnitX, 14, 1.4f, .75f));
        Assert.True(High(car) < 1.15f, "the gates of the bed are the highest now");

        // far away and in the shadow maps too
        var hit = new Stand().Ram(80);
        for (int c = 0; c < CelRenderer.CascadeCount; c++) Assert.Same(hit.Bent.Model, hit.Bent.Caster(c).Model);
        for (int band = 0; band < CelRenderer.LineBands.Length; band++) Assert.Same(hit.Bent.Model, hit.Bent.At(band));
        Assert.NotNull(some.Bent.Far);                                       // it has all of them
        hit.Hit.Forget(hit.Truck);
        Assert.DoesNotContain(hit.Scene.Bent, b => b.Model.Name == "damaged car");
        hit.Things.Hurt!(hit.Truck, new(new(-1.65f, 0, .5f), Flat3.UnitX, 14, 1.4f, .75f));
        hit.Hit.Follow(true);
        Assert.Equal(8, hit.Boxes.Length);                                   // another truck with a load of its own
    }

    [Fact]
    public void A_box_looks_on_the_road_as_it_did_on_the_truck_and_has_a_lower_side()
    {
        var car = new CarDamage(Truck.Body);
        var before = Truck.Draw(car).Corners;
        car.Take(new(new(-1.65f, 0, .5f), Flat3.UnitX, 14, 1.4f, .75f));
        var boxes = car.Off.Where(CarDamage.IsBox).ToArray();
        Assert.Equal(4, boxes.Length);
        foreach (int box in boxes)
        {
            var (corners, _, edges) = Truck.Draw(car, null, box);
            Vector3 low = new(9), high = new(-9);
            foreach (var c in corners) (low, high) = (Vector3.Min(low, c.Position), Vector3.Max(high, c.Position));
            var size = high - low;
            Assert.True(size.X is > .45f and < .61f && MathF.Abs(size.X - size.Y) < .005f && MathF.Abs(size.X - size.Z) < .005f, $"{size}");
            Assert.True(edges.Length > 0);
            Assert.All(corners, c => Assert.Contains(before, o => (o.Light, o.Mid, o.Shade) == (c.Light, c.Mid, c.Shade)));
            float area = 0, below = 0;
            for (int i = 0; i < corners.Length; i += 3)
            {
                var across = Vector3.Cross(corners[i + 1].Position - corners[i].Position, corners[i + 2].Position - corners[i].Position);
                area += across.Length() / 2;
                if (across.Z < -.9f * across.Length()) below += across.Length() / 2;
            }
            Assert.Equal(6 * size.X * size.X, area, .02f);
            Assert.Equal(size.X * size.X, below, .01f);
        }
        foreach (var bent in Traffic.CarKind.All.Where(k => k.Model != "truckbody").Select(k => new BentCar(CityFiles.Model(k.Model), k, Colors)))
            Assert.DoesNotContain(bent.Body.PartOf, p => CarDamage.IsBox((int)p));
    }

    [Fact]
    public void A_recorded_drive_throws_the_same_boxes()
    {
        var first = new Stand().Ram(65);
        Assert.Equal(4, first.Boxes.Length);
        foreach (var b in first.Boxes) Assert.Equal(b, Things.Thrown(name => Things.ToText(b).Split(' ').First(w => w.StartsWith(name + "="))[(name.Length + 1)..]));
    }
}
