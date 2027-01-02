using System.Globalization;

namespace Stories;

/// <summary>
/// The moments of a shop's day at which its owner can add a line when the player takes a load, and the one after closing. Each is worked out from the shop's own hours, see At.
/// In a bucket of talks/ a row is one of these words, a colon and the line: "morning: A bright day ahead."
/// </summary>
public static class JobMoments
{
    public const string Morning = "morning", Midday = "midday", Afternoon = "afternoon", Closing = "closing", Last = "last", Closed = "closed";
    /// <summary>All of them, as a bucket names them.</summary>
    public static readonly string[] All = [Morning, Midday, Afternoon, Closing, Last, Closed];
    /// <summary>Midday is these hours for every shop.</summary>
    public static readonly Hours Lunch = new(11.5, 13.5);
    /// <summary>From so many deliveries today on, the afternoon has its line.</summary>
    public const int Few = 3;
    /// <summary>The last load: one whose way there and back ends within so many hours of closing, or after it.</summary>
    public const double Soon = .25;

    /// <summary>The bucket that every shop without its own line for a moment takes it from.</summary>
    public const string Shared = "job_lines";
    /// <summary>In a line: the hour at which the shop closes, as the clock writes it.</summary>
    public const string Closes = "{closes}";

    /// <summary>
    /// The moments that fit a load taken at this hour, the one that counts most first. open: the shop's hours. today: deliveries of its job that were finished today.
    /// back: the hour of the clock at which a car is at the shop again that drives the way the delivery is paid by, there and back, at MinutePay.Kmh: see Story.Away, which turns the real seconds of the drive into hours of the clock.
    /// Last: back is within Soon of closing or after it. Otherwise by the hour: morning is the first quarter of the open hours, and never after midday begins; midday is Lunch; the last hour before closing is closing;
    /// between midday and that hour it is afternoon once there were Few deliveries today.
    /// </summary>
    public static List<string> At(Hours open, double hour, int today, double back)
    {
        var fit = new List<string>();
        if (!open.Has(hour)) return fit;
        double Since(double h) => ((h - open.From) % 24 + 24) % 24;                  // hours after opening, also for a shop that is open over midnight
        double length = Since(open.To), now = Since(hour);
        if (now + (back - hour) >= length - Soon) fit.Add(Last);
        if (now >= length - 1) fit.Add(Closing);
        else if (Lunch.Has(hour)) fit.Add(Midday);
        else if (now < length / 4 && open.From < Lunch.From && hour < Lunch.From) fit.Add(Morning);
        else if (now >= Since(Lunch.To) && today >= Few) fit.Add(Afternoon);
        return fit;
    }

    /// <summary>When each moment is for a shop with these hours, for who writes the lines.</summary>
    public static string When(string moment, Hours open)
    {
        double length = ((open.To - open.From) % 24 + 24) % 24, early = Math.Min(open.From + length / 4, Lunch.From);
        string To(double from, double to) => $"{Hours.Text((from % 24 + 24) % 24)} to {Hours.Text((to % 24 + 24) % 24)}";
        return moment switch
        {
            Morning => early > open.From ? To(open.From, early) : "never",
            Midday => To(Lunch.From, Lunch.To),
            Afternoon => $"{To(Lunch.To, open.To - 1)}, from {Few} deliveries today on",
            Closing => To(open.To - 1, open.To),
            Last => $"a load whose way there and back, at {MinutePay.Kmh:0} km/h, ends after {Hours.Text(((open.To - Soon) % 24 + 24) % 24)} on the clock of the game",
            _ => "Enter at the closed shop, while somebody is still inside",
        };
    }
}

public static partial class QuestActions
{
    /// <summary>
    /// The owner of the shop adds a line that fits the hour, from a bucket of talks/, when there is one for the moment that wasn't said today: see JobMoments. who: says it. No details.
    /// For a quest that a spot with hours plays.
    /// </summary>
    public sealed class SayOfHour : QuestAction
    {
        readonly QuestRow _row;
        Say? _says;

        public SayOfHour(QuestRow row)
        {
            if (row.Details != "") throw new FormatException($"'{row.Details}': this row has no details. Its lines are in a bucket of talks/: a block 'lines {JobMoments.Shared}' with rows such as '{JobMoments.Morning}: A bright day ahead.'");
            _row = row;
            new Say(row with { Details = "?" });                                 // who speaks is checked as for say
        }

        /// <summary>Who says it, for the face.</summary>
        internal (string Speaker, string Mood) Face => new Say(_row with { Details = "?" }).Face;

        public override void Begin(Story story) => (_says = story.OfHour(story.Playing!) is { } line ? new(_row with { Details = line }) : null)?.Begin(story);
        public override void Pass(Story story) { }
        public override bool Step(Story story, float seconds) => _says == null || _says.Step(story, seconds);
    }
}

public sealed partial class StoryBook
{
    /// <summary>The buckets of talks/, each by its name: the lines of every moment of JobMoments that it has.</summary>
    public Dictionary<string, Dictionary<string, List<string>>> Lines { get; } = new();

