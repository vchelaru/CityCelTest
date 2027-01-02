using System.Numerics;
using CityCelTest;
using Stories;
using Xunit;

/// <summary>A made-up job, a flower shop: what every job is made of, and none of the real ones.</summary>
public class JobTests
{
    static readonly Dictionary<string, QuestPlace> Places = new[] { ("shop", 0f), ("mill", 1000), ("inn", 2000), ("home", 3000) }.ToDictionary(p => p.Item1, p => new QuestPlace(p.Item1, new(p.Item2, 0), new(p.Item2, 9), new(p.Item2, -9)));
    const string Job = """
        # the flower shop
        begin,shop,start,,Flowers
        ,,open,,"after first, every time"
        ,,refuse,Ida,damage from 40 and can pay the repair: Repair it first.
        ,,refuse,Ida,damage from 40 and can't pay the repair: Ask at home.
        ,mill,customer,,the Old Mill
        ,inn,customer,,Inn
        ,shop,say one of,Ida,To {customer}!
        ,,say one of,Ida,{customer} is waiting.
        ,,carries,,medium
        # the way
        go,{customer},drive,,Deliver to {customer}
        there,,say one of,{customer},Lovely.
        ,,say one of,{customer},Thank you.
        ,,pay,,2000 and 400 per 100 m
        ,,end,,
        """;
    const string Shops = """
        spot flowers
          place shop
          action Take flowers
          name Ida's Flowers
          hours 6:00 to 19:00
          closed cleaning until 21:00
          plays job
        talk cleaning
        Ida: Come back tomorrow.
        spot workshop
          place home
          action Repair
          name Home's Repair Shop
          opens repair_shop
        """;

    float _damage;
    double _hour = 9;
    bool _pays;
    float _way = 404;
    readonly Purse _purse = new(0);

    string _look = "Plain";

    /// <summary>hire: a third quest, or none.</summary>
    StoryBook Book(string job = Job, string shops = Shops, string? hire = null)
    {
        var book = StoryBook.Parse([("talks/test.txt", shops)], p => Places.GetValueOrDefault(p)?.Stop, ["first", "job", "hire"]);
        var measures = new Dictionary<string, QuestMeasure> { ["damage"] = new("percent", 0, 100, _ => _damage), [QuestTerms.Times] = QuestTerms.TimesPlayed, [$"{QuestTerms.Times} {QuestTerms.Today}"] = QuestTerms.TimesPlayedToday };
        var facts = new Dictionary<string, Func<Story, bool>> { ["can pay the repair"] = _ => _pays };
        var named = new Dictionary<string, QuestFactOf> { ["the car is"] = new("look", (_, look) => _look == look, look => look is "Plain" or "Rose red" ? null : $"there is no look '{look}'") };
        var kinds = QuestActions.Kinds.Append(new("open", r => new QuestActions.Open(r, measures, facts, named))).Append(new("refuse", r => new QuestActions.Refuse(r, measures, facts, named)))
            .Append(new("say once", r => new QuestActions.SayOnce(r, measures, facts, named))).Append(new("end if", r => new QuestActions.EndIf(r, measures, facts, named))).ToDictionary(k => k.Key, k => k.Value);
        const string head = "point,place,action,who,details\n";
        PlayedQuest.Read(book, new[] { ("quests/first.csv", head + "a,home,start,,First\n,,end,,"), ("quests/job.csv", head + job) }.Concat(hire == null ? [] : new[] { ("quests/hire.csv", head + hire) }), kinds, Places);
        return book;
    }

    /// <summary>One delivery, or a refusal: every line before the drive.</summary>
    static List<string> Lines(Story story)
    {
        At(story, "shop");
        if (story.Playing == null) Assert.NotNull(story.Enter());
        story.Step(.1f);
        var said = new List<string>();
        while (story.Playing != null && story.DrivesTo == null)
        {
            said.Add(story.Text);
            story.Next();
            story.Step(.1f);
        }
        if (story.Playing == null) return said;
        story.Drive(story.DrivesTo!.Place, 0);
        story.Step(.1f);
        story.Next();
        story.Step(.1f);
        Assert.Null(story.Playing);
        return said;
    }

    const string Hint = ",shop,say once,Ida,times job from 2: Well done.\n,,say once,Ida,times job from 2: The mill needs drivers.\n,,say once,Ida,\"Welcome, {player}.\"\n,shop,say one of,Ida,To {customer}!";
    static string WithHint => Job.ReplaceLineEndings("\n").Replace(",shop,say one of,Ida,To {customer}!", Hint);

    [Fact]
    public void A_row_say_once_is_said_the_first_time_ever_and_one_with_conditions_the_first_time_that_they_hold()
    {
        var story = New(Book(WithHint));
        Assert.Equal(["Welcome.", "load"], Lines(story).Select(l => l.StartsWith("To ") || l.EndsWith("waiting.") ? "load" : l));
        Assert.Single(Lines(story));
        Assert.Equal(2, story.Times("job"));
        Assert.Equal(["Well done.", "The mill needs drivers."], Lines(story)[..2]);               // below each other: one after the other, then the load
        Assert.Single(Lines(story));
        Assert.Equal((4, 0), (story.Times("job"), story.Times("first")));                       // only a quest that opens every time is counted
    }

