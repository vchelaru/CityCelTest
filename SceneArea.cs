using CityGen;
using Effects;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>The models of the pieces, each loaded when the first copy of it needs it, and shared by all areas.</summary>
sealed class PieceModels(ToGraphics? graphics, Palette palette) : IDisposable
{
    readonly Dictionary<string, (CelModel Model, CelModel? Far, CelModel? Farthest, CelModel? Distant)> _models = new();

    public (CelModel Model, CelModel? Far, CelModel? Farthest, CelModel? Distant) this[string piece] => _models[piece];

    /// <summary>Loads it, if it isn't there. In short steps, see Beside. Different ones can load at the same time, while nobody uses any.</summary>
    public IEnumerable<object?> Load(string piece)
    {
        lock (_models) if (_models.ContainsKey(piece)) yield break;
        CelModel model = null!;
        CelModel? far = null, farthest = null, distant = null;
        foreach (var step in LandWoods.Is(piece) ? LandWoods.Model(graphics, piece, palette, false) : CelModel.Steps(graphics, CityFiles.Model(piece), palette))
            if (step == null) yield return null; else model = step;
        if (LandWoods.Is(piece) || CityFiles.HasFar(piece))
            foreach (var step in LandWoods.Is(piece) ? LandWoods.Model(graphics, piece, palette, true) : CelModel.Steps(graphics, CityFiles.Model("far_" + piece), palette))
                if (step == null) yield return null; else far = step;
        if (!LandWoods.Is(piece) && CityFiles.HasFarthest(piece))
            foreach (var step in CelModel.Steps(graphics, CityFiles.Model("far_far_" + piece), palette))
                if (step == null) yield return null; else farthest = step;
        if (LandWoods.For(piece) is { } other)
            foreach (var step in LandWoods.Model(graphics, other, palette, false))
                if (step == null) yield return null; else distant = step;
        lock (_models) _models[piece] = (model, far, farthest, distant);
    }

    readonly List<Fronts.Joined> _fronts = new();
    int _joined;

    /// <summary>The models that the shop fronts share, for all that are loaded. In short steps, with null for those that have no result.</summary>
    public IEnumerable<Fronts.Joined[]?> Fronts()
    {
        CelModel[] all;
        Dictionary<CelModel, CelModel?> fars;
        lock (_models) (all, fars) = (_models.Where(m => CityCelTest.Fronts.Is(m.Key)).Select(m => m.Value.Model).ToArray(), _models.Where(m => CityCelTest.Fronts.Is(m.Key)).ToDictionary(m => m.Value.Model, m => m.Value.Far));
        if (all.Length != _joined)
        {
            _now.Clear();
            foreach (var step in CityCelTest.Fronts.Make(graphics, palette, all, m => fars[m])) if (step == null) yield return null; else _now.Add(step);
            _fronts.AddRange(_now);                              // the ones before may still be drawn
            _joined = all.Length;
        }
        yield return _now.ToArray();
    }
    readonly List<Fronts.Joined> _now = new();

    public void Dispose()
    {
        foreach (var f in _fronts)
        {
            f.Model.Dispose();
            f.Far?.Dispose();
        }
        foreach (var (model, far, farthest, distant) in _models.Values)
        {
            model.Dispose();
            far?.Dispose();
            farthest?.Dispose();
            distant?.Dispose();
        }
    }
}

