using System.Globalization;

namespace Stories;

/// <summary>
/// What a delivery pays by its length, shops.txt: Yen for one of a minute, and Percent more on all of it for each further minute, so that a longer one is the better deal.
/// The minutes are the meters of its way at Kmh, never the time that the player took.
/// </summary>
public readonly record struct MinutePay(int Yen, int Percent)
{
    /// <summary>How fast a delivery counts as driven.</summary>
    public const double Kmh = 40;

    public static double Minutes(float meters) => meters / (Kmh * 1000 / 60);

    /// <summary>For a way of so many meters, in whole tens of yen.</summary>
    public long For(float meters)
    {
        double m = Minutes(meters);
        return (long)Math.Round(Yen * m * (1 + Percent / 100.0 * (m - 1)) / 10, MidpointRounding.AwayFromZero) * 10;
    }
}

/// <summary>What makes a quest a job: it pays, and each time it goes to another customer with other words. Every quest can use each of these rows.</summary>
public static partial class QuestActions
{
    /// <summary>details: "1500", or "by the minute": of the drive before it, by the numbers of shops.txt, or as before them "2000 and 400 per 100 m". The player has the money at once.</summary>
    public sealed class Pay : QuestAction
    {
        /// <summary>Yen in any case, and for each 100 m.</summary>
        public readonly int Always, Per100;
        /// <summary>As it is written.</summary>
        public readonly string Text;
        /// <summary>By the minutes of the drive, see MinutePay.</summary>
        public readonly bool ByMinute;
        /// <summary>By the drive before it, in either way.</summary>
        public bool ByWay => ByMinute || Per100 > 0;

        public Pay(QuestRow row)
        {
            Text = row.Details;
            var w = row.Details.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            static bool Yen(string word, out int yen) => int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out yen) && yen > 0;
            if (w is [var all] && Yen(all, out Always)) return;
            if (ByMinute = w is ["by", "the", "minute"]) return;
            if (w is [var always, "and", var per, "per", "100", "m"] && Yen(always, out Always) && Yen(per, out Per100)) return;
            throw new FormatException($"'{row.Details}' is no pay: write the yen, as 1500, or with the way: by the minute");
        }

        /// <summary>For a drive of so many meters, in whole tens of yen when it goes by them.</summary>
        public long Yen(float meters, MinutePay minute = default) => ByMinute ? minute.For(meters) : Per100 == 0 ? Always : Always + (long)Math.Round(Per100 * (double)meters / 1000) * 10;

        /// <summary>As an offer says it: "¥1,500", for one by the minute what this delivery pays (yen), or "¥2,000 + ¥400 per 100 m".</summary>
        public string Offered(long yen) => ByMinute ? Story.Money(yen) : Per100 == 0 ? Story.Money(Always) : $"{Story.Money(Always)} + {Story.Money(Per100)} per 100 m";