    [Fact]
    public void How_often_a_job_was_done_and_what_was_said_once_are_kept_in_the_settings_file_and_come_back()
    {
        string file = Path.Combine(Path.GetTempPath(), $"kept-{Guid.NewGuid():N}.txt");
        try
        {
            var story = New(Book(WithHint));
            for (int i = 0; i < 3; i++) Lines(story);
            CarsKept.Write(file, "played", story.Played);
            CarsKept.Write(file, "said", story.SaidOnce);
            Assert.Contains("played job 3", File.ReadAllLines(file));
            Assert.Matches("^said job [0-9a-f]{8}; job [0-9a-f]{8}; job [0-9a-f]{8}$", File.ReadAllLines(file)[1]);

            var next = New(Book(WithHint));
            next.Remember(CarsKept.Pairs(file, "played"), CarsKept.Pairs(file, "said"));
            Assert.Equal(3, next.Times("job"));
            Assert.Single(Lines(next));                                                         // nothing is said a second time
            Assert.Equal(2, Lines(New(Book(WithHint))).Count);                                  // a game that kept nothing: the welcome again, and the load
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void A_row_can_ask_for_the_paint_of_the_car()
    {
        var story = New(Book(Job.Replace("damage from 40 and can pay the repair: Repair it first.", "the car isn't Rose red: Not in that color.")));
        Assert.Equal(["Not in that color."], Lines(story));
        Assert.Equal(0, story.Times("job"));
        _look = "Rose red";
        Assert.Single(Lines(story));
        Assert.Equal(1, story.Times("job"));
    }

    static readonly Hours Tofu = new(6, 19), Pizza = new(11, 22);

    [Theory]
    [InlineData("tofu", 6, 6.1, "morning")]
    [InlineData("tofu", 9.5, 9.6, "morning")]                        // until midday begins
    [InlineData("tofu", 11.5, 11.6, "midday")]
    [InlineData("tofu", 13.4, 13.5, "midday")]
    [InlineData("tofu", 13.5, 13.6, "afternoon")]
    [InlineData("tofu", 17.9, 18, "afternoon")]
    [InlineData("tofu", 18.2, 18.3, "closing")]
    [InlineData("tofu", 18.2, 18.8, "last closing")]                 // back 12 minutes before closing
    [InlineData("tofu", 16.5, 19.2, "last afternoon")]
    [InlineData("tofu", 19.5, 19.6, "")]
    [InlineData("pizza", 11.2, 11.3, "morning")]
    [InlineData("pizza", 11.6, 11.7, "midday")]
    [InlineData("pizza", 13.6, 13.7, "afternoon")]
    [InlineData("pizza", 21.5, 21.6, "closing")]
    [InlineData("pizza", 21.9, 22.1, "last closing")]
    [InlineData("late", 12, 12.1, "midday")]                         // a shop that opens after 11:30 has no morning
    [InlineData("late", 14, 14.1, "afternoon")]
    [InlineData("night", 20.5, 20.6, "afternoon")]
    [InlineData("night", 1.5, 1.6, "closing")]
    public void The_moments_of_a_shop_are_worked_out_from_its_hours(string shop, double hour, double back, string moments) =>
        Assert.Equal(moments, string.Join(' ', JobMoments.At(Open(shop), hour, back)));

    static Hours Open(string shop) => shop switch { "tofu" => Tofu, "pizza" => Pizza, "late" => new(12, 20), _ => new(20, 2) };

    [Theory]
    [InlineData("tofu", "morning 6:00 to 11:30, midday 11:30 to 13:30, afternoon 13:30 to 18:00, closing 18:00 to 19:00")]
    [InlineData("pizza", "morning 11:00 to 11:30, midday 11:30 to 13:30, afternoon 13:30 to 21:00, closing 21:00 to 22:00")]
    [InlineData("late", "morning never, midday 12:00 to 13:30, afternoon 13:30 to 19:00, closing 19:00 to 20:00")]
    [InlineData("night", "morning never, midday never, afternoon 20:00 to 1:00, closing 1:00 to 2:00")]
    public void Every_open_hour_of_a_shop_belongs_to_one_moment(string shop, string day)
    {
        Assert.Equal(day, string.Join(", ", JobMoments.All[..4].Select(m => $"{m} {JobMoments.When(m, Open(shop))}")));
        var parts = JobMoments.Day(Open(shop));
        Assert.Equal((0, ((Open(shop).To - Open(shop).From) % 24 + 24) % 24), (parts[0].From, parts[^1].To));
        Assert.All(parts.Zip(parts.Skip(1)), p => Assert.Equal(p.First.To, p.Second.From));           // no gap from opening to closing
    }

    const string Bucket = "\nlines job_lines\n  morning: Good morning!\n  midday: Lunch time.\n  afternoon: Keep going!\n  closing: We close at {closes}.\n  last: The last one today.\n  closed: Closed. See you tomorrow!\n";
    static string OfHour => Job.ReplaceLineEndings("\n").Replace(",,carries,,medium", ",,say of the hour,Ida,\n,,carries,,medium");
    /// <summary>The bucket of the game, as its designer wrote it.</summary>
    static string Real => "\n" + File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "talks", "job_lines.txt"));
    static string ShopsOpen(string shop) => shop == "tofu" ? Shops : Shops.Replace("hours 6:00 to 19:00", "hours 11:00 to 22:00").Replace("until 21:00", "until 23:00");

