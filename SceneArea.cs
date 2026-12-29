using CityGen;
using Effects;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>The models of the pieces, each loaded when the first copy of it needs it, and shared by all areas.</summary>
sealed class PieceModels(ToGraphics graphics) : IDisposable
{
    readonly Dictionary<string, (CelModel Model, CelModel? Far)> _models = new();

    public (CelModel Model, CelModel? Far) this[string piece]
    {
        get
        {
            if (_models.TryGetValue(piece, out var m)) return m;
            return _models[piece] = (new CelModel(graphics, CityFiles.Model(piece)), CityFiles.HasFar(piece) ? new CelModel(graphics, CityFiles.Model("far_" + piece)) : null);
        }
    }

    public void Dispose()
    {
        foreach (var (model, far) in _models.Values)
        {
            model.Dispose();
            far?.Dispose();
        }
    }
}

/// <summary>What is drawn of one area: a hub, or the land of a region with its freeways. Copies: of the shared models. Own: ground, wires, rails, ramps and walls, which only this area has.</summary>
sealed record SceneArea((string Name, Batch Batch)[] Copies, Batch[] Own, SteamOutlet[] Steam) : IDisposable
{
    public void Dispose()
    {
        foreach (var b in Own) b.Model.Dispose();
    }

    /// <summary>One batch for each model, with the copies of all these areas, and then what each of them has of its own. from: a point close by.</summary>
    public static Batch[] Join(IReadOnlyList<SceneArea> areas, System.Numerics.Vector2 from) =>
        areas.SelectMany(a => a.Copies).GroupBy(c => c.Name, c => c.Batch).Select(g => new Batch(g.ToArray(), from)).Concat(areas.SelectMany(a => a.Own)).ToArray();
}

/// <summary>Makes what is drawn of a region, area by area: its hubs in their order, and then the land. By one thread at a time, but any.</summary>
sealed class SceneRegion
{
    readonly BuiltRegion _built;
    readonly CityMesh _city;
    readonly Palette _palette;
    readonly PieceModels _models;
    readonly ToGraphics _graphics;
    readonly HashSet<object> _stepped;
    readonly Layout[] _areas;
    readonly bool _lights;

    /// <summary>lights: every traffic light is there in red and in blue, and one of the two below the ground.</summary>
    public SceneRegion(BuiltRegion built, Palette palette, PieceModels models, ToGraphics graphics, bool lights = false)
    {
        _lights = lights;
        (_built, _city, _palette, _models, _graphics, _areas) = (built, new CityMesh(built.Region, palette), palette, models, graphics, built.Region.All.ToArray());
        // Eaves of neighbors overlap, often in the same plane, where they would flicker: every other building stands a little higher and farther out.
        _stepped = _areas.SelectMany(l => l.Pieces).Where(p => Catalog.IsBuilding(p.Name)).Where((_, i) => i % 2 == 1).ToHashSet<object>(ReferenceEqualityComparer.Instance);
    }

    public IEnumerable<SceneArea> All => _areas.Select(Area);

    SceneArea Area(Layout layout, int index) => new(Copies(layout), Own(layout).ToArray(),
        index < _built.Region.Hubs.Count ? SteamOutlets.Of(_built.Region.Plan.Hubs[index].Name, layout, (x, y) => _city.HeightAt(x, y)).ToArray() : []);

    public static bool IsLight(string piece) => Catalog.Kind(piece) == "light";
    public static Copy Below(Copy copy) => copy.By(new(0, 0, -5000));

    (string, Batch)[] Copies(Layout layout)
    {
        var copies = layout.Pieces.Where(p => !_lights || !IsLight(p.Name)).GroupBy(p => p.Name).Select(g => (g.Key, Of(g.Key, g))).ToList();
        if (!_lights) return copies.ToArray();
        foreach (var size in layout.Pieces.Where(p => IsLight(p.Name)).GroupBy(p => p.Name[p.Name.LastIndexOf('_')..]))
            foreach (var name in new[] { "light_red" + size.Key, "light_blue" + size.Key })
            {
                // all of them stand while the batch groups them, so that each is found where it will show
                var batch = Of(name, size);
                var shown = size.Where(p => p.Name == name).Select(p => ToCopy(p, 0).Place).ToHashSet();
                for (int k = 0; k < batch.Places.Length; k++) if (!shown.Contains(batch.Places[k].Place)) batch.Move(k, Below(batch.Places[k]), batch.From);
                copies.Add((name, batch));
            }
        return copies.ToArray();
    }

    Batch Of(string piece, IEnumerable<Piece> copies)
    {
        string kind = Catalog.Kind(piece);
        var (model, far) = _models[piece];
        return new(model, copies.Select(p => ToCopy(p, _stepped.Contains(p) ? .008f : 0)).ToArray(), kind is not ("hill" or "tower"), part: true)
        {
            From = _built.Middle, Far = far, Tinted = kind is "hill" ? Tinted.Mountain : Tinted.City, GlintStrength = kind is "car" or "taxi" or "truck" ? 1 : .6f,
        };
    }

    IEnumerable<Batch> Own(Layout layout)
    {
        var (region, playground, country) = _built;
        if (layout == region.Land)
        {
            foreach (var m in _city.Land(_graphics).Concat(_city.Freeways(_graphics))) yield return Fixed(m, false);
            foreach (var m in _city.Rails(_graphics)) yield return Fixed(m, true);
            yield break;
        }
        yield return Fixed(_city.Ground(_graphics, layout), false);
        if (layout.Wires.Any()) yield return Fixed(CityMesh.Wires(_graphics, layout), false);
        if (layout.Relief != null)
        {
            var works = new Works(layout);
            yield return At(works.At, _city.Shapes(_graphics, works.Faces, works.Edges), true);
        }
        if (BuiltRegion.Is(layout, playground?.At)) yield return At(playground!.At, _city.Shapes(_graphics, playground.Faces, playground.Edges), true);
        if (!BuiltRegion.Is(layout, country?.At)) yield break;
        // the uneven ground casts no shadow: under a low sun its ruts would speckle themselves
        var (ground, bridge) = _city.Country(_graphics, country!);
        yield return At(country!.At, ground, false);
        yield return At(country.At, bridge, true);
    }

    static Batch Fixed(CelModel m, bool castsShadow) => new(m, new[] { Vector4.Zero }, castsShadow) { From = m.From };

    static Batch At(System.Numerics.Vector2 at, CelModel m, bool castsShadow)
    {
        var from = CarPhysics.Car.Near(at);
        return new(m, new[] { new Vector4(at.X - from.X, at.Y - from.Y, 0, 0) }, castsShadow) { From = from };
    }

    Copy ToCopy(Piece p, float step)
    {
        float Paint(int i) => p.Paint.Length > i && p.Paint[i] != "" ? _palette.Number(p.Paint[i]) + 1 : 0;
        var (dx, dy) = Piece.Rotate(0, -step, p.Turn);
        var from = _built.Middle;
        return new Copy(new Vector4((float)(p.X - from.X + dx), (float)(p.Y - from.Y + dy), ((float?)p.Base ?? _city.HeightAt(p.X, p.Y)) + (float)p.Z + step, MathHelper.ToRadians(p.Turn)), new Vector4(Paint(0), Paint(1), Paint(2), 0));
    }
}
