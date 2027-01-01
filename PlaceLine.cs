using System.Globalization;
using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// The line "place ..." of city.txt or towns/ for where the car stands, which P writes in the game, so that nobody has to work out the road, the position and the side.
/// The lines are kept in out/places.txt, the newest last; "citycli talk" names the file.
/// </summary>
public static class PlaceLine
{
    /// <summary>The name in a new line, for its writer to change.</summary>
    public const string Name = "new_place";
    public static string List => Path.Combine(CityFiles.Root, "out", "places.txt");
    const string Intro = "# Places for quests, where the car stood when P was pressed in the game, the newest last. Give each a name of its own, and put its line into the file above it.\n";

    /// <summary>
    /// The line for a car that stands here and heads this way, and the file that the line belongs in: that of the road, or for a road of city.txt also the section of the town that the place is in. The side is the one that the car stands on, and in the
    /// middle of the road the one to its left, where it would stop. Null when it stands on no street of a town.
    /// </summary>
    public static (string Line, string File)? Of(RegionPlan plan, Vector2 at, float heading)
    {
        (Plan Hub, Road Road, double U, double Off)? best = null;
        foreach (var hub in plan.Hubs)
            foreach (var r in hub.Roads)
                if (r.Locate(at.X - hub.X, at.Y - hub.Y, out double u, out double off) && Math.Abs(off) < r.Front + 3 && (best == null || Math.Abs(off) < Math.Abs(best.Value.Off)))
                    best = (hub, r, u, off);
        if (best is not var (town, road, along, beside)) return null;
        if (Math.Abs(beside) < 1)
        {
            var (sin, cos) = MathF.SinCos(heading);
            var left = at + new Vector2(-sin, cos) * 2;
            if (road.Locate(left.X - town.X, left.Y - town.Y, out _, out double there)) beside = there - beside;
        }
        string file = road.Line.File != "" ? road.Line.File.Replace('\\', '/') : town.Sections.Count > 0 ? $"city.txt or a file of towns/{town.Name}/" : "city.txt";
        return (string.Create(CultureInfo.InvariantCulture, $"place {Name} on {road.Name} at {along:0} {CityBuilder.SideName(road, beside > 0 ? 1 : -1)}"), file);
    }

    /// <summary>Adds a line to the list.</summary>
    public static void Add((string Line, string File) place)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(List)!);
        File.AppendAllText(List, $"{(File.Exists(List) ? "" : Intro)}# in {place.File}:\n{place.Line}\n");
    }

    /// <summary>The newest lines of the list, each with its file, or nothing.</summary>
    public static string[] Newest(int most) => File.Exists(List) ? File.ReadAllLines(List).Skip(1).Chunk(2).Where(c => c.Length == 2).TakeLast(most).Select(c => $"{c[1]}   ({c[0][5..].TrimEnd(':')})").ToArray() : [];
}
