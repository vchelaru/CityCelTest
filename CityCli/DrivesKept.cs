using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using CarPhysics;
using CityCelTest;
using CityGen;

namespace CityCli;

/// <summary>
/// The roads between the towns that check drove without trouble, in files that are not committed, so that it drives only those again that a change can touch. One file for each road, with nothing in it but
/// a hash of all that the drives follow from: the ground between the towns and the source files, as LandKept has them, the car, and what lies or stands near the road.
/// A road with trouble has none, so that what check says about it always comes from a drive.
/// </summary>
sealed class DrivesKept(string folder, Region region, string[] car, string[]? sources = null) : CityChecks.IDriven
{
    /// <summary>The source files that a drive follows from, beside those of LandKept. DrivesKeptTests finds one that is missing.</summary>
    internal static readonly string[] Ours = ["Countryside.cs", "HeightField.cs", "LandFar.cs", "Terrain.cs", "Works.cs", "World.cs", "WorldArea.cs", "WorldSource.cs"],
        Checks = ["CityChecks.cs", "HeadlightShade.cs", "Tour.cs"],
        Towns = ["Mistakes.cs", "Plot.cs", "Relief.cs", "TownEdge.cs"],
        Physics = ["Car.cs", "CarBlows.cs", "CarThings.cs", "Guests.cs", "Handling.cs", "Movables.cs", "MovablesJolts.cs", "MovablesWind.cs", "Shelter.cs", "Solid.cs", "Tank.cs", "ThingBlows.cs"];

    /// <summary>All files together, in bytes: some hundred roads.</summary>
    const long Most = 10_000;
    /// <summary>Squares of so many meters. What reaches into the square of a road or one of the two around it counts as near. The car drives at most 40 m past the ends of the road.</summary>
    const double Square = 64;

    internal static readonly Lazy<string[]> Sources = new(() =>
        [.. LandKept.Sources.Value, .. Ours.Select(f => Kept.Source(typeof(World).Assembly, f)), .. Checks.Select(f => Kept.Source(typeof(World).Assembly, f + ".check")), .. Towns.Select(f => Kept.Source(typeof(Land).Assembly, f)), .. Physics.Select(f => Kept.Source(typeof(Car).Assembly, f)), Kept.Source(typeof(DrivesKept).Assembly, "DrivesKept.cs")]);

    readonly Lazy<string> _land = new(() => LandKept.From(region, new Palette(CityFiles.Materials), sources ?? Sources.Value));
    readonly Dictionary<Freeway, byte[]> _hashes = new();

    /// <summary>For the city itself. Null for another plan or land, or for one without a land.</summary>
    public static DrivesKept? Of(Region region) => region.Plan.Land == null || CityFiles.OtherPlan != null || CityFiles.OtherLand != null ? null
        : new(Path.Combine(CityFiles.Root, "out", "driven"), region, City.CarTexts());

    static string Name(Freeway road) => "road_" + road.Plan.Name;
    public bool Has(Freeway road) => Kept.Known(folder, Name(road), _hashes[road] = Kept.Hash([_land.Value, road.Plan.Name, .. car, Near(road)])) != null;
    public void Keep(Freeway road)
    {
        Kept.Put(folder, Name(road), _hashes[road], []);
        LandKept.Clean(folder, Most);
    }

    /// <summary>All that a car on this road can feel of the towns and of what stands beside the road, with every bit of each number.</summary>
    internal string Near(Freeway road)
    {
        static int Index(double v) => (int)Math.Floor(v / Square);
        var near = new HashSet<(int, int)>();
        for (double s = 0; s < road.Line.Length + 10; s += 10)
        {
            var (x, y) = road.Line.At(Math.Min(s, road.Line.Length));
            for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++) near.Add((Index(x) + i, Index(y) + j));
        }
        bool Reaches(Rect r)
        {
            for (int x = Index(r.X0); x <= Index(r.X1); x++) for (int y = Index(r.Y0); y <= Index(r.Y1); y++) if (near.Contains((x, y))) return true;
            return false;
        }

        var all = new StringBuilder();
        var lines = new Dictionary<Curve, int>();                             // many strips and rails lie along one line: it is written once
        foreach (var l in region.All)
        {
            var end = TownEdge.End(l);
            if (!Reaches(end)) continue;
            all.Append("\nplace");
            int hub = region.Hubs.IndexOf(l);
            Write((l.Bounds, l.Rise, end, l.Start, hub >= 0 && region.Plan.Open(region.Plan.Hubs[hub])));
            Write((l.Relief, l.Decks, l.Piers, l.Canals));
            foreach (var f in l.Fences) if (Reaches(new(Math.Min(f.X0, f.X1), Math.Min(f.Y0, f.Y1), Math.Max(f.X0, f.X1), Math.Max(f.Y0, f.Y1)))) Write(f);
            foreach (var s in l.Sections)
            {
                foreach (var p in s.Pieces) if (near.Contains((Index(p.X), Index(p.Y)))) Write((p.Name, p.X, p.Y, p.Z, p.Turn, p.Base, Catalog.Solids(p.Name).ToArray(), Catalog.IsBuilding(p.Name) ? Catalog.Footprint(p.Name) : default));
                foreach (var m in s.Marks) if (Reaches(m.Area)) Write(m);
                foreach (var t in s.Strips) if (Reaches(t.Line.Around)) Write(t);
                foreach (var r in s.Rails) if (Reaches(r.Line.Around)) Write(r);
            }
        }
        return all.ToString();

        // every field of a value, those that nobody else sees too: whoever adds one to a type has it in the hash
        void Write(object? what)
        {
            switch (what)
            {
                case null: all.Append(" -"); return;
                case string s: all.Append(" \"").Append(s).Append('"'); return;
                case double d: all.Append(' ').Append(d.ToString("R", CultureInfo.InvariantCulture)); return;
                case float f: all.Append(' ').Append(f.ToString("R", CultureInfo.InvariantCulture)); return;
                case Curve c when !lines.TryAdd(c, lines.Count): all.Append(" line ").Append(lines[c]); return;
                case IEnumerable many:
                    all.Append(" [");
                    foreach (var one in many) Write(one);
                    all.Append(" ]");
                    return;
            }
            var type = what.GetType();
            if (type.IsPrimitive || type.IsEnum) { all.Append(' ').Append(Convert.ToString(what, CultureInfo.InvariantCulture)); return; }
            all.Append(" (");
            foreach (var f in Fields.GetOrAdd(type, t => t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))) Write(f.GetValue(what));
            all.Append(" )");
        }
    }

    static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, FieldInfo[]> Fields = new();
}
