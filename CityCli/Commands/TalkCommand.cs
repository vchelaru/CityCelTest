using CityCelTest;
using CityGen;
using Daylight;
using Stories;

namespace CityCli.Commands;

/// <summary>Checks the files of talks/, and shows a talk as the game does.</summary>
static class TalkCommand
{
    /// <summary>The city of the run before, for a game that stays open: it is the same while OpenGame.Same says so.</summary>
    static CityGen.Region? _region;
    internal static CityGen.Region Region() => _region = OpenGame.Same && _region != null ? _region : City.Build();
    const int Most = 60;                                    // pictures, for a talk that comes back to its first line

    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("talk", argv, 0, 1, "pick", "hour", "size", "dir", "from", "only", "places", "text?", "alone?", "pad?", "times?", "damage", "at", "type");
        string? hour = args.Get("hour");
        double? time = hour == null ? null : Day.Clock(hour) ?? throw args.Wrong($"--hour needs a time such as 17:45, not '{hour}'");
        int[] Numbers(string option, char between) => args.Get(option) is not { } list ? [] : list.Split(between).Select(n => int.TryParse(n, out int v) && v > 0 ? v : throw args.Wrong($"--{option} needs numbers, not '{list}'")).ToArray();
        var picks = Numbers("pick", ',');
        var size = Numbers("size", 'x') is { Length: 2 } s ? new Microsoft.Xna.Framework.Point(s[0], s[1]) : new(1280, 720);

        City.Open();
        var region = Region();
        StoryBook book;
        try
        {
            book = StoryBook.Parse(StoryPlaces.Texts(), p => StoryPlaces.Find(region.Plan, p), StoryPlaces.Played());
            SceneActions.Read(book, region.Plan.Hubs);
        }
        catch (FormatException e) when (args.Get("places") == null) { return (e.Message, 1); }
        catch (FormatException) { book = StoryBook.Empty; }                     // the places are looked up while a quest still names one that is gone: Missing says which
        if (CityFiles.Faces().Where(f => f.Face == "").ToArray() is { Length: > 0 } unclear)
            return (string.Join('\n', unclear.Select(f => $"faces.txt, line {f.Line}: '{f.Name}' is not a name and its face: write Mr. Sato = neighbor, for the files Content/Portraits/neighbor*.png")), 1);
        if (args.Get("places") is { } asked)
        {
            if (args.Positional.Count > 0 || new[] { "from", "only", "pick", "hour", "pad", "damage", "at" }.Any(o => args.Get(o) != null)) throw args.Wrong("--places makes the sheet of a town's places, and goes with --text, --type, --size and --dir only");
            var on = asked.Split('.', 2);
            var (town, section, wrong) = City.Part(on[0]);
            if (wrong != null) throw args.Wrong(wrong);
            if (on.Length == 2 && (section != null || !region.Plan.Hubs.Find(h => h.Name == town)!.Roads.Exists(r => r.Name == on[1]))) throw args.Wrong($"{town} has no road '{on[1]}'. Write <town>.<street>, as \"citycli map {town}\" names it");
            if (on.Length == 2 || args.Get("type") != null) return (PlaceSheet.Buildings(region, town!, section, on.Length == 2 ? on[1] : null, args.Get("type")), 0);
            return (string.Join('\n', Missing(region).Append(PlaceSheet.Run(region, town!, section, Path.GetFullPath(args.Get("dir") ?? Path.Combine(CityFiles.Root, "out", "places")), size, args.Get("text") != null))), 0);
        }
        bool quest = args.Positional is [var played] && book.Played.Exists(q => q.Quest.Name == played);
        if (quest && (args.Get("text") ?? args.Get("damage")) != null)
        {
            if (new[] { "from", "only", "pick", "hour", "pad", "at", "size", "dir" }.Any(o => args.Get(o) != null)) throw args.Wrong("--text and --damage tell about a quest without playing it, and go with its name only");
            return (QuestFacts.Of(region, book, args.Positional[0], args.Get("damage") is { } list ? Levels(list) : QuestFacts.Usual), 0);
        }
        float[] Levels(string list)
        {
            var levels = list.Split(',').Select(n => float.TryParse(n, System.Globalization.CultureInfo.InvariantCulture, out float v) && v is >= 0 and < 100 ? v : throw args.Wrong($"--damage needs percents from 0 to 99 in rising order, such as 10,25,40,60, not '{list}'")).ToArray();
            return levels.Length <= 8 && levels.SequenceEqual(levels.Order().Distinct()) ? levels : throw args.Wrong($"--damage needs up to 8 percents in rising order, such as 10,25,40,60, not '{list}'");
        }
        if (args.Get("damage") is { } damages)
        {
            if (args.Positional.Count > 0 || new[] { "from", "only", "pick", "hour", "pad", "text" }.Any(o => args.Get(o) != null)) throw args.Wrong("--damage shows the car at several damages at a place, and goes with --at, --size and --dir only");
            var levels = Levels(damages);
            var places = region.Plan.Hubs.SelectMany(StoryPlaces.Named).ToList();
            if (places.Find(p => p.Name == args.Get("at")) is not { } where) throw args.Wrong($"--damage needs --at <place>, with a name that \"citycli talk\" lists{(args.Get("at") is { } no ? $": there is no place '{no}'" : "")}");
            return (DamageSheet.Run(region, where, levels, Path.GetFullPath(args.Get("dir") ?? Path.Combine(CityFiles.Root, "out", "talks")), size), 0);
        }
        if (args.Get("at") != null) throw args.Wrong("--at is for --damage");
        if (args.Get("type") != null) throw args.Wrong("--type is for --places");
        if (args.Get("text") != null) throw args.Wrong("--text is for --places and for a quest of quests/");
        if (args.Positional.Count == 0) return (List(book, region.Plan.Hubs.SelectMany(StoryPlaces.Named).Select(p => p.Name), Unlit(book, region)), 0);

