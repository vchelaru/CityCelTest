using System.Numerics;

namespace Stories;

public enum QuestState { None, Offered, Active, Done, Failed }

/// <summary>Everything in the files of talks/, checked: every name in it exists, and every talk can end. No graphics.</summary>
public sealed partial class StoryBook
{
    public static readonly StoryBook Empty = new();

    public readonly Dictionary<string, Talk> Talks = new();
    public readonly List<Quest> Quests = new();
    public readonly List<Spot> Spots = new();             // also those of quest steps
    /// <summary>The spots that only mark a place on the map: no circle, and nothing to do there.</summary>
    public readonly List<Spot> Marks = new();
    /// <summary>The files of quests/. Their quests are among Quests too.</summary>
    public readonly List<PlayedQuest> Played = new();
    /// <summary>As the story goes: each one is followed by the one that begins at its end. Those that lead on come first, and apart from that they are in the order of their files.</summary>
    public IEnumerable<PlayedQuest> InOrder
    {
        get
        {
            var told = new List<PlayedQuest>();
            foreach (var first in Played.OrderBy(q => Played.Exists(p => p.Next == q.Quest.Name)).ThenBy(q => q.Next == ""))
                for (var q = first; q != null && !told.Contains(q); q = Played.Find(p => p.Quest.Name == q.Next)) told.Add(q);
            return told;
        }
    }

    /// <summary>This book without its quests and talks: the spots that open a place, and the marks of the map.</summary>
    public StoryBook Places()
    {
        var places = new StoryBook();
        places.Spots.AddRange(Spots.Where(s => s.Opens != null));
        places.Marks.AddRange(Marks);
        return places;
    }

    /// <summary>The places that a spot can open. The game shows them, see CityGame.Enter.</summary>
    public static readonly string[] Opened = ["paint_shop", "repair_shop", "gas_station", "mod_shop", Bed];
    /// <summary>The signs that a spot can choose for the map with a "sign" line.</summary>
    public static readonly string[] Signs = [House, Job];
    /// <summary>The sign of a spot that plays a quest, and of a place that one is to be had at.</summary>
    public const string Job = "job";
    public const string House = "house";
    /// <summary>Where the player sleeps, and chooses the hour to wake up at.</summary>
    public const string Bed = "bed";

    /// <summary>place: where a place is that the files name, or null when there is none. Throws one FormatException that lists every mistake with its file and line.</summary>
    public static StoryBook Parse(IEnumerable<(string Name, string Text)> files, Func<string, Vector2?> place, IEnumerable<string>? played = null) => new StoryParser(place, played).Read(files);
}

/// <summary>Radio: it comes while driving and never takes the keys.</summary>
public sealed record Talk(string Name, bool Radio)
{
    internal Line[] Lines = [];
    /// <summary>All that is said in it, whatever is answered.</summary>
    public string Said => string.Join(" / ", Lines.OfType<Say>().Select(s => s.Speaker == "" ? s.Text : $"{s.Speaker}: {s.Text}"));
}

public sealed record Quest(string Name, string Title)
{
    public Step[] Steps { get; internal set; } = [];
}

/// <summary>What to do now, in a few words, and where, if it is somewhere. Carries: what lies on the car until the step is over.</summary>
public sealed record Step(string Name, string Text, Vector2? Place, LoadSize? Carries = null);

public enum LoadSize { Small, Medium, Large }

/// <summary>
/// Where a talk begins: when the driver asks for it there, or, at the place of a quest's step, as soon as the car is slow, or when it drives through.
/// Without a talk it opens a place, or it belongs to a quest, whose next step begins there.
/// </summary>
public sealed record Spot(string Name, Vector2 Place, float Radius, bool Driving, Talk? Talk)
{
    internal Term[] If = [];
    /// <summary>The quests that are done before it is there: "if aunt done".</summary>
    public IEnumerable<string> After => If.Where(t => t is { Not: false, Quest: not null, State: QuestState.Done, Step: null }).Select(t => t.Quest!.Name);
    /// <summary>Its "if" as words, for the recording and the marks: "aunt done and not tofu done". Nothing: it is always there.</summary>
    public string Terms => string.Join(" and ", If.Select(t => (t.Not ? "not " : "") + (t.Times is { } times ? $"times {times.Quest} from {times.Least}" : t.Quest is { } q ? $"{q.Name} {t.State.ToString().ToLowerInvariant()}{(t.Step is { } step ? $" {step}" : "")}" : t.Flag)));
    internal Quest? Advances;                            // when it has no talk
    internal bool OfStep;
    /// <summary>The place that Enter opens there, one of StoryBook.Opened, or null.</summary>
    public string? Opens { get; internal set; }
    /// <summary>Where the car stands after a night in the bed that the spot opens, or null: where it stopped.</summary>
    public Vector2? Parks { get; internal set; }
    /// <summary>On the highest deck there, and not on the road below it.</summary>
    public bool Deck { get; internal set; }
    /// <summary>What to do there, in a few words that begin with a verb, or null.</summary>
    public string? Action => _action ??= OfStep || Talk == null ? null : Talk.Lines.OfType<Say>().FirstOrDefault(s => s.Speaker != "") is { } first ? $"Talk to {first.Speaker}" : "Start";
    internal string? _action;
    /// <summary>What the place is called, on the map and on its screen: "Oki's Repair Shop". Without a "name" line: who speaks first in its talk. Null: it has no sign.</summary>
    public string? Called => _called ?? Talk?.Lines.OfType<Say>().FirstOrDefault(s => s.Speaker != "")?.Speaker;
    internal string? _called;
    /// <summary>What its "name" line says, or null: the hint for a car that hasn't stopped says it.</summary>
    public string? Named => _called;
    /// <summary>The sign that its "sign" line chooses for the map, one of StoryBook.Signs, or null: that of what it opens, or of a talk.</summary>
    public string? Sign { get; internal set; }
    /// <summary>When it is open. Null: always.</summary>
    public Hours? Hours { get; internal set; }
    /// <summary>What Enter starts from closing until ClosedUntil, while somebody is still inside, or null.</summary>
    public Talk? ClosedTalk { get; internal set; }
    /// <summary>Its own bucket of lines for the moments of its day, from its line "bucket", see JobMoments, or null: the shared one alone.</summary>
    public string? Lines { get; internal set; }
    public double ClosedUntil { get; internal set; }
    /// <summary>The quest of quests/ that Enter begins there, once its row "open" holds.</summary>
    public string? Plays { get; internal set; }
    /// <summary>It waits for Enter. Nothing new begins by itself, but a quest goes on by itself.</summary>
    public bool Asks => !Driving && !OfStep;
}

// ---- what a talk is made of. To: the number of a line, and the number of lines means the end
abstract record Line;
sealed record Say(string Speaker, string Text, Choice[] Choices, string Mood = "") : Line;
sealed record Go(int To, Term[] If) : Line;
sealed record Change(Quest Quest, QuestState To, int? Step) : Line;     // Step: of an active quest; -1 is the next one
sealed record Mark(string Flag, bool On) : Line;
readonly record struct Choice(string Text, int To, Term[] If);

/// <summary>One part of a condition: a quest in a state, or at a step, or something that a talk has set.</summary>
/// <summary>Times: a quest of quests/ that opens every time was played to its end at least so often.</summary>
readonly record struct Term(bool Not, Quest? Quest, QuestState State, int? Step, string? Flag, (string Quest, int Least)? Times = null);