/// <summary>Makes what is drawn of a region, area by area: its hubs in their order, and then the land. On any thread, and several areas at the same time once their models are loaded.</summary>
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
    /// <summary>The ground of the squares from the last start, while the game starts.</summary>
    public LandKept? Kept { get; set; }
    float Rise(int area) => area < _areas.Length ? (float)_areas[area].Rise : 0;

    public SteamOutlet[] Steam(int area) => area < _built.Region.Hubs.Count ? SteamOutlets.Of(_built.Region.Plan.Hubs[area].Name, _areas[area], (x, y) => _city.HeightAt(x, y) + (float)_areas[area].Rise).ToArray() : [];

    public static bool IsLight(string piece) => Catalog.Kind(piece) == "light";
    public static Copy Below(Copy copy) => copy.By(new(0, 0, -5000));

    /// <summary>The models that the copies in an area need.</summary>
    public IEnumerable<string> Pieces(int area) => (area < _areas.Length ? _areas[area].Pieces : []).Select(p => Tall.Model(p.Name)).Distinct()
        .SelectMany(n => _lights && IsLight(n) ? LightsOf(n[n.LastIndexOf('_')..]) : [n]).Concat(area < _areas.Length ? _areas[area].Pieces.SelectMany(p => Tall.On(p.Name)).Distinct() : []);
    static string[] LightsOf(string size) => ["light_red" + size, "light_yellow" + size, "light_blue" + size];

    /// <summary>The copies of the shared models in an area, by model. In short steps, with null for those that have no result.</summary>
    public IEnumerable<(string, Batch)?> Copies(int area)
    {
        if (area >= _areas.Length) yield break;
        var layout = _areas[area];
        float rise = Rise(area);
        foreach (var g in layout.Pieces.Where(p => !_lights || !IsLight(p.Name)).GroupBy(p => Tall.Model(p.Name)))
        {
            foreach (var _ in _models.Load(g.Key)) yield return null;
            yield return (g.Key, Of(g.Key, g, rise));
        }
        // the boards and masts of offices, whose bodies are copies of one model
        foreach (var g in Tall.On(layout.Pieces, p => _city.HeightAt(p.X, p.Y)).GroupBy(p => p.Name))
        {
            foreach (var _ in _models.Load(g.Key)) yield return null;
            yield return (g.Key, Of(g.Key, g, rise));
        }
        if (!_lights) yield break;
        foreach (var size in layout.Pieces.Where(p => IsLight(p.Name)).GroupBy(p => p.Name[p.Name.LastIndexOf('_')..]))
            foreach (var name in LightsOf(size.Key))
            {
                foreach (var _ in _models.Load(name)) yield return null;
                // all of them stand while the batch groups them, so that each is found where it will show
                var batch = Of(name, size, rise);
                var shown = size.Where(p => p.Name == name).Select(p => ToCopy(p, 0, rise).Place).ToHashSet();
                for (int k = 0; k < batch.Places.Length; k++) if (!shown.Contains(batch.Places[k].Place)) batch.Move(k, Below(batch.Places[k]), batch.From);
                yield return (name, batch);
            }
    }

    /// <summary>In how many shadow maps a thing is. A texel of the last one is .4 m wide, and of the third .1 m: there a flower, a hedge, a pole and a sign on a wall throw no shadow that is seen.</summary>
    static int Shaded(string kind, float high) => kind is "flowers" or "tuft" ? 2 : kind is "blade" or "trade" or "pole" or "lamp" or "lantern" or "vending" || high < 1.6 && kind != "car" ? 3 : CelRenderer.CascadeCount;

    float Step(Piece p) => _stepped.Contains(p) ? .008f : 0;

    Batch Of(string piece, IEnumerable<Piece> copies, float rise)
    {
        string kind = Catalog.Kind(piece);
        var (model, far, farthest, distant) = _models[piece];
        return new(model, copies.Select(p => ToCopy(p, Step(p), rise)).ToArray(), kind is not ("hill" or "tower" or "firm" or "lettering"), part: true, trees: CityFiles.IsTree(piece))
        {
            From = _built.Middle, Far = far, Farthest = farthest, Distant = distant, Tinted = kind is "hill" ? Tinted.Mountain : Tinted.City, GlintStrength = kind is "car" or "taxi" or "truck" ? 1 : .6f, FarShadows = CityFiles.IsTree(piece) ? 2 : CelRenderer.CascadeCount - 1,
            ShadowMaps = Shaded(kind, model.Box.Max.Z),
            Until = _built.Tiles != null && (FarTowns.Has(piece) || Tall.IsOn(piece) || kind == "lettering") ? FarTowns.From : float.MaxValue,
        };
    }

    /// <summary>The whole land roughly, with a section for each of its squares.</summary>
    public Batch? Whole { get; private set; }
    /// <summary>Its towns, for where they are too far away for their models.</summary>
    public FarTown[] Towns { get; private set; } = [];
    /// <summary>The heights of the whole land, for the shade of its mountains.</summary>
    public HillShade? Hills { get; private set; }

    public IEnumerable<string> TreeModels => _built.Region.Plan.Land is { } land ? LandTrees.Models(land.Land).Concat(LandThings.Models).Concat(LandWoods.Models) : [];

    /// <summary>The trees of a square of the land, by model: copies of shared models, as in Copies, but only where the ground is complete.</summary>
    public IEnumerable<(string, Batch)?> Trees(int area)
    {
        if (area < _areas.Length) yield break;
        // a quarter of the square at a time
        foreach (var g in _built.Tiles![area - _areas.Length].Trees.GroupBy(t => (t.Model, Math.Floor(t.X / LandTile.Size * 2), Math.Floor(t.Y / LandTile.Size * 2))))
        {
            foreach (var _ in _models.Load(g.Key.Model)) yield return null;
            var (model, far, farthest, distant) = _models[g.Key.Model];
            var from = _built.Tiles.At(area - _areas.Length) is var r ? CarPhysics.Car.Near(new((float)(r.X0 + r.X1) / 2, (float)(r.Y0 + r.Y1) / 2)) : default;
            yield return (g.Key.Model, new Batch(model, g.Select(t => new Copy(new Vector4((float)(t.X - from.X), (float)(t.Y - from.Y), (float)t.Z, (float)(t.Turn * Math.PI / 180)), Copy.Leaning(t.East, t.North, t.Sizes))).ToArray(), true, part: true, cell: 50, trees: true) { From = from, Far = far, Farthest = farthest, Distant = distant, FarShadows = 2 });
        }
        foreach (var t in Things(_built.Tiles[area - _areas.Length])) yield return t;
    }

    /// <summary>What stands for the trees of a square whose ground isn't there, see LandWoods.</summary>
    public IEnumerable<(string, Batch)?> Woods(int area, bool thin) => LandWoods.Batches(_built.Tiles!, area - _areas.Length, _models, thin);

    /// <summary>They are drawn as trees, but closer by, and throw shadows only close to the eye.</summary>
    IEnumerable<(string, Batch)?> Things(LandTile tile)
    {
        var from = CarPhysics.Car.Near(new((float)(tile.X0 + LandTile.Size / 2), (float)(tile.Y0 + LandTile.Size / 2)));
        var things = tile.Things;
        var numbers = new Dictionary<string, List<int>>();
        for (int i = 0; i < things.Length; i++) (numbers.TryGetValue(things[i].Model, out var l) ? l : numbers[things[i].Model] = []).Add(i);
        foreach (var name in numbers.Keys)
        {
            foreach (var _ in _models.Load(name)) yield return null;
            var (model, far, _, _) = _models[name];
            var copies = new Copy[numbers[name].Count];
            float farther = LandThings.Far(name);
            for (int i = 0; i < copies.Length; i++)
            {
                var t = things[numbers[name][i]];
                copies[i] = new(new Vector4((float)(t.X - from.X), (float)(t.Y - from.Y), (float)t.Z, (float)(t.Turn * Math.PI / 180)), Copy.Leaning(LandThings.Floating(name) ? Copy.Floats : LandThings.Stops(name) ? Copy.Stiff : 0, 0, t.Sizes, farther));
            }
            yield return (name, new Batch(model, copies, true, part: true, cell: 50, trees: true) { From = from, Far = far, FarShadows = CelRenderer.CascadeCount, ShadowMaps = 2, Small = true });
        }
    }

    /// <summary>What only this area has: its ground, wires, rails, ramps and walls. In short steps, with null for those that have no result.</summary>
    public IEnumerable<Batch?> Own(int area, bool atOnce = false)
    {
        if (area >= _areas.Length)
        {
            var tile = _built.Tiles![area - _areas.Length];
            if (Kept is { } kept)
            {
                foreach (var m in new CityMesh(_city).Tile(_graphics, tile, kept)) yield return Fixed(m, true, 0);
                yield break;
            }
            foreach (var _ in tile.Steps()) yield return null;
            foreach (var m in new CityMesh(_city).Tile(_graphics, tile, atOnce)) yield return Fixed(m, true, 0);
            yield break;
        }
        var layout = _areas[area];
        var (region, playground, country) = _built;
        var city = new CityMesh(_city);
        float rise = Rise(area);
        if (layout == region.Land && _built.Tiles is { } tiles)
        {
            // they don't need each other: beside each other where the game waits for them
            IEnumerable<Batch?>[] parts = [Ground(), Far(), Lines(m => m.Roads(_graphics), false), Lines(m => m.Beds(_graphics), false), Lines(m => m.Alongside(_graphics), true)];
            if (atOnce && !Beside.Alone) parts = Beside.Each(parts.Length, i => parts[i].ToArray());
            foreach (var b in parts.SelectMany(p => p)) yield return b;
            yield break;

            IEnumerable<Batch?> Ground()
            {
                foreach (var m in city.Whole(_graphics, tiles, atOnce)) if (m == null) yield return null; else yield return Whole = Fixed(m, false, 0);
                Whole!.Sights = Enumerable.Range(0, tiles.Count).Select(i => new LandWoods.Sight(tiles.Rough, tiles.At(i).X0, tiles.At(i).Y0)).ToArray();
                Hills = city.Hills;
            }

            IEnumerable<Batch?> Far()
            {
                var towns = new List<FarTown>();
                foreach (var t in FarTowns.Of(region, _palette, _built.Middle, (hub, p) => ToCopy(p, Step(p), (float)hub.Rise).Place)) if (t == null) yield return null; else towns.Add(t);
                Towns = towns.ToArray();
            }

            IEnumerable<Batch?> Lines(Func<CityMesh, IEnumerable<CelModel?>> make, bool castsShadow) => make(new CityMesh(city)).Select(m => Fixed(m, castsShadow, rise));
        }
        if (layout == region.Land)
        {
            foreach (var m in city.Land(_graphics).Concat(city.Freeways(_graphics))) yield return Fixed(m, false, rise);
            foreach (var m in city.Rails(_graphics)) yield return Fixed(m, true, rise);
            yield break;
        }
        foreach (var m in city.Ground(_graphics, layout)) yield return Fixed(m, false, rise);
        if (layout.Wires.Any()) yield return Fixed(CityMesh.Wires(_graphics, layout), false, rise);
        if (Works.Has(layout))
        {
            Works works = null!;
            foreach (var step in Works.Steps(layout))
                if (step == null) yield return null; else works = step;
            foreach (var m in city.Shapes(_graphics, works.Faces, works.Edges)) yield return At(works.At, m, true, rise);
        }
        if (BuiltRegion.Is(layout, playground?.At)) foreach (var m in city.Shapes(_graphics, playground!.Faces, playground.Edges)) yield return At(playground.At, m, true, rise);
        if (!BuiltRegion.Is(layout, country?.At)) yield break;
        // the uneven ground casts no shadow: under a low sun its ruts would speckle themselves
        bool bridge = false;
        foreach (var m in city.Country(_graphics, country!))
        {
            yield return At(country!.At, m, bridge, rise);
            bridge |= m != null;
        }
    }

    Batch? Fixed(CelModel? m, bool castsShadow, float rise) => m == null ? null : new(m, new[] { new Vector4(0, 0, rise, 0) }, castsShadow) { From = m.From };

    Batch? At(System.Numerics.Vector2 at, CelModel? m, bool castsShadow, float rise)
    {
        if (m == null) return null;
        var from = CarPhysics.Car.Near(at);
        return new(m, new[] { new Vector4(at.X - from.X, at.Y - from.Y, rise, 0) }, castsShadow) { From = from };
    }

    Copy ToCopy(Piece p, float step, float rise)
    {
        float Paint(int i) => p.Paint.Length > i && p.Paint[i] != "" ? _palette.Number(p.Paint[i]) + 1 : 0;
        var (dx, dy) = Piece.Rotate(0, -step, p.Turn);
        var from = _built.Middle;
        return new Copy(new Vector4((float)(p.X - from.X + dx), (float)(p.Y - from.Y + dy), ((float?)p.Base ?? _city.HeightAt(p.X, p.Y)) + rise + (float)p.Z + step, MathHelper.ToRadians(p.Turn)), CityFiles.IsTree(p.Name) ? Copy.Leaning(0, 0) : Countryside.Waves(p.Name) is (> 0, _) and var (bends, hangs) ? Copy.Waving(bends, hangs) : new Vector4(Paint(0), Tall.Board(p.Name) is { } board ? _palette.Number(board) + 1 : Paint(1), Tall.Lower(p.Name) is < 0 and var lower ? lower : Paint(2), 0));
    }
}