        var name = args.Positional[0];
        var folder = Path.GetFullPath(args.Get("dir") ?? Path.Combine(CityFiles.Root, "out", "talks"));
        if (book.Played.Exists(q => q.Quest.Name == name)) 
        {
            if (args.Get("from") != null && args.Get("only") != null) throw args.Wrong("--from and --only are two ways to say where it begins: give one");
            var points = Story.Points(book.Played.Find(q => q.Quest.Name == name)!);
            if ((args.Get("only") ?? args.Get("from")) is { } point && !points.Contains(point)) throw args.Wrong($"{name} has no point '{point}'. It has: {string.Join(", ", points)}");
            return (QuestShow.Run(region, name, folder, size, args.Get("only") ?? args.Get("from"), args.Get("only") != null, args.Get("pad") != null, args.Get("times") != null), 0);
        }
        if ((args.Get("from") ?? args.Get("only") ?? args.Get("pad") ?? args.Get("times")) != null) throw args.Wrong($"--from, --only, --pad and --times are for a quest of quests/, and {name} is none");
        if (!book.Talks.ContainsKey(name)) throw args.Wrong($"there is no talk or radio '{name}'. There are: {string.Join(", ", book.Talks.Keys.Concat(book.Played.Select(q => q.Quest.Name)))}");
        var at = book.Spots.Find(p => p.Talk?.Name == name)?.Place;
        var lane = at is { } place ? LaneSpots.Nearest(region, new World(region), City.Car().Values, place) : LaneSpots.Nearest(region, new World(region), City.Car().Values, new(-636.8f, 153.5f));
        Blender.Export(City.ToExport(region));
        QuestShow._game = null;                                 // Take loads the city again
        int pick = 0;
        var taken = new List<string>();
        CityGame.Take(new CityRuns(Enumerable.Range(1, Most).Select(i => new CityRuns.Shot($"{name}_{i:00}", $"{name} {i}", lane.Position.X, lane.Position.Y, lane.Heading * 180 / MathF.PI, Talk: game => Step(game, i))), folder, time, size: size) { Built = CityGame.Play(region) });
        return (string.Join('\n', taken), 0);

