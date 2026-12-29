using CityGen;
using Effects;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>The models of the pieces, each loaded when the first copy of it needs it, and shared by all areas.</summary>
sealed class PieceModels(ToGraphics? graphics) : IDisposable
{
    readonly Dictionary<string, (CelModel Model, CelModel? Far)> _models = new();

    public (CelModel Model, CelModel? Far) this[string piece] => _models[piece];

    /// <summary>Loads it, if it isn't there. In short steps, see Beside.</summary>
    public IEnumerable<object?> Load(string piece)
    {
        if (_models.ContainsKey(piece)) yield break;
        CelModel model = null!;
        CelModel? far = null;
        foreach (var step in CelModel.Steps(graphics, CityFiles.Model(piece)))
            if (step == null) yield return null; else model = step;
        if (CityFiles.HasFar(piece))
            foreach (var step in CelModel.Steps(graphics, CityFiles.Model("far_" + piece)))
                if (step == null) yield return null; else far = step;
        _models[piece] = (model, far);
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

/// <summary>Makes what is drawn of a region, area by area: its hubs in their order, and then the land. By one thread at a time, but any.</summary>
sealed class SceneRegion
{
    readonly BuiltRegion _built;
    readonly CityMesh _city;
    readonly Palette _palette;
    readonly PieceModels _models;
    readonly ToGraphics? _graphics;
    readonly HashSet<object> _stepped;
    readonly Layout[] _areas;
    readonly bool _lights;

    /// <summary>lights: every traffic light is there in red and in blue, and one of the two below the ground.</summary>
    public SceneRegion(BuiltRegion built, Palette palette, PieceModels models, ToGraphics? graphics, bool lights = false)
    {
        _lights = lights;
        (_built, _city, _palette, _models, _graphics, _areas) = (built, new CityMesh(built.Region, palette), palette, models, graphics, built.Region.All.ToArray());
        // Eaves of neighbors overlap, often in the same plane, where they would flicker: every other building stands a little higher and farther out.
        _stepped = _areas.SelectMany(l => l.Pieces).Where(p => Catalog.IsBuilding(p.Name)).Where((_, i) => i % 2 == 1).ToHashSet<object>(ReferenceEqualityComparer.Instance);
    }

    public int Count => _built.Areas;
    float _rise;                                                    // of the area that is made now

    public SteamOutlet[] Steam(int area) => area < _built.Region.Hubs.Count ? SteamOutlets.Of(_built.Region.Plan.Hubs[area].Name, _areas[area], (x, y) => _city.HeightAt(x, y) + (float)_areas[area].Rise).ToArray() : [];

    public static bool IsLight(string piece) => Catalog.Kind(piece) == "light";
    public static Copy Below(Copy copy) => copy.By(new(0, 0, -5000));

    /// <summary>The copies of the shared models in an area, by model. In short steps, with null for those that have no result.</summary>
    public IEnumerable<(string, Batch)?> Copies(int area)
    {
        if (area >= _areas.Length) yield break;
        var layout = _areas[area];
        _rise = (float)layout.Rise;
        foreach (var g in layout.Pieces.Where(p => !_lights || !IsLight(p.Name)).GroupBy(p => p.Name))
        {
            foreach (var _ in _models.Load(g.Key)) yield return null;
            yield return (g.Key, Of(g.Key, g));
        }
        if (!_lights) yield break;
        foreach (var size in layout.Pieces.Where(p => IsLight(p.Name)).GroupBy(p => p.Name[p.Name.LastIndexOf('_')..]))
            foreach (var name in new[] { "light_red" + size.Key, "light_blue" + size.Key })
            {
                foreach (var _ in _models.Load(name)) yield return null;
                // all of them stand while the batch groups them, so that each is found where it will show
                var batch = Of(name, size);
                var shown = size.Where(p => p.Name == name).Select(p => ToCopy(p, 0).Place).ToHashSet();
                for (int k = 0; k < batch.Places.Length; k++) if (!shown.Contains(batch.Places[k].Place)) batch.Move(k, Below(batch.Places[k]), batch.From);
                yield return (name, batch);
            }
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

    /// <summary>The whole land roughly, with a section for each of its squares.</summary>
    public Batch? Whole { get; private set; }

    /// <summary>What only this area has: its ground, wires, rails, ramps and walls. In short steps, with null for those that have no result.</summary>
    public IEnumerable<Batch?> Own(int area)
    {
        if (area >= _areas.Length)
        {
            _rise = 0;
            var tile = _built.Tiles![area - _areas.Length];
            foreach (var _ in tile.Steps()) yield return null;
            foreach (var m in _city.Tile(_graphics, tile)) yield return Fixed(m, false);
            yield break;
        }
        var layout = _areas[area];
        var (region, playground, country) = _built;
        _rise = (float)layout.Rise;
        if (layout == region.Land && _built.Tiles is { } tiles)
        {
            foreach (var m in _city.Whole(_graphics, tiles)) if (m == null) yield return null; else yield return Whole = Fixed(m, false);
            foreach (var m in _city.Roads(_graphics)) yield return Fixed(m, false);
            foreach (var m in _city.Alongside(_graphics)) yield return Fixed(m, true);
            yield break;
        }
        if (layout == region.Land)
        {
            foreach (var m in _city.Land(_graphics).Concat(_city.Freeways(_graphics))) yield return Fixed(m, false);
            foreach (var m in _city.Rails(_graphics)) yield return Fixed(m, true);
            yield break;
        }
        foreach (var m in _city.Ground(_graphics, layout)) yield return Fixed(m, false);
        if (layout.Wires.Any()) yield return Fixed(CityMesh.Wires(_graphics, layout), false);
        if (Works.Has(layout))
        {
            Works works = null!;
            foreach (var step in Works.Steps(layout))
                if (step == null) yield return null; else works = step;
            foreach (var m in _city.Shapes(_graphics, works.Faces, works.Edges)) yield return At(works.At, m, true);
        }
        if (BuiltRegion.Is(layout, playground?.At)) foreach (var m in _city.Shapes(_graphics, playground!.Faces, playground.Edges)) yield return At(playground.At, m, true);
        if (!BuiltRegion.Is(layout, country?.At)) yield break;
        // the uneven ground casts no shadow: under a low sun its ruts would speckle themselves
        bool bridge = false;
        foreach (var m in _city.Country(_graphics, country!))
        {
            yield return At(country!.At, m, bridge);
            bridge |= m != null;
        }
    }

    Batch? Fixed(CelModel? m, bool castsShadow) => m == null ? null : new(m, new[] { new Vector4(0, 0, _rise, 0) }, castsShadow) { From = m.From };

    Batch? At(System.Numerics.Vector2 at, CelModel? m, bool castsShadow)
    {
        if (m == null) return null;
        var from = CarPhysics.Car.Near(at);
        return new(m, new[] { new Vector4(at.X - from.X, at.Y - from.Y, _rise, 0) }, castsShadow) { From = from };
    }

    Copy ToCopy(Piece p, float step)
    {
        float Paint(int i) => p.Paint.Length > i && p.Paint[i] != "" ? _palette.Number(p.Paint[i]) + 1 : 0;
        var (dx, dy) = Piece.Rotate(0, -step, p.Turn);
        var from = _built.Middle;
        return new Copy(new Vector4((float)(p.X - from.X + dx), (float)(p.Y - from.Y + dy), ((float?)p.Base ?? _city.HeightAt(p.X, p.Y)) + _rise + (float)p.Z + step, MathHelper.ToRadians(p.Turn)), new Vector4(Paint(0), Paint(1), Paint(2), 0));
    }
}
