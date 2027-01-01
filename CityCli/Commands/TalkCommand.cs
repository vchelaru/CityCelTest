using CityCelTest;
using CityGen;
using Daylight;
using Stories;

namespace CityCli.Commands;

/// <summary>Checks the files of talks/, and shows a talk as the game does.</summary>
static class TalkCommand
{
    const int Most = 60;                                    // pictures, for a talk that comes back to its first line

    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("talk", argv, 0, 1, "pick", "hour", "size", "dir");
        string? hour = args.Get("hour");
        double? time = hour == null ? null : Day.Clock(hour) ?? throw args.Wrong($"--hour needs a time such as 17:45, not '{hour}'");
        int[] Numbers(string option, char between) => args.Get(option) is not { } list ? [] : list.Split(between).Select(n => int.TryParse(n, out int v) && v > 0 ? v : throw args.Wrong($"--{option} needs numbers, not '{list}'")).ToArray();
        var picks = Numbers("pick", ',');
        var size = Numbers("size", 'x') is { Length: 2 } s ? new Microsoft.Xna.Framework.Point(s[0], s[1]) : new(1280, 720);

        City.Open();
        var region = City.Build();
        StoryBook book;
        try
        {
            book = StoryBook.Parse(StoryPlaces.Texts(), p => StoryPlaces.Find(region.Plan, p));
            SceneActions.Read(book, region.Plan.Hubs);
        }
        catch (FormatException e) { return (e.Message, 1); }
        if (args.Positional.Count == 0) return (List(book), 0);

        var name = args.Positional[0];
        var folder = Path.GetFullPath(args.Get("dir") ?? Path.Combine(CityFiles.Root, "out", "talks"));
        if (book.Played.Exists(q => q.Quest.Name == name)) return (QuestShow.Run(name, folder, size), 0);
        if (!book.Talks.ContainsKey(name)) throw args.Wrong($"there is no talk or radio '{name}'. There are: {string.Join(", ", book.Talks.Keys.Concat(book.Played.Select(q => q.Quest.Name)))}");
        var at = book.Spots.Find(p => p.Talk?.Name == name)?.Place;
        var lane = at is { } place ? LaneSpots.Nearest(region, new World(region), City.Car().Values, place) : LaneSpots.Nearest(region, new World(region), City.Car().Values, new(-636.8f, 153.5f));
        Blender.Export(City.ToExport(region));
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

    static string List(StoryBook book) => string.Join('\n', book.Talks.Values.Select(t => $"{(t.Radio ? "radio" : "talk ")} {t.Name}{(book.Spots.Where(s => s.Talk == t).Select(s => FormattableString.Invariant($" at {s.Place.X:0},{s.Place.Y:0}")).ToArray() is { Length: > 0 } at ? string.Concat(at) : "  (no spot starts it)")}")
        .Concat(book.Spots.Where(s => s.Opens != null).Select(s => FormattableString.Invariant($"spot {s.Name} opens {s.Opens} at {s.Place.X:0},{s.Place.Y:0}")))
        .Concat(book.Quests.Select(q => $"quest {q.Name}: {q.Title} ({string.Join(", ", q.Steps.Select(s => s.Name))})"))
        .Concat(book.Played.SelectMany(q => q.Faces.Where(f => f.Mood != "" && !(CityFiles.Portrait(f.Speaker, f.Mood)?.EndsWith($"_{f.Mood.ToLowerInvariant()}.png") ?? false)).Select(f => $"  look at this, though it is no mistake: quests/{q.Quest.Name}.csv has '{f.Speaker} ({f.Mood})', and Content/Portraits has no face of that mood")))
        .Append("no mistakes"));
}