    /// <summary>The lines that a shop has for a moment, and the bucket that they are from: its own, or the shared one where its own has none. Null: nobody has any.</summary>
    public (string Bucket, List<string> Lines)? LinesOf(Spot shop, string moment)
    {
        foreach (var bucket in new[] { shop.Lines, JobMoments.Shared })
            if (bucket != null && Lines.GetValueOrDefault(bucket)?.GetValueOrDefault(moment) is { Count: > 0 } lines) return (bucket, lines);
        return null;
    }

    /// <summary>The spot that plays a quest: the shop of a job.</summary>
    public Spot? ShopOf(string quest) => Spots.Find(s => s.Plays == quest);
}

public sealed partial class Story
{
    int _day;                                               // another number for every day, as far as this story saw the clock
    double _hourSeen = -1;
    readonly Dictionary<string, (int Day, int Times, HashSet<string> Said)> _today = new();

    /// <summary>
    /// A new day has begun: what counts for a day counts from 0, and every moment has its line again. Step calls it when the hour of the clock is earlier than it was.
    /// The game calls it too after a sleep past midnight, which can end at the hour that it began at. Nothing of this is kept: the clock isn't either.
    /// </summary>
    public void NewDay() => _day++;

    void SeeClock()
    {
        double hour = Hour();
        if (hour < _hourSeen) NewDay();
        _hourSeen = hour;
    }

    (int Day, int Times, HashSet<string> Said) Today(string quest)
    {
        SeeClock();
        return _today.GetValueOrDefault(quest) is { Said: not null } kept && kept.Day == _day ? kept : (_day, 0, new());
    }

    /// <summary>How often a quest that opens every time was played to its end today.</summary>
    public int TimesToday(string quest) => Today(quest).Times;

    void CountToday(string quest)
    {
        var now = Today(quest);
        _today[quest] = now with { Times = now.Times + 1 };
    }

    /// <summary>The moments that fit the load that the player takes now for this job, the one that counts most first, see JobMoments.At. None for a quest that no spot with hours plays.</summary>
    public List<string> Moments(PlayedQuest quest)
    {
        if (Book.ShopOf(quest.Quest.Name) is not { Hours: { } open }) return [];
        quest = Dealt(quest);
        var (from, to) = PaysOf(quest).Select(p => (p.From, p.To)).FirstOrDefault(p => p.From != null && p.To != null);
        return JobMoments.At(open, Hour(), TimesToday(quest.Quest.Name), Hour() + (from == null ? 0 : Away(from, to!)));
    }

    /// <summary>The hour of the clock after so many seconds of real time, as the clock runs now: a drive takes real seconds, and the day of the game is far shorter than 24 real hours. Without a game the clock stands.</summary>
    public Func<double, double> After { get; init; } = _ => double.NaN;

    /// <summary>
    /// How many hours of the clock a car is away that drives to a customer and back: twice the way that the delivery is paid by, at MinutePay.Kmh, in real seconds, and those as the clock turns them into its hours.
    /// 0 while the clock stands.
    /// </summary>
    public double Away(QuestPlace from, QuestPlace to) => After(MinutePay.Minutes(2 * Way(from, to)) * 60) is var back && double.IsNaN(back) ? 0 : ((back - Hour()) % 24 + 24) % 24;

    /// <summary>The line that the owner adds to this load, and it counts as said for today. Null: no moment fits that has a line and wasn't said today.</summary>
    internal string? OfHour(PlayedQuest quest)
    {
        if (Book.ShopOf(quest.Quest.Name) is not { Hours: { } open } shop) return null;
        var today = Today(quest.Quest.Name);
        foreach (var moment in Moments(quest))
        {
            if (today.Said.Contains(moment) || Book.LinesOf(shop, moment) is not { } found) continue;
            today.Said.Add(moment);
            _today[quest.Quest.Name] = today;
            return WithHour(found.Lines[Chance(found.Lines.Count)], open);
        }
        return null;
    }

    static string WithHour(string line, Hours open) => line.Replace(JobMoments.Closes, Hours.Text(open.To));

    /// <summary>What Enter starts at a closed shop: its closed talk, with the line of its bucket for "closed" when its job has a row "say of the hour" and a bucket has such a line.</summary>
    Talk ClosedTalk(Spot shop)
    {
        var talk = shop.ClosedTalk!;
        if (shop.Plays == null || Book.Played.Find(q => q.Quest.Name == shop.Plays) is not { } job || !job.Rows.Any(r => r.Action is QuestActions.SayOfHour) || Book.LinesOf(shop, JobMoments.Closed) is not { } found) return talk;
        var first = talk.Lines.OfType<Say>().FirstOrDefault();
        return new(talk.Name, false) { Lines = [new Say(first?.Speaker ?? "", WithHour(found.Lines[Chance(found.Lines.Count)], shop.Hours!.Value), [], first?.Mood ?? "")] };
    }
}
