using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;

namespace CityCli.Commands;

/// <summary>Pictures of one type on an empty road, in all its colors.</summary>
static class ShowCommand
{
    const int Apart = 300;                         // so far that no other one is in the picture

    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("show", argv, 1, 1, "out");
        City.Open();
        var type = args.Positional[0];
        var lots = Plan.LotTypes.Select(t => t.Name).ToArray();
        if (!lots.Contains(type) && !Plan.LandmarkTypes.Contains(type)) throw args.Wrong($"there is no type '{type}'. For lots: {string.Join(", ", lots)}. Landmarks: {string.Join(", ", Plan.LandmarkTypes)}");
        IReadOnlyList<Layout> towns = [];
        string note = "";
        var texts = CityFiles.CityTexts();
        try { towns = Recolored(RegionPlan.Parse(texts[0].Text, CityFiles.Sections(texts))); }
        catch (PlanException) { note = "the plan has mistakes, see check: colors that only its towns give are missing\n"; }
        var (region, looks) = Alone(type, towns);
        var missing = City.ToExport(region);
        Blender.Export(missing);
        var path = Path.GetFullPath(args.Get("out") ?? Path.Combine(CityFiles.Root, "out", $"show_{type}.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var shots = region.Hubs[0].Sections.Where(s => s.Pieces.Count > 0 && (s.Order != null || s.Landmark != null)).SelectMany((s, i) => Views(s, type, looks[i])).ToArray();
        CityGame.Take(new CityRuns(shots, Path.GetDirectoryName(path)!, null) { City = region, Sheet = new(path, 2, shots.Length) });
        return (note + (missing.Length > 0 ? $"exported first: {string.Join(", ", missing)}\n" : "") + path, 0);
    }

    /// <summary>The towns with a walls= or roofs= of their own or of an area. Only there a type can get a color that isn't one of its own, and which one shows only once the town is built.</summary>
    public static IReadOnlyList<Layout> Recolored(RegionPlan plan) =>
        plan.Hubs.Where(h => h.Walls != null || h.Roofs != null || h.Areas.Exists(a => a.Walls != null || a.Roofs != null)).AsParallel().AsOrdered().Select(CityBuilder.Build).ToList();

    /// <summary>A road with nothing but this type, once for every color that its walls or its roof can have by itself or got in one of these towns, and those colors.</summary>
    public static (Region Region, string[] Looks) Alone(string type, IReadOnlyList<Layout> towns)
    {
        var (walls, roofs) = CityBuilder.Colors(type);
        var built = towns.SelectMany(t => t.Sections).SelectMany(s => s.Pieces).Where(p => Catalog.IsBuilding(p.Name) && Catalog.Kind(p.Name) == type).ToList();
        // what has no color of its own there isn't painted, or has another meaning: the balconies of an apartment
        string[] With(string[] own, int slot) => own.Length == 0 ? own : own.Concat(built.Select(p => p.Paint.ElementAtOrDefault(slot) ?? "").Where(c => c != "")).Distinct().ToArray();
        (walls, roofs) = (With(walls, 0), With(roofs, 1));
        bool lot = Plan.LotTypes.Any(t => t.Name == type);
        int count = Math.Max(1, Math.Max(walls.Length, roofs.Length));
        string[] Look(int i) => new[] { walls.Length > 0 ? "wall=" + walls[i % walls.Length] : "", roofs.Length > 0 ? "roof=" + roofs[i % roofs.Length] : "" };
        var looks = Enumerable.Range(0, count).Select(i => string.Join(' ', Look(i)).Trim()).ToArray();
        var lines = looks.Select((look, i) => lot ? $"lot on Row centered at {(i + 1) * Apart} north = {type} {look}" : $"landmark {type} on Row at {(i + 1) * Apart} north");
        var region = RegionBuilder.Build(RegionPlan.Parse($"hub Show Show at 0,0 skyline=hills\nroad Row street 0,0 -> {(count + 1) * Apart},0\n{string.Join('\n', lines)}"));
        foreach (var s in region.Hubs[0].Sections.Where(s => s.Order == null && s.Landmark == null && s.Title != "horizon"))
        {
            s.Pieces.Clear();
            s.Wires.Clear();
            if (s.Title.StartsWith("lot ")) s.Marks.Clear();
        }
        // landmark lines take no colors
        if (!lot && count > 1)
            foreach (var (s, i) in region.Hubs[0].Sections.Where(s => s.Landmark != null).Select((s, i) => (s, i)))
                s.Pieces[s.Pieces.FindIndex(p => p.Name == type)] = s.Pieces.Find(p => p.Name == type)! with { Paint = Look(i).Select(c => c.Split('=')[^1]).ToArray() };
        return (region, looks);
    }

    /// <summary>From the front, and from the front left and a little higher.</summary>
    static IEnumerable<CityRuns.Shot> Views(Layout.Section s, string type, string look)
    {
        // a landmark by its building, and a lot with everything that hangs and stands on it
        var parts = s.Landmark != null ? s.Pieces.Where(p => p.Name == type).ToList() : s.Pieces;
        var materials = new Palette(CityFiles.Materials);
        var box = parts.Select(p =>
        {
            var b = new CelModel(null, CityFiles.Model(p.Name), materials).Box;
            var r = p.ToWorld(new(b.Min.X, b.Min.Y, b.Max.X, b.Max.Y));
            return new BoundingBox(new((float)r.X0, (float)r.Y0, b.Min.Z + (float)p.Z), new((float)r.X1, (float)r.Y1, b.Max.Z + (float)p.Z));
        }).Aggregate(BoundingBox.CreateMerged);
        Vector3 size = box.Max - box.Min, middle = (box.Min + box.Max) / 2;
        const float wide = .70f, high = wide * 9 / 16;                      // the picture's half width and height at 1 m, as in CityGame.Draw
        float back = 1.15f * Math.Max(size.X / 2 / wide, size.Z / 2 / high) + size.Y / 2;
        yield return Shot("front", new(0, -1, 0), back);
        yield return Shot("front left", Vector3.Normalize(new(-.64f, -.77f, .22f)), 1.1f * size.Length() / 2 / MathF.Sin(MathF.Atan(high)));

        CityRuns.Shot Shot(string from, Vector3 way, float far)
        {
            var eye = middle + way * far;
            return new("", $"{type}{(look == "" ? "" : " " + look)}, {from}", 0, 0, 0, Eye: eye with { Z = Math.Max(eye.Z, 1.7f) }, Target: middle);
        }
    }
}
