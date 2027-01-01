using System.Numerics;
using Online;
using Xunit;

/// <summary>The rules of the events as plain data: who is harmed by which hit, who is out, when a round ends and who has won, and what goes over the network.</summary>
public sealed class EventTests
{
    static readonly Derby Bowl = new(new(2310, -1910), 41, 61);
    static readonly Vector2 Ahead = new(1, 0), Back = new(-1, 0), Left = new(0, 1);
    const float Fast = 12;                                              // m/s
    const float Harm = (Fast - Derby.Harmless) * Derby.PerSpeed;

    /// <summary>Of two or three, when all may drive.</summary>
    static Round On(int players = 2)
    {
        var r = Round.Begin(Bowl, players == 2 ? [true, true] : [true, true, true])!;
        r.Step(Bowl.Counts);
        Assert.Equal(Stage.On, r.Stage);
        return r;
    }

    /// <summary>What the car that was hit tells, and what the one that hit it tells: the push goes into this face of each.</summary>
    static (Knock Hit, Knock Hitter) Meet(Vector2 intoHit, Vector2 intoHitter) => (new(intoHit, 1, intoHitter, Fast), new(intoHitter, 0, intoHit, Fast));

    [Fact]
    public void A_hit_into_the_side_harms_the_car_that_is_hit_and_not_the_one_that_hits()
    {
        var r = On();
        var (hit, hitter) = Meet(Left, Back);
        r.Knocked(0, hit);
        r.Knocked(1, hitter);
        Assert.Equal((1 - Harm, 1f), (r.Health[0], r.Health[1]), Close);
    }

    [Fact]
    public void Side_against_side_harms_both()
    {
        var r = On();
        var (a, b) = Meet(Left, -Left);
        r.Knocked(0, a);
        r.Knocked(1, b);
        Assert.Equal((1 - Harm, 1 - Harm), (r.Health[0], r.Health[1]), Close);
    }

    [Fact]
    public void A_hit_into_the_back_harms_the_car_that_is_hit_and_not_the_one_that_hits()
    {
        var r = On();
        var (hit, hitter) = Meet(Ahead, Back);
        r.Knocked(0, hit);
        r.Knocked(1, hitter);
        Assert.Equal((1 - Harm, 1f), (r.Health[0], r.Health[1]), Close);
    }

    [Fact]
    public void Front_against_front_harms_both_lightly_by_the_share_of_a_front()
    {
        var r = On();
        var (a, b) = Meet(Back, Back);
        r.Knocked(0, a);
        r.Knocked(1, b);
        Assert.Equal((1 - Harm * Derby.FrontShare, 1 - Harm * Derby.FrontShare), (r.Health[0], r.Health[1]), Close);
        Assert.InRange(Derby.FrontShare, .1f, .4f);
        Assert.InRange(r.Health[0], 1 - Harm * .4f, 1 - Harm * .1f);
    }

