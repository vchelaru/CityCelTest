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
}
