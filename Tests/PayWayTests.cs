using System.Numerics;
using CityCelTest;
using Stories;
using Traffic;
using Xunit;

/// <summary>The way that a delivery pays by, in the town of tiny_town.txt: a shop and a customer on the west side of Naka, the customer 35 m to the south.</summary>
public class PayWayTests
{
    const float North = MathF.PI / 2, South = -MathF.PI / 2;
    static readonly Dictionary<string, QuestPlace> Places = new[] { ("shop", 45f), ("inn", 10) }.ToDictionary(p => p.Item1, p => new QuestPlace(p.Item1, new(63.4f, p.Item2), new(55, p.Item2), new(75, p.Item2)));
    static readonly Route Ways = new(new RoadMap(TinyTown.Region));
    const string Job = """
        point,place,action,who,details
        begin,shop,start,,Tofu
        go,inn,drive,,Deliver to the inn
        there,,pay,,by the minute
        ,,end,,
        """;

    /// <summary>
    /// Cars drive on the left. Before the shop a car faces north and has the customer behind it: around the block, as a driver doesn't turn around on the spot.
    /// In the other lane it faces south, and the customer is just ahead. The pay is for the shorter of the two.
    /// </summary>
    [Fact]
    public void The_way_is_the_shorter_of_the_two_that_a_car_has_from_the_shop()
    {
        var (shop, inn) = (Places["shop"], Places["inn"]);
        float before = Ways.Meters(shop.Stop, null, North, inn.Stop), other = Ways.Meters(shop.Stop, null, South, inn.Stop);
        Assert.InRange(before, 180, 240);
        Assert.InRange(other, 30, 45);
        Assert.Equal(other, Ways.Meters(shop.Stop, shop.Front, inn.Stop));
    }

    /// <summary>However the car stands at the shop when the delivery is offered, the offer and the pay are the same: for 37 m.</summary>
    [Theory]
    [InlineData(63.4f)]
    [InlineData(66.6f)]
    public void A_delivery_pays_the_same_however_the_car_stands_at_the_shop(float x)
    {
        var book = StoryBook.Parse([], p => Places.GetValueOrDefault(p)?.Stop, ["job"]);
        PlayedQuest.Read(book, [("quests/job.csv", Job)], QuestActions.Kinds, Places);
        long paid = 0;
        var story = new Story(book) { Pays = yen => paid += yen, Minute = () => new(1000, 10), Way = (from, to) => Ways.Meters(from.Stop, from.Front, to.Stop) };
        story.Drive(new(x, 45), 0);
        story.Begin(book.Played.Single());
        Assert.Equal(["¥50"], story.Offers(story.Playing!));
        story.Step(.1f);
        story.Drive(Places["inn"].Stop, 0);
        story.Step(.1f);
        Assert.Equal((50, null), (paid, story.Playing));
    }

    static Story Begun(string job, Action<long>? pays = null)
    {
        var book = StoryBook.Parse([], p => Places.GetValueOrDefault(p)?.Stop, ["job"]);
        PlayedQuest.Read(book, [("quests/job.csv", job)], QuestActions.Kinds, Places);
        var story = new Story(book) { Pays = pays ?? (_ => { }), Minute = () => new(1000, 10), Way = (from, to) => Ways.Meters(from.Stop, from.Front, to.Stop) };
        story.Drive(Places["shop"].Stop, 0);
        story.Begin(book.Played.Single());
        story.Step(.1f);
        return story;
    }

    /// <summary>The line on the map as the game follows it for the drive of a story: the way that is paid where the story says so, and else the quickest from how the car stands.</summary>
    static float Line(Story story, float x, float heading)
    {
        var line = new Route(new RoadMap(TinyTown.Region));
        line.Follow(story.DrivesTo!.Place, new(x, 45), 0, heading, true, story.Delivers);
        return line.Left;
    }

    const string Fixed = """
        point,place,action,who,details
        begin,shop,start,,Tofu
        go,inn,drive,,To the inn
        there,,pay,,1000
        ,,end,,
        """;

    /// <summary>
    /// What the player is shown is what a delivery is paid for: facing north before the shop, the line leads back to the customer, 37 m, and not around the
    /// block. A delivery is paid by its way, or the car carries something, as in a story with a fixed pay.
    /// </summary>
    [Theory]
    [InlineData(Job, 63.4f, North)]
    [InlineData(Job, 66.6f, South)]
    [InlineData(Fixed + "carries", 63.4f, North)]
    [InlineData(Fixed + "carries", 66.6f, South)]
    public void The_line_of_a_delivery_is_the_way_that_one_is_paid_by_however_the_car_stands(string job, float x, float heading)
    {
        var story = Begun(job.Replace(Fixed + "carries", Fixed.Replace("go,inn,drive", ",,carries,,medium\ngo,inn,drive")));
        Assert.True(story.Delivers);
        Assert.InRange(Line(story, x, heading), 33, 41);
    }

    /// <summary>A drive with nothing on the car and a fixed pay keeps the line of every other drive, which here leads around the block to the lane on the customer's side: 192 m.</summary>
    [Theory]
    [InlineData(63.4f, North)]
    [InlineData(66.6f, South)]
    public void The_line_of_a_drive_that_is_no_delivery_stays_as_it_was(float x, float heading)
    {
        var story = Begun(Fixed);
        Assert.False(story.Delivers);
        Assert.InRange(Line(story, x, heading), 180, 200);
    }

    /// <summary>
    /// Looking for the way of a delivery can take longer than a frame, so the game never does it in a call of its own: the call that begins the search comes
    /// back without the line, and a later one has it.
    /// </summary>
    [Fact]
    public void The_line_of_a_delivery_is_looked_for_beside_the_game()
    {
        var (line, goal, car) = (new Route(new RoadMap(TinyTown.Region)), Places["inn"].Stop, new Vector2(63.4f, 45));
        var since = System.Diagnostics.Stopwatch.StartNew();
        for (; !line.Leads && since.Elapsed.TotalSeconds < 10; Thread.Sleep(1)) line.Follow(goal, car, 0, North);
        Assert.InRange(line.Left, 180, 200);
        line.Follow(goal, car, 0, North, false, true);
        Assert.False(line.Leads);
        for (since.Restart(); !line.Leads && since.Elapsed.TotalSeconds < 10; Thread.Sleep(1)) line.Follow(goal, car, 0, North, false, true);
        Assert.InRange(line.Left, 33, 41);
    }
}
