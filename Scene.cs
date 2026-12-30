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
    /// <summary>Towering: the high clouds around a hub on a hill.</summary>
    public readonly Batch Mountain, Clouds, Towering;
    /// <summary>Where the mountain and the clouds are, from the camera.</summary>
    public readonly Copy[] Backdrop;
    public readonly (Batch Batch, int[] Of)[] Things;
    /// <summary>Those of them that are parked cars, and four wheels for each.</summary>
    public readonly (Batch Wheels, int[] Of) Parked;
    /// <summary>The parked cars that were hit. Null where nothing can be pushed.</summary>
    public readonly PushedCars? Pushed;
    /// <summary>Four for each car of the traffic, in their order. Null without traffic.</summary>
    public readonly Batch? TrafficWheels;
    /// <summary>The wheels without caps of the other cars that were hit, four for each.</summary>
    public readonly Batch? BareWheels;
    /// <summary>The models of Blink, each with a copy for every car of the traffic.</summary>
    public readonly Batch[] Blinkers = [];
    /// <summary>For HitCars, one for each car.</summary>
    public readonly Batch[] Bent = [];
    /// <summary>For LostParts, one for each.</summary>
    public readonly Batch[] Parts = [];
    public Batch[] Batches { get; private set; } = [];

    /// <summary>For each kind of person one for each of their pictures, with room for all people of that kind.</summary>
    public readonly Batch[][] People = [];

    /// <summary>home: a hub, whose size says how far away the mountain is.</summary>
    public Scene(ToGraphics graphics, Palette palette, Rect home, CarValues[] cars, string root, Movables? things, int people = 0, bool land = false)
    {
        Palette = palette;
        // ---- the backdrop: always the same way off, so it is loaded larger and stands far behind everything else
        const float far = 7;
        float sky = land ? 60 : far;
        Backdrop = new Copy[]
        {
            new(new Vector4(10 * far, (float)(home.Y1 + 430 - (float)(home.Y0 + home.Y1) / 2) * far, 2.5f - 2.5f * far, 0)),
        }.Concat(Enumerable.Range(0, 4).Select(i => new Copy(new Vector4(-260 * MathF.Sin(i * MathHelper.PiOver2) * sky, 260 * MathF.Cos(i * MathHelper.PiOver2) * sky, land ? -14 * sky : 2.5f - 2.5f * far, i * MathHelper.PiOver2)))).ToArray();
        Mountain = new Batch(new CelModel(graphics, CityFiles.Model("mountain"), palette, far), new[] { Backdrop[0] }, false) { Tinted = Tinted.Mountain };
        Clouds = new Batch(new CelModel(graphics, Path.Combine(root, "Content", "Models", "clouds.mesh"), palette, sky), Backdrop[1..], false) { Tinted = Tinted.Clouds, GlintStrength = 1 };
        Towering = new Batch(new CelModel(graphics, CityFiles.Model("cumulus"), palette, far), new Copy[] { new(Vector4.Zero) }, false) { Tinted = Tinted.Clouds };
        // things that move: a batch for each kind, in their order, which Movables begins with
        Things = Enumerable.Range(0, things?.Count ?? 0).Where(i => things!.Begins(i).Kind != CityCelTest.Things.Part).GroupBy(i => things!.Begins(i).Kind).Select(g => (g.Key, All: g.ToArray()))
            .Select(g => (Batch: new Batch(new CelModel(graphics, CityFiles.Model(CityCelTest.Things.Model(g.Key)), palette), new Copy[g.All.Length], true, moves: true) { GlintStrength = 1 }, Of: g.All)).ToArray();
        var parked = Enumerable.Range(0, things?.Count ?? 0).Where(i => things!.Begins(i).Kind is var k && CityCelTest.Things.Model(k) != k).ToArray();
        Parked = (new Batch(new CelModel(graphics, CityFiles.Model("wheel"), palette), new Copy[4 * parked.Length], true, moves: true), parked);
        if (things != null)
        {
            Pushed = new PushedCars(graphics, palette);
            Parts = CityCelTest.Things.Parts.Select(_ => new Batch(Pushed.Whole("carbody"), [SceneRegion.Below(new(Vector4.Zero))], true, moves: true)).ToArray();
            Bent = Enumerable.Range(0, HitCars.Most).Select(_ => new Batch(Pushed.Whole("carbody"), [SceneRegion.Below(new(Vector4.Zero))], true, moves: true) { GlintStrength = 1 }).ToArray();
            BareWheels = new Batch(BentCar.BareWheel(graphics, CityFiles.Model("wheel"), palette), Enumerable.Repeat(SceneRegion.Below(new(Vector4.Zero)), 4 * HitCars.Most).ToArray(), true, moves: true);
        }
        Cars = Array.ConvertAll(cars, c => (Body: new Batch(new CelModel(graphics, CityFiles.Model(c.Body), palette), new Copy[1], true) { GlintStrength = 1 }, Wheels: new Batch(new CelModel(graphics, CityFiles.Model(c.Wheel), palette), new Copy[4], true),
            Bare: new Batch(BentCar.BareWheel(graphics, CityFiles.Model(c.Wheel), palette), new Copy[4], true)));
        for (int i = 0; i < cars.Length; i++) PutAway(i);
        if (Traffic(things) is > 0 and var count)
        {
            TrafficWheels = new Batch(new CelModel(graphics, CityFiles.Model("wheel"), palette), new Copy[4 * count], true, moves: true);
            Blinkers = Blink.Models(graphics, palette).Select(m => new Batch(m, Enumerable.Repeat(Blink.Dark, count).ToArray(), false, moves: true) { Tinted = Tinted.Lamp }).ToArray();
        }
        if (people > 0) People = Folk.Batches(graphics, people / global::Traffic.PersonKind.All.Length + 1);
        _always = Things.Select(t => t.Batch).Append(Parked.Wheels).Concat(Bent).Concat(BareWheels is { } bare ? [bare] : []).Concat(Parts).Concat(TrafficWheels is { } wheels ? [wheels, .. Blinkers] : []).Append(Mountain).Append(Clouds).Append(Towering).Concat(People.SelectMany(p => p)).Concat(Stage.Now?.Batches(graphics, palette) ?? []).Concat(Cars.SelectMany(c => new[] { c.Body, c.Wheels, c.Bare })).ToArray();
        Areas = [];
    }

    /// <summary>How many of the things are cars of the traffic.</summary>
    public static int Traffic(Movables? things) => things == null ? 0 : Enumerable.Range(0, things.Count).Count(i => global::Traffic.CarKind.All.Any(k => k.Model == things.Begins(i).Kind));

    /// <summary>Draws these batches of areas from now on.</summary>
    public Batch[] Areas { get => _areas; set => Batches = [.. _areas = value, .. Pushed?.Batches ?? [], .. _always]; }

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
