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
    /// <summary>The last load: one whose way there and back ends within so many hours of closing, or after it.</summary>
    public const double Soon = .25;

    /// <summary>The bucket that every shop without its own line for a moment takes it from.</summary>
    public const string Shared = "job_lines";
    /// <summary>In a line: the hour at which the shop closes, as the clock writes it.</summary>
    public const string Closes = "{closes}";
    /// <summary>In a row of a bucket, between the moment and the colon: the line is only said from this delivery of the day on. "afternoon from 3: Great job so far."</summary>
    public const string From = "from";

    /// <summary>
    /// The moments that fit a load taken at this hour, the one that counts most first: every open hour has one. open: the shop's hours.
    /// back: the hour of the clock at which a car is at the shop again that drives the way the delivery is paid by, there and back, at MinutePay.Kmh: see Story.Away, which turns the real seconds of the drive into hours of the clock.
    /// Last: back is within Soon of closing or after it. Then the one of the hour: closing is the last hour before the shop closes; before it, morning is from opening to midday, for a shop that opens before midday;
    /// midday is Lunch; every other hour is afternoon.
    /// </summary>
    public static List<string> At(Hours open, double hour, double back)
    {
        var fit = new List<string>();
        if (!open.Has(hour)) return fit;
        double Since(double h) => ((h - open.From) % 24 + 24) % 24;                  // hours after opening, also for a shop that is open over midnight
        double length = Since(open.To), now = Since(hour);
        if (now + (back - hour) >= length - Soon) fit.Add(Last);
        fit.Add(now >= length - 1 ? Closing : open.From < Lunch.From && now < Lunch.From - open.From ? Morning : Lunch.Has(hour) ? Midday : Afternoon);
        return fit;
    }

    /// <summary>The moments of the hour that a shop with these hours has, each with its first and its last minute after opening, in the order of its day.</summary>
    public static List<(string Moment, double From, double To)> Day(Hours open)
    {
        var day = new List<(string Moment, double From, double To)>();
        double length = ((open.To - open.From) % 24 + 24) % 24;
        for (int minute = 0; minute < Math.Round(length * 60); minute++)
        {
            string moment = At(open, (open.From + minute / 60.0) % 24, double.NegativeInfinity)[0];
            if (day.Count > 0 && day[^1].Moment == moment) day[^1] = day[^1] with { To = (minute + 1) / 60.0 };
            else day.Add((moment, minute / 60.0, (minute + 1) / 60.0));
        }
        return day;
    }

    /// <summary>The hour of the clock so many hours after a shop opened, as the clock writes it.</summary>
    public static string Clock(Hours open, double since) => Hours.Text((open.From + since) % 24 + 1e-6);

    /// <summary>When each moment is for a shop with these hours, for who writes the lines.</summary>
    public static string When(string moment, Hours open)
    {
        string To(double from, double to) => $"{Clock(open, from)} to {Clock(open, to)}";
        return moment switch
        {
            Last => $"a load whose way there and back, at {MinutePay.Kmh:0} km/h, ends after {Hours.Text(((open.To - Soon) % 24 + 24) % 24)} on the clock of the game",
            Closed => "Enter at the closed shop, while somebody is still inside",
            _ => Day(open).Where(d => d.Moment == moment).Select(d => To(d.From, d.To)).DefaultIfEmpty("never").Aggregate((a, b) => $"{a} and {b}"),
        };
    }
}

/// <summary>A line of a bucket. From: the delivery of the day from which on it is said; 1: it fits any load.</summary>
public readonly record struct JobLine(string Text, int From = 1);

public static partial class QuestActions
{
    /// <summary>
    /// The owner of the shop adds a line that fits the hour to every load, from a bucket of talks/: see JobMoments and Story.OfHour. who: says it. No details.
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
    public Dictionary<string, Dictionary<string, List<JobLine>>> Lines { get; } = new();

    /// <summary>The lines that a shop has for a moment, and the bucket that they are from: its own, or the shared one where its own has none. Null: nobody has any.</summary>
    public (string Bucket, List<JobLine> Lines)? LinesOf(Spot shop, string moment)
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
    readonly Dictionary<string, (int Day, int Times)> _today = new();
    readonly Dictionary<(string Quest, string Moment), HashSet<string>> _told = new();  // the lines of a moment that a shop has said since it last began with them again; a new day keeps it
    readonly Dictionary<string, string> _toldLast = new();                               // what each shop said the last time

    /// <summary>
    /// A new day has begun: what counts for a day counts from 0. Step calls it when the hour of the clock is earlier than it was.
    /// The game calls it too after a sleep past midnight, which can end at the hour that it began at. Nothing of this is kept: the clock isn't either.
    /// </summary>
    public void NewDay() => _day++;