    /// <summary>The line that the owner adds to one delivery, or null.</summary>
    static string? Added(Story story) => Lines(story) is [_, var added] ? added : null;

    [Fact]
    public void The_owner_adds_a_line_of_the_moment_to_every_load_in_the_order_of_the_bucket_and_none_twice_in_a_row()
    {
        var story = New(Book(OfHour, Shops + Bucket.Replace("  midday: Lunch time.", "  morning: Fresh today.\n  morning: Off you go.\n  midday: Off you go.\n  midday: Lunch time.")));
        _hour = 7;
        Assert.Equal(["Good morning!", "Fresh today.", "Off you go.", "Good morning!"], [Added(story), Added(story), Added(story), Added(story)]);  // all of them before one comes again
        Assert.Equal(["Fresh today.", "Off you go."], [Added(story), Added(story)]);
        _hour = 12;
        Assert.Equal(["Lunch time.", "Off you go.", "Lunch time."], [Added(story), Added(story), Added(story)]);     // the first of midday was the last line of the morning: the other one first
        _hour = 14;
        Assert.Equal(["Keep going!", "Keep going!"], [Added(story), Added(story)]);                                  // a moment with one line has only that one
        _hour = 18.2;
        Assert.Equal("We close at 19:00.", Added(story));
        _hour = 18.8;                                                           // 808 m there and back are 1.2 minutes
        Assert.Equal("The last one today.", Added(story));
        _hour = 7;                                                              // the clock went back: another day, and the morning goes on where it was
        Assert.Equal(("Good morning!", 1, 14), (Added(story), story.TimesToday("job"), story.Times("job")));
        story.NewDay();                                                         // after a sleep of 24 hours the game says so
        Assert.Equal(("Fresh today.", 1), (Added(story), story.TimesToday("job")));
    }