        public override void Begin(Story story) => story.Pay(story.Paid(this));
        public override void Pass(Story story) { }
    }

    /// <summary>details: small, medium or large, a package that lies on the car until the quest ends, or nothing.</summary>
    sealed class Carry(QuestRow row) : QuestAction
    {
        readonly LoadSize? _size = row.Details switch { "small" => LoadSize.Small, "medium" => LoadSize.Medium, "large" => LoadSize.Large, "nothing" => null, _ => throw new FormatException($"'{row.Details}' is no size: write small, medium, large or nothing") };
        public override void Begin(Story story) => story.Loaded = _size;
    }

    /// <summary>The place and the name of somebody that the quest can go to. One of these rows counts each time, and never the one of the last time: {customer} in the rows below is that one, as a place, as who speaks and in a text.</summary>
    internal sealed class Customer(QuestRow row) : QuestAction
    {
        public readonly (QuestPlace At, string Name) Is = (row.Place, Short(row.Details, StoryParser.LongestName, "the name of the customer"));
    }

    /// <summary>As say. Of such rows right below each other one is said, and not the one of the last time.</summary>
    internal class SayOneOf(QuestRow row) : Say(row)
    {
        bool _unsaid;                                                           // a drive in time has lines of its own, see SayInTime
        public override void Begin(Story story)
        {
            if (!(_unsaid = story.Unsaid(this))) base.Begin(story);
        }
        public override bool Step(Story story, float seconds) => _unsaid || base.Step(story, seconds);
    }

    /// <summary>
    /// As say, but said only the first time ever: for a quest that repeats. details: what they say, or "times tofu_job from 10: You're doing well." with conditions as in open, a colon with a space, and the line:
    /// then it is said the first time that they hold. Such rows below each other are said one after the other.
    /// </summary>
    public sealed class SayOnce : QuestAction
    {
        public readonly QuestTerms? Terms;
        public readonly string Line;
        internal readonly Say Says;
        readonly string _words;
        bool _skips;

        public SayOnce(QuestRow row, IReadOnlyDictionary<string, QuestMeasure> measures, IReadOnlyDictionary<string, Func<Story, bool>> facts, IReadOnlyDictionary<string, QuestFactOf>? named = null)
        {
            // what stands before a colon with a space is conditions, as in refuse: a word that is none is a mistake, and nobody says it
            var (terms, line) = row.Details.Split(": ", 2, StringSplitOptions.TrimEntries) is [{ Length: > 0 } a, var b] ? (a, b) : (null, row.Details);
            (Terms, Line, Says) = (terms == null ? null : new(terms, measures, facts, named), line, new(row with { Details = line }));
            uint sum = 2166136261;                                              // the same number for the same words on every computer and at every start
            foreach (char c in line) sum = (sum ^ c) * 16777619;
            _words = sum.ToString("x8");
        }

        public override void Begin(Story story)
        {
            _skips = story.Said(story.Playing!.Quest.Name, _words) || Terms?.Hold(story) == false;
            if (!_skips) Says.Begin(story);
        }
        public override void Pass(Story story) { }
        public override bool Step(Story story, float seconds)
        {
            if (_skips) return true;
            if (!Says.Step(story, seconds)) return false;
            story.Say(story.Playing!.Quest.Name, _words);
            return true;
        }
    }

    /// <summary>
    /// details: "the car is Pizza blue: pizza_job", conditions as in open, a colon with a space, and the quest that begins then, by its file, or nothing after the colon.
    /// While they hold when its row is reached, the quest ends there as one that was played to its end. Otherwise the next row.
    /// </summary>
    public sealed class EndIf : QuestAction
    {
        public readonly QuestTerms Terms;
        public readonly string Next;

        public EndIf(QuestRow row, IReadOnlyDictionary<string, QuestMeasure> measures, IReadOnlyDictionary<string, Func<Story, bool>> facts, IReadOnlyDictionary<string, QuestFactOf>? named = null)
        {
            if (row.Details.Split(':', 2, StringSplitOptions.TrimEntries) is not [{ Length: > 0 } terms, var next] || next.Contains(' ')) throw new FormatException($"'{row.Details}' doesn't say when it ends: write '<conditions>: <the quest that begins then>', such as 'the car is Pizza blue: pizza_job', or nothing after the colon");
            (Terms, Next) = (new(terms, measures, facts, named), next);
        }

        public override void Begin(Story story)
        {
            if (Terms.Hold(story)) story.Finish(Next);
        }
        public override void Pass(Story story) { }
    }
}

public sealed partial record PlayedQuest
{
    /// <summary>In a place, in who speaks and in a text: who the quest goes to this time.</summary>
    public const string CustomerName = "{customer}";

    /// <summary>Makes each of Rows that names the customer, for one of them.</summary>
    internal Func<(QuestPlace At, string Name), QuestAction>?[] Makes { get; init; } = [];
    /// <summary>Who this one goes to, once it is dealt.</summary>
    public string? Customer { get; private init; }