    void SeeClock()
    {
        double hour = Hour();
        if (hour < _hourSeen) NewDay();
        _hourSeen = hour;
    }

    /// <summary>How often a quest that opens every time was played to its end today.</summary>
    public int TimesToday(string quest)
    {
        SeeClock();
        return _today.GetValueOrDefault(quest) is var kept && kept.Day == _day ? kept.Times : 0;
    }

    void CountToday(string quest) => _today[quest] = (_day, TimesToday(quest) + 1);

    /// <summary>The moments that fit the load that the player takes now for this job, the one that counts most first, see JobMoments.At. None for a quest that no spot with hours plays.</summary>
    public List<string> Moments(PlayedQuest quest)
    {
        if (Book.ShopOf(quest.Quest.Name) is not { Hours: { } open }) return [];
        quest = Dealt(quest);
        var (from, to) = PaysOf(quest).Select(p => (p.From, p.To)).FirstOrDefault(p => p.From != null && p.To != null);
        return JobMoments.At(open, Hour(), Hour() + (from == null ? 0 : Away(from, to!)));
    }

    /// <summary>The hour of the clock after so many seconds of real time, as the clock runs now: a drive takes real seconds, and the day of the game is far shorter than 24 real hours. Without a game the clock stands.</summary>
    public Func<double, double> After { get; init; } = _ => double.NaN;

    /// <summary>
    /// How many hours of the clock a car is away that drives to a customer and back: twice the way that the delivery is paid by, at MinutePay.Kmh, in real seconds, and those as the clock turns them into its hours.
    /// 0 while the clock stands.
    /// </summary>
    public double Away(QuestPlace from, QuestPlace to) => After(MinutePay.Minutes(2 * Way(from, to)) * 60) is var back && double.IsNaN(back) ? 0 : ((back - Hour()) % 24 + 24) % 24;

    /// <summary>The line that the owner adds to this load: one of the first moment that fits and has a line for this delivery of the day, see Told. Null: no bucket has one.</summary>
    internal string? OfHour(PlayedQuest quest)
    {
        if (Book.ShopOf(quest.Quest.Name) is not { Hours: { } open } shop) return null;
        foreach (var moment in Moments(quest))
            if (Book.LinesOf(shop, moment) is { } found && Told(quest.Quest.Name, moment, found.Lines) is { } line) return WithHour(line, open);
        return null;
    }

    /// <summary>
    /// The next line of a moment for a shop, and it counts as said. Nothing is drawn: it is the first in the order of the bucket that fits this delivery of the day (JobLine.From) and that the shop hasn't said
    /// since it last began with the moment's lines again, so the same loads hear the same lines on every computer. When all that fit were said they begin again, with another than the one said last.
    /// What was said stays over the end of a moment and a new day, and isn't kept between sessions. Null: no line fits this delivery.
    /// </summary>
    string? Told(string quest, string moment, List<JobLine> lines)
    {
        int load = TimesToday(quest) + 1;
        var fit = lines.Where(l => l.From <= load).Select(l => l.Text).ToList();
        if (fit.Count == 0) return null;
        if (!_told.TryGetValue((quest, moment), out var said)) _told[(quest, moment)] = said = new();
        string? last = _toldLast.GetValueOrDefault(quest);
        if (fit.All(said.Contains)) said.ExceptWith(fit);
        string line = fit.FirstOrDefault(l => !said.Contains(l) && l != last) ?? fit.First(l => !said.Contains(l));
        said.Add(line);
        return _toldLast[quest] = line;
    }

    static string WithHour(string line, Hours open) => line.Replace(JobMoments.Closes, Hours.Text(open.To));

    /// <summary>What Enter starts at a closed shop: its closed talk, with the next line of its bucket for "closed" when its job has a row "say of the hour" and a bucket has such a line.</summary>
    Talk ClosedTalk(Spot shop)
    {
        var talk = shop.ClosedTalk!;
        if (shop.Plays == null || Book.Played.Find(q => q.Quest.Name == shop.Plays) is not { } job || !job.Rows.Any(r => r.Action is QuestActions.SayOfHour) || Book.LinesOf(shop, JobMoments.Closed) is not { } found || Told(shop.Plays, JobMoments.Closed, found.Lines) is not { } line) return talk;
        var first = talk.Lines.OfType<Say>().FirstOrDefault();
        return new(talk.Name, false) { Lines = [new Say(first?.Speaker ?? "", WithHour(line, shop.Hours!.Value), [], first?.Mood ?? "")] };
    }
}