        // one page further, and after the end one picture of what it left
        bool Step(CityGame game, int i)
        {
            var story = game.Story;
            if (i == 1) story.Start(name);
            else if (story.Talk == null) return false;
            else if (game.StoryView.Asks) game.StoryView.Pick(pick < picks.Length ? Math.Min(picks[pick++], story.Choices.Count) - 1 : 0);
            else game.StoryView.Press();
            game.StoryView.Finish();
            taken.Add(Path.Combine(folder, $"{name}_{i:00}.png") + (story.Talk == null ? "  after it" : $"  {story.Speaker}: {story.Text}"));
            return true;
        }
    }

    /// <summary>
    /// For the sheet of places: one line for each place that talks/ or quests/ name and no map has, which is the usual state while a quest is moved, and one that counts their other mistakes.
    /// </summary>
    internal static IEnumerable<string> Missing(CityGen.Region region)
    {
        var mistakes = new List<string>();
        var book = new StoryBook();
        try { book = StoryBook.Parse(StoryPlaces.Texts(), p => StoryPlaces.Find(region.Plan, p), StoryPlaces.Played()); }
        catch (FormatException e) { mistakes.AddRange(e.Message.Split('\n')); }
        try { SceneActions.Read(book, region.Plan.Hubs); }
        catch (FormatException e) { mistakes.AddRange(e.Message.Split('\n')); }
        mistakes.RemoveAll(m => m.StartsWith("  "));
        foreach (var m in mistakes.Where(m => m.Contains(PlayedQuest.NoPlace))) yield return "MISSING: " + (m.IndexOf(": write ") is >= 0 and var at ? m[..at] : m);
        if (mistakes.Count(m => !m.Contains(PlayedQuest.NoPlace)) is > 0 and var more) yield return $"and {more} other mistake{(more == 1 ? "" : "s")} in talks/ and quests/, which \"citycli talk\" names";
    }

    /// <summary>What the cells of a quest can name, so that nobody has to guess.</summary>
    static IEnumerable<string> Words(StoryBook book, IEnumerable<string> places)
    {
        foreach (var q in book.InOrder)
            yield return $"quest {q.Quest.Name} of quests/: {q.Quest.Title}. Points: {string.Join(", ", Story.Points(q).Select(p => $"{p} (row {q.Lines[Array.FindIndex(q.Rows, r => r.Point == p)]})"))}{(q.Next == "" ? "" : $". Then {q.Next}")}{(q.Opens is { } open ? $". Waits at {open.Spot.Name}{(open.Text == "" ? "" : $": {open.Text}")}{(open.EveryTime ? ", every time" : "")}{(open.WithoutAsking ? ", without asking" : "")}" : "")}";
        if (book.Played.Count == 0) yield break;
        string Files(string folder, string ending) => Path.Combine(CityFiles.Root, folder) is var f && Directory.Exists(f) ? string.Join(", ", Directory.GetFiles(f, "*" + ending).Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal)) : "";
        yield return $"  place: {string.Join(", ", places)}";
        yield return $"  a new place: stop the car before it in the game and press P. Its line for city.txt or towns/ is on the screen and in {Path.GetRelativePath(CityFiles.Root, PlaceLine.List).Replace('\\', '/')}";
        foreach (var line in PlaceLine.Newest(3)) yield return $"    {line}";
        yield return Faces(CityFiles.Faces(), Drawn(), []).First();
        yield return $"  car: {Files("cars", ".txt")}";
        yield return $"  condition (open, refuse, say once, end if): {SceneActions.Conditions}";
        yield return $"  look: {string.Join(", ", SceneActions.Looks())}";
        yield return $"  weather: {string.Join(", ", CloudPlan.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "clouds.txt"))).Weathers.Keys)}";
    }

    /// <summary>The files of Content/Portraits, without their ending and without the face of who has none.</summary>
    static string[] Drawn() => Path.Combine(CityFiles.Root, "Content", "Portraits") is var f && Directory.Exists(f) ? [.. Directory.GetFiles(f, "*.png").Where(p => !p.Equals(CityFiles.Nobody, StringComparison.OrdinalIgnoreCase)).Select(p => Path.GetFileNameWithoutExtension(p)).Order(StringComparer.Ordinal)] : [];

    /// <summary>
    /// What talk says about faces: first who a cell can name, by the name on the box, and then a line for everybody whose face, or whose mood, nobody has drawn.
    /// names: of faces.txt. drawn: the files of Content/Portraits. said: who speaks in which row of which quest.
    /// </summary>
    internal static IEnumerable<string> Faces((int Line, string Name, string Face)[] names, string[] drawn, IEnumerable<(string Quest, int Row, string Speaker, string Mood)> said)
    {
        const string look = "  look at this, though it is no mistake: ";
        names = [.. names.Where(n => n.Face != "")];
        var moods = drawn.GroupBy(n => n.Split('_')[0]).ToDictionary(g => g.Key, g => g.Where(n => n.Contains('_')).Select(n => n[(n.IndexOf('_') + 1)..]).ToArray());
        string Shown(string face) => names.Where(n => n.Face == face).Select(n => n.Name).ToArray() is { Length: > 0 } called ? string.Join(" or ", called) : $"{char.ToUpperInvariant(face[0])}{face[1..]}";
        yield return $"  who: {string.Join("; ", moods.Select(m => $"{Shown(m.Key)}{(m.Value.Length == 0 ? "" : $" ({string.Join(", ", m.Value)})")}"))}. Anybody else speaks with the face of nobody.png. faces.txt gives a name the face of a file that is called otherwise";
        foreach (var n in names.Where(n => !moods.ContainsKey(n.Face)))
            yield return $"{look}{n.Name} has no face yet: there is no Content/Portraits/{n.Face}.png";
        foreach (var who in said.Where(s => s.Speaker != "").GroupBy(s => (s.Quest, s.Speaker)))
        {
            string face = names.FirstOrDefault(n => n.Name.Equals(who.Key.Speaker, StringComparison.OrdinalIgnoreCase)).Face ?? who.Key.Speaker.ToLowerInvariant();
            string Rows(IEnumerable<(string Quest, int Row, string Speaker, string Mood)> rows) => $"quests/{who.Key.Quest}.csv, row {string.Join(", ", rows.Select(r => r.Row))}";
            if (!moods.TryGetValue(face, out var has))
            {
                if (!names.Any(n => n.Face == face)) yield return $"{look}{Rows(who)}: {who.Key.Speaker} has no face yet: there is no Content/Portraits/{face}.png";
            }
            else foreach (var mood in who.Where(s => s.Mood != "" && !has.Contains(s.Mood.ToLowerInvariant())).GroupBy(s => s.Mood))
                yield return $"{look}{Rows(mood)}: '{who.Key.Speaker} ({mood.Key})', and Content/Portraits has no face of that mood";
        }
    }

    /// <summary>The rows "lights | on" that light nothing: at a place without a house, or with one whose model has no window. Nothing else says so before somebody looks at the dark house in a picture.</summary>
    internal static IEnumerable<string> Unlit(StoryBook book, CityGen.Region region)
    {
        foreach (var q in book.Played)
            for (int i = 0; i < q.Rows.Length; i++)
            {
                if (q.Rows[i].Action is not SceneActions.Lights { Lit: { } place }) continue;
                string? why = PlaceFacts.House(region, place) is not { } house ? "no house stands there"
                    : File.Exists(CityFiles.Model(house.Model)) && !MeshFile.Has(CityFiles.Model(house.Model), NightPaint.Panes) ? $"the house there is a {house.Model.Split('_')[0]}, and its model has no window (none of the materials {string.Join(", ", NightPaint.Panes)})" : null;
                if (why != null) yield return $"quests/{q.Quest.Name}.csv, row {q.Lines[i]}: lights on at {place.Name} lights nothing: {why}";
            }
    }

    static string List(StoryBook book, IEnumerable<string> places, IEnumerable<string> unlit) => string.Join('\n', book.Talks.Values.Select(t => $"{(t.Radio ? "radio" : "talk ")} {t.Name}{(book.Spots.Where(s => s.Talk == t || s.ClosedTalk == t).Select(s => FormattableString.Invariant($" at {s.Place.X:0},{s.Place.Y:0}")).ToArray() is { Length: > 0 } at ? string.Concat(at) : "  (no spot starts it)")}")
        .Concat(book.Spots.Where(s => s.Opens != null).Select(s => FormattableString.Invariant($"spot {s.Name} opens {s.Opens} at {s.Place.X:0},{s.Place.Y:0}")))
        .Concat(book.Spots.Where(s => s.Plays != null).Select(s => FormattableString.Invariant($"spot {s.Name} plays {s.Plays} at {s.Place.X:0},{s.Place.Y:0}{(s.Hours is { } open ? $", open {open}" : "")}")))
        .Concat(book.Quests.Where(q => !book.Played.Exists(p => p.Quest == q)).Select(q => $"quest {q.Name}: {q.Title} ({string.Join(", ", q.Steps.Select(s => s.Name))})"))
        .Concat(Words(book, places))
        .Concat(Faces(CityFiles.Faces(), Drawn(), book.Played.SelectMany(q => q.Said.Select(s => (q.Quest.Name, s.Row, s.Speaker, s.Mood)))).Skip(1))
        .Concat(StoryPlaces.Quests().Select(q => (q.Name, Rows: QuestDraft.Unwritten(q.Text))).Where(q => q.Rows.Length > 0).Select(q => $"  look at this, though it is no mistake: {q.Name} still has {QuestDraft.ToWrite} in row {string.Join(", ", q.Rows)}"))
        .Concat(unlit.Select(l => $"  look at this, though it is no mistake: {l}"))
        .Concat(QuestShape.Look(book.InOrder).Select(l => $"  look at this, though it is no mistake: {l}"))
        .Append("no mistakes"));
}
