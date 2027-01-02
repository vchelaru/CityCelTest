using System.Numerics;
using CityCelTest;
using Stories;

namespace CityCli.Commands;

/// <summary>
/// What a quest asks and pays, in one short answer and without a game: where and when it begins, what each customer is away and pays, and what happens with a damaged car.
/// It reads the same rows and measures the same ways as the game, so that nobody plays a job eight times to see its pay.
/// </summary>
static class QuestFacts
{
    /// <summary>The damages that are looked at when nobody names others.</summary>
    public static readonly float[] Usual = [10, 25, 40, 60];
    const float Speed = 40 / 3.6f;                                              // m/s, as a run of talk drives
    const float Apart = .1f;                                                    // of the longer one: from here on the way that is paid and the drive differ

    public static string Of(CityGen.Region region, StoryBook book, string name, float[] damages)
    {
        var quest = book.Played.Find(q => q.Quest.Name == name)!;
        var prices = ShopPrices.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "shops.txt")));
        var minute = prices.Delivery;
        var map = new Traffic.RoadMap(region);
        var ways = new Traffic.Route(map);
        // the clock as the game runs it: the day's length of daylight.txt, with the night of night.txt
        var day = Daylight.Day.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "daylight.txt")));
        if (Path.Combine(CityFiles.Root, "night.txt") is var nights && File.Exists(nights)) { day.Whole = true; day = day.With(Daylight.Day.Parse(File.ReadAllText(nights))); }
        var story = new Story(book) { Way = (from, to) => ways.Meters(from.Stop, from.Front, to.Stop), Minute = () => minute, Tip = () => prices.Tip, Hour = () => day.Hour, After = day.After };
        var lines = new List<string> { $"{name}: {quest.Quest.Title}" };
        foreach (var spot in book.Spots.Where(s => s.Plays == name))
        {
            lines.Add($"at the spot {spot.Name}: {spot.Called}, \"{spot.Action}\", open {(spot.Hours is { } open ? open.ToString() : "always")}");
            if (spot.ClosedTalk is { } closed) lines.Add($"  then until {Hours.Text(spot.ClosedUntil)}, {closed.Said}");
        }
        if (quest.Opens is { } waits) lines.Add($"waits at {waits.Spot.Name} for: {(waits.Text == "" ? "nothing" : waits.Text)}{(waits.EveryTime ? ", every time" : ", once")}{(waits.WithoutAsking ? ", without asking" : "")}");

        for (int i = 0; i < quest.Rows.Length; i++)
            if (quest.Rows[i].Action is QuestActions.SayOnce once) lines.Add($"row {quest.Lines[i]} is said once{(once.Terms == null ? "" : $", the first time that: {once.Terms.Text}")}: {once.Line}");
            else if (quest.Rows[i].Action is QuestActions.EndIf early) lines.Add($"row {quest.Lines[i]} ends it at once while: {early.Terms.Text}{(early.Next == "" ? "" : $". Then {early.Next} begins")}");

        if (quest.Rows.Any(r => r.Action is QuestActions.SayOfHour) && book.ShopOf(name) is { Hours: { } opens } shop)
        {
            foreach (var moment in JobMoments.All)
                lines.Add($"{moment}, {JobMoments.When(moment, opens)}: {(book.LinesOf(shop, moment) is { } found ? $"{string.Join(" / ", found.Lines.Select(l => (l.From > 1 ? $"(from delivery {l.From} of the day) " : "") + l.Text.Replace(JobMoments.Closes, Hours.Text(opens.To))))}   (lines {found.Bucket})" : "NOTHING IS SAID")}");
            var silent = JobMoments.Day(opens).Where(d => book.LinesOf(shop, d.Moment) == null).Select(d => $"{JobMoments.Clock(opens, d.From)} to {JobMoments.Clock(opens, d.To)} ({d.Moment})").ToList();
            lines.Add(silent.Count == 0 ? $"  every load from {Hours.Text(opens.From)} to {Hours.Text(opens.To)} gets a line: {string.Join(", ", JobMoments.Day(opens).Select(d => $"{d.Moment} from {JobMoments.Clock(opens, d.From)}"))}. They are said in the order of the bucket, and begin again when all were said"
                : $"  A LOAD GETS NO LINE: {string.Join(", ", silent)}");
        }
        if (quest.Rows.Any(r => r.Action is QuestActions.SayOfHour) && book.ShopOf(name) is { Hours: { } hours } && day.Minutes > 0)
        {
            // from which hour on a load is the last one: the first minute from which the way there and back ends too late, with the clock as fast as it is at each hour
            double length = ((hours.To - hours.From) % 24 + 24) % 24;
            day.Set(hours.From);
            lines.Add(FormattableString.Invariant($"  a day of the game is {day.Minutes:0.##} real minutes, and the shop is open {day.SecondsFor(length) / 60:0.#} of them"));
            foreach (var (c, to) in (quest.Customers.ToList() is { Count: > 0 } all ? all.Select((c, i) => (c.Name, quest.Deal(i, (_, _) => 0))) : [("the delivery", quest)]).Select(c => (c.Item1, story.PaysOf(c.Item2).FirstOrDefault(p => p.From != null && p.To != null))).Where(c => c.Item2.From != null))
            {
                double first = -1, away = 0;
                for (double since = 0; since < length && first < 0; since += 1 / 60.0)
                {
                    day.Set(hours.From + since);
                    if (since + (away = story.Away(to.From!, to.To!)) >= length - JobMoments.Soon) first = since;
                }
                lines.Add(FormattableString.Invariant($"  {c}: there and back {2 * to.Meters:0} m, {MinutePay.Minutes(2 * to.Meters) * 60:0} real s, {away:0.0} hours on the clock then: the last load {(first <= 0 ? "all day" : $"from {Hours.Text((hours.From + first) % 24)} on")}"));
            }
        }

        // For the car where the game puts it at the place: the line that the player is shown, and what a run of talk drives, the way that its Driver lays.
        World? world = null;
        (float Line, float Drive) Shown(QuestPlace from, QuestPlace to)
        {
            var (values, handling) = City.Car();
            var car = new CarPhysics.Car(values, world ??= new World(region), handling);
            var (at, heading) = LaneSpots.Nearest(region, world, values, from.Stop);
            car.Place(at, heading, world.StreetAt(at));
            var line = new Traffic.Route(map);
            line.Follow(to.Stop, at, world.StreetAt(at), heading, true, true);
            var driver = new Traffic.Driver(map, null, to.Stop, Speed, car);
            driver.Next(car);
            return (line.Left, driver.Left);
        }
        string Way((QuestActions.Pay Pay, long Yen, float Meters, QuestPlace? From, QuestPlace? To) p)
        {
            if (p.From == null) return "";
            var (line, drive) = Shown(p.From, p.To!);
            string Apart(float shown) => Math.Abs(shown - p.Meters) > QuestFacts.Apart * Math.Max(shown, p.Meters) ? FormattableString.Invariant($" PAID FOR {(p.Meters / shown - 1) * 100:+0;-0} %") : "";
            return FormattableString.Invariant($" for {p.Meters:0} m, {p.Meters / Speed:0} s at 40 km/h; the line is {line:0} m{Apart(line)}; the drive is {drive:0} m{Apart(drive)}");
        }
        string Tip(PlayedQuest one, QuestActions.Pay pay) => story.TipOf(one, pay) is { } tip ? $"; tip {Story.Money(tip.Yen)} within {Story.Clock(tip.Within)}" : "";
        string Pays(PlayedQuest one) => string.Join(", ", story.PaysOf(one).Select(p => Story.Money(p.Yen) + Way(p) + Tip(one, p.Pay)));
        var rows = quest.Rows.Select(r => r.Action).OfType<QuestActions.Pay>().ToList();
        if (rows.Count == 0) lines.Add("pays nothing");
        else if (quest.Customers.ToList() is { Count: > 0 } customers)
        {
            lines.Add($"pays {string.Join(", ", rows.Select(r => r.Text))}:");
            for (int i = 0; i < customers.Count; i++) lines.Add($"  {customers[i].Name} ({customers[i].At.Name}): {Pays(quest.Deal(i, (_, _) => 0))}");
        }
        else lines.Add($"pays {Pays(quest)}");

        var refuses = quest.Rows.Select(r => r.Action).OfType<QuestActions.Refuse>().ToList();
        var others = book.Played.Where(q => q.Opens is { Terms.States.Length: > 0 }).ToList();
        if (refuses.Count == 0 && !others.Contains(quest)) return string.Join('\n', lines);
        foreach (float damage in damages)
            foreach (bool can in new[] { true, false })
            {
                bool Would(QuestTerms terms) => terms.Would(m => m == "damage" ? damage : null, f => f == "can pay the repair" ? can : null);      // what else a row asks for, a count or the car's paint, is taken as there
                string here = quest.Opens is { } own && !Would(own.Terms) ? "doesn't begin" : refuses.Find(r => Would(r.Terms)) is { } no ? $"refused: {no.Line}" : "begins";
                var open = others.Where(q => q != quest && Would(q.Opens!.Terms)).Select(q => $"{q.Quest.Name} at {q.Opens!.Spot.Name} ({q.Opens.Text})").ToList();
                lines.Add(FormattableString.Invariant($"damage {damage} %, {(can ? "with" : "without")} the money for the repair: {here}{(open.Count > 0 ? $"   waiting: {string.Join("; ", open)}" : "")}"));
            }
        return string.Join('\n', lines);
    }
}
