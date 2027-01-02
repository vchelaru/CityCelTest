using System.Globalization;

namespace CityGen;

/// <summary>What a lot line may say about a type. Floors: the fewest and the most.</summary>
public sealed record LotType(string Name, string[] Options, int Least = 0, int Most = 0);

/// <summary>Where steam comes out of a building: x to the right and y back from the middle of its front wall, z up. Strength 1 is a chimney. With a width and a depth it rises from a surface.</summary>
public sealed record SteamLine(double X, double Y, double Z, double Strength, double Width, double Depth);

/// <summary>Something that stands around a landmark: x to the right of its middle, y back from the sidewalk. Or something loose before any other building, and then y counts from its front wall, below 0 toward the street.</summary>
public sealed record Thing(string Piece, double X, double Y, int Turn, string Color);
/// <summary>Where the name of a building is written: the middle of its letters, measured like its things, and the room for them. Text: what it says when the plan gives no name.</summary>
public sealed record NameSpot(double X, double Y, double Z, double Width, double Height, string Text, string Ink)
{
    public string Piece(string name) => FormattableString.Invariant($"lettering_{Width * 10:0}_{Height * 10:0}_{(name == "" ? Text : name)}_{Ink}");
}
/// <summary>A piece of a landmark's land with another ground, measured like its things.</summary>
public sealed record Ground(string Kind, Rect Area);

/// <summary>
/// A building type that lives in two files: buildings/name.txt says how it stands on its lot and buildings/name.py builds its model.
/// No code mentions it. With land of its own it is a landmark, which landmark lines place instead of lot lines.
/// </summary>
public sealed class BuildingType
{
    public required string Name { get; init; }
    public double Width, Depth, Beside = .4, Front = .1, Eaves = Catalog.LowEaves;
    public int Floors;                                                           // how many it has, for what says where a tall building may stand. 0: nothing says
    public double Door;                                                          // where its door is, to the right of the middle
    public string Paving = "";
    public string[] Walls = Array.Empty<string>(), Roofs = Array.Empty<string>();
    public readonly Dictionary<string, double> Areas = new();                     // how often it comes up by itself

    public readonly List<SteamLine> Steam = new();

    public readonly List<(double X, double Y, double Z, int Width, int Height)> Boards = new();      // billboards, their sizes in tenths of a meter
    public NameSpot? Sign;                                                       // its name, which a line of the plan can change
    public readonly List<(double X, double Z, int Most)> Signs = new();           // columns of signs that stick out from the front wall

    public readonly List<(Rect Area, bool Tall)> Solids = new();                 // what stops a car. None: all of it. Tall: it also hides the car from the camera

    public bool Far;                                                             // it has a simpler model for the distance
    public double LandWidth, LandDepth;                                          // of a landmark
    public bool IsLandmark => LandWidth > 0;
    public int Tracks;                                                           // loading tracks behind its land, which come off a railway that runs past it
    public readonly List<Thing> Things = new();
    public readonly List<Ground> Grounds = new();
    static readonly string[] Pavings = { "pave_sidewalk", "pave_stone", "pave_concrete", "pave_sand", "pave_asphalt" };

    public LotType Lot => new(Name, new[] { Walls.Length > 0 ? "wall" : "", Roofs.Length > 0 ? "roof" : "", Sign != null ? "name" : "" }.Where(o => o != "").ToArray());