    [Theory]
    [InlineData(-1, 0, Derby.FrontSolid)]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 1)]
    public void Something_solid_harms_the_one_who_hits_it_and_the_front_by_its_share_which_is_all(float x, float y, float share)
    {
        var r = On();
        r.Knocked(1, new(new(x, y), Knock.Solid, default, Fast));
        Assert.Equal((1f, 1 - Harm * share), (r.Health[0], r.Health[1]), Close);
        Assert.Equal(1, Derby.FrontSolid);
    }

    [Fact]
    public void A_faster_hit_harms_more_and_a_slow_touch_not_at_all()
    {
        var r = On();
        r.Knocked(0, new(Left, 1, Back, Derby.Harmless));
        Assert.Equal(1, r.Health[0]);
        r.Knocked(0, new(Left, 1, Back, 10));
        float one = 1 - r.Health[0];
        r.Knocked(0, new(Left, 1, Back, 20));
        Assert.True(1 - r.Health[0] - one > 2 * one);
    }

    [Fact]
    public void Nothing_counts_before_they_may_drive_or_for_somebody_who_doesnt_take_part()
    {
        var r = Round.Begin(Bowl, [true, true, false])!;
        r.Knocked(0, new(Left, 1, Back, Fast));
        Assert.Equal(1, r.Health[0]);
        r.Step(Bowl.Counts);
        r.Knocked(2, new(Left, 1, Back, Fast));
        r.Knocked(0, new(Left, 2, Back, Fast));
        r.Knocked(0, new(Left, 0, Back, Fast));
        Assert.Equal((1f, 0f), (r.Health[0], r.Health[2]));
    }

    [Fact]
    public void Who_flies_out_of_the_bowl_is_out_at_once_and_the_other_one_wins()
    {
        var r = On();
        r.Drives(0, Bowl.Circle + new Vector2(0, 61 + 15), 6);          // on the rim of the bank
        r.Drives(1, Bowl.Begins(1, 2).At, 0);
        Assert.Equal((Stage.On, false), (r.Stage, r.Out[0]));
        r.Drives(0, Bowl.Circle + new Vector2(0, 61 + 19), 7);
        Assert.Equal((Stage.Over, true, 0f, 1), (r.Stage, r.Out[0], r.Health[0], r.Winner));
    }

    [Fact]
    public void It_ends_when_all_but_one_are_out_and_that_one_wins()
    {
        var r = On(3);
        for (int i = 0; i < 10; i++) r.Knocked(0, new(Left, 1, Back, 30));
        Assert.Equal((true, Stage.On), (r.Out[0], r.Stage));
        r.Knocked(0, new(Left, 1, Back, 30));                           // a wreck takes no more
        for (int i = 0; i < 10; i++) r.Knocked(2, new(Ahead, 1, Back, 30));
        Assert.Equal((Stage.Over, 1), (r.Stage, r.Winner));
        r.Knocked(1, new(Left, Knock.Solid, default, 100));             // nor does the winner
        Assert.Equal(1, r.Health[1]);
        Assert.True(r.Step(Bowl.Shows - 1));
        Assert.False(r.Step(2));
    }

    [Fact]
    public void After_three_minutes_the_one_with_the_most_health_wins_and_equal_ones_tie()
    {
        Assert.Equal(180, Bowl.Lasts);
        var r = On(3);
        r.Knocked(0, new(Left, 1, Back, Fast));
        r.Step(179);
        Assert.Equal(Stage.On, r.Stage);
        r.Step(1);
        Assert.Equal((Stage.Over, Round.Tie), (r.Stage, r.Winner));
        r = On(3);
        r.Knocked(0, new(Left, 1, Back, Fast));
        r.Knocked(2, new(Left, 1, Back, 20));
        r.Step(180);
        Assert.Equal((Stage.Over, 1), (r.Stage, r.Winner));
    }

    [Fact]
    public void Alone_it_doesnt_begin()
    {
        Assert.Null(Round.Begin(Bowl, [true, false, false]));
        Assert.Null(Round.Begin(Bowl, [false, false, true]));
        Assert.NotNull(Round.Begin(Bowl, [true, false, true]));
    }

    [Fact]
    public void Who_leaves_the_game_is_out()
    {
        var r = On();
        r.Gone(1);
        Assert.Equal((Stage.Over, 0), (r.Stage, r.Winner));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void They_begin_inside_the_bowl_apart_from_each_other_and_along_the_oval(int players)
    {
        var all = Enumerable.Range(0, players).Select(i => Bowl.Begins(i, players)).ToArray();
        for (int i = 0; i < players; i++)
        {
            var from = all[i].At - Bowl.Circle;
            Assert.False(Bowl.Left(all[i].At, 0));
            Assert.InRange(from.X * from.X / (41 * 41) + from.Y * from.Y / (61 * 61), .2f, .5f);
            // along the oval: the way it looks is across the way out of a circle that the oval is squeezed from
            var way = new Vector2(MathF.Cos(all[i].Heading), MathF.Sin(all[i].Heading));
            Assert.Equal(0, Vector2.Dot(way, new(from.X / (41 * 41), from.Y / (61 * 61))), 3);
            for (int j = 0; j < i; j++) Assert.True(Vector2.Distance(all[i].At, all[j].At) > 30);
            for (int j = 0; j < i; j++) Assert.True(Vector2.Distance(Bowl.After(i, players).At, Bowl.After(j, players).At) > 5);
            Assert.False(Bowl.Left(Bowl.After(i, players).At, 0));
        }
    }

    [Fact]
    public void A_round_comes_out_of_its_bytes_as_it_went_in()
    {
        var r = On(3);
        r.Knocked(0, new(Left, 1, Back, Fast));
        for (int i = 0; i < 10; i++) r.Knocked(2, new(Left, 1, Back, 30));
        r.Step(12.3f);
        var read = Round.Read(r.Bytes(), [Bowl])!;
        Assert.Equal((r.Stage, r.Winner, r.Serial), (read.Stage, read.Winner, read.Serial));
        Assert.Equal(r.In, read.In);
        Assert.Equal(r.Out, read.Out);
        Assert.Equal(r.Clock, read.Clock, .06f);
        for (int i = 0; i < 3; i++) Assert.Equal(r.Health[i], read.Health[i], .0001f);
        r.Knocked(1, new(Left, Knock.Solid, default, 100));
        read = Round.Read(r.Bytes(), [Bowl])!;
        Assert.Equal((Stage.Over, 0), (read.Stage, read.Winner));
    }

    [Fact]
    public void A_round_with_nonsense_in_it_is_refused()
    {
        var good = On().Bytes();
        Assert.NotNull(Round.Read(good, [Bowl]));
        Assert.Null(Round.Read(good, []));
        Assert.Null(Round.Read(good.AsSpan(0, good.Length - 1), [Bowl]));
        Assert.Null(Round.Read([.. good, 0], [Bowl]));
        byte[] With(int at, byte value) { var b = (byte[])good.Clone(); b[at] = value; return b; }
        Assert.Null(Round.Read(With(0, 9), [Bowl]));                    // an event that nobody knows
        Assert.Null(Round.Read(With(2, 0), [Bowl]));                    // no stage
        Assert.Null(Round.Read(With(2, 4), [Bowl]));
        Assert.Null(Round.Read(With(2, (byte)Stage.Over), [Bowl]));     // over without a winner
        Assert.Null(Round.Read(With(5, 0), [Bowl]));                    // a winner while it goes on
        Assert.Null(Round.Read(With(4, 0x80), [Bowl]));                 // a clock below 0
        Assert.Null(Round.Read(With(6, 2), [Bowl]));                    // out without taking part
        Assert.Null(Round.Read(With(6, 0), [Bowl]));                    // health of one who doesn't take part, and then alone
        Assert.Null(Round.Read(With(8, 0x7f), [Bowl]));                 // more health than there is
        Assert.Null(Round.Read(With(8, 0x80), [Bowl]));                 // less than none
        var over = On();
        over.Gone(1);
        Assert.Null(Round.Read(over.Bytes().Select((b, i) => i == 5 ? (byte)2 : b).ToArray(), [Bowl]));      // a winner who doesn't take part
    }

    [Fact]
    public void A_knock_comes_out_of_its_bytes_and_one_with_nonsense_in_it_is_refused()
    {
        var k = new Knock(Vector2.Normalize(new(-.8f, .6f)), 2, Back, 23.45f);
        var read = Knock.Read(k.Bytes())!.Value;
        Assert.Equal((k.By, k.Theirs), (read.By, read.Theirs));
        Assert.Equal(k.Speed, read.Speed, .01f);
        Assert.True(Vector2.Distance(k.Way, read.Way) < .001f);
        Assert.NotNull(Knock.Read(new Knock(Left, Knock.Solid, default, 5).Bytes()));
        Assert.Null(Knock.Read(new Knock(Left, 7, Back, 5).Bytes()));                       // no such player
        Assert.Null(Knock.Read(new Knock(Left, Knock.Solid, Back, 5).Bytes()));             // a wall has no faces
        Assert.Null(Knock.Read(new Knock(Left, 1, default, 5).Bytes()));
        Assert.Null(Knock.Read(new Knock(Left * 2, 1, Back, 5).Bytes()));
        Assert.Null(Knock.Read(new Knock(default, 1, Back, 5).Bytes()));
        Assert.Null(Knock.Read(new Knock(Left, 1, Back, -5).Bytes()));
        Assert.Null(Knock.Read(new Knock(Left, 1, Back, 200).Bytes()));
        Assert.Null(Knock.Read(k.Bytes().AsSpan(0, 10)));
        Assert.Null(Knock.Read([.. k.Bytes(), 0]));
    }

    [Fact]
    public void The_host_tells_all_of_the_round_also_who_comes_later_and_hears_alone_what_the_others_wish_and_what_hit_them()
    {
        var net = new OnlineTests.Net(.05, .02, .1);
        var host = new Host(net.Wire(1), OnlineTests.Files, "");
        var a = OnlineTests.Join(net, host, 2);
        var seen = new Dictionary<Party, List<(int From, Kind Kind, byte[] Data)>> { [host] = [], [a] = [] };
        void Run(double seconds)
        {
            for (double end = net.Now + seconds; net.Now < end; net.Now += 1 / 60.0)
                foreach (var p in seen.Keys) { p.Step(net.Now); while (p.Next(out var h)) if (h.Kind is Kind.Event or Kind.Knock) seen[p].Add((h.From, h.Kind, h.Data)); }
        }
        Run(2);
        a.Say(Kind.Event, [Bowl.Number]);
        var knock = new Knock(Left, 0, Back, Fast);
        a.Say(Kind.Knock, knock.Bytes());
        Run(2);
        Assert.Equal([(1, Kind.Event, 1), (1, Kind.Knock, 11)], seen[host].Select(s => (s.From, s.Kind, s.Data.Length)));
        Assert.Empty(seen[a]);
        var r = On();
        r.Knocked(1, Knock.Read(seen[host][1].Data)!.Value);
        host.Say(Kind.Event, r.Bytes());
        Run(2);
        var b = OnlineTests.Join(net, host, 3);
        seen[b] = [];
        Run(2);
        foreach (var guest in new[] { a, b })
        {
            var (from, kind, data) = Assert.Single(seen[guest]);
            Assert.Equal((0, Kind.Event), (from, kind));
            Assert.Equal(1 - Harm, Round.Read(data, [Bowl])!.Health[1], .001f);
        }
        host.Say(Kind.Event, []);
        Run(2);
        Assert.Empty(seen[a][^1].Data);
        Assert.Equal((3, Why.None, Why.None), (host.There.Count(), a.Over, b.Over));
    }

    static readonly IEqualityComparer<(float, float)> Close = EqualityComparer<(float, float)>.Create((x, y) => MathF.Abs(x.Item1 - y.Item1) < 1e-5f && MathF.Abs(x.Item2 - y.Item2) < 1e-5f);
}
