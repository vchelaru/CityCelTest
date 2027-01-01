using CityCelTest;

namespace CityCli.Commands;

/// <summary>
/// The places of a town that a quest can name, on one sheet: a picture of each as "look" shows it in a quest, with the car where the game puts it for that place, and on it the section, the name,
/// the street and what is built there. Each section has a sheet of its own too. What is built and whether a car can stand in the stop come from the city (PlaceFacts), not from the picture.
/// The game is that of QuestShow, so in a game that stays open the second run doesn't wait for one to start.
/// </summary>
static class PlaceSheet
{
    const int Columns = 4;

    public static string Run(CityGen.Region region, string town, string? section, string folder, Microsoft.Xna.Framework.Point size, bool text = false)
    {
        var places = PlaceFacts.Of(region, new World(region), City.Car().Values, town, section);
        string part = section == null ? town : $"{town}/{section}";
        if (places.Count == 0) return $"{part} has no places. A place is a line \"place <name> on <road> at <x or y> <side>\" in city.txt or towns/, which P writes in the game";
        if (text) return string.Join('\n', Words(part, places));
        Directory.CreateDirectory(folder);
        var game = QuestShow.Game(region, size).Game;

        string File(string? of) => Path.Combine(folder, $"{town}{(of == null ? "" : "_" + (of == "" ? "city" : of))}_places.png");
        var whole = new Sheet(File(section), Math.Min(Columns, places.Count), places.Count);
        var sections = section != null ? [] : places.GroupBy(p => p.Section).ToDictionary(g => g.Key, g => (Sheet: new Sheet(File(g.Key), Math.Min(Columns, g.Count()), g.Count()), First: places.IndexOf(g.First())));
        var told = Words(part, places);
        for (int i = 0; i < places.Count; i++)
        {
            var p = places[i];
            game.Put(p.Car.Position, p.Car.Heading);
            game.ShowPlace(p.Place);
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !game.LooksThere || game.Jumps || game.Cover > 0; game.RunOneFrame())
                if (since.Elapsed.TotalMinutes > 2) throw new CliError($"the land at {p.Place.Name} didn't come");
            for (int f = 0; f < 12; f++) game.RunOneFrame();                    // as QuestShow: the picture is that of the frame before
            game.Caption = $"{i + 1:00} {(p.Section == "" ? "" : p.Section + ": ")}{p.Place.Name}, {p.Street}, {Short(p)}";
            for (int f = 0; f < 2; f++) game.RunOneFrame();
            var pixels = Capture.Pixels(game.GraphicsDevice);
            game.Caption = null;
            whole.Add(game.GraphicsDevice, i, pixels);
            if (sections.TryGetValue(p.Section, out var own)) own.Sheet.Add(game.GraphicsDevice, i - own.First, pixels);
        }
        game.ShowPlace(null);
        game.ToStart();
        told.Add($"{File(section)}  all {places.Count} pictures, each with its number, section, name, street and building, {Pixels(Math.Min(Columns, places.Count), places.Count)}");
        foreach (var s in sections.OrderBy(s => s.Value.First)) told.Add($"{File(s.Key)}  those of {(s.Key == "" ? "city.txt" : s.Key)}, {Pixels(Math.Min(Columns, places.Count(p => p.Section == s.Key)), places.Count(p => p.Section == s.Key))}");
        string Pixels(int columns, int count) => $"{columns * (size.X / 2 + 4) - 4}x{(count + columns - 1) / columns * (size.Y / 2 + 4) - 4} pixels";
        return string.Join('\n', told);
    }

    /// <summary>The buildings along a street, or those of one type in a town or section, each as a line that can be copied as it is: what stands there is behind its #.</summary>
    public static string Buildings(CityGen.Region region, string town, string? section, string? street, string? type)
    {
        var (found, kinds) = PlaceFacts.Along(region, new World(region), City.Car().Values, town, section, street, type);
        string part = street != null ? $"{town}.{street}" : section == null ? town : $"{town}/{section}";
        if (found.Count == 0) return $"{part} has no {type ?? "buildings"}{(kinds.Count == 0 ? "" : $". It has: {string.Join(", ", kinds.Select(k => $"{k.Type} {k.Count}"))}")}";
        var told = new List<string> { $"{part}: {found.Count} {(type == null ? "" : type + " ")}building{(found.Count == 1 ? "" : "s")}. Copy a line into the file above it and give it a name of its own" };
        for (int i = 0; i < found.Count; i++)
        {
            if (i == 0 || found[i].File != found[i - 1].File) told.Add(found[i].File);
            told.Add(Line(found[i]));
        }
        return string.Join('\n', told);
    }

    internal static string Line(StreetFact b) => $"  {b.Line}  # {string.Join(", ", new[] { b.Building, b.Floors == 0 ? "" : $"{b.Floors} floor{(b.Floors == 1 ? "" : "s")}", b.Sign == "" ? "" : $"sign {b.Sign}", b.Turned, b.Parked == "" ? "" : $"{b.Parked} parked", b.Blocked == null ? "" : $"BLOCKED: {b.Blocked}" }.Where(w => w != ""))}";

    /// <summary>All places in words, by section, each with the number of its picture, and at the end those that have no building or no free stop.</summary>
    internal static List<string> Words(string part, List<PlaceFact> places)
    {
        var told = new List<string> { $"{part}: {places.Count} places" };
        for (int i = 0; i < places.Count; i++)
        {
            if (i == 0 || places[i].Section != places[i - 1].Section) told.Add($"{(places[i].Section == "" ? "no section" : places[i].Section)} ({places[i].File})");
            told.Add(Line(i + 1, places[i]));
        }
        told.Add($"no building: {(places.Where(p => p.Building == null).Select(p => p.Place.Name).ToArray() is { Length: > 0 } bare ? string.Join(", ", bare) : "none")}");
        told.Add($"blocked stop: {(places.Where(p => p.Blocked != null).Select(p => p.Place.Name).ToArray() is { Length: > 0 } blocked ? string.Join(", ", blocked) : "none")}");
        return told;
    }

    /// <summary>On the picture.</summary>
    static string Short(PlaceFact p) => $"{p.Building ?? "NO BUILDING"}{(p.Blocked == null ? "" : ", BLOCKED")}";

    /// <summary>One place in words, with the number that its picture has.</summary>
    internal static string Line(int number, PlaceFact p) => FormattableString.Invariant($"  {number:00} {p.Place.Name}  {p.Street} at {p.At:0.#} {p.Side}  ")
        + (p.Building == null ? FormattableString.Invariant($"NO BUILDING within {PlaceFacts.Deep:0} m behind the street front") : p.Back > 3 ? FormattableString.Invariant($"{p.Building}, {p.Back:0.#} m behind the street front") : p.Building)
        + (p.Sign == "" ? "" : $", sign {p.Sign}")
        + (p.Blocked == null ? "" : FormattableString.Invariant($"  BLOCKED: {p.Blocked}, and the game puts a car {p.Away:0} m from it"));
}
