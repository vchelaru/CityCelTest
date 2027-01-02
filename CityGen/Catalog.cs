namespace CityGen;

/// <summary>Sizes of the pieces, as the Blender builders in 3d-art/japan.py make them. Local space: front at y = 0 facing -y, x centered.</summary>
public static class Catalog
{
    static readonly HashSet<string> BuildingKinds = new() { "zakkyo", "ramen", "konbini", "house", "townhouse", "apartment", "machiya", "kura", "station", "shrine", "office", "warehouse", "pagoda", "school", "home", "rowhome" };

    static readonly HashSet<string> OtherKinds = new() { "shop", "blade", "trade", "torii", "lantern", "arch", "pole", "light", "tree", "vending", "guardrail", "railfence", "radiotower", "crane", "containers",
        "nobori", "edge", "step", "carport", "gantry", "car", "truck", "taxi", "track", "train", "traincar", "locomotive", "flatcar", "bufferstop", "freightbox", "forklift", "freighttruck", "railboom", "raillamp", "rooflamp", "tower", "mountain", "hill", "boat", "ship", "lamp", "grove", "carbody", "wheel", "far", "yard", "crate", "carton", "can", "woods", "cedars", "bamboo", "hasa", "stubs", "ripe", "young", "scarecrow", "hokora", "shed", "woodpole", "stakes", "mast", "firm", "susuki", "bench", "cone", "barrel", "crown", "footbridge", "booth", "board", "lettering", "railsignal", "railgate", "tuft", "pampas", "flowers", "reeds", "rocks", "shrub", "driftwood", "rowboat", "fence", "skerry", "buoy", "floats", "trawler", "planter", "shopbench", "cumulus", "castle", "culvert" };
    /// <summary>What can stand around a landmark of the buildings folder.</summary>
    public static readonly string[] Things = { "tree_1_7", "tree_2_7", "tree_1_10", "tree_2_10", "tree_1_14", "tree_2_14", "lantern", "torii", "railfence", "guardrail", "vending_red", "vending_blue", "car", "taxi", "truck",
        "boat", "ship", "containers_1", "containers_2", "containers_3", "planter", "shopbench",
        "freightbox_1", "freightbox_2", "freightbox_3", "forklift", "forklift_teal", "freighttruck_0", "freighttruck_1", "freighttruck_2", "lamp" };
    /// <summary>The shops that show no goods before them put out a flag on a pole instead, in a foot that holds it: the piece nobori_ with the kind of the shop.</summary>
    public static readonly string[] Nobori = { "book", "drug", "cafe", "bakery", "bento", "pizza" };
    /// <summary>How far from the front its middle stands. With its foot it ends under half a meter from the wall, which is the narrowest sidewalk: it is on the shop's side of every curb, and where the asphalt reaches the houses it is at the wall.</summary>
    public const double NoboriOut = .3;
    /// <summary>These stand turned across the sidewalk, the pole at the wall, and read from both ends of the street. Their middle is this far from the front, so the foot clears the posts of the front.</summary>
    public static readonly string[] NoboriAcross = { "pizza" };
    public const double NoboriAcrossOut = .5;
    /// <summary>What gives way to a car and to a strong wind and stands before a house: never a part of the house's model. Any building of the buildings folder can put these before its front wall.</summary>
    public static readonly string[] Loose = ["planter", "shopbench", .. Nobori.Select(k => "nobori_" + k)];
    public static bool IsLoose(string name) => Array.IndexOf(Loose, name) >= 0;
    /// <summary>What stands until a car pushes it away: a parked car, a vending machine and what is loose.</summary>
    public static bool GivesWay(string name) => Kind(name) == "vending" || name is "car" or "taxi" or "truck" || IsLoose(name);

    /// <summary>The loose things that belong to a building, wherever it is placed. Measured as the building.</summary>
    public static IEnumerable<Thing> Before(string building) =>
        Kind(building) == "machiya" ? new[] { new Thing("shopbench", -Width(building) * .25, -.45, 0, "") }
        : Kind(building) == "shop" ? building.Split('_') is var shop && Array.IndexOf(Nobori, shop[1]) >= 0 ? new[] { Array.IndexOf(NoboriAcross, shop[1]) >= 0 ? new Thing("nobori_" + shop[1], -int.Parse(shop[2]) / 10.0 * .42, -NoboriAcrossOut, 270, "") : new Thing("nobori_" + shop[1], -int.Parse(shop[2]) / 10.0 * .42, -NoboriOut, 0, "") } : []
        : OwnType(building) is { IsLandmark: false } own ? own.Things : Enumerable.Empty<Thing>();
    static Dictionary<string, BuildingType> _own = new();

