using System.Globalization;
using System.Numerics;

namespace Stories;

/// <summary>Something about the player that a quest can wait for, such as the damage of the car. Unit, Least and Most: for who writes a quest. Now: how much it is.</summary>
public sealed record QuestMeasure(string Unit, float Least, float Most, Func<Story, float> Now);

/// <summary>Hours of the day from one to another, also over midnight: "6:00 to 19:00". The last one isn't among them.</summary>
public readonly record struct Hours(double From, double To)
{
    public bool Has(double hour) => From < To ? hour >= From && hour < To : hour >= From || hour < To;
    public override string ToString() => $"{Text(From)} to {Text(To)}";
    public static string Text(double hour) => $"{(int)hour}:{(int)Math.Round(hour % 1 * 60):00}";
    public static Hours? Parse(string text) => text.Split(" to ", StringSplitOptions.TrimEntries) is [var from, var to] && Clock(from) is { } a && Clock(to) is { } b && a != b ? new(a, b) : null;
    public static double? Clock(string text) => TimeOnly.TryParseExact(text, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.ToTimeSpan().TotalHours : null;
}

/// <summary>What a row waits for: "after aunt and damage from 40 and hour 6:00 to 12:00". Quests that are finished or not, measures over, from or under a number, hours, and facts such as "can pay the repair", with "and" between them.</summary>
public sealed class QuestTerms
{
    /// <summary>The conditions as they are written.</summary>
    public readonly string Text;
    /// <summary>The quests that are finished before it, and those that aren't.</summary>
    public readonly string[] After, Before;
    /// <summary>What has to be over and under a number.</summary>
    public readonly (string What, float? Over, float? Under)[] States;
    public readonly Hours? Hours;
    /// <summary>Which facts have to hold or not.</summary>
    public readonly (string What, bool Is)[] Facts;
    readonly QuestMeasure[] _measures;
    readonly Func<Story, bool>[] _facts;

    /// <summary>facts: by their words, "can pay the repair". With can't in place of can it is the opposite.</summary>
    public QuestTerms(string text, IReadOnlyDictionary<string, QuestMeasure> measures, IReadOnlyDictionary<string, Func<Story, bool>> facts)
    {
        Text = text.Trim();
        string how = $"write {string.Join(", ", new[] { "'after <quest>'", "'before <quest>'" }.Concat(measures.Select(m => $"'{m.Key} over <{m.Value.Unit}>', '{m.Key} from <{m.Value.Unit}>', '{m.Key} under <{m.Value.Unit}>'")).Append("'hour 6:00 to 12:00'").Concat(facts.Keys.SelectMany(f => new[] { $"'{f}'", $"'{Opposite(f)}'" })))}, with 'and' between several";
        var (after, before, states, holds) = (new List<string>(), new List<string>(), new List<(string What, float? Over, float? Under)>(), new List<(string What, bool Is)>());
        foreach (var part in Text.Split(" and ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var words = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words is ["after", var done]) after.Add(done);
            else if (words is ["before", var open]) before.Add(open);
            else if (words is ["hour", ..] && Hours == null && Stories.Hours.Parse(part[4..].Trim()) is { } hours) Hours = hours;
            else if (facts.Keys.FirstOrDefault(f => part == f || part == Opposite(f)) is { } fact) holds.Add((fact, part == fact));
            else if (words is [var what, "over" or "from" or "under", var number] && measures.ContainsKey(what) && float.TryParse(number, CultureInfo.InvariantCulture, out float n))
            {
                int at = states.FindIndex(s => s.What == what);
                (string What, float? Over, float? Under) state = at < 0 ? (what, null, null) : states[at];
                if (words[1] == "from") n = MathF.BitDecrement(n);              // the number itself counts
                state = words[1] == "under" ? state with { Under = Math.Min(n, state.Under ?? n) } : state with { Over = Math.Max(n, state.Over ?? n) };
                if (at < 0) states.Add(state); else states[at] = state;
            }
            else throw new FormatException($"'{part}' is no condition: {how}");
        }
        foreach (var (what, over, under) in states)
            if (measures[what] is var m && (over >= m.Most || under <= m.Least || over >= under))
                throw new FormatException(FormattableString.Invariant($"this quest can never open: {what} is from {m.Least} to {m.Most} {m.Unit}, and never {(over == null ? "" : $"over {over}")}{(over != null && under != null ? " and " : "")}{(under == null ? "" : $"under {under}")}"));
        if (holds.Exists(h => holds.Contains((h.What, !h.Is))) || after.Intersect(before).Any()) throw new FormatException($"this quest can never open: '{Text}' asks for something and for its opposite");
        (After, Before, States, _measures, Facts, _facts) = ([.. after], [.. before], [.. states], [.. states.Select(s => measures[s.What])], [.. holds], [.. holds.Select(h => facts[h.What])]);
    }

    /// <summary>Whether what it says about the player would hold, with the quests and the hour left out. measure: how much each is. fact: what can be so or not.</summary>
    public bool Would(Func<string, float> measure, Func<string, bool> fact) => States.All(s => !(measure(s.What) <= s.Over) && !(measure(s.What) >= s.Under)) && Facts.All(f => fact(f.What) == f.Is);

    static string Opposite(string fact) => fact.Replace("can ", "can't ");

    /// <summary>anyHour: whatever the clock says.</summary>
    public bool Hold(Story story, bool anyHour = false)
    {
        foreach (var quest in After) if (story.State(quest) != QuestState.Done) return false;
        foreach (var quest in Before) if (story.State(quest) == QuestState.Done) return false;
        for (int i = 0; i < States.Length; i++)
            if (_measures[i].Now(story) is var now && (now <= States[i].Over || now >= States[i].Under)) return false;
        if (!anyHour && Hours is { } hours && !hours.Has(story.Hour())) return false;
        for (int i = 0; i < Facts.Length; i++) if (_facts[i](story) != Facts[i].Is) return false;
        return true;
    }
}

public static partial class QuestActions
{
    /// <summary>
    /// The row below start of a quest that lies in wait: it begins by itself when the car stops at the row's place while all of details holds, or when Enter is pressed at a spot that plays it. Until then nothing shows it.
    /// details: see QuestTerms. Nothing: at the first stop there. With ", every time" at the end it can begin again and again, and is never in a list.
    /// With ", without asking" as the last words the game plays it at once, with no offer: for what the story gives the player at a moment that they didn't choose, such as waking up.
    /// </summary>
    public sealed class Open : QuestAction
    {
        const string Again = "every time", Unasked = "without asking";
        /// <summary>Where it waits.</summary>
        public readonly Spot Spot;
        public readonly QuestTerms Terms;
        public readonly bool EveryTime;
        /// <summary>No offer comes before it.</summary>
        public readonly bool WithoutAsking;
        public string Text => Terms.Text;
        public string[] After => Terms.After;
        public (string What, float? Over, float? Under)[] States => Terms.States;

        public Open(QuestRow row, IReadOnlyDictionary<string, QuestMeasure> measures, IReadOnlyDictionary<string, Func<Story, bool>>? facts = null)
        {
            Spot = new(row.Place.Name, row.Place.Stop, 8, false, null) { OfStep = true };
            var text = row.Details.Trim();
            bool Ends(string word)
            {
                if (text != word && !text.EndsWith(", " + word)) return false;
                text = text[..^word.Length].TrimEnd(' ', ',');
                return true;
            }
            WithoutAsking = Ends(Unasked);
            EveryTime = Ends(Again);
            Terms = new(text, measures, facts ?? new Dictionary<string, Func<Story, bool>>());
        }
    }

    /// <summary>details: "damage from 40: I can't send it out in a car like that." While the conditions hold, who says it and the quest doesn't begin.</summary>
    public sealed class Refuse : QuestAction
    {
        public readonly QuestTerms Terms;
        internal readonly Say Says;
        public readonly string Line;
        bool _refuses;

        public Refuse(QuestRow row, IReadOnlyDictionary<string, QuestMeasure> measures, IReadOnlyDictionary<string, Func<Story, bool>> facts)
        {
            // a colon with a space: an hour has one without
            if (row.Details.Split(": ", 2, StringSplitOptions.TrimEntries) is not [{ Length: > 0 } terms, { Length: > 0 } line]) throw new FormatException($"'{row.Details}' doesn't say when it refuses: write '<conditions>: <what is said then>', such as 'damage from 40: Not in a car like that!'");
            (Terms, Line, Says) = (new(terms, measures, facts), line, new(row with { Details = line }));
        }

        public override void Begin(Story story)
        {
            if (_refuses = Terms.Hold(story)) Says.Begin(story);
        }
        public override void Pass(Story story) { }
        public override bool Step(Story story, float seconds)
        {
            if (!_refuses) return true;
            if (Says.Step(story, seconds)) story.Leave();
            return false;
        }
    }
}

public sealed partial class Story
{
    PlayedQuest[] _waits = [];
    StoryBook? _waitsOf;

    /// <summary>A quest that lay in wait could begin now: the game asks the player and plays it, or plays it at once when its row open ends in "without asking". Without a game it just plays.</summary>
    public Action<PlayedQuest>? Begins { get; init; }

    /// <summary>As when the car stops where it waits, or Enter is pressed at a spot that plays it.</summary>
    public void Begin(PlayedQuest quest)
    {
        quest = Dealt(quest);                             // the player is told who it goes to
        if (Begins != null) Begins(quest);
        else Play(quest);
    }

    /// <summary>It lies in wait: nothing shows or names it until it has been played to its end.</summary>
    public bool Hides(PlayedQuest quest) => quest.Opens is { } open && (open.EveryTime || State(quest.Quest.Name) != QuestState.Done);

    /// <summary>The hour of the day.</summary>
    public Func<double> Hour { get; init; } = () => 12;

    /// <summary>Whether its "hours" line has the hour of now. Without one it is always open.</summary>
    public bool IsOpen(Spot spot) => spot.Hours is not { } hours || hours.Has(Hour());
    /// <summary>It is closed, and somebody is still there who says so.</summary>
    public bool Closes(Spot spot) => spot.ClosedTalk != null && !IsOpen(spot) && new Hours(spot.Hours!.Value.To, spot.ClosedUntil).Has(Hour());

    /// <summary>The quest that Enter begins at a spot now, or null: it has none, or that one still waits for something.</summary>
    public PlayedQuest? Offers(Spot spot) => spot.Plays is { } name && Book.Played.Find(q => q.Quest.Name == name) is { } quest && Opens(quest) && (State(name) != QuestState.Done || quest.Opens is { EveryTime: true }) ? quest : null;

    /// <summary>Whether it is there as things are now: its "if" holds, and it has more to do than to begin a quest that still waits for something.</summary>
    bool There(Spot spot) => Holds(spot.If) && (spot.Plays == null || spot.Talk != null || Offers(spot) != null);

    /// <summary>The quests of quests/ that were played to their end, for keeping them until the next time.</summary>
    public IEnumerable<string> Finished => Book.Played.Where(q => q.Opens is not { EveryTime: true }).Select(q => q.Quest.Name).Where(q => State(q) == QuestState.Done);

    /// <summary>These were played to their end the last time.</summary>
    public void Remember(IEnumerable<string> finished)
    {
        foreach (var quest in finished) _progress[quest] = new() { State = QuestState.Done };
    }

    /// <summary>Every frame of driving: the first quest that waits where the car stops, and whose conditions hold, begins. Once for each visit, and after its end only one that opens every time.</summary>
    void Wait(Vector2 car, float speed)
    {
        if (_waitsOf != Book) (_waits, _waitsOf) = ([.. Book.Played.Where(q => q.Opens != null && !Book.Spots.Exists(s => s.Plays == q.Quest.Name))], Book);
        if (Playing != null || Talk != null || speed >= Slow) return;
        foreach (var quest in _waits)
        {
            var open = quest.Opens!;
            if (Vector2.Distance(open.Spot.Place, car) > open.Spot.Radius + Around || _used.Contains(open.Spot) || State(quest.Quest.Name) == QuestState.Done && !open.EveryTime || !Opens(quest)) continue;
            _used.Add(open.Spot);
            Begin(quest);
            return;
        }
    }
}
