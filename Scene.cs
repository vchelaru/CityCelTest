using CarPhysics;
using CityGen;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>Layer 3: everything that is drawn: of the areas that are there, and what is there always, which are the backdrop, the things that move and the cars to choose from.</summary>
sealed class Scene : IDisposable
{
    readonly Batch[] _always;
    Batch[] _areas = [];
    public readonly Palette Palette;
    /// <summary>Bare: the wheels that lost their caps.</summary>
    public readonly (Batch Body, Batch Wheels, Batch Bare)[] Cars;
    public readonly Batch Mountain;
    /// <summary>Where the mountain is, from the camera.</summary>
    public readonly Vector4 Peak;
    public readonly (Batch Batch, int[] Of)[] Things;
    /// <summary>Those of them that are parked cars, and four wheels for each.</summary>
    public readonly (Batch Wheels, int[] Of) Parked;
    /// <summary>The parked cars that were hit. Null where nothing can be pushed.</summary>
    public readonly PushedCars? Pushed;
    /// <summary>Four for each car of the traffic, in their order. Null without traffic.</summary>
    public readonly Batch? TrafficWheels;
    /// <summary>The same for its delivery trucks, whose wheels are larger. They are the last cars, from this one on.</summary>
    public readonly Batch? TruckWheels, BareTruckWheels;
    public readonly int TrucksFrom = int.MaxValue;
    /// <summary>The wheels without caps of the other cars that were hit, four for each.</summary>
    public readonly Batch? BareWheels;
    /// <summary>The models of Blink, each with a copy for every car of the traffic.</summary>
    public readonly Batch[] Blinkers = [];
    /// <summary>For HitCars, one for each car.</summary>
    public readonly Batch[] Bent = [];
    /// <summary>For LostParts, one for each.</summary>
    public readonly Batch[] Parts = [];
    /// <summary>For VendingMachines, one for each of Things.Wrecks.</summary>
    public readonly Batch[] Machines = [];
    /// <summary>The cars of the other players, while there are any.</summary>
    public Batch[] Others = [];
    /// <summary>What an event puts up for its time, as the wall of the derby. Areas has to be set again after this.</summary>
    public Batch[] Standing = [];
    /// <summary>The lit blinker of the driven car. Its model is that of the car and the side that blinks, and belongs to the game.</summary>
    public readonly Batch? Signal;
    /// <summary>The tail lamps of the driven car as they shine while it brakes.</summary>
    public readonly Batch? Brake;
    /// <summary>The plane, once somebody has flown. Areas has to be set again after this.</summary>
    public Batch[] Planes = [];
    public Batch[] Batches { get; private set; } = [];

    /// <summary>For each kind of person one for each of their pictures, with room for all people of that kind.</summary>
    public readonly Batch[][] People = [];

