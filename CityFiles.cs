using System.Security.Cryptography;
using System.Text;
using CarPhysics;
using CityGen;
using Stories;

namespace CityCelTest;

/// <summary>What is on a car besides what it is made of: a package of a quest, and the ram bar. Their models become a part of the car's own, so that it stays one draw and they bend with it.</summary>
public readonly record struct Extras(LoadSize? Load, bool Bar)
{
    /// <summary>On the wire, see Kind.Load: one byte, or nothing when nothing is on it.</summary>
    public byte[] Bytes() => this == default ? [] : [(byte)((Load is { } size ? (int)size + 1 : 0) | (Bar ? Barred : 0))];
    const int Barred = 4;

    /// <summary>What another player's computer says about this car there. Anything may be in it.</summary>
    public static Extras Read(ReadOnlySpan<byte> bytes, CarValues car)
    {
        if (bytes.Length == 0) return default;                           // other bits, and bytes behind it, are of a later version
        var size = (bytes[0] & 3) is > 0 and var s ? (LoadSize)(s - 1) : (LoadSize?)null;
        return new(size is { } l && CityFiles.Load(car, l) != null ? size : null, (bytes[0] & Barred) != 0);
    }
}

/// <summary>Where the city's files are, and which models it needs.</summary>
public static class CityFiles
{
    public static string Root { get; set; } = "";