    /// <summary>The places and names of its rows "customer".</summary>
    public IEnumerable<(QuestPlace At, string Name)> Customers => Rows.Select(r => r.Action).OfType<QuestActions.Customer>().Select(c => c.Is);

    /// <summary>{customer} in a cell: "the Crane Inn" as it is, but who speaks is "Crane Inn", and a line that begins with it has a capital letter.</summary>
    internal static string Named(string text, string customer, bool speaker = false)
    {
        if (speaker) return text.Replace(CustomerName, customer.StartsWith("the ") ? customer[4..] : customer);
        return text.StartsWith(CustomerName) ? char.ToUpperInvariant(customer[0]) + customer[1..] + Named(text[CustomerName.Length..], customer) : text.Replace(CustomerName, customer);
    }

    /// <summary>The quest as it plays this time. customer: which of Customers. said: which of so many rows "say one of", and the number of the first of them.</summary>
    public PlayedQuest Deal(int customer, Func<int, int, int> said)
    {
        var all = Customers.ToArray();
        (string Point, QuestAction Action)[] rows = [.. Rows.Select((r, i) => all.Length > 0 && Makes.ElementAtOrDefault(i) is { } make ? (r.Point, make(all[customer])) : r)];
        var kept = new List<int>();
        for (int i = 0; i < rows.Length; i++)
        {
            int more = rows.Skip(i).TakeWhile(r => r.Action is QuestActions.SayOneOf && r.Action.GetType() == rows[i].Action.GetType() && r.Point == rows[i].Point).Count();
            kept.Add(more > 1 ? i + said(more, i) : i);
            i += Math.Max(more, 1) - 1;
        }
        Quest.Steps = StepsOf(rows.Select(r => r.Action));
        return this with { Rows = [.. kept.Select(i => rows[i])], Lines = [.. kept.Select(i => Lines[i])], Makes = [], Customer = all.Length > 0 ? all[customer].Name : "" };
    }

    static Step[] StepsOf(IEnumerable<QuestAction> rows) => [.. rows.OfType<QuestActions.Drive>().Select((d, i) => new Step($"{i}", d.Text, d.Spot.Place))];
}

public sealed partial class Story
{
    readonly Dictionary<string, int> _dealt = new();         // what was picked the last time, by the quest and the row
    /// <summary>A number below this one, by chance.</summary>
    public Func<int, int> Chance { get; init; } = Random.Shared.Next;
    /// <summary>The player gets so many yen.</summary>
    public Action<long> Pays { get; init; } = _ => { };
    /// <summary>The quest that plays has no drive left: what changes hands now does so at its end, and only that is for the words about what came of it.</summary>
    public bool Closing => Playing is { } quest && !quest.Rows.Skip(_row).Any(r => r.Action.Drives);
    /// <summary>What the quest that plays, or the one that just ended, paid at its end. What it paid before a drive was seen when it was paid.</summary>
    public long Gained { get; private set; }
    internal void Pay(long yen)
    {
        if (Closing) Gained += yen;
        Pays(yen);
    }
    /// <summary>Meters of the way from one place to another. What a quest pays by it is known before it begins, and changes neither with how the car stands there nor with the way that the player takes.</summary>
    public Func<QuestPlace, QuestPlace, float> Way { get; init; } = (_, _) => 0;
    /// <summary>What a row "pay | by the minute" pays by, as shops.txt has it now.</summary>
    public Func<MinutePay> Minute { get; init; } = () => default;
    /// <summary>In a line: what the next row "pay" pays.</summary>
    public const string PayName = "{pay}";