    [Theory]
    [InlineData("tofu")]
    [InlineData("pizza")]
    public void Every_hour_of_the_day_of_a_shop_gives_a_line_of_the_games_bucket(string shop)
    {
        var story = New(Book(OfHour, ShopsOpen(shop) + Real));
        var said = new List<string?>();
        for (_hour = Open(shop).From; _hour < Open(shop).To; _hour += .25) said.Add(Added(story));
        Assert.All(said, line => Assert.False(string.IsNullOrEmpty(line)));
        Assert.All(said.Zip(said.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.DoesNotContain(said, line => line!.Contains('{'));
    }

    /// <summary>The day of the game as it is: 32 real minutes. A delivery of 2 km there and back with a stop takes about 4 real minutes: a few loads a day, and three days in a row.</summary>
    [Theory]
    [InlineData("tofu", 5, 7)]
    [InlineData("pizza", 3, 5)]
    public void Over_days_of_loads_with_the_clock_of_the_game_every_load_has_a_line_and_none_is_said_twice_in_a_row(string shop, int least, int most)
    {
        var day = Daylight.Day.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "daylight.txt")));
        day.Whole = true;                                                       // with its night, as the game runs it
        day = day.With(Daylight.Day.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "night.txt"))));
        Assert.Equal(32, day.Minutes);
        _way = 1000;
        var story = new Story(Book(OfHour, ShopsOpen(shop) + Real)) { Hour = () => day.Hour, After = day.After, Pays = _purse.Earn, Minute = () => new(1000, 10), Way = (_, _) => _way };
        story.Remember(["first"]);
        var said = new List<string>();
        for (int days = 0; days < 3; days++)
        {
            int loads = 0;
            for (day.Set(Open(shop).From); Open(shop).Has(day.Hour); day.Set(day.After(240)), loads++)
            {
                string? line = Added(story);
                Assert.False(string.IsNullOrEmpty(line), $"day {days}, {Hours.Text(day.Hour)}: no line");
                said.Add(line!);
            }
            Assert.InRange(loads, least, most);
            day.Set(2);                                                         // the night: the clock goes back, and the next day begins
            story.Step(.1f);
        }
        Assert.All(said.Zip(said.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.True(said.Distinct().Count() >= 8, string.Join(" | ", said));
    }

    [Fact]
    public void A_line_with_from_is_only_said_from_that_delivery_of_the_day_on()
    {
        var story = New(Book(OfHour, Shops + Bucket.Replace("  afternoon: Keep going!", "  afternoon from 3: Great job so far.\n  afternoon: Here you are.\n  afternoon: The next one.")));
        _hour = 14;
        Assert.Equal(["Here you are.", "The next one.", "Great job so far.", "Here you are."], [Added(story), Added(story), Added(story), Added(story)]);
        story.NewDay();
        Assert.Equal(["The next one.", "Here you are.", "Great job so far."], [Added(story), Added(story), Added(story)]);      // the first of a day never has it, also when the others were said

        story = New(Book(OfHour, Shops + Real));
        _hour = 14;
        Assert.Equal(["The afternoon is moving along nicely.", "A quiet hour. Good time for a drive.", "Here's the next one.", "Great job so far. Keep going!", "You're getting the hang of this.", "Steady work. I like it.", "The afternoon is moving along nicely."],
            Enumerable.Range(0, 7).Select(_ => Added(story)));
    }

    /// <summary>A drive takes real seconds, and the clock is far faster: with a day of 32 real minutes a real minute is 45 minutes of the clock by day, and with one of 64 half as many.</summary>
    [Theory]
    [InlineData(32, 15.5, "The last one today.")]                    // 8 km there and back are 12 real minutes: about 5 hours on the clock
    [InlineData(64, 15.5, "Keep going!")]                            // about 2.5 hours: back around 18:00, so the line of the hour
    [InlineData(64, 17.5, "The last one today.")]
    [InlineData(0, 18.7, "We close at 19:00.")]                      // the clock stands: no drive ends later than it began, and only the hour counts
    public void The_last_load_is_worked_out_with_the_length_of_the_day_of_the_game(int minutes, double hour, string? added)
    {
        var day = Daylight.Day.Parse(System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "daylight.txt")), @"(?m)^minutes\s+\S+", $"minutes {minutes}"));
        _way = 4000;
        day.Set(_hour = hour);
        var story = new Story(Book(OfHour, Shops + Bucket)) { Hour = () => _hour, After = day.After, Pays = _purse.Earn, Minute = () => new(1000, 10), Way = (_, _) => _way };
        story.Remember(["first"]);
        Assert.Equal(added, Lines(story) is [_, var line] ? line : null);
    }

    [Fact]
    public void A_shop_with_its_own_bucket_has_its_line_for_a_moment_and_the_shared_one_for_the_others()
    {
        var story = New(Book(OfHour, Shops.Replace("  plays job", "  plays job\n  bucket ida_lines") + Bucket + "lines ida_lines\n  midday: Soup for the whole street!\n  midday: Hot and ready.\n  closed: Shut. Off you go!\n"));
        _hour = 7;
        Assert.Equal("Good morning!", Lines(story)[1]);
        _hour = 12;
        Assert.Equal(["Soup for the whole street!", "Hot and ready.", "Soup for the whole street!"], [Added(story), Added(story), Added(story)]);    // its own two in turn, and none of the shared bucket's midday
        _hour = 14;
        Assert.Equal("Keep going!", Added(story));                                                   // a moment that it lacks: the shared one
        Assert.Equal(("ida_lines", "job_lines"), (story.Book.LinesOf(story.Book.ShopOf("job")!, JobMoments.Midday)!.Value.Bucket, story.Book.LinesOf(story.Book.ShopOf("job")!, JobMoments.Last)!.Value.Bucket));
        _hour = 19.5;
        At(story, "shop");
        story.Enter();
        Assert.Equal(("Ida", "Shut. Off you go!"), (story.Speaker, story.Text));
    }

    [Theory]
    [InlineData(true, "Closed. See you tomorrow!")]
    [InlineData(false, "Come back tomorrow.")]                       // a job without the row keeps the words of its closed talk
    public void The_closed_talk_of_a_shop_takes_its_line_from_the_bucket_when_its_job_has_the_row(bool row, string says)
    {
        var story = New(Book(row ? OfHour : Job, Shops + Bucket));
        _hour = 19.5;
        At(story, "shop");
        story.Enter();
        Assert.Equal(("Ida", says), (story.Speaker, story.Text));
    }

    [Fact]
    public void A_row_can_ask_for_the_deliveries_of_today()
    {
        var story = New(Book(Job.Replace("damage from 40 and can pay the repair: Repair it first.", "times job today from 2: Enough for today.")));
        _hour = 7;
        Assert.Equal([1, 1, 1], new[] { Lines(story), Lines(story), Lines(story) }.Select(l => l.Count));
        Assert.Equal((2, "Enough for today."), (story.TimesToday("job"), Lines(story)[0]));
        _hour = 6.5;
        Assert.Equal((0, 2), (story.TimesToday("job"), story.Times("job")));
        Assert.NotEqual("Enough for today.", Lines(story)[0]);
    }

    [Theory]
    [InlineData("lines job_lines\n  evening: Good evening.", "'evening' is no moment of a shop's day: write morning, midday, afternoon, closing, last, closed, a colon and the line")]
    [InlineData("lines job_lines\n  morning:", "there is no line after the colon")]
    [InlineData("lines job_lines\n  morning from: Hello.", "'morning from' is no moment of a shop's day")]
    [InlineData("lines job_lines\n  morning from x: Hello.", "'x' is no delivery of the day from which on the line is said: write a number from 2, as in 'morning from 3: Hello.'")]
    [InlineData("lines job_lines\n  morning: Hello.\n  midday from 3: Well done.", "the bucket job_lines has no line for the first load of 'midday': every row of it has 'from'")]
    [InlineData("spot s\n  place mill\n  plays job\n  hours 6:00 to 19:00\n  bucket nobody", "there is no bucket of lines 'nobody'")]
    [InlineData("", "no spot with hours plays this quest")]
    public void A_mistake_in_a_bucket_or_at_its_shop_is_named(string shops, string message) =>
        Assert.Contains(message, Assert.Throws<FormatException>(() => Book(OfHour, shops)).Message);

    [Theory]
    [InlineData("tofu", null, "midday", "quests/job.csv, row 11: the bucket job_lines has no line for midday, and a load at that time would get none")]
    [InlineData("tofu", null, "morning", "the bucket job_lines has no line for morning, and")]
    [InlineData("pizza", null, "morning", "the bucket job_lines has no line for morning, and")]
    [InlineData("late", null, "morning", null)]                      // it opens at 12:00 and has no morning
    [InlineData("tofu", null, "closed", "the bucket job_lines has no line for closed, and")]
    [InlineData("tofu", "afternoon", "last", "the buckets ida_lines and job_lines have no line for last, and")]
    [InlineData("tofu", "last", "last", null)]                       // its own bucket has it
    public void A_moment_of_the_shop_without_a_line_in_its_buckets_is_a_mistake(string shop, string? own, string without, string? message)
    {
        string shops = (shop == "late" ? Shops.Replace("hours 6:00", "hours 12:00") : ShopsOpen(shop)) + string.Join('\n', Bucket.Split('\n').Where(l => !l.Contains($" {without}:"))) + "\n";
        if (own != null) shops = shops.Replace("  plays job", "  plays job\n  bucket ida_lines") + $"lines ida_lines\n  {own}: Mine.\n";
        if (message == null) Book(OfHour, shops);
        else Assert.Contains(message, Assert.Throws<FormatException>(() => Book(OfHour, shops)).Message);
    }

    [Theory]
    [InlineData("Plain", "hire", "Paint it first.")]
    [InlineData("Rose red", "job", null)]
    public void A_row_end_if_ends_the_quest_at_once_and_begins_the_one_that_it_names(string look, string plays, string? says)
    {
        _look = look;
        var story = New(Book(Job, Shops, "begin,shop,start,,Hire\n,,open,,after first\n,,end if,,the car is Rose red: job\n,,say,Ida,Paint it first.\ngo,home,drive,,To the paint\n,,end,,"));
        At(story, "shop");
        Assert.Equal(plays, story.Playing?.Quest.Name);
        Assert.Equal(look == "Rose red" ? QuestState.Done : QuestState.None, story.State("hire"));
        if (says != null) Assert.Equal(says, story.Text);
    }

    [Theory]
    [InlineData("from 2", 1, false, 2, true)]
    [InlineData("over 2", 2, false, 3, true)]
    [InlineData("under 2", 1, true, 2, false)]
    public void A_spot_that_marks_a_job_on_the_map_can_wait_for_the_times_that_another_one_was_done(string times, int before, bool there, int from, bool then)
    {
        var story = New(Book(Job, Shops + $"\nspot wanted\n  place mill\n  sign job\n  name The Mill\n  if times job {times}\n"));
        bool Marked() => story.Signs.Any(s => s is { Name: "wanted", Sign: StoryBook.Job });
        while (story.Times("job") < before) Lines(story);
        Assert.Equal(there, Marked());
        while (story.Times("job") < from) Lines(story);
        Assert.Equal(then, Marked());
    }


    Story New(StoryBook? book = null, bool first = true)
    {
        var story = new Story(book ?? Book()) { Hour = () => _hour, Pays = _purse.Earn, Minute = () => new(1000, 10), Way = (from, to) => { Assert.Equal("shop", from.Name); Assert.Contains(to.Name, new[] { "mill", "inn" }); return _way; } };
        if (first) story.Remember(["first"]);
        return story;
    }

    static void At(Story story, string place) { story.Drive(new(-5000, 0), 9); story.Drive(Places[place].Stop, 0); story.Step(.1f); }

    /// <summary>One delivery. Who it went to, and the two lines.</summary>
    static (string Goal, string Load, string Thanks) Deliver(Story story)
    {
        At(story, "shop");
        Assert.NotNull(story.Enter());
        story.Step(.1f);
        string load = story.Text;
        story.Next();
        story.Step(.1f);
        Assert.Equal(LoadSize.Medium, story.Carries);
        string goal = story.Active(story.Current!)!.Text;
        story.Drive(story.DrivesTo!.Place, 0);
        story.Step(.1f);
        string thanks = $"{story.Speaker}: {story.Text}";
        story.Next();
        story.Step(.1f);
        Assert.Equal((null, (LoadSize?)null), (story.Playing, story.Carries));
        return (goal, load, thanks);
    }

    [Fact]
    public void Each_delivery_goes_to_another_customer_with_other_words_and_pays_in_full()
    {
        var story = New();
        var all = Enumerable.Range(0, 8).Select(_ => Deliver(story)).ToArray();
        Assert.Equal(8 * 3620, _purse.Money);                               // 2000 and 404 m at 400 for each 100
        for (int i = 1; i < all.Length; i++) Assert.True(all[i].Goal != all[i - 1].Goal && all[i].Thanks.Split(':')[1] != all[i - 1].Thanks.Split(':')[1]);
        Assert.Equal(["Deliver to Inn", "Deliver to the Old Mill"], all.Select(a => a.Goal).Distinct().Order());
        Assert.All(all, a => Assert.Contains(a.Load, new[] { "To Inn!", "Inn is waiting.", "To the Old Mill!", "The Old Mill is waiting." }));
        Assert.Contains(all, a => a.Thanks.StartsWith("Old Mill: "));
        Assert.DoesNotContain("job", story.Finished);
        Assert.True(story.Hides(story.Book.Played[1]));
    }

    const string Moves = "begin,home,start,,Moving\n,,say,Ida,Go to the inn.\ngo,inn,drive,,To the inn\nthere,,say,Ida,Your bed is ready.\n,,end,,";
    const string Morning = "begin,inn,start,,A job\n,,open,,\"after job and hour 6:00 to 12:00, without asking\"\n,,say,Ida,Good morning!\ngo,mill,drive,,To the mill\n,,end,,";
    const string Bed = "spot bed\n  place inn\n  radius 9\n  action Sleep\n  name Home\n  opens bed\n  if job done\n";

    /// <summary>Mark 152: the quest that leads to the bed ends where the quest of the morning waits, and the car never leaves between the evening and the morning.</summary>
    [Theory]
    [InlineData(6, "hire")]
    [InlineData(14, null)]
    public void Waking_up_is_a_new_visit_for_what_waits_there_and_a_bed_that_was_slept_in_has_no_circle_until_the_car_has_left(double wakes, string? plays)
    {
        _hour = 18.5;
        var story = New(Book(Moves, Bed, Morning));
        var inn = Places["inn"].Stop;
        story.Play(story.Book.Played.Single(q => q.Quest.Name == "job"));
        for (int i = 0; i < 2; i++)
        {
            story.Step(.1f);
            story.Next();
            story.Step(.1f);
            if (i == 0) story.Drive(inn, 0);
        }
        Assert.Equal((null, QuestState.Done), (story.Playing, story.State("job")));
        story.Drive(inn, 0);
        Assert.Equal(("bed", true, "bed"), (story.Inside?.Name, story.SlowEnough, Assert.Single(story.Shown).Name));
        Assert.Equal("shown=\"bed in if job done\" used=\"\" waits=\"hire waits for after job and hour 6:00 to 12:00\"", story.Circles());
        var bed = story.Enter()!;
        _hour = wakes;
        story.Wake(bed);
        story.Drive(inn, 0);
        story.Step(.1f);
        Assert.Equal(plays, story.Playing?.Quest.Name);
        if (plays != null) return;
        Assert.Equal((null, 0), (story.Inside, story.Shown.Count));          // no circle that does nothing
        Assert.Equal("shown=\"\" used=\"bed\" waits=\"hire waits for after job and hour 6:00 to 12:00\"", story.Circles());
        story.Drive(inn + new Vector2(30, 0), 5);
        story.Drive(inn, 0);
        Assert.Equal(("bed", "bed"), (story.Inside?.Name, Assert.Single(story.Shown).Name));
    }

    [Fact]
    public void The_shop_is_there_after_its_first_quest_and_never_begins_by_itself()
    {
        var story = New(first: false);
        At(story, "shop");
        Assert.Equal((0, null), (story.Waiting.Count(s => s.Plays != null), story.Inside));
        story.Remember(["first"]);
        At(story, "shop");
        Assert.Equal((1, "flowers", null), (story.Waiting.Count(s => s.Plays != null), story.Inside?.Name, story.Playing));
    }

    [Theory]
    [InlineData(6, true, null)]
    [InlineData(18.99, true, null)]
    [InlineData(19, false, "Come back tomorrow.")]
    [InlineData(21, false, "")]
    [InlineData(5.9, false, "")]
    public void A_spot_with_hours_is_closed_outside_of_them_and_for_a_while_somebody_says_so(double hour, bool open, string? says)
    {
        _hour = hour;
        var story = New();
        At(story, "shop");
        Assert.Equal((open, 1), (story.IsOpen(story.Inside!), story.Shown.Count));        // the circle stays, in gray
        Assert.Equal(open, story.Enter() != null);
        Assert.Equal(open, story.Playing != null);
        if (says != null) Assert.Equal(says, story.Text);
    }

    [Fact]
    public void A_load_that_was_taken_is_paid_after_closing_time_too()
    {
        var story = New();
        At(story, "shop");
        story.Enter();
        story.Step(.1f);
        story.Next();
        story.Step(.1f);
        _hour = 22;
        story.Drive(story.DrivesTo!.Place, 0);
        story.Step(.1f);
        story.Next();
        story.Step(.1f);
        Assert.Equal(3620, _purse.Money);
    }

    [Theory]
    [InlineData(39, false, null)]
    [InlineData(40, false, "Ask at home.")]
    [InlineData(90, true, "Repair it first.")]
    public void From_a_damage_on_the_shop_gives_no_load_and_says_where_to_go(float damage, bool pays, string? says)
    {
        (_damage, _pays) = (damage, pays);
        var story = New();
        At(story, "shop");
        story.Enter();
        story.Step(.1f);
        if (says == null) { Assert.Contains(story.Text, new[] { "To Inn!", "Inn is waiting.", "To the Old Mill!", "The Old Mill is waiting." }); return; }
        Assert.Equal(says, story.Text);
        story.Next();
        story.Step(.1f);
        Assert.Equal((null, null, 0L), (story.Playing, story.Talk, _purse.Money));
        _damage = 0;                                                        // repaired: the next time it is there again
        Deliver(story);
    }

    [Fact]
    public void On_the_way_the_car_can_be_repaired_and_a_delivery_that_is_left_pays_nothing()
    {
        var story = New();
        At(story, "shop");
        story.Enter();
        story.Step(.1f);
        story.Next();
        story.Step(.1f);
        At(story, "home");
        Assert.Equal(("workshop", "workshop"), (story.Inside?.Name, story.Enter()?.Name));
        Assert.NotNull(story.Playing);
        At(story, "shop");
        Assert.Null(story.Inside);                                          // no second load
        story.Leave();
        Assert.Equal((0L, (LoadSize?)null), (_purse.Money, story.Carries));
    }

    [Fact]
    public void With_new_files_a_delivery_goes_on_to_the_same_customer()
    {
        var story = New();
        At(story, "shop");
        story.Enter();
        story.Step(.1f);
        story.Next();
        story.Step(.1f);
        string goal = story.Active(story.Current!)!.Text;
        for (int i = 0; i < 5; i++)
        {
            story.Book = Book();
            Assert.Equal(goal, story.Active(story.Current!)!.Text);
        }
    }

    [Theory]
    [InlineData("2000 and 400 per 100 m", "¥2,000 + ¥400 per 100 m")]
    [InlineData("1500", "¥1,500")]
    [InlineData("by the minute", "¥580")]                                   // one number, what this delivery pays: 404 m
    public void An_offer_says_the_pay_as_its_row_has_it(string pay, string offered)
    {
        var book = Book(Job.Replace("2000 and 400 per 100 m", pay));
        Assert.Equal([offered], New(book).Offers(book.InOrder.Single(q => q.Quest.Name == "job").Deal(0, (_, _) => 0)));
    }

    [Theory]
    [InlineData(666.67f, 1000)]                                             // a minute at 40 km/h
    [InlineData(1333.33f, 2200)]                                            // two, and 10 % more for the second
    [InlineData(1555.56f, 2640)]                                            // 2 min 20 s
    [InlineData(3333.33f, 7000)]                                            // five
    [InlineData(400, 580)]                                                  // 36 s: a little less than its share of a minute
    [InlineData(0, 0)]
    public void A_delivery_by_the_minute_pays_more_for_each_minute_the_longer_it_is(float meters, long yen) => Assert.Equal(yen, new MinutePay(1000, 10).For(meters));

    [Fact]
    public void A_job_by_the_minute_pays_what_its_offer_said()
    {
        var book = Book(Job.Replace("2000 and 400 per 100 m", "by the minute"));
        _way = 1333.33f;
        var story = New(book);
        Deliver(story);
        Assert.Equal(2200, _purse.Money);
    }

    /// <summary>The words after the conditions of a row open: ", every time" and, last, ", without asking".</summary>
    [Theory]
    [InlineData("after first", "after first", false, false)]
    [InlineData("after first, every time", "after first", true, false)]
    [InlineData("after first, without asking", "after first", false, true)]
    [InlineData("after first and hour 6:00 to 12:00, every time, without asking", "after first and hour 6:00 to 12:00", true, true)]
    [InlineData("without asking", "", false, true)]
    [InlineData("every time, without asking", "", true, true)]
    public void A_row_open_says_whether_the_quest_begins_again_and_whether_it_asks_first(string details, string terms, bool again, bool unasked)
    {
        var open = Book(Job.Replace("after first, every time", details)).Played.Find(q => q.Quest.Name == "job")!.Opens!;
        Assert.Equal((terms, again, unasked), (open.Text, open.EveryTime, open.WithoutAsking));
    }

    [Fact]
    public void A_quest_that_begins_without_asking_needs_somebody_who_says_why_above_its_first_drive()
    {
        const string quiet = "begin,shop,start,,Flowers\n,,open,,\"after first, without asking\"\ngo,mill,drive,,To the mill\n,,say,Ida,Here we are.\n,,end,,";
        Assert.Contains("quests/job.csv, row 3: it begins without asking, and nobody says why: write a row say above its first drive", Assert.Throws<FormatException>(() => Book(quiet, "")).Message);
        Book(quiet.Replace("go,mill,drive", ",,say,Ida,Take these to the mill!\ngo,mill,drive"), "");
        Book(quiet.Replace(", without asking", ""), "");
    }

    [Theory]
    [InlineData("after first, every time", "after first, without asking, every time", "'after first, without asking' is no condition")]
    [InlineData("after first, every time", "after first and times first from 2, every time", "quests/job.csv, row 4: there is no quest 'first' whose times it could count: write one that opens every time: job")]
    [InlineData("after first, every time", "after first and times job under 0, every time", "this quest can never open: times job is from 0")]
    [InlineData("damage from 40 and can pay the repair: Repair it first.", "the car is Mud: Repair it first.", "there is no look 'Mud'")]
    [InlineData("damage from 40 and can pay the repair: Repair it first.", "the car is Plain and the car isn't Plain: Repair it first.", "asks for something and for its opposite")]
    [InlineData(",,carries,,medium", ",,say once,Ida,time job from 2: Hello.\n,,carries,,medium", "'time job from 2' is no condition: write 'after <quest>', 'before <quest>', 'damage over <percent>', 'damage from <percent>', 'damage under <percent>', 'times <quest> over <number>', 'times <quest> from <number>', 'times <quest> under <number>', 'times <quest> today over <number>', 'times <quest> today from <number>', 'times <quest> today under <number>', 'hour 6:00 to 12:00', 'can pay the repair', 'can't pay the repair', 'the car is <look>', 'the car isn't <look>'")]
    [InlineData(",,carries,,medium", ",,end if,,the car is Plain: nowhere\n,,carries,,medium", "there is no quest 'nowhere' that could begin at the end")]
    [InlineData(",,carries,,medium", ",,end if,,job\n,,carries,,medium", "doesn't say when it ends")]
    [InlineData(",,carries,,medium", ",,say of the hour,Ida,Hello.\n,,carries,,medium", "'Hello.': this row has no details. Its lines are in a bucket of talks/")]
    [InlineData(",,carries,,medium", ",,say of the hour,Ida,\n,,carries,,medium", "the bucket job_lines has no line for morning, midday, afternoon, closing, last, closed, and a load at that time would get none: write a block 'lines job_lines' in talks/")]
    [InlineData("after first, every time", "after first and times job today from x, every time", "'times job today from x' is no condition")]
    [InlineData("2000 and 400 per 100 m", "much", "'much' is no pay: write the yen, as 1500, or with the way: by the minute")]
    [InlineData("the Old Mill", "the Extraordinarily Long Name", "the name of the customer has 29 letters")]
    [InlineData(",,say one of,Ida,To {customer}!\n", ",nowhere,say one of,Ida,To {customer}!\n", "there is no place 'nowhere'")]
    [InlineData("after first, every time", "hour 6 to 12", "'hour 6 to 12' is no condition")]
    [InlineData("damage from 40 and can pay the repair: Repair it first.", "Repair it first.", "doesn't say when it refuses")]
    public void A_mistake_is_named_with_its_row(string what, string wrong, string message)
    {
        string job = Job.ReplaceLineEndings("\n").Replace(",shop,say one of", ",,say one of");
        Assert.Contains(what, job);
        Assert.Contains(message, Assert.Throws<FormatException>(() => Book(job.Replace(what, wrong))).Message);
    }

    [Theory]
    [InlineData("a,home,start,,Leaving\n,,pay,,5000\ngo,mill,drive,,To the mill\n,,end,,", 0)]                       // paid at the door, before the drive
    [InlineData("a,home,start,,Leaving\ngo,mill,drive,,To the mill\n,,pay,,5000\n,,end,,", 5000)]
    [InlineData("a,home,start,,Leaving\n,,pay,,300\ngo,mill,drive,,To the mill\n,,pay,,1000\nback,home,drive,,Home\n,,pay,,20\n,,pay,,5\n,,end,,", 25)]
    public void What_a_quest_says_it_paid_when_it_is_over_is_only_the_pay_after_its_last_drive(string quest, long gained)
    {
        var book = StoryBook.Parse([], p => Places.GetValueOrDefault(p)?.Stop, ["leaving"]);
        PlayedQuest.Read(book, [("quests/leaving.csv", "point,place,action,who,details\n" + quest)], QuestActions.Kinds.ToDictionary(k => k.Key, k => k.Value), Places);
        long total = quest.Split('\n').Where(r => r.StartsWith(",,pay,,")).Sum(r => long.Parse(r[7..]));
        List<long> over = [];
        Story story = null!;
        story = new Story(book) { Pays = _purse.Earn, Ends = _ => over.Add(story.Gained) };
        story.Play(book.Played[0]);
        for (int i = 0; i < 20 && story.Playing != null; i++)
        {
            if (story.DrivesTo is { } to) story.Drive(to.Place, 0);
            story.Step(.1f);
        }
        Assert.Equal((total, gained), (_purse.Money, Assert.Single(over)));     // the purse has all of it at once
    }

    [Fact]
    public void Money_and_what_it_bought_are_there_the_next_time()
    {
        string file = Path.Combine(Directory.CreateTempSubdirectory("money").FullName, "settings.txt");
        PaintLook red = new("Deep red", "red", "red", 300);
        var purse = new Purse(1000, file);
        purse.Earn(500);
        Assert.True(new Mods(purse, file).Buy("cars/kei.txt", Mods.RamBar, 200) && new PaintJobs(purse, file, [red]).Paint("cars/kei.txt", red));
        Assert.False(purse.Pay(1001));
        var again = new Purse(99, file);
        var paint = new PaintJobs(again, file, [red]);
        Assert.Equal((1000L, true, true, red), (again.Money, new Mods(again, file).Owns("cars/kei.txt", Mods.RamBar), paint.Owns("cars/kei.txt", red), paint.On("cars/kei.txt")));
        // Story Mode has its own, and nothing that Free Mode bought
        Assert.Equal((0L, false, false), (new Purse(0, file, "story_").Money, new Mods(again, file, "story_").Owns("cars/kei.txt", Mods.RamBar), new PaintJobs(again, file, [red], "story_").Owns("cars/kei.txt", red)));
        new Purse(0, file, "story_").Earn(70);
        Assert.Equal((70L, 1000L), (new Purse(0, file, "story_").Money, new Purse(99, file).Money));
        Assert.Equal(99, new Purse(99, Path.Combine(Path.GetDirectoryName(file)!, "old.txt")).Money);        // kept before there was money
    }
}
