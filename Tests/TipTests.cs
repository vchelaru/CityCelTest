using CityCelTest;
using Stories;
using Xunit;

/// <summary>The tip of a delivery that arrives in time: its yen, its seconds, and a made-up pizza shop whose customers are 1,466 m away.</summary>
public class TipTests
{
    static readonly MinutePay Minute = new(1000, 10);
    static readonly TipPay Tip = new(20, 2.5, 30);

    /// <summary>The customers of quests/pizza_job.csv, as "citycli talk pizza_job --text" lists them: 20 % of the pay in whole tens, within 2.5 times the seconds of the way at 40 km/h and 30 s, rounded up to 10 s.</summary>
    [Theory]
    [InlineData(702, 1060, "3:10", 210)]         // the Mori house
    [InlineData(880, 1360, "3:50", 270)]         // the Sato house
    [InlineData(1018, 1610, "4:20", 320)]        // the Hara house
    [InlineData(1243, 2030, "5:10", 410)]        // the Kashiwa flats
    [InlineData(1466, 2460, "6:00", 490)]        // the Ono farm
    [InlineData(1471, 2470, "6:10", 490)]        // the Kato house: 361 s of 2.5 times its way and 30, and a begun ten counts
    [InlineData(1604, 2740, "6:40", 550)]        // the Abe house
    [InlineData(1798, 3150, "7:20", 630)]        // the Ueda house
    public void A_delivery_in_time_pays_a_fifth_on_top_within_two_and_a_half_times_its_way_and_half_a_minute(float meters, long pay, string time, long tip)
    {
        Assert.Equal(pay, Minute.For(meters));
        Assert.Equal((time, tip), (Story.Clock(Tip.Within(meters)), Tip.Of(pay)));
    }

    [Theory]
    [InlineData(0, 30)]              // only what it has on top
    [InlineData(400, 120)]           // 36 s of the way: 90 and 30
    [InlineData(401, 130)]
    public void The_time_is_rounded_up_to_ten_seconds(float meters, int seconds) => Assert.Equal(seconds, Tip.Within(meters));

    [Fact]
    public void The_game_reads_the_tip_from_its_line_of_shops_txt()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        Assert.Equal(Tip, ShopPrices.Parse(File.ReadAllText(Path.Combine(root, "shops.txt"))).Tip);
    }

    [Theory]
    [InlineData("delivery 1000 10\ngas 170\ntank 40\nmod ram_bar 5", "no tip of a delivery")]
    [InlineData("tip a fifth 2.5 30", "line 1: write gas")]
    [InlineData("tip 20 fast 30", "line 1: the time for a tip")]
    [InlineData("tip 20 2.5 soon", "line 1: what the time for a tip has on top")]
    [InlineData("tip much 2.5 30", "line 1: a tip is a whole number of percent")]
    public void A_mistake_in_the_line_of_the_tip_is_named(string text, string says) => Assert.Contains(says, Assert.Throws<FormatException>(() => ShopPrices.Parse(text)).Message);

    static readonly Dictionary<string, QuestPlace> Places = new[] { ("shop", 0f), ("farm", 1000) }.ToDictionary(p => p.Item1, p => new QuestPlace(p.Item1, new(p.Item2, 0), new(p.Item2, 9), new(p.Item2, -9)));
    const string Job = """
        point,place,action,who,details
        begin,shop,start,,Pizza
        ,farm,customer,,the Ono farm
        ,shop,say,Riku,It goes to {customer}.
        go,{customer},drive,,Deliver to {customer}
        there,,say one of,{customer},Thank you.
        ,,say in time one of,{customer},Still hot!
        ,,pay,,by the minute
        ,,tip,,in time
        ,,end,,
        """;

    long _paid, _tipped;

    Story Begun(string job = Job)
    {
        var book = StoryBook.Parse([], p => Places.GetValueOrDefault(p)?.Stop, ["job"]);
        PlayedQuest.Read(book, [("quests/job.csv", job)], QuestActions.Kinds, Places);
        var story = new Story(book) { Pays = yen => _paid += yen, Tips = yen => _tipped += yen, Minute = () => Minute, Tip = () => Tip, Way = (_, _) => 1466 };
        story.Drive(Places["shop"].Stop, 0);
        story.Begin(book.Played.Single());
        return story;
    }

    /// <summary>The drive, which takes so long, and what the customer says at its end.</summary>
    static string Deliver(Story story, float seconds)
    {
        story.Step(.1f);
        story.Next();
        story.Step(.1f);
        Assert.NotNull(story.DrivesTo);
        for (int i = 0; i < 10; i++) story.Step(seconds / 10);
        story.Drive(Places["farm"].Stop, 0);
        story.Step(0);
        string said = story.Text;
        story.Next();
        story.Step(.1f);
        Assert.Null(story.Playing);
        return said;
    }

    [Fact]
    public void An_offer_names_the_tip_and_its_time_under_the_pay()
    {
        var story = Begun();
        Assert.Equal(["¥2,460", "Tip ¥490 in 6:00"], story.Offers(story.Playing!));
        var plain = Begun(Job.ReplaceLineEndings("\n").Replace(",,tip,,in time\n", "").Replace(",,say in time one of,{customer},Still hot!\n", ""));
        Assert.Equal(["¥2,460"], plain.Offers(plain.Playing!));
    }

    [Fact]
    public void A_delivery_within_its_time_pays_the_tip_on_top_and_has_a_line_of_its_own()
    {
        var story = Begun();
        Assert.Equal("Still hot!", Deliver(story, 359));
        Assert.Equal((2460, 490), (_paid, _tipped));
    }

    [Fact]
    public void A_late_delivery_pays_the_pay_alone_and_the_usual_line()
    {
        var story = Begun();
        Assert.Equal("Thank you.", Deliver(story, 361));
        Assert.Equal((2460, 0), (_paid, _tipped));
    }

    [Fact]
    public void The_clock_runs_from_the_start_of_the_drive_and_what_is_left_goes_down_to_nothing()
    {
        var story = Begun();
        story.Step(.1f);
        for (int i = 0; i < 50; i++) story.Step(10);                            // Riku talks for as long as he likes
        Assert.Null(story.Tipped);                                              // no drive yet
        story.Next();
        story.Step(.1f);
        Assert.Equal((490, 360), (story.Tipped!.Value.Yen, story.Tipped.Value.Within));
        Assert.InRange(story.Tipped.Value.Left, 359.8f, 360);
        for (int i = 0; i < 30; i++) story.Step(10);
        Assert.InRange(story.Tipped!.Value.Left, 59.5f, 60);
        for (int i = 0; i < 7; i++) story.Step(10);
        Assert.Null(story.Tipped);                                              // too late: the plate is as without a tip
    }

    [Theory]
    [InlineData(",,pay,,by the minute\n,,tip,,in time", ",,pay,,1500\n,,tip,,in time", "row 9: a tip is the row right below a row pay with by the minute")]
    [InlineData(",,pay,,by the minute\n,,tip,,in time", ",,tip,,in time\n,,pay,,by the minute", "row 8: a tip is the row right below")]
    [InlineData(",,tip,,in time", ",,tip,,soon", "row 9: 'soon' is no tip: write in time")]
    [InlineData(",,tip,,in time\n", "", "row 7: nothing is in time here: no row with the action tip comes below it")]
    public void A_tip_in_the_wrong_place_is_a_mistake_with_its_row(string row, string written, string says) =>
        Assert.Contains(says, Assert.Throws<FormatException>(() => Begun(Job.ReplaceLineEndings("\n").Replace(row, written))).Message);
}
