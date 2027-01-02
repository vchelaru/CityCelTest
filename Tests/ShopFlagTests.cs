using System.Numerics;
using CarPhysics;
using CityCelTest;
using CityGen;
using Traffic;
using Xunit;
using Xunit.Abstractions;

/// <summary>The flags on poles before the shops that show no goods: each stands at its shop's front and never in a lane, and it gives way to a car as a bench does. On made-up ground.</summary>
public class ShopFlagTests(ITestOutputHelper output)
{
    sealed class Level : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
    }

    // a street of every width that has shops at its edge, with and without a sidewalk
    const string Text = """
        hub Mise 店 at 0,0 seed=4
        road Odori avenue 0,0 -> 240,0
        road Nishi main 0,0 -> 0,300
        road Higashi street 240,0 -> 240,300
        road Naka street 0,60 -> 240,60
        road Shizuka quiet 0,110 -> 240,110
        road Furui old 0,160 -> 240,160
        road Hoso narrow 0,205 -> 240,205
        road Ura alley 0,250 -> 240,250
        road Komichi lane 0,300 -> 240,300
        area shopping -30,-30 -> 270,330
        lot on Odori at 120 north = zakkyo shop=pizza
        lot on Naka at 120 north = zakkyo shop=pizza
        lot on Shizuka at 120 south = zakkyo shop=pizza
        """;
    static readonly RegionPlan Planned = RegionPlan.Parse(Text);
    static readonly Region Region = RegionBuilder.Build(Planned);
    static readonly Layout Town = Region.Hubs[0];
    static List<Piece> Flags => Town.Pieces.Where(p => Catalog.Kind(p.Name) == "nobori").ToList();

    [Fact]
    public void Every_shop_without_goods_has_one_and_no_other()
    {
        var shops = Town.Pieces.Where(p => Catalog.Kind(p.Name) == "shop").ToList();
        foreach (string kind in Plan.ShopKinds.Concat(Plan.OrderedShopKinds))
        {
            var these = shops.Where(s => s.Name.Split('_')[1] == kind).ToList();
            Assert.True(these.Count > 2, $"{these.Count} shops of {kind}");
            Assert.Equal(Array.IndexOf(Catalog.Nobori, kind) >= 0 ? these.Count : 0, Flags.Count(f => f.Name == "nobori_" + kind));
            Assert.Equal(Array.IndexOf(Catalog.Nobori, kind) >= 0, Things.Kinds.ContainsKey("nobori_" + kind));
        }
        Assert.All(Catalog.Nobori, k => Assert.True(Catalog.IsLoose("nobori_" + k) && Catalog.GivesWay("nobori_" + k)));
        Assert.Contains("pizza", Catalog.Nobori);
    }

    /// <summary>The pizza shop's flag is read by a driver who arrives from either end of the street: its cloth stands out from the front, and the others' lie along it.</summary>
    [Fact]
    public void The_flags_across_the_sidewalk_are_turned_from_their_fronts()
    {
        var shops = Town.Pieces.Where(p => Catalog.Kind(p.Name) == "shop").ToList();
        foreach (var f in Flags)
        {
            var shop = shops.Where(s => s.Name.Split('_')[1] == f.Name.Split('_')[1]).MinBy(s => Math.Pow(s.X - f.X, 2) + Math.Pow(s.Y - f.Y, 2))!;
            bool across = Array.IndexOf(Catalog.NoboriAcross, f.Name.Split('_')[1]) >= 0;
            Assert.Equal(across ? 270 : 0, ((f.Turn - shop.Turn) % 360 + 360) % 360);
            // its foot ends before the posts of the front, which stand out by up to 14 cm
            var (dx, dy) = Piece.Rotate(f.X - shop.X, f.Y - shop.Y, -shop.Turn);
            if (across) Assert.InRange(-dy - .35, .14, .2);
        }
        Assert.Equal(3, Flags.Count(f => f.Name == "nobori_pizza"));
        // and the lowest sign at the edge of its house names it
        Assert.All(shops.Where(s => s.Name.Split('_')[1] == "pizza"), s => Assert.Contains(Town.Pieces, p => p.Name == "blade_ピザ" && Math.Abs(p.Z - 5.2) < .01 && Math.Sqrt(Math.Pow(p.X - s.X, 2) + Math.Pow(p.Y - s.Y, 2)) < 4));
    }

    /// <summary>Half a meter is the narrowest sidewalk. So with a curb it is on the shop's side of it, and where the asphalt reaches the houses it stands at the wall.</summary>
    [Fact]
    public void None_stands_further_from_the_fronts_than_the_narrowest_sidewalk()
    {
        var roads = Planned.Hubs[0].Roads;
        var seen = new HashSet<string>();
        foreach (var f in Flags)
            foreach (var (x, y) in f.Solids().SelectMany(s => s.Corners))
                foreach (var r in roads)
                {
                    if (!r.Locate(x, y, out _, out double off) || Math.Abs(off) > r.Front + 2) continue;
                    seen.Add(r.Class);
                    // one across the sidewalk reaches further, and stands only where a lot line orders its shop
                    double reach = Array.IndexOf(Catalog.NoboriAcross, f.Name.Split('_')[1]) >= 0 ? Catalog.NoboriAcrossOut + .35 : .5;
                    Assert.True(Math.Abs(off) >= r.Front - reach - 1e-6, $"{f.Name} at {f.X:0.0},{f.Y:0.0} reaches {r.Front - Math.Abs(off):0.00} m before the fronts of {r.Name}, a road of the class {r.Class}");
                    if (r.Walk >= reach) Assert.True(Math.Abs(off) >= r.Half, $"{f.Name} at {f.X:0.0},{f.Y:0.0} is on the roadway of {r.Name}");
                }
        output.WriteLine(string.Join(" ", seen.Order()));
        Assert.Superset(new HashSet<string> { "avenue", "main", "street", "quiet", "old", "narrow" }, seen);
    }

    /// <summary>The widest cars are trucks. On the narrowest road, which is a lane from wall to wall, a car in its middle still passes.</summary>
    [Fact]
    public void No_car_that_keeps_to_its_lane_touches_one()
    {
        const float half = .85f;
        var boxes = Flags.SelectMany(p => p.Solids()).Select(r => r.Around).ToList();
        float closest = float.MaxValue;
        foreach (var l in new RoadMap(Region).Hub(0).Links)
            for (float s = 0; s <= l.Length; s += .5f)
            {
                var p = l.At(s);
                var at = new Vector2((float)l.X + p.X, (float)l.Y + p.Y);
                foreach (var b in boxes) closest = Math.Min(closest, Vector2.Distance(at, new((float)Math.Clamp(at.X, b.X0, b.X1), (float)Math.Clamp(at.Y, b.Y0, b.Y1))));
            }
        output.WriteLine($"{closest:0.00} m from the middle of a lane");
        Assert.True(closest > half, $"{closest:0.00} m from the middle of a lane");
    }

    /// <summary>The small car comes at this speed and keeps its foot on the gas for 3 s after it touched the flag. It is hit as a bench is: it goes, and the car drives on.</summary>
    [Theory]
    [InlineData("cafe", 0, 15), InlineData("cafe", 90, 50), InlineData("cafe", 0, 90), InlineData("pizza", 0, 50), InlineData("pizza", 90, 50)]
    public void A_car_pushes_it_away_and_drives_on(string kind, float degrees, float kmh)
    {
        var things = new Movables([new("nobori_" + kind, default, 0, degrees * MathF.PI / 180)], Things.Kinds);
        var car = new Car(TinyTown.Read("kei"), new Level(), TinyTown.Rules);
        car.Place(new(-300, .3f), 0);
        while (car.Latest.Speed < kmh / 3.6f) car.Advance(new(1, 0), Car.Step);
        float ran = car.Latest.InWorld.X + 300;
        car.Place(new(-ran - 4, .3f), 0);
        while (car.Latest.Speed < kmh / 3.6f) car.Advance(new(1, 0), Car.Step);
        car.Things = things;
        float height = car.Latest.Height, highest = 0, worst = 0;
        car.Struck = b => worst = Math.Max(worst, b.Speed);
        for (int i = 0; i < 120 * 3; i++)
        {
            car.Advance(new(.6f, 0), Car.Step);
            highest = Math.Max(highest, car.Latest.Height - height);
        }
        var (at, turn) = things.Place(0, default);
        output.WriteLine($"at {at}, up {Vector3.Transform(Vector3.UnitZ, turn).Z:0.00}, car at {car.Latest.InWorld.X:0.0}, rose {highest:0.00}, hit {worst:0.0} m/s");
        Assert.True(at.X > 1, $"it is still at {at}");
        Assert.True(car.Latest.InWorld.X > 3 && car.Latest.Speed > 2, $"the car stands at {car.Latest.InWorld}");
        Assert.InRange(highest, 0, .15f);
        Assert.Equal(0, worst);
    }

    /// <summary>From all sides. The wind of an ordinary day is 12 m/s at the ground.</summary>
    [Fact]
    public void It_stays_in_an_ordinary_wind_and_goes_in_a_storm()
    {
        float Moves(float wind, float degrees)
        {
            var things = new Movables([new("nobori_cafe", default, 0, degrees * MathF.PI / 180)], Things.Kinds) { Wind = new(wind, 0), Air = TinyTown.Rules.WindThings };
            for (int i = 0; i < 120 * 4; i++) things.Step((float)Car.Step, new Level(), default);
            return things.Place(0, default).At.X;
        }
        float most = new[] { 0f, 45, 90, 135 }.Max(d => Moves(32, d));
        output.WriteLine($"{most:0.0} m in 4 s of 32 m/s");
        foreach (float d in new[] { 0f, 45, 90, 135 }) Assert.Equal(0, Moves(13, d));
        Assert.True(most > .5f, $"{most} m");
    }
}