    /// <summary>home: a hub, whose size says how far away the mountain is.</summary>
    public Scene(ToGraphics graphics, Palette palette, Rect home, CarValues[] cars, Movables? things, int people = 0)
    {
        Palette = palette;
        // ---- the backdrop: always the same way off, so it is loaded larger and stands far behind everything else
        const float far = 7;
        Peak = new Vector4(10 * far, (float)(home.Y1 + 430 - (float)(home.Y0 + home.Y1) / 2) * far, 2.5f - 2.5f * far, 0);
        Mountain = new Batch(new CelModel(graphics, CityFiles.Model("mountain"), palette, far), new Copy[] { new(Peak) }, false) { Tinted = Tinted.Mountain };
        // things that move: a batch for each kind, in their order, which Movables begins with
        Things = Enumerable.Range(0, things?.Count ?? 0).Where(i => things!.Begins(i).Kind != CityCelTest.Things.Part && !things.Kind(i).Fixed).GroupBy(i => things!.Begins(i).Kind).Select(g => (g.Key, All: g.ToArray()))
            .Select(g => (Batch: new Batch(new CelModel(graphics, CityFiles.Model(CityCelTest.Things.Model(g.Key)), palette), new Copy[g.All.Length], true, moves: true) { GlintStrength = 1, ShadowMaps = g.Key == CityCelTest.Things.Can ? 2 : CelRenderer.CascadeCount }, Of: g.All)).ToArray();
        var parked = Enumerable.Range(0, things?.Count ?? 0).Where(i => things!.Begins(i).Kind is var k && CityCelTest.Things.Model(k) != k).ToArray();
        Parked = (new Batch(new CelModel(graphics, CityFiles.Model("wheel"), palette), new Copy[4 * parked.Length], true, moves: true) { ShadowMaps = CelRenderer.CascadeCount - 1 }, parked);
        if (things != null)
        {
            Pushed = new PushedCars(graphics, palette, Enumerable.Range(0, things.Count).Count(i => CityCelTest.Things.Model(things.Begins(i).Kind) == "truckbody"));
            Parts = CityCelTest.Things.Parts.Select(_ => new Batch(Pushed.Whole("carbody"), [SceneRegion.Below(new(Vector4.Zero))], true, moves: true)).ToArray();
            Machines = Array.ConvertAll(CityCelTest.Things.Wrecks, n => new Batch(new CelModel(graphics, CityFiles.Model(n), palette), Enumerable.Repeat(SceneRegion.Below(new(Vector4.Zero)), VendingMachines.Most).ToArray(), true, moves: true));
            Bent = Enumerable.Range(0, HitCars.Most).Select(_ => new Batch(Pushed.Whole("carbody"), [SceneRegion.Below(new(Vector4.Zero))], true, moves: true) { GlintStrength = 1 }).ToArray();
            BareWheels = new Batch(BentCar.BareWheel(graphics, CityFiles.Model("wheel"), palette), Enumerable.Repeat(SceneRegion.Below(new(Vector4.Zero)), 4 * HitCars.Most).ToArray(), true, moves: true);
        }
        Cars = Array.ConvertAll(cars, c => (Body: new Batch(new CelModel(graphics, CityFiles.Model(c.Body), palette), new Copy[1], true) { GlintStrength = 1 }, Wheels: new Batch(new CelModel(graphics, CityFiles.Model(c.Wheel), palette), new Copy[4], true),
            Bare: new Batch(BentCar.BareWheel(graphics, CityFiles.Model(c.Wheel), palette), new Copy[4], true)));
        if (Cars.Length > 0) (Signal, Brake) = (new Batch(Cars[0].Body.Model, [new Copy(new Vector4(0, 0, -5000, 0))], false, moves: true) { Tinted = Tinted.Lamp }, new Batch(Cars[0].Body.Model, [new Copy(new Vector4(0, 0, -5000, 0))], false, moves: true) { Tinted = Tinted.Lamp });
        for (int i = 0; i < cars.Length; i++) PutAway(i);
        if (Traffic(things) is > 0 and var count)
        {
            int trucks = Enumerable.Range(0, things!.Count).Count(i => global::Traffic.CarKind.All.Any(k => k.Wide && k.Model == things.Begins(i).Kind));
            TrafficWheels = new Batch(new CelModel(graphics, CityFiles.Model("wheel"), palette), new Copy[4 * (count - trucks)], true, moves: true) { ShadowMaps = CelRenderer.CascadeCount - 1 };
            if (trucks > 0) (TrucksFrom, TruckWheels, BareTruckWheels) = (count - trucks, new Batch(new CelModel(graphics, CityFiles.Model("wheel_boxtruck"), palette), new Copy[4 * trucks], true, moves: true) { ShadowMaps = CelRenderer.CascadeCount - 1 },
                new Batch(BentCar.BareWheel(graphics, CityFiles.Model("wheel_boxtruck"), palette), Enumerable.Repeat(SceneRegion.Below(new(Vector4.Zero)), 4 * HitCars.Most).ToArray(), true, moves: true));
            Blinkers = Blink.Models(graphics, palette).Select(m => new Batch(m, Enumerable.Repeat(Blink.Dark, count).ToArray(), false, moves: true) { Tinted = Tinted.Lamp }).ToArray();
        }
        if (people > 0) People = Folk.Batches(graphics, people / global::Traffic.PersonKind.All.Length + 1);
        _always = Things.Select(t => t.Batch).Append(Parked.Wheels).Concat(Bent).Concat(BareWheels is { } bare ? [bare] : []).Concat(Parts).Concat(Machines).Concat(TrafficWheels is { } wheels ? [wheels, .. Blinkers] : []).Concat(TruckWheels is { } large ? [large, BareTruckWheels!] : []).Append(Mountain).Concat(People.SelectMany(p => p)).Concat(Stage.Now?.Batches(graphics, palette) ?? []).Concat(Cars.SelectMany(c => new[] { c.Body, c.Wheels, c.Bare })).ToArray();
        Areas = [];
    }

    /// <summary>How many of the things are cars of the traffic.</summary>
    public static int Traffic(Movables? things) => things == null ? 0 : Enumerable.Range(0, things.Count).Count(i => global::Traffic.CarKind.All.Any(k => k.Model == things.Begins(i).Kind));

    /// <summary>Draws these batches of areas from now on.</summary>
    public Batch[] Areas { get => _areas; set => Batches = [.. _areas = value, .. Pushed?.Batches ?? [], .. Others, .. Planes, .. Standing, .. Signal is { } signal ? new[] { signal, Brake! } : [], .. _always]; }

    /// <summary>A car that nobody drives is deep below the ground, where nothing of it is drawn.</summary>
    public void PutAway(int car)
    {
        var (body, wheels, bare) = Cars[car];
        var below = new Copy(new Vector4(0, 0, -5000, 0));
        body.Move(0, below, default);
        for (int i = 0; i < 4; i++) { wheels.Move(i, below, default); bare.Move(i, below, default); }
    }

    public void Dispose()
    {
        foreach (var b in _always.Concat(Pushed?.Batches ?? [])) b.Model.Dispose();
    }
}