    /// <summary>The closest folder above with a city.txt.</summary>
    public static string FindRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "city.txt"))) return Root = d.FullName;
        throw new FileNotFoundException("city.txt was not found: run this from the CityCelTest folder");
    }

    public static string Buildings => Path.Combine(Root, "buildings");
    public static string Models => Path.Combine(Root, "Content", "Models", "City");
    public static string Model(string piece) => Path.Combine(Models, piece + ".mesh");

    /// <summary>The model of a package of this size, which lies on this car. Null for a small or medium one in the van: that is out of sight.</summary>
    public static string? Load(CarValues car, LoadSize size) => car.Body == "carbody_van" && size != LoadSize.Large ? null : $"{car.Body.Replace("carbody", "load")}_{size.ToString().ToLowerInvariant()}";

    /// <summary>The model of this car while it carries something: the van's doors stand open for a large one.</summary>
    public static string Body(CarValues car, LoadSize? load) => car.Body == "carbody_van" && load == LoadSize.Large ? "carbody_vanopen" : car.Body;

    /// <summary>The models of the plane: its body, and what moves on it. See PlaneLook.</summary>
    public static readonly string[] Plane = ["plane_body", "plane_prop", "plane_aileron", "plane_flap", "plane_elevator", "plane_rudder", "plane_blades", "plane_disc"];

    /// <summary>The model of the ram bar on this car.</summary>
    public static string Bar(CarValues car) => car.Body.Replace("carbody", "bar");

    /// <summary>The files of the models that are on this car.</summary>
    public static string[] On(CarValues car, Extras extras) => [.. new[] { extras.Load is { } size ? Load(car, size) : null, extras.Bar ? Bar(car) : null }.OfType<string>().Select(Model)];

    /// <summary>faces.txt: "Mr. Sato = neighbor" gives the name on a box the face of Content/Portraits that is called otherwise. Face "": the line isn't written that way.</summary>
    public static IEnumerable<(int Line, string Name, string Face)> ReadFaces(string text) => text.Split('\n').Select((l, i) => (Line: i + 1, Text: l.Split('#')[0].Trim())).Where(l => l.Text != "")
        .Select(l => l.Text.Split('=', StringSplitOptions.TrimEntries) is [{ Length: > 0 } name, { Length: > 0 } face] ? (l.Line, name, face.ToLowerInvariant()) : (l.Line, l.Text, ""));

    /// <summary>Those of the folder's faces.txt, or none.</summary>
    public static (int Line, string Name, string Face)[] Faces(string? root = null) => Path.Combine(root ?? Root, "faces.txt") is var file && File.Exists(file) ? [.. ReadFaces(File.ReadAllText(file))] : [];

    /// <summary>The name of the files of this speaker's face in Content/Portraits: what faces.txt says, or else their own name in small letters.</summary>
    public static string Face(string speaker, string? root = null) => Faces(root).FirstOrDefault(f => f.Face != "" && f.Name.Equals(speaker, StringComparison.OrdinalIgnoreCase)).Face ?? speaker.ToLowerInvariant();

    /// <summary>The picture of somebody who speaks: in this mood, or else as they usually look. Null: there is none of them.</summary>
    public static string? Portrait(string speaker, string mood, string? root = null)
    {
        string who = Face(speaker, root);
        return new[] { $"{who}_{mood.ToLowerInvariant()}", who }.Select(n => Path.Combine(root ?? Root, "Content", "Portraits", n + ".png")).FirstOrDefault(File.Exists);
    }

    /// <summary>The face of everybody who speaks and has no picture yet.</summary>
    public static string Nobody => Path.Combine(Root, "Content", "Portraits", "nobody.png");

    public static string Materials => Path.Combine(Root, "materials.txt");

    /// <summary>As many materials can be the paint of a copy: the first ones, because Cel.fx has no room for more.</summary>
    public const int Paintable = 72;

    /// <summary>The materials that walls, roofs and the like can have.</summary>
    public static HashSet<string> Colors() => File.ReadLines(Materials).Select(l => l.Split(' ')[0]).Where(w => w is not ("" or "#")).Take(Paintable).ToHashSet();

    /// <summary>Every model that this city and these cars are drawn with.</summary>
    public static string[] Pieces(Region region, params CarValues[] cars) => region.All.SelectMany(l => l.Pieces).Select(p => p.Name).Concat(region.Hubs.Any(h => h.Railways.Count > 0) ? Railway.Moving : []).Concat(region.Plan.Rails.SelectMany(r => r.Trains).SelectMany(t => t.Cars).Select(c => c.Model)).Concat(Countryside.Models).Concat(region.Plan.Land is { } land ? LandTrees.Models(land.Land).Concat(LandThings.Models) : []).SelectMany(n => new[] { n, Tall.Model(n) }).SelectMany(n => Catalog.HomeFrom(n) is { } whole ? new[] { n, whole } : [n, .. Tall.On(n)]).Distinct()
        .SelectMany(n => HasFarthest(n) ? new[] { n, "far_" + n, "far_far_" + n } : HasFar(n) ? new[] { n, "far_" + n } : new[] { n }).Append("mountain").Concat(Plane).Concat(Things.Kinds.Values.Where(k => k.Name != Things.Part && !k.Fixed).Select(k => k.Name)).Concat(Things.Wrecks).Concat(cars.SelectMany(c => new[] { c.Body, c.Wheel, Bar(c) }.Concat(Enum.GetValues<LoadSize>().SelectMany(s => new[] { Body(c, s), Load(c, s) }).OfType<string>()))).Distinct().Order(StringComparer.Ordinal).ToArray();

    /// <summary>The files of all cars to choose from, as cars/kei.txt.</summary>
    public static string[] Cars(string? root = null) => Directory.GetFiles(Path.Combine(root ?? Root, "cars"), "*.txt").Select(f => "cars/" + Path.GetFileName(f)).Order(StringComparer.Ordinal).ToArray();

    /// <summary>Another plan than city.txt, or null. It has the towns/ folder beside it, and lies on level land without a land.txt and a drawn.txt.</summary>
    public static string? OtherPlan { get; set; }

    /// <summary>Another land than land.txt, or null. Nothing that is made from it is kept in Content/Land.</summary>
    public static string? OtherLand { get; set; }

    /// <summary>The text files that the city is made of: city.txt, the sections of its towns, those of our own buildings, land.txt and drawn.txt.</summary>
    public static (string Name, string Text)[] CityTexts() => [.. PlanTexts(OtherPlan ?? Path.Combine(Root, "city.txt")),
        .. (Directory.Exists(Buildings) ? Directory.GetFiles(Buildings, "*.txt") : []).Order(StringComparer.Ordinal).Select(f => ("buildings/" + Path.GetFileName(f), File.ReadAllText(f))),
        .. OtherLand is { } land ? new[] { ("land.txt", File.ReadAllText(land)) } : [],
        .. new[] { "land.txt", "drawn.txt" }.Where(f => (f != "land.txt" || OtherLand == null) && OtherPlan == null && File.Exists(Path.Combine(Root, f))).Select(f => (f, File.ReadAllText(Path.Combine(Root, f))))];

    /// <summary>A plan, first and always by the name city.txt, and the sections of its towns: all of towns/ beside it.</summary>
    public static (string Name, string Text)[] PlanTexts(string plan)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(plan))!, towns = Path.Combine(folder, "towns");
        return (Directory.Exists(towns) ? Directory.GetFiles(towns, "*.txt", SearchOption.AllDirectories) : []).Select(f => (Path.GetRelativePath(folder, f).Replace('\\', '/'), File.ReadAllText(f)))
            .OrderBy(f => f.Item1, StringComparer.Ordinal).Prepend(("city.txt", File.ReadAllText(plan))).ToArray();
    }

    /// <summary>The sections of towns among these texts.</summary>
    public static (string Name, string Text)[] Sections((string Name, string Text)[] texts) => Array.FindAll(texts, t => t.Name.StartsWith(RegionPlan.Towns));

    /// <summary>The city that is played, from those texts. The building types are the ones in them from then on.</summary>
    public static Region Read((string Name, string Text)[] texts, Playground playground, Countryside country)
    {
        Use(texts);
        return Steps(texts[0].Text, playground, country, default, Land(texts), Drawn(texts), Sections(texts)).Last()!;
    }

    /// <summary>The building types in these texts are the ones from now on.</summary>
    public static void Use((string Name, string Text)[] texts) => Catalog.Use(texts.Where(t => t.Name.StartsWith("buildings/")).Select(t => BuildingType.Parse(Path.GetFileNameWithoutExtension(t.Name), t.Text)));

    static (string Text, Landscape Land)? _land;

    /// <summary>The land in these texts, or null when they have none. It takes a while to make, so the last one is kept.</summary>
    public static Landscape? Land((string Name, string Text)[] texts)
    {
        if (texts.FirstOrDefault(t => t.Name == "land.txt").Text is not { } text) return null;
        (Kept.Folder, Kept.Only) = OtherLand == null ? (Path.Combine(Root, "Content", "Land"), text) : (null, null);
        if (_land is { } last && last.Text == text) return last.Land;
        var made = new Landscape(new Land(text));
        _land = (text, made);
        return made;
    }

    /// <summary>Another land than the city's, to look at. Nothing of it is kept.</summary>
    public static T Aside<T>(Func<T> make)
    {
        var folder = Kept.Folder;
        Kept.Folder = null;
        try { return make(); }
        finally { Kept.Folder = folder; }
    }

    /// <summary>What these texts say about how the streets were drawn, or null when they don't.</summary>
    public static Drawn? Drawn((string Name, string Text)[] texts) => texts.FirstOrDefault(t => t.Name == "drawn.txt").Text is { } text ? CityGen.Drawn.Parse(text) : null;

    /// <summary>With the building types that there are. at: where the 0,0 of the plan goes.</summary>
    public static Region Build(string plan, Playground playground, Countryside country, System.Numerics.Vector2 at = default) => Steps(plan, playground, country, at).Last()!;

    /// <summary>The same in short steps, see Beside.</summary>
    public static IEnumerable<Region?> Steps(string plan, Playground playground, Countryside country, System.Numerics.Vector2 at, Landscape? land = null, Drawn? drawn = null, (string Name, string Text)[]? sections = null)
    {
        var mistakes = new List<Mistake>();
        Region? region = null;
        foreach (var step in PlanCheck.Steps(plan, Colors(), mistakes, at.X, at.Y, land, drawn, sections))
        {
            region = step;
            yield return null;
        }
        if (region == null) throw new PlanException(PlanCheck.InOrder(mistakes));
        playground.AddTo(region);
        yield return null;
        yield return country.AddTo(region);
    }

    /// <summary>Throws when a model isn't there that this is drawn with.</summary>
    public static void CheckModels(Region region, params CarValues[] cars)
    {
        var missing = Pieces(region, cars).Where(n => !Catalog.InCode(n) && !File.Exists(Model(n))).ToArray();
        if (missing.Length > 0)
            throw new FileNotFoundException($"{missing.Length} pieces have no model yet ({string.Join(", ", missing.Take(6))}...). Build them with the Blender command in README.md, or take a picture with citycli, which does it by itself.");
    }

    /// <summary>One more, for still farther away: of the pieces that stand on the hills in thousands.</summary>
    public static bool HasFarthest(string piece) => Catalog.Kind(piece) is "woods" or "cedars";
    public static bool IsTree(string piece) => Catalog.Kind(piece) is "tree" or "grove" or "woods" or "cedars" or "bamboo" or "crown";
    /// <summary>A simpler model from 250 m on, far_ and its name: trees, things on open ground, our own buildings that say "far", and the kinds that a large town has hundreds of.</summary>
    public static bool HasFar(string piece) => IsTree(piece) || LandThings.Is(piece) || Catalog.OwnType(piece) is { Far: true } || Catalog.Kind(piece) is "zakkyo" or "ramen" or "blade" or "lettering" or "shop" or "office" or "firm" or "apartment" || Catalog.IsHouse(piece);

    /// <summary>Those without a model, and those of the buildings folder whose files are others than the model was made from. Never by the times of the files: git gives them new ones.</summary>
    public static string[] ToExport(IEnumerable<string> pieces)
    {
        var from = MadeFrom();
        return pieces.Where(n => !Catalog.InCode(n) && !File.Exists(Model(n)) || Sources(n) is { } now && from.GetValueOrDefault(n) != now).ToArray();
    }

    /// <summary>Notes that these models are made from the files as they are now. Whoever writes a model says so here.</summary>
    public static void Exported(IEnumerable<string> pieces)
    {
        var from = MadeFrom();
        bool any = false;
        foreach (var n in pieces) if (Sources(n) is { } now) (from[n], any) = (now, true);
        if (!any) return;
        var fresh = Path.Combine(Root, "out", $"made-from-{Environment.ProcessId}.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(fresh)!);
        File.WriteAllText(fresh, "# What each model of a building of ours was made from: a hash of its .py and .txt in buildings/. citycli writes it.\n" + string.Concat(from.Select(f => $"{f.Key} {f.Value}\n")));
        File.Move(fresh, MadeFromFile, true);
    }

    static string MadeFromFile => Path.Combine(Models, "made-from.txt");
    static SortedDictionary<string, string> MadeFrom()
    {
        var from = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (File.Exists(MadeFromFile)) foreach (var line in File.ReadLines(MadeFromFile)) if (line.Split(' ') is [{ Length: > 0 } name, var hash]) from[name] = hash;
        return from;
    }

    /// <summary>A hash of the files that a model of the buildings folder is made from, which one for far away shares with the near one. Null for any other.</summary>
    static string? Sources(string piece)
    {
        while (piece.StartsWith("far_")) piece = piece[4..];
        // not Catalog.Own: a type that "new-building" just made isn't in there yet
        if (!File.Exists(Path.Combine(Buildings, piece + ".txt"))) return null;
        // how many floors it has says nothing to the model: the line can come and go without a new one
        var files = new[] { ".py", ".txt" }.Select(e => Path.Combine(Buildings, piece + e)).Select(f => File.Exists(f) ? string.Join('\n', File.ReadAllText(f).Replace("\r", "").Split('\n').Where(l => !l.StartsWith("floors "))) : "");
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\0', files))))[..16];
    }
}