    /// <summary>The types of the buildings folder, which every layout from now on may use.</summary>
    public static void Use(IEnumerable<BuildingType> own) => _own = own.ToDictionary(t => t.Name);
    public static IEnumerable<BuildingType> Own => _own.Values;
    public static BuildingType? OwnType(string name) => _own.GetValueOrDefault(name);
    /// <summary>Where the name of a building of this type stands, or null when it has no sign for one.</summary>
    public static NameSpot? NameSpot(string type) => type == "school" ? new(0, -1.66, 6.4, 5.9, .92, "小学校", "indigo") : OwnType(type)?.Sign;
    public static bool IsBuiltIn(string kind) => BuildingKinds.Contains(kind) || OtherKinds.Contains(kind);

    /// <summary>Pieces whose models the game makes itself, see MadeHere.cs, and that have no file.</summary>
    public static bool InCode(string name) => Kind(name) is "castle" or "culvert" or "rooflamp" || IsHomeShape(name) || name.StartsWith("far_") && Kind(name[4..]) is "home" or "rowhome";

    /// <summary>The model that a home of HomeShapes.cs is made from, or null. The one for the distance, far_ and its name, is made from the far model of that one in the same way.</summary>
    public static string? HomeFrom(string piece) => piece.StartsWith("far_") ? HomeFrom(piece[4..]) is { } near ? "far_" + near : null : Kind(piece) switch { "home" => "house" + piece[4..], "rowhome" => "townhouse", _ => null };

    /// <summary>The houses that streets are made of, by the hundred in a large town: each has a simpler model for the distance. A new kind of house belongs here too; FarHouseTests names those that are left out.</summary>
    public static bool IsHouse(string name) => Kind(name) is "machiya" or "trade" or "house" or "townhouse" or "kura" or "home" or "rowhome";

    public static string Kind(string name) => name.Split('_')[0];
    public static bool IsBuilding(string name) => BuildingKinds.Contains(Kind(name)) || _own.ContainsKey(name);

    /// <summary>What HomeShapes.cs makes, without a file.</summary>
    public static bool IsHomeShape(string name) => Kind(name) is "home" or "rowhome" or "edge" or "step" or "carport";

    /// <summary>Width from a name like zakkyo_56x5 or house_74 (tenths of a meter).</summary>
    public static double Width(string name) => Kind(name) switch
    {
        "ramen" => 6, "konbini" => 12, "townhouse" or "rowhome" => 5.2, "kura" => 5, "station" => 12.2, "shrine" => 11.6, "pagoda" => 9, "school" => 44,
        _ when OwnType(name) is { } own => own.Width,
        _ => int.Parse(name.Split('_')[1].Split('x')[0]) / 10.0,
    };

    /// <summary>m from the middle of a building to its door, to the right as seen from the street.</summary>
    public static double Door(string name) => OwnType(name)?.Door ?? Kind(name) switch { "machiya" => Width(name) * .26, "house" => 2.2, "townhouse" => 1.65, _ => 0 };

    /// <summary>How many floors a building has, or 0 where nothing says: the number after the x of a name such as zakkyo_56x5 or office_120x9a, and for a type of the buildings folder its "floors" line.</summary>
    public static int Floors(string name)
    {
        if (OwnType(name) is { } own) return own.Floors;
        if (Kind(name) is not ("zakkyo" or "apartment" or "office") || name.LastIndexOf('x') is not (> 0 and var x)) return 0;
        int end = x + 1;
        while (end < name.Length && char.IsAsciiDigit(name[end])) end++;
        return int.TryParse(name.AsSpan(x + 1, end - x - 1), out int floors) ? floors : 0;
    }

    /// <summary>What hides the view: the footprint without the low garden wall.</summary>
    public static Rect Walls(string name) => Kind(name) == "house" ? new(-Width(name) / 2, 0, Width(name) / 2, 7) : Footprint(name);

    /// <summary>What a building has that says nothing else: the eaves of a small house.</summary>
    public const double LowEaves = 2.9;

