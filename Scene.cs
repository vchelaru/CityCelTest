using CarPhysics;
using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>Layer 3: everything that is drawn of a region and the cars to choose from. Backdrop: where the mountain and the clouds are, from the camera. Towering: the high clouds around a hub on a hill.</summary>
sealed record Scene(CityMesh City, Palette Palette, Batch[] Batches, (Batch Body, Batch Wheels)[] Cars, Batch Mountain, Batch Clouds, Batch Towering, Copy[] Backdrop, (Batch Batch, int[] Of)[] Things) : IDisposable
{
    /// <summary>Four for each car of the traffic, in their order. Null without traffic.</summary>
    public Batch? TrafficWheels { get; private init; }
    /// <summary>The traffic lights, by model. With traffic every light is in the red and in the blue one.</summary>
    public readonly Dictionary<string, Batch> Lights = new();
    public static bool IsLight(string piece) => Catalog.Kind(piece) == "light";
    public static Copy Below(Copy copy) => copy.By(new(0, 0, -5000));

    public static Scene Build(GraphicsDevice device, Region region, CarValues[] cars, string root, Playground? playground = null, Movables? things = null, Countryside? country = null)
    {
        var home = region.Hubs[0];
        string models = CityFiles.Models;
        var missing = CityFiles.Pieces(region, cars).Where(n => !File.Exists(Path.Combine(models, n + ".mesh"))).ToArray();
        if (missing.Length > 0)
            throw new FileNotFoundException($"{missing.Length} pieces have no model yet ({string.Join(", ", missing.Take(6))}...). Build them with the Blender command in README.md, or take a picture with citycli, which does it by itself.");
        var palette = new Palette(Path.Combine(models, "palette.txt"));
        var city = new CityMesh(region, palette);
        var batches = new List<Batch>();
        var origin = new[] { Vector4.Zero };
        Batch Fixed(CelModel m, bool castsShadow) => new(m, origin, castsShadow) { From = m.From };
        // ---- the backdrop: always the same way off, so it is loaded larger and stands far behind everything else
        const float far = 7;
        var middle = new Vector2((float)(home.Bounds.X0 + home.Bounds.X1) / 2, (float)(home.Bounds.Y0 + home.Bounds.Y1) / 2);
        var backdrop = new Copy[]
        {
            new(new Vector4(10 * far, (float)(home.Bounds.Y1 + 430 - middle.Y) * far, 2.5f - 2.5f * far, 0)),
        }.Concat(Enumerable.Range(0, 4).Select(i => new Copy(new Vector4(-260 * MathF.Sin(i * MathHelper.PiOver2) * far, 260 * MathF.Cos(i * MathHelper.PiOver2) * far, 2.5f - 2.5f * far, i * MathHelper.PiOver2)))).ToArray();
        var mountain = new Batch(new CelModel(device, Path.Combine(models, "mountain.mesh"), far), new[] { backdrop[0] }, false) { Tinted = Tinted.Mountain };
        var clouds = new Batch(new CelModel(device, Path.Combine(root, "Content", "Models", "clouds.mesh"), far), backdrop[1..], false) { Tinted = Tinted.Clouds, GlintStrength = 1 };

        var towering = new Batch(new CelModel(device, Path.Combine(models, "cumulus.mesh"), far), new Copy[] { new(Vector4.Zero) }, false) { Tinted = Tinted.Clouds };

        // Eaves of neighbors overlap, often in the same plane, where they would flicker: every other building stands a little higher and farther out.
        var stepped = region.All.SelectMany(l => l.Pieces).Where(p => Catalog.IsBuilding(p.Name)).Where((_, i) => i % 2 == 1).ToHashSet(ReferenceEqualityComparer.Instance);
        int traffic = things == null ? 0 : Enumerable.Range(0, things.Count).Count(i => global::Traffic.CarKind.All.Any(k => k.Model == things.Begins(i).Kind));
        foreach (var group in region.All.SelectMany(l => l.Pieces).Where(p => traffic == 0 || !IsLight(p.Name)).GroupBy(p => p.Name))
            batches.Add(new Batch(new CelModel(device, Path.Combine(models, group.Key + ".mesh")), group.Select(p => ToCopy(p, city, palette, stepped.Contains(p) ? .008f : 0)).ToArray(),
                Catalog.Kind(group.Key) is not ("hill" or "tower")) 
            {
                Tinted = Catalog.Kind(group.Key) is "hill" ? Tinted.Mountain : Tinted.City,
                GlintStrength = Catalog.Kind(group.Key) is "car" or "taxi" or "truck" ? 1 : .6f,
                Far = CityFiles.HasFar(group.Key) ? new CelModel(device, Path.Combine(models, "far_" + group.Key + ".mesh")) : null,
            });
        var lights = new Dictionary<string, Batch>();
        if (traffic > 0)
            foreach (var size in region.All.SelectMany(l => l.Pieces).Where(p => IsLight(p.Name)).GroupBy(p => p.Name[p.Name.LastIndexOf('_')..]))
                foreach (var name in new[] { "light_red" + size.Key, "light_blue" + size.Key })
                {
                    // all of them stand while the batch groups them, so that each is found where it will show
                    var batch = lights[name] = new Batch(new CelModel(device, Path.Combine(models, name + ".mesh")), size.Select(p => ToCopy(p, city, palette, 0)).ToArray(), true);
                    batches.Add(batch);
                    var shown = size.Where(p => p.Name == name).Select(p => ToCopy(p, city, palette, 0).Place).ToHashSet();
                    for (int k = 0; k < batch.Places.Length; k++) if (!shown.Contains(batch.Places[k].Place)) batch.Move(k, Below(batch.Places[k]), default);
                }
        foreach (var hub in region.Hubs)
        {
            batches.Add(Fixed(city.Ground(device, hub), false));
            if (hub.Wires.Any()) batches.Add(Fixed(CityMesh.Wires(device, hub), false));
        }
        batches.AddRange(city.Land(device).Concat(city.Freeways(device)).Select(m => Fixed(m, false)));
        batches.AddRange(city.Rails(device).Select(m => Fixed(m, true)));
        if (playground != null) batches.Add(new Batch(city.Shapes(device, playground.Faces, playground.Edges), new[] { new Vector4(playground.At.X, playground.At.Y, 0, 0) }, true));
        foreach (var w in Works.In(region)) batches.Add(new Batch(city.Shapes(device, w.Faces, w.Edges), new[] { new Vector4(w.At.X, w.At.Y, 0, 0) }, true));
        if (country != null)
        {
            // the uneven ground casts no shadow: under a low sun its ruts would speckle themselves
            var (ground, bridge) = city.Country(device, country);
            var at = new[] { new Vector4(country.At.X, country.At.Y, 0, 0) };
            batches.Add(new Batch(ground, at, false));
            batches.Add(new Batch(bridge, at, true));
        }
        // things that move: a batch for each kind, in their order, which Movables begins with
        var moving = Enumerable.Range(0, things?.Count ?? 0).GroupBy(i => things!.Begins(i).Kind).Select(g => (g.Key, All: g.ToArray())).Select(g => (Batch: new Batch(
            new CelModel(device, Path.Combine(models, g.Key + ".mesh")), new Copy[g.All.Length], true, moves: true) { GlintStrength = 1 }, Of: g.All)).ToArray();
        batches.AddRange(moving.Select(m => m.Batch));
        var wheels = traffic == 0 ? null : new Batch(new CelModel(device, Path.Combine(models, "wheel.mesh")), new Copy[4 * traffic], true, moves: true);
        if (wheels != null) batches.Add(wheels);
        batches.Add(mountain);
        batches.Add(clouds);
        batches.Add(towering);
        var driven = Array.ConvertAll(cars, c => (Body: new Batch(new CelModel(device, Path.Combine(models, c.Body + ".mesh")), new Copy[1], true) { GlintStrength = 1 },
            Wheels: new Batch(new CelModel(device, Path.Combine(models, c.Wheel + ".mesh")), new Copy[4], true)));
        batches.AddRange(driven.SelectMany(d => new[] { d.Body, d.Wheels }));
        var scene = new Scene(city, palette, batches.ToArray(), driven, mountain, clouds, towering, backdrop, moving) { TrafficWheels = wheels };
        foreach (var (name, batch) in lights) scene.Lights[name] = batch;
        for (int i = 0; i < cars.Length; i++) scene.PutAway(i);
        return scene;
    }

    /// <summary>A car that nobody drives is deep below the ground, where nothing of it is drawn.</summary>
    public void PutAway(int car)
    {
        var (body, wheels) = Cars[car];
        var below = new Copy(new Vector4(0, 0, -5000, 0));
        body.Move(0, below, default);
        for (int i = 0; i < 4; i++) wheels.Move(i, below, default);
    }

    public void Dispose()
    {
        foreach (var b in Batches)
        {
            b.Model.Dispose();
            b.Far?.Dispose();
        }
    }

    static Copy ToCopy(Piece p, CityMesh city, Palette palette, float step)
    {
        float Paint(int i) => p.Paint.Length > i && p.Paint[i] != "" ? palette.Number(p.Paint[i]) + 1 : 0;
        var (dx, dy) = Piece.Rotate(0, -step, p.Turn);
        return new Copy(new Vector4((float)(p.X + dx), (float)(p.Y + dy), ((float?)p.Base ?? city.HeightAt(p.X, p.Y)) + (float)p.Z + step, MathHelper.ToRadians(p.Turn)), new Vector4(Paint(0), Paint(1), Paint(2), 0));
    }
}