    /// <summary>What each row "pay" of a quest pays, in its order, and the drive that it pays by. One with customers is dealt first.</summary>
    public IEnumerable<(QuestActions.Pay Pay, long Yen, float Meters, QuestPlace? From, QuestPlace? To)> PaysOf(PlayedQuest quest)
    {
        QuestPlace? from = null, to = null;
        foreach (var (_, action) in quest.Rows)
        {
            if (action is QuestActions.Drive) (from, to) = (to, action.CarAt);
            else if (action.CarAt is { } at) (from, to) = (null, at);
            if (action is not QuestActions.Pay pay) continue;
            float meters = pay.ByWay && from != null ? Way(from, to!) : 0;
            yield return (pay, pay.Yen(meters, Minute()), meters, pay.ByWay ? from : null, pay.ByWay ? to : null);
        }
    }
    /// <summary>
    /// The drive of now is a delivery: the car carries something, or the next row "pay" after it pays by the way, with no other drive between them. The line on
    /// the map then shows the way that such a drive is paid by, however the car stands where it begins.
    /// </summary>
    public bool Delivers => _failed == null && _passTo == null && Playing is { } quest && quest.Rows[_row].Action.Drives
        && (Carries != null || quest.Rows.Skip(_row + 1).Select(r => r.Action).FirstOrDefault(a => a.Drives || a is QuestActions.Pay) is QuestActions.Pay { ByWay: true });
    /// <summary>What an offer of the quest says, a line for each row "pay", and one for its tip: "Tip ¥490 in 6:00". One with customers is dealt first, so that it is the pay of this delivery.</summary>
    public List<string> Offers(PlayedQuest quest) => [.. PaysOf(quest).SelectMany(p => TipOf(quest, p.Pay) is { } tip ? new[] { p.Pay.Offered(p.Yen), $"Tip {Money(tip.Yen)} in {Clock(tip.Within)}" } : [p.Pay.Offered(p.Yen)])];
    internal long Paid(QuestActions.Pay pay) => PaysOf(Playing!).First(p => p.Pay == pay).Yen;
    string Yen(string text) => text.Contains(PayName) && Playing is { } quest && quest.Rows.Skip(_row).Select(r => r.Action).OfType<QuestActions.Pay>().FirstOrDefault() is { } pay ? text.Replace(PayName, Money(Paid(pay))) : text;
    public static string Money(long yen) => "¥" + yen.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>It would only say why it doesn't begin now.</summary>
    public bool Refuses(PlayedQuest quest) => quest.Rows.TakeWhile(r => !r.Action.Drives).Any(r => r.Action is QuestActions.Refuse no && no.Terms.Hold(this));

    readonly HashSet<string> _declined = new();
    /// <summary>The player doesn't want it now. It is offered at each new visit, whatever the hour, and stands in the list of quests meanwhile.</summary>
    public void Decline(PlayedQuest quest)
    {
        _declined.Add(quest.Quest.Name);
        if (quest.Opens is not { EveryTime: true } && State(quest.Quest.Name) == QuestState.None) _progress[quest.Quest.Name] = new() { State = QuestState.Offered };
        Changes++;
    }
    bool Opens(PlayedQuest quest) => quest.Opens?.Terms.Hold(this, _declined.Contains(quest.Quest.Name)) ?? true;
    /// <summary>What the quest that plays has put on the car.</summary>
    internal LoadSize? Loaded { get; set; }

    /// <summary>Who it goes to and what is said this time. One that is dealt stays as it is. customer: this one again, if it is still there.</summary>
    PlayedQuest Dealt(PlayedQuest quest, string? customer = null)
    {
        if (quest.Customer != null || !quest.Rows.Any(r => r.Action is QuestActions.Customer or QuestActions.SayOneOf)) return quest;
        var names = quest.Customers.Select(c => c.Name).ToList();
        int to = customer == null ? -1 : names.IndexOf(customer);
        return quest.Deal(to >= 0 || names.Count == 0 ? Math.Max(to, 0) : Other(quest.Quest.Name, names.Count), (of, row) => Other($"{quest.Quest.Name} {row}", of));
    }

    int Other(string what, int of)
    {
        int last = _dealt.GetValueOrDefault(what, -1);
        bool not = last >= 0 && last < of && of > 1;
        int pick = Chance(not ? of - 1 : of);
        return _dealt[what] = not && pick >= last ? pick + 1 : pick;
    }
}