    /// <summary>The height from which on parts of a building stick out over its walls, so far that the camera beside it would be in them: eaves, balconies, an upper floor.</summary>
    public static double Eaves(string name) => Kind(name) switch
    {
        "zakkyo" => 4.6, "kura" or "warehouse" => 4.4, "station" => 4.2, "pagoda" => 4, "office" => 3.8, "school" => 3.5, "shrine" => 3.2,
        "apartment" or "konbini" => 9, "townhouse" or "rowhome" => 2.7,
        _ => OwnType(name)?.Eaves ?? LowEaves,
    };

    /// <summary>What hides a car from the camera.</summary>
    public static Rect[] Hiding(string name) => OwnType(name) is { Solids.Count: > 0 } own ? own.Solids.Where(s => s.Tall).Select(s => s.Area).ToArray() : new[] { Walls(name) };

    /// <summary>Walls, and the garden wall of a house.</summary>
    public static Rect Footprint(string name)
    {
        double w = Width(name) / 2;
        return Kind(name) switch
        {
            "zakkyo" => new(-w, 0, w, 9), "konbini" => new(-w, 0, w, 8.5), "ramen" or "townhouse" or "rowhome" or "machiya" => new(-w, 0, w, 8), "home" => new(-w, 0, w, 7),
            "apartment" => new(-w, -1.15, w, 8), "kura" => new(-w, 0, w, 7), "house" => new(-w - .9, -2.75, w + .9, 7),
            "office" => new(-w, 0, w, Width(name) > 14 ? 14.6 : 12.6), "warehouse" => new(-w, 0, w, 12), "pagoda" => new(-w, -w, w, w), "school" => new(-w, 0, w, 9),
            "station" => new(-w, -1.35, w, 6.8), "shrine" => new(-w, -3.1, w, 7.9),
            _ when OwnType(name) is { } own => new(-w, 0, w, own.Depth),
            _ => throw new ArgumentException(name),
        };
    }

    /// <summary>Where the five trees of a piece of woods or cedars stand, as in art/countryside.py.</summary>
    public static IEnumerable<(double X, double Y)> Trunks(string name) => name.Split('_') is { Length: > 1 } part ? Trunks(int.Parse(part[1])) : Trunks(3);
    static IEnumerable<(double X, double Y)> Trunks(int seed) => Enumerable.Range(0, 5).Select(i =>
    {
        double a = i * 2 * Math.PI / 5 + seed, r = 2.2 + 1.3 * ((i * 2 + seed) % 3) / 2.0;
        return (r * Math.Cos(a), r * Math.Sin(a));
    });

    /// <summary>
    /// What ends the light of a headlamp, for a building whose box of Solids is larger than what stands there at the height of a lamp: the walls of a house, and the
    /// block wall of its garden where house() in art/japan.py builds it. That wall ends 1.85 m behind the front, and the gate has bars. null: its Solids.
    /// </summary>
    public static Rect[]? StopsLight(string name)
    {
        if (Kind(name) != "house") return null;
        double w = Width(name) / 2 + .8;
        return [Walls(name), new(-w - .09, -2.69, 1.48, -2.51), new(2.92, -2.69, w + .09, -2.51), new(-w - .09, -2.65, -w + .09, 1.85), new(w - .09, -2.65, w + .09, 1.85)];
    }