    public static BuildingType Parse(string name, string text)
    {
        var type = new BuildingType { Name = CheckName(name) };
        var seen = new HashSet<string>();
        int line = 0;
        foreach (var raw in text.Split('\n'))
        {
            line++;
            var w = raw.Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) continue;
            double[] Numbers(int from, int to) => w.Skip(from).Take(to - from).Select(t => double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ToArray();
            FormatException Bad(string m) => new($"buildings/{name}.txt:{line}: {m}");
            double Number(int i, double least) => w.Length == i + 1 && double.TryParse(w[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= least ? v
                : throw Bad($"write '{string.Join(' ', w.Take(i))}' and one number of {least.ToString(CultureInfo.InvariantCulture)} or more");
            if (w[0] is not ("steam" or "put" or "ground" or "board" or "signs" or "solid") && !seen.Add(w[0] == "area" && w.Length > 1 ? "area " + w[1] : w[0])) throw Bad($"'{w[0]}' is there twice");
            switch (w[0])
            {
                case "width": type.Width = Number(1, 2); break;
                case "depth": type.Depth = Number(1, 2); break;
                case "beside": type.Beside = Number(1, 0); break;
                case "front": type.Front = Number(1, 0); break;
                case "door":
                    type.Door = Numbers(1, w.Length) is [var door] && !double.IsNaN(door) ? door : throw Bad("write it as: door <x>, to the right of the middle as seen from the street");
                    break;
                case "eaves": type.Eaves = Number(1, 0); break;
                case "floors": type.Floors = Number(1, 1) is var n && n == Math.Floor(n) ? (int)n : throw Bad("floors is a whole number"); break;
                case "paving":
                    type.Paving = w.Length == 2 && Pavings.Contains(w[1]) ? w[1] : throw Bad($"paving is one of: {string.Join(", ", Pavings)}");
                    break;
                case "land":
                    var land = Numbers(1, w.Length);
                    if (land.Length != 2 || !land.All(d => d >= 2)) throw Bad("write it as: land <width> <depth>, of 2 or more");
                    (type.LandWidth, type.LandDepth) = (land[0], land[1]);
                    break;
                case "tracks": type.Tracks = Number(1, 1) is var count && count is 1 or 2 or 3 ? (int)count : throw Bad("write it as: tracks <1 to 3>"); break;
                case "ground":
                    var g = Numbers(2, w.Length);
                    if (g.Length != 4 || g.Any(double.IsNaN) || !Pavings.Contains(w[1])) throw Bad($"write it as: ground <{string.Join('|', Pavings)}> <x> <y> <x> <y>, two opposite corners");
                    type.Grounds.Add(new(w[1], Rect.Of(g[0], g[1], g[2], g[3])));
                    break;
                case "put":
                    var p = Numbers(2, 4);
                    if (p.Length != 2 || p.Any(double.IsNaN)) throw Bad("write it as: put <piece> <x> <y> [turn=<degrees>] [color=<name>]");
                    if (!Catalog.Things.Contains(w[1])) throw Bad($"'{w[1]}' is not one of: {string.Join(", ", Catalog.Things)}");
                    var more = w.Skip(4).Select(o => o.Split('=')).ToArray();
                    if (more.FirstOrDefault(o => o.Length != 2 || o[0] is not ("turn" or "color")) is { } odd) throw Bad($"'{string.Join('=', odd)}' is not turn=<degrees> or color=<name>");
                    int turn = 0;
                    if (more.FirstOrDefault(o => o[0] == "turn") is { } to && !(int.TryParse(to[1], out turn) && turn is 0 or 90 or 180 or 270)) throw Bad("turn is 0, 90, 180 or 270");
                    var color = more.FirstOrDefault(o => o[0] == "color")?[1] ?? "";
                    if (color != "" && Catalog.Kind(w[1]) is not ("tree" or "car")) throw Bad($"a {w[1]} has no color: only trees and cars do");
                    type.Things.Add(new(w[1], p[0], p[1], turn, color == "" && Catalog.Kind(w[1]) == "tree" ? "leaf" : color == "" && w[1] == "car" ? "white" : color));
                    break;
                case "board":
                    var o = Numbers(1, w.Length);
                    if (o.Length != 5 || o.Any(double.IsNaN) || o[3] < 2 || o[4] < 1) throw Bad("write it as: board <x> <y> <z> <width> <height>, from the foot of its frame");
                    type.Boards.Add((o[0], o[1], o[2], (int)Math.Round(o[3] * 10), (int)Math.Round(o[4] * 10)));
                    break;
                case "name":
                    var b = Numbers(1, 6);
                    if (w.Length != 8 || b.Length != 5 || b.Any(double.IsNaN) || b[3] < .5 || b[4] < .2) throw Bad("write it as: name <x> <y> <z> <width> <height> <text> <color>, from the middle of its letters");
                    if (!Plan.FitsSign(w[6])) throw Bad($"the text of a name {Plan.SignRule}");
                    type.Sign = new(b[0], b[1], b[2], b[3], b[4], w[6], w[7]);
                    break;
                case "signs":
                    var c = Numbers(1, w.Length);
                    if (c.Length != 3 || c.Any(double.IsNaN) || c[2] < 1) throw Bad("write it as: signs <x> <z of the lowest> <how many at most>");
                    type.Signs.Add((c[0], c[1], (int)c[2]));
                    break;
                case "solid":
                    var q = Numbers(1, 5);
                    if (q.Length != 4 || q.Any(double.IsNaN) || w.Length > 6 || w.Length == 6 && w[5] != "tall") throw Bad("write it as: solid <x> <y> <x> <y> [tall], two opposite corners");
                    type.Solids.Add((Rect.Of(q[0], q[1], q[2], q[3]), w.Length == 6));
                    break;
                case "far": type.Far = w.Length == 1 ? true : throw Bad("write only: far"); break;
                case "steam":
                    var v = w.Skip(1).Select(t => double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ToArray();
                    if (v.Length is not (4 or 6) || v.Any(double.IsNaN) || v.Skip(3).Any(d => d <= 0)) throw Bad("write it as: steam <x> <y> <z> <strength> [<width> <depth>], with a strength and a size above 0");
                    type.Steam.Add(new(v[0], v[1], v[2], v[3], v.Length > 4 ? v[4] : 0, v.Length > 4 ? v[5] : 0));
                    break;
                case "wall": type.Walls = w[1..]; break;
                case "roof": type.Roofs = w[1..]; break;
                case "area":
                    if (w.Length != 3 || !Plan.AreaTypes.Contains(w[1])) throw Bad($"write it as: area <{string.Join('|', Plan.AreaTypes)}> <how often>");
                    type.Areas[w[1]] = Number(2, 0);
                    break;
                default: throw Bad($"'{w[0]}' is not one of: width, depth, beside, front, door, eaves, floors, paving, wall, roof, solid, steam, board, name, signs, far, area, put, and for a landmark: land, tracks, ground");
            }
        }
        if (type.Width == 0 || type.Depth == 0) throw new FormatException($"buildings/{name}.txt: width and depth are missing");
        FormatException Wrong(string m) => new($"buildings/{name}.txt: {m}");
        if (type.Tracks > 0 && !type.IsLandmark) throw Wrong("'tracks' is for landmarks: add 'land <width> <depth>'");
        if (!type.IsLandmark) return type.Grounds.Count == 0 && type.Things.TrueForAll(t => Catalog.IsLoose(t.Piece)) ? type
            : throw Wrong($"'put' and 'ground' are for landmarks: add 'land <width> <depth>', or take them out. Only what is loose can be put before any building: {string.Join(", ", Catalog.Loose)}");
        if (type.Areas.Count > 0 || seen.Contains("beside")) throw Wrong("a landmark stands only where a landmark line puts it, on its own land: take out 'area' and 'beside'");
        if (type.Width > type.LandWidth || type.Front + type.Depth > type.LandDepth)
            throw Wrong(FormattableString.Invariant($"its land of {type.LandWidth} by {type.LandDepth} m is too small: the building is {type.Width} m wide, and reaches {type.Front + type.Depth} m back from the sidewalk"));
        var area = new Rect(-type.LandWidth / 2, 0, type.LandWidth / 2, type.LandDepth);
        if (type.Things.Find(t => !area.Contains(t.X, t.Y)) is { } outside) throw Wrong(FormattableString.Invariant($"the {outside.Piece} at {outside.X} {outside.Y} is not on its land, which is {area.X0} to {area.X1} and 0 to {area.Y1}"));
        if (type.Grounds.Find(t => t.Area.X0 < area.X0 || t.Area.X1 > area.X1 || t.Area.Y0 < 0 || t.Area.Y1 > area.Y1) is { } over) throw Wrong(FormattableString.Invariant($"a ground reaches past its land, which is {area.X0} to {area.X1} and 0 to {area.Y1}"));
        return type;
    }

    public static string CheckName(string name)
    {
        if (name.Length == 0 || !char.IsAsciiLetterLower(name[0]) || !name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c)))
            throw new FormatException($"'{name}' can't be the name of a building type: use only small letters a to z and digits, such as bathhouse");
        if (Catalog.IsBuiltIn(name)) throw new FormatException($"'{name}' is the name of a piece that comes with the city: use another one");
        return name;
    }

    public static List<BuildingType> Load(string folder) =>
        !Directory.Exists(folder) ? new() : Directory.GetFiles(folder, "*.txt").Order(StringComparer.Ordinal).Select(f => Parse(Path.GetFileNameWithoutExtension(f), File.ReadAllText(f))).ToList();
}
