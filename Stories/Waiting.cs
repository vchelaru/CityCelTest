using System.Globalization;
using System.Numerics;

namespace Stories;

/// <summary>Something about the player that a quest can wait for, such as the damage of the car. Unit, Least and Most: for who writes a quest. Now: how much it is.</summary>
public sealed record QuestMeasure(string Unit, float Least, float Most, Func<Story, float> Now)
{
    /// <summary>It is of something that the row names after its word, as the quest in "times tofu_job from 10": what that is, for who writes a quest, and how much it is for one of them. Null: the word alone, as "damage".</summary>
    public (string What, Func<Story, string, float> Now)? Of { get; init; }
}

/// <summary>Something about a thing that a row names after the words, as the look in "the car is Pizza blue". Of: what that is, for who writes a quest. Wrong: what is wrong with a name, or null.</summary>
public sealed record QuestFactOf(string Of, Func<Story, string, bool> Is, Func<string, string?> Wrong);

/// <summary>Hours of the day from one to another, also over midnight: "6:00 to 19:00". The last one isn't among them.</summary>
public readonly record struct Hours(double From, double To)
{
    public bool Has(double hour) => From < To ? hour >= From && hour < To : hour >= From || hour < To;
    public override string ToString() => $"{Text(From)} to {Text(To)}";
    public static string Text(double hour) => $"{(int)hour}:{(int)Math.Round(hour % 1 * 60):00}";
    public static Hours? Parse(string text) => text.Split(" to ", StringSplitOptions.TrimEntries) is [var from, var to] && Clock(from) is { } a && Clock(to) is { } b && a != b ? new(a, b) : null;
    public static double? Clock(string text) => TimeOnly.TryParseExact(text, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.ToTimeSpan().TotalHours : null;
}

/// <summary>
/// What a row waits for: "after aunt and damage from 40 and hour 6:00 to 12:00". Quests that are finished or not, measures over, from or under a number, also of something ("times tofu_job from 10"), hours,
/// and facts such as "can pay the repair" or, about something, "the car is Pizza blue", with "and" between them.
/// </summary>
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
    /// <summary>The quests whose times it counts: "times tofu_job from 10".</summary>
    public readonly string[] Counted;
    readonly (QuestMeasure Measure, Func<Story, float> Now)[] _measures;
    readonly Func<Story, bool>[] _facts;

    /// <summary>The measure that Story itself has: how often a quest that opens every time was played to its end.</summary>
    public const string Times = "times";
    public static readonly QuestMeasure TimesPlayed = new("number", 0, float.PositiveInfinity, _ => 0) { Of = ("quest", (story, quest) => story.Times(quest)) };
    /// <summary>The same for today only, "times tofu_job today from 3": under the word Times and Today.</summary>
    public const string Today = "today";
    public static readonly QuestMeasure TimesPlayedToday = new("number", 0, float.PositiveInfinity, _ => 0) { Of = ("quest", (story, quest) => story.TimesToday(quest)) };

    /// <summary>Every condition that there is, as who writes a quest writes it.</summary>
    public static string Words(IReadOnlyDictionary<string, QuestMeasure> measures, IReadOnlyDictionary<string, Func<Story, bool>> facts, IReadOnlyDictionary<string, QuestFactOf> named) =>
        string.Join(", ", new[] { "'after <quest>'", "'before <quest>'" }.Concat(measures.Select(m => (Words: m.Value.Of is { } of ? m.Key.Split(' ', 2) is [var first, var rest] ? $"{first} <{of.What}> {rest}" : $"{m.Key} <{of.What}>" : m.Key, m.Value.Unit)).Select(m => $"'{m.Words} over <{m.Unit}>', '{m.Words} from <{m.Unit}>', '{m.Words} under <{m.Unit}>'")).Append("'hour 6:00 to 12:00'").Concat(facts.Keys.SelectMany(f => new[] { $"'{f}'", $"'{Opposite(f)}'" })).Concat(named.SelectMany(f => new[] { $"'{f.Key} <{f.Value.Of}>'", $"'{Opposite(f.Key)} <{f.Value.Of}>'" })));

    /// <summary>facts: by their words, "can pay the repair". With can't in place of can it is the opposite. named: those about something, "the car is" before a look, with isn't for the opposite.</summary>
    public QuestTerms(string text, IReadOnlyDictionary<string, QuestMeasure> measures, IReadOnlyDictionary<string, Func<Story, bool>> facts, IReadOnlyDictionary<string, QuestFactOf>? named = null)
    {
        Text = text.Trim();
        named ??= new Dictionary<string, QuestFactOf>();
        string how = $"write {Words(measures, facts, named)}, with 'and' between several";
        var (after, before, states, holds) = (new List<string>(), new List<string>(), new List<(string What, float? Over, float? Under)>(), new List<(string What, bool Is)>());
        var (nows, are, counted) = (new Dictionary<string, (QuestMeasure, Func<Story, float>)>(), new Dictionary<string, Func<Story, bool>>(), new List<string>());
        foreach (var part in Text.Split(" and ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var words = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words is ["after", var done]) after.Add(done);
            else if (words is ["before", var open]) before.Add(open);
            else if (words is ["hour", ..] && Hours == null && Stories.Hours.Parse(part[4..].Trim()) is { } hours) Hours = hours;
            else if (facts.Keys.FirstOrDefault(f => part == f || part == Opposite(f)) is { } fact)
            {
                holds.Add((fact, part == fact));
                are[fact] = facts[fact];
            }
            else if (named.Keys.FirstOrDefault(f => part.StartsWith(f + " ") || part.StartsWith(Opposite(f) + " ")) is { } about)
            {
                bool is_ = part.StartsWith(about + " ");
                string name = part[((is_ ? about : Opposite(about)).Length + 1)..].Trim();
                if (named[about].Wrong(name) is { } wrong) throw new FormatException(wrong);
                holds.Add(($"{about} {name}", is_));
                are[$"{about} {name}"] = story => named[about].Is(story, name);
            }
            else if ((words is [var word, "over" or "from" or "under", _] && measures.GetValueOrDefault(word) is { Of: null } ? word : words is [var of, var thing, "over" or "from" or "under", _] && measures.GetValueOrDefault(of) is { Of: not null } ? $"{of} {thing}"
                : words is [var ofDay, var job, var day, "over" or "from" or "under", _] && measures.GetValueOrDefault($"{ofDay} {day}") is { Of: not null } ? $"{ofDay} {job} {day}" : null) is { } what
                && float.TryParse(words[^1], CultureInfo.InvariantCulture, out float n))
            {
                var (measure, second) = (measures[words.Length == 5 ? $"{words[0]} {words[2]}" : words[0]], words[1]);
                nows[what] = (measure, measure.Of is { } ofIt ? story => ofIt.Now(story, second) : measure.Now);
                if (words[0] == Times && measure.Of != null && !counted.Contains(second)) counted.Add(second);
                words = [what, words[^2], words[^1]];
                int at = states.FindIndex(s => s.What == what);
                (string What, float? Over, float? Under) state = at < 0 ? (what, null, null) : states[at];
                if (words[1] == "from") n = MathF.BitDecrement(n);              // the number itself counts
                state = words[1] == "under" ? state with { Under = Math.Min(n, state.Under ?? n) } : state with { Over = Math.Max(n, state.Over ?? n) };
                if (at < 0) states.Add(state); else states[at] = state;
            }
            else throw new FormatException($"'{part}' is no condition: {how}");
        }
        foreach (var (what, over, under) in states)
            if (nows[what].Item1 is var m && (over >= m.Most || under <= m.Least || over >= under))
                throw new FormatException(FormattableString.Invariant($"this quest can never open: {what} is from {m.Least} to {m.Most} {m.Unit}, and never {(over == null ? "" : $"over {over}")}{(over != null && under != null ? " and " : "")}{(under == null ? "" : $"under {under}")}"));
        if (holds.Exists(h => holds.Contains((h.What, !h.Is))) || after.Intersect(before).Any()) throw new FormatException($"this quest can never open: '{Text}' asks for something and for its opposite");
        (After, Before, States, _measures, Facts, _facts, Counted) = ([.. after], [.. before], [.. states], [.. states.Select(s => nows[s.What])], [.. holds], [.. holds.Select(h => are[h.What])], [.. counted]);
    }

    /// <summary>Whether what it says about the player would hold, with the quests and the hour left out. measure: how much each is, or null for one that is left out too. fact: what can be so or not, or null.</summary>
    public bool Would(Func<string, float?> measure, Func<string, bool?> fact) => States.All(s => measure(s.What) is not { } now || !(now <= s.Over) && !(now >= s.Under)) && Facts.All(f => fact(f.What) is not { } is_ || is_ == f.Is);

    /// <summary>"can pay" and "can't pay", "the car is" and "the car isn't".</summary>
    static string Opposite(string fact) => fact.Contains("can ") ? fact.Replace("can ", "can't ") : fact.EndsWith(" is") ? fact + "n't" : "not " + fact;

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

        public Open(QuestRow row, IReadOnlyDictionary<string, QuestMeasure> measures, IReadOnlyDictionary<string, Func<Story, bool>>? facts = null, IReadOnlyDictionary<string, QuestFactOf>? named = null)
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
            Terms = new(text, measures, facts ?? new Dictionary<string, Func<Story, bool>>(), named);
        }
    }

    /// <summary>details: "damage from 40: I can't send it out in a car like that." While the conditions hold, who says it and the quest doesn't begin.</summary>
    public sealed class Refuse : QuestAction
    {
        public readonly QuestTerms Terms;
        internal readonly Say Says;
        public readonly string Line;
        bool _refuses;

        public Refuse(QuestRow row, IReadOnlyDictionary<string, QuestMeasure> measures, IReadOnlyDictionary<string, Func<Story, bool>> facts, IReadOnlyDictionary<string, QuestFactOf>? named = null)
        {
            // a colon with a space: an hour has one without
            if (row.Details.Split(": ", 2, StringSplitOptions.TrimEntries) is not [{ Length: > 0 } terms, { Length: > 0 } line]) throw new FormatException($"'{row.Details}' doesn't say when it refuses: write '<conditions>: <what is said then>', such as 'damage from 40: Not in a car like that!'");
            (Terms, Line, Says) = (new(terms, measures, facts, named), line, new(row with { Details = line }));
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

    readonly Dictionary<string, int> _times = new();
    readonly HashSet<(string Quest, string Line)> _saidOnce = new();

    /// <summary>How often a quest that opens every time was played to its end.</summary>
    public int Times(string quest) => _times.GetValueOrDefault(quest);
    /// <summary>The same for all that were, for keeping it until the next time.</summary>
    public IEnumerable<(string Quest, string Times)> Played => _times.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => (t.Key, t.Value.ToString(CultureInfo.InvariantCulture)));
    /// <summary>The rows "say once" that were said, each by its quest and a number made of its words, for keeping them until the next time.</summary>
    public IEnumerable<(string Quest, string Line)> SaidOnce => _saidOnce.Order();
    internal bool Said(string quest, string line) => _saidOnce.Contains((quest, line));
    internal void Say(string quest, string line)
    {
        if (_saidOnce.Add((quest, line))) Changes++;
    }

    /// <summary>These were counted and said the last time: Played and SaidOnce.</summary>
    public void Remember(IEnumerable<(string Quest, string Times)> played, IEnumerable<(string Quest, string Line)> said)
    {
        foreach (var (quest, times) in played) if (int.TryParse(times, NumberStyles.None, CultureInfo.InvariantCulture, out int n)) _times[quest] = n;
        _saidOnce.UnionWith(said);
    }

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