    public static Rect[] Solids(string name)
    {
        Rect Box(double x, double y, double hx, double hy) => new(x - hx, y - hy, x + hx, y + hy);
        if (OwnType(name) is { Solids.Count: > 0 } own) return own.Solids.Select(s => s.Area).ToArray();
        if (name == "shrine") return new[] { new Rect(-4.8, -.9, 4.8, 6.9), new Rect(-2.2, -3, 2.2, -.9) };      // its base and the steps, without the eaves
        if (IsBuilding(name)) return new[] { Footprint(name) };
        var part = name.Split('_');
        switch (part[0])
        {
            case "shop" when part[1] is "fruit" or "flower" or "fish":
                double w = int.Parse(part[2]) / 10.0;
                return new[] { Box(-w * .2, -.45, 1.05, .45) };                 // crates of goods in front
            case "culvert": return new[] { Box(0, .2, 1.7, .2) };
            case "castle": return new[] { Box(0, 0, 48, 38) };
            case "torii": return new[] { Box(-3.5, 0, .37, .37), Box(3.5, 0, .37, .37) };
            case "arch":
                double half = int.Parse(part[1]) / 10.0;
                return new[] { Box(-half, 0, .26, .26), Box(half, 0, .26, .26) };
            case "lantern": return new[] { Box(0, 0, .42, .42) };
            case "pole": case "light": return new[] { Box(0, 0, .18, .18) };
            case "tree": return new[] { Box(0, 0, .2, .2) };
            case "footbridge":                                     // its columns, and the stairs along the sidewalk
                double span = int.Parse(part[1]) / 10.0;
                return new[] { Box(-span - 1, 0, .4, .4), Box(span + 1, 0, .4, .4), Box(-span - 2.4, 6.5, .9, 4), Box(span + 2.4, 6.5, .9, 4) };
            case "booth": return new[] { Box(0, 0, .5, .5) };
            case "crown": return new[] { Box(0, 0, .3, .3) };
            case "woods": case "cedars": return Trunks(name).Select(t => Box(t.X, t.Y, .25, .25)).ToArray();
            case "bamboo": return new[] { Box(0, 0, 1.6, 1.6) };
            case "hasa": return new[] { Box(0, 0, 3.0, .15) };
            case "hokora": return new[] { Box(0, .45, .5, .45) };
            case "shed": return new[] { Box(0, 2, 2.6, 2) };
            case "woodpole": return new[] { Box(0, 0, .15, .15) };
            case "stakes": return new[] { Box(-1.5, 0, .06, .06), Box(1.5, 0, .06, .06) };
            case "bench": return new[] { Box(0, 0, .8, .2) };
            case "rocks": return new[] { Box(0, 0, .65, .65), Box(1.15, .4, .35, .35) };
            case "driftwood": return Enumerable.Range(-3, 7).Select(i => Box(i * .55, 0, .22, .22)).ToArray();        // along it, as it lies in any direction
            case "skerry": return [Box(0, 0, 1.4, 1.4), Box(2.3, .8, .8, .8)];
            case "buoy": return [Box(0, 0, .6, .6)];
            case "trawler": return Enumerable.Range(-3, 7).Select(i => Box(i * 1.3, 0, .9, .9)).ToArray();
            case "rowboat": return Enumerable.Range(-2, 5).Select(i => Box(i * .8, 0, .6, .6)).ToArray();
            case "vending": return new[] { Box(0, .36, .53, .36) };
            case "planter": return new[] { Box(0, 0, .65, .2) };
            case "shopbench": return new[] { Box(0, 0, .7, .2) };
            case "nobori": return new[] { Box(0, 0, .35, .15) };
            case "railsignal": return new[] { Box(.32, 0, .42, .24) };       // the mast, and the box that holds the barrier
            case "railgate": return new[] { Box(0, 0, .24, .24) };
            case "edge": return new[] { Box(0, 0, .5, part[1] == "hedge" ? .3 : .12) };
            case "carport": return new[] { Box(-1.12, -1.55, .05, .05), Box(1.12, -1.55, .05, .05), Box(-1.12, 1.55, .05, .05), Box(1.12, 1.55, .05, .05) };
            case "guardrail": return new[] { Box(0, 0, 2, .06) };
            case "railfence": return new[] { Box(0, 0, 4.5, .06) };
            case "tower": return new[] { Box(0, 0, 7.35, 7.35) };
            case "radiotower": return new[] { Box(-12, -12, .95, .95), Box(12, -12, .95, .95), Box(-12, 12, .95, .95), Box(12, 12, .95, .95), Box(0, 0, 4.2, 4.2) };
            case "crane": return new[] { Box(-7, -5, .9, .9), Box(7, -5, .9, .9), Box(-7, 5, .9, .9), Box(7, 5, .9, .9) };
            case "containers": return new[] { Box(0, 0, 3.05, 1.22) };
            case "freightbox": return new[] { Box(0, 0, 7.5, 2.5) };
            case "forklift": return new[] { part.Length > 1 ? new Rect(-1.83, -4, 1.83, 2.25) : new Rect(-1.1, -3.7, 1.1, 2.25) };
            case "freighttruck": return new[] { Box(0, 0, 4.35, 1.2) };
            case "flatcar": return new[] { Box(0, 0, 9.8, 1.25) };           // one that stands. Those of a train are bodies of their own
            case "bufferstop": return new[] { new Rect(-.35, -1.25, 1.55, 1.25) };
            case "gantry": return new[] { Box(5, 0, .25, .25) };
            case "car": return new[] { Box(0, 0, 1.5, .74) };
            case "truck": return new[] { Box(0, 0, 1.65, .74) };
            case "taxi": return new[] { Box(0, 0, 2.02, .82) };
            default: return Array.Empty<Rect>();
        }
    }
}
