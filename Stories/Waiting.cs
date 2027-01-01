using System.Globalization;
using System.Numerics;

namespace Stories;

/// <summary>Something about the player that a quest can wait for, such as the damage of the car. Unit, Least and Most: for who writes a quest. Now: how much it is.</summary>
public sealed record QuestMeasure(string Unit, float Least, float Most, Func<Story, float> Now);

public static partial class QuestActions
{
    /// <summary>
    /// The row below start of a quest that lies in wait: it begins by itself when the car stops at the row's place while all of details holds, and until then nothing shows it.
    /// details: "after aunt and damage over 40": quests that are finished, and measures over or under a number, with "and" between them. Nothing: at the first stop there.
    /// </summary>
    public sealed class Open : QuestAction
    {
        /// <summary>Where it waits.</summary>
        public readonly Spot Spot;
        /// <summary>The conditions as they are written.</summary>
        public readonly string Text;
        /// <summary>The quests that are finished before it.</summary>
        public readonly string[] After;
        /// <summary>What has to be over and under a number.</summary>
        public readonly (string What, float? Over, float? Under)[] States;
        readonly QuestMeasure[] _measures;

        public Open(QuestRow row, IReadOnlyDictionary<string, QuestMeasure> measures)
        {
            Spot = new(row.Place.Name, row.Place.Stop, 8, false, null) { OfStep = true };
            Text = row.Details.Trim();
            string how = $"write {string.Join(", ", measures.Select(m => $"'{m.Key} over <{m.Value.Unit}>', '{m.Key} under <{m.Value.Unit}>'").Prepend("'after <quest>'"))}, with 'and' between several";
            var (after, states) = (new List<string>(), new List<(string What, float? Over, float? Under)>());
            foreach (var part in Text.Split(" and ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var words = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (words is ["after", var quest]) after.Add(quest);
                else if (words is [var what, "over" or "under", var number] && measures.ContainsKey(what) && float.TryParse(number, CultureInfo.InvariantCulture, out float n))
                {
                    int at = states.FindIndex(s => s.What == what);
                    (string What, float? Over, float? Under) state = at < 0 ? (what, null, null) : states[at];
                    state = words[1] == "over" ? state with { Over = Math.Max(n, state.Over ?? n) } : state with { Under = Math.Min(n, state.Under ?? n) };
                    if (at < 0) states.Add(state); else states[at] = state;
                }
                else throw new FormatException($"'{part}' is no condition: {how}");
            }
            foreach (var (what, over, under) in states)
                if (measures[what] is var m && (over >= m.Most || under <= m.Least || over >= under))
                    throw new FormatException(FormattableString.Invariant($"this quest can never open: {what} is from {m.Least} to {m.Most} {m.Unit}, and never {(over == null ? "" : $"over {over}")}{(over != null && under != null ? " and " : "")}{(under == null ? "" : $"under {under}")}"));
            (After, States, _measures) = ([.. after], [.. states], [.. states.Select(s => measures[s.What])]);
        }

        internal bool Holds(Story story)
        {
            foreach (var quest in After) if (story.State(quest) != QuestState.Done) return false;
            for (int i = 0; i < States.Length; i++)
                if (_measures[i].Now(story) is var now && (now <= States[i].Over || now >= States[i].Under)) return false;
            return true;
        }
    }
}

public sealed partial class Story
{
    PlayedQuest[] _waits = [];
    StoryBook? _waitsOf;

    /// <summary>A quest that lay in wait begins now: the game makes room for it and plays it. Without it, it just plays.</summary>
    public Action<PlayedQuest>? Begins { get; init; }

    /// <summary>It lies in wait: nothing shows or names it until it has been played to its end.</summary>
    public bool Hides(PlayedQuest quest) => quest.Opens != null && State(quest.Quest.Name) != QuestState.Done;

    /// <summary>The quests of quests/ that were played to their end, for keeping them until the next time.</summary>
    public IEnumerable<string> Finished => Book.Played.Select(q => q.Quest.Name).Where(q => State(q) == QuestState.Done);

    /// <summary>These were played to their end the last time.</summary>
    public void Remember(IEnumerable<string> finished)
    {
        foreach (var quest in finished) _progress[quest] = new() { State = QuestState.Done };
    }

    /// <summary>Every frame of driving: the first quest that waits where the car stops, and whose conditions hold, begins. Once for each visit, and never after its end.</summary>
    void Wait(Vector2 car, float speed)
    {
        if (_waitsOf != Book) (_waits, _waitsOf) = ([.. Book.Played.Where(q => q.Opens != null)], Book);
        if (Playing != null || Talk != null || speed >= Slow) return;
        foreach (var quest in _waits)
        {
            var open = quest.Opens!;
            if (Vector2.Distance(open.Spot.Place, car) > open.Spot.Radius + Around || _used.Contains(open.Spot) || State(quest.Quest.Name) == QuestState.Done || !open.Holds(this)) continue;
            _used.Add(open.Spot);
            if (Begins != null) Begins(quest);
            else Play(quest);
            return;
        }
    }
}
