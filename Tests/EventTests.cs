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

    /// <summary>A game holds six now, and a round still goes to the others whole when two or three are in it.</summary>
    [Theory, InlineData(2), InlineData(3)]
    public void A_round_of_two_or_three_is_read_as_it_was_written_in_a_game_for_six(int players)
    {
        Assert.Equal(6, Party.Players);
        var r = On(players);
        Hit(r, 1, new(Ahead, players == 2 ? 0 : 2, Ahead, 80));          // out, by the last of them
        Assert.True(r.Out[1]);
        var read = Round.Read(r.Bytes(), [Bowl])!;
        Assert.Equal((r.Stage, r.Winner, r.Count), (read.Stage, read.Winner, read.Count));
        Assert.Equal(r.In, read.In);
        Assert.Equal(r.Out, read.Out);
        Assert.Equal(r.Why, read.Why);
        Assert.Equal(r.By, read.By);
        Assert.Equal(r.Health, read.Health);
    }

    /// <summary>
    /// TODO, until the race branch's event messages hold six: a round names who knocked somebody out in two bits, so with the fourth to sixth player in the game none begins, and
    /// the player reads why. When this fails because the message holds six, delete it and EventSix.cs.
    /// </summary>
    [Fact]
    public void A_round_waits_for_its_message_while_a_fourth_player_is_there()
    {
        Assert.Null(CityCelTest.EventSix.Waits([0, 1, 2], "Derby"));
        Assert.Equal("The derby takes 3 players until the next update. With more in the game it can't begin.", CityCelTest.EventSix.Waits([0, 3], "Derby"));
        var r = Round.Begin(Bowl, [true, false, false, true])!;
        r.Step(Bowl.Counts);
        Hit(r, 0, new(Ahead, 3, Ahead, 80));
        Assert.True(r.Out[0]);
        Assert.Null(Round.Read(r.Bytes(), [Bowl]));                     // this is what the refusal is for
    }

    /// <summary>One computer tells what hit its car, and nobody tells the other half. Each is a crash of its own: the next comes after the time in which knocks are one crash.</summary>
    static void Hit(Round r, int player, Knock k)
    {
        r.Knocked(player, k);
        r.Step(Round.Once);
    }

    /// <summary>What the car that was hit tells, and what the one that hit it tells: the push goes into this face of each.</summary>
    static (Knock Hit, Knock Hitter) Meet(Vector2 intoHit, Vector2 intoHitter) => (new(intoHit, 1, intoHitter, Fast), new(intoHitter, 0, intoHit, Fast));

    [Fact]
    public void A_hit_into_the_side_harms_the_car_that_is_hit_and_not_the_one_that_hits()
    {
        var r = On();
        var (hit, hitter) = Meet(Left, Back);
        Hit(r, 0, hit);
        Hit(r, 1, hitter);
        Assert.Equal((1 - Harm, 1f), (r.Health[0], r.Health[1]), Close);
    }

    [Fact]
    public void Side_against_side_harms_both()
    {
        var r = On();
        var (a, b) = Meet(Left, -Left);
        Hit(r, 0, a);
        Hit(r, 1, b);
        Assert.Equal((1 - Harm, 1 - Harm), (r.Health[0], r.Health[1]), Close);
    }

    [Fact]
    public void A_hit_into_the_back_harms_the_car_that_is_hit_and_not_the_one_that_hits()
    {
        var r = On();
        var (hit, hitter) = Meet(Ahead, Back);
        Hit(r, 0, hit);
        Hit(r, 1, hitter);
        Assert.Equal((1 - Harm, 1f), (r.Health[0], r.Health[1]), Close);
    }

    [Fact]
    public void Front_against_front_harms_both_lightly_by_the_share_of_a_front()
    {
        var r = On();
        var (a, b) = Meet(Back, Back);
        Hit(r, 0, a);
        Hit(r, 1, b);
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
        Hit(r, 1, new(new(x, y), Knock.Solid, default, Fast));
        Assert.Equal((1f, 1 - Harm * share), (r.Health[0], r.Health[1]), Close);
        Assert.Equal(1, Derby.FrontSolid);
    }

    [Fact]
    public void A_faster_hit_harms_more_and_a_slow_touch_not_at_all()
    {
        var r = On();
        Hit(r, 0, new(Left, 1, Back, Derby.Harmless));
        Assert.Equal(1, r.Health[0]);
        Hit(r, 0, new(Left, 1, Back, 10));
        float one = 1 - r.Health[0];
        Hit(r, 0, new(Left, 1, Back, 20));
        Assert.True(1 - r.Health[0] - one > 2 * one);
    }

    [Fact]
    public void Nothing_counts_before_they_may_drive_or_for_somebody_who_doesnt_take_part()
    {
        var r = Round.Begin(Bowl, [true, true, false])!;
        Hit(r, 0, new(Left, 1, Back, Fast));
        Assert.Equal(1, r.Health[0]);
        r.Step(Bowl.Counts);
        Hit(r, 2, new(Left, 1, Back, Fast));
        Hit(r, 0, new(Left, 2, Back, Fast));
        Hit(r, 0, new(Left, 0, Back, Fast));
        Assert.Equal((1f, 0f), (r.Health[0], r.Health[2]));
    }

    [Fact]
    public void Who_flies_out_of_the_bowl_is_out_at_once_and_the_other_one_wins()
    {
        var r = On();
        r.Drives(0, Bowl.Begins(0, 2).At);
        r.Drives(1, Bowl.Begins(1, 2).At);
        r.Drives(0, Bowl.Circle + new Vector2(0, 61 + Derby.Bank));     // on the rim of the bank
        Assert.Equal((Stage.On, false), (r.Stage, r.Out[0]));
        r.Drives(0, Bowl.Circle + new Vector2(0, 61 + Derby.Bank + 6));
        Assert.Equal((Stage.Over, true, 0f, 1, Cause.Left), (r.Stage, r.Out[0], r.Health[0], r.Winner, r.Why[0]));
    }

    // the user's round: a car that drove slowly high on the bank was out, and the wrong one won
    [Fact]
    public void Nowhere_on_the_bank_up_to_its_rim_is_a_car_out_and_everywhere_6_m_beyond_the_rim_it_is()
    {
        for (int i = 0; i < 360; i++)
        {
            float t = i * MathF.Tau / 360;
            var onFloor = Bowl.Circle + new Vector2(41 * MathF.Cos(t), 61 * MathF.Sin(t));
            var outward = Vector2.Normalize(new(MathF.Cos(t) / 41, MathF.Sin(t) / 61));                     // as Playground.Bowl leans its bank
            Assert.True(Bowl.Far(onFloor + outward * Derby.Bank) < .97f, $"{i}: {Bowl.Far(onFloor + outward * Derby.Bank)}");
            Assert.True(Bowl.Left(onFloor + outward * (Derby.Bank + 6)), $"{i}");
        }
        Assert.False(Bowl.Left(Bowl.Circle));
    }

    [Fact]
    public void Who_hasnt_come_into_the_bowl_yet_is_not_out_for_being_outside()
    {
        var r = On(3);
        var away = Bowl.Circle + new Vector2(500, 0);
        r.Drives(2, away);                                              // still where the round before left it, or the land there takes long
        r.Drives(2, away);
        Assert.Equal((Stage.On, false), (r.Stage, r.Out[2]));
        r.Drives(2, Bowl.Begins(2, 3).At);
        r.Drives(2, away);
        Assert.Equal((true, Cause.Left), (r.Out[2], r.Why[2]));
    }

    // the user's round: the host told its half of a head-on with 37 m/s and was out, and the other half came 7 steps later with 11 m/s, when the round was over
    [Fact]
    public void Of_a_crash_between_two_both_lose_by_one_speed_before_anybody_has_won()
    {
        var r = On();
        for (int i = 0; i < 6; i++) { Hit(r, 0, new(Left, Knock.Solid, default, 10.5f)); Hit(r, 1, new(Left, Knock.Solid, default, 10.5f)); }
        Assert.Equal(r.Health[0], r.Health[1]);
        Assert.InRange(r.Health[0], .05f, .15f);
        r.Knocked(0, new(Back, 1, Back, 37.2f));
        Assert.Equal((Stage.On, false), (r.Stage, r.Out[0]));           // waits for the other half
        r.Step(.1f);
        r.Knocked(1, new(Back, 0, Back, 11.3f));
        Assert.Equal((Stage.Over, Round.Tie, true, true), (r.Stage, r.Winner, r.Out[0], r.Out[1]));
        Assert.Equal((Cause.Hit, 1, Cause.Hit, 0), (r.Why[0], r.By[0], r.Why[1], r.By[1]));
        // the speed is the same for both whoever tells first, and one half alone counts after a moment
        var (a, b) = (On(), On());
        a.Knocked(0, new(Left, 1, -Left, 30)); a.Knocked(1, new(-Left, 0, Left, 10));
        b.Knocked(1, new(-Left, 0, Left, 10)); b.Knocked(0, new(Left, 1, -Left, 30));
        float both = 1 - (20 - Derby.Harmless) * Derby.PerSpeed;
        Assert.Equal((both, both, both, both), (a.Health[0], a.Health[1], b.Health[0], b.Health[1]));
        var alone = On();
        alone.Knocked(0, new(Left, 1, Back, Fast));
        Assert.Equal(1, alone.Health[0]);
        alone.Step(Round.Pairs);
        Assert.Equal(1 - Harm, alone.Health[0], 5);
    }

    // a crash gives a car several knocks: the two meet again while one pushes, and a car bounces off a wall and back into it
    [Fact]
    public void The_knocks_of_one_crash_cost_what_the_hardest_of_them_costs_once()
    {
        float Cost(float speed) => (speed - Derby.Harmless) * Derby.PerSpeed;
        var r = On(3);
        // the user's kind of crash: a light touch first, the hard knock a moment later, and two more while the other one pushes on
        foreach (float speed in (ReadOnlySpan<float>)[4.7f, 20, 9.6f, 6]) { r.Knocked(0, new(Left, 1, Back, speed)); r.Step(.1f); }
        r.Step(Round.Pairs);
        Assert.Equal(1 - Cost(20), r.Health[0], 5);
        // another car at the same time is another crash, and so is a wall
        r.Knocked(0, new(Left, 2, Back, 8));
        r.Knocked(0, new(Left, Knock.Solid, default, 7));
        // against the wall again while it bounces: once
        r.Step(.1f);
        r.Knocked(0, new(Left, Knock.Solid, default, 5));
        r.Step(Round.Pairs);
        Assert.Equal(1 - Cost(20) - Cost(8) - Cost(7), r.Health[0], 5);
        // and the same car a second later is the next crash
        r.Step(Round.Once);
        Hit(r, 0, new(Left, 1, Back, 6));
        Assert.Equal(1 - Cost(20) - Cost(8) - Cost(7) - Cost(6), r.Health[0], 5);
        // nobody else paid for any of it
        Assert.Equal((1, 1), (r.Health[1], r.Health[2]));
    }

    [Fact]
    public void It_ends_when_all_but_one_are_out_and_that_one_wins()
    {
        var r = On(3);
        for (int i = 0; i < 10; i++) Hit(r, 0, new(Left, 1, Back, 30));
        Assert.Equal((true, Stage.On), (r.Out[0], r.Stage));
        Hit(r, 0, new(Left, 1, Back, 30));                           // a wreck takes no more
        for (int i = 0; i < 2; i++) Hit(r, 2, new(Ahead, 1, Back, 30));
        Assert.Equal((Stage.Over, 1), (r.Stage, r.Winner));
        Hit(r, 1, new(Left, Knock.Solid, default, 100));             // nor does the winner
        Assert.Equal(1, r.Health[1]);
        Assert.True(r.Step(Bowl.Shows - 2));
        Assert.False(r.Step(2));
    }

    [Fact]
    public void After_three_minutes_the_one_with_the_most_health_wins_and_equal_ones_tie()
    {
        Assert.Equal(180, Bowl.Lasts);
        var r = On(3);
        Hit(r, 0, new(Left, 1, Back, Fast));
        r.Step(179 - Round.Once);
        Assert.Equal(Stage.On, r.Stage);
        r.Step(1);
        Assert.Equal((Stage.Over, Round.Tie), (r.Stage, r.Winner));
        r = On(3);
        Hit(r, 0, new(Left, 1, Back, Fast));
        Hit(r, 2, new(Left, 1, Back, 20));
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
    public void The_way_in_is_closed_from_the_countdown_until_it_is_over_and_everybody_stands_inside()
    {
        var (a, b, high) = Bowl.Gate!.Value;
        // both ends at the outer ends of the bank that Playground.Bowl leaves out in the east, where it is as high as the wall: 14.1 m out from the edge of the floor, as far to the north as to the south
        var foot = CityCelTest.Playground.OnDerby(2 * MathF.Tau / 120) + new Vector2(2310, -1910) - CityCelTest.Playground.Derby;
        var away = Vector2.Normalize(new Vector2((foot.X - 2310) / (41 * 41), (foot.Y + 1910) / (61 * 61)));
        Assert.InRange(Vector2.Distance(b, foot + away * 14.14f), 0, .1f);
        Assert.True(a.X == b.X && a.Y - Bowl.Circle.Y == -(b.Y - Bowl.Circle.Y) && Vector2.Distance(a, b) is > 14 and < 16, $"{a} {b}");
        // a car that stands before it has not left the bowl
        Assert.True(Bowl.Far(a) < .95f && Bowl.Far((a + b) / 2) < .95f);
        Assert.InRange(high, 5.8f, 5.9f);
        for (int n = 2; n <= 3; n++)
            for (int i = 0; i < n; i++) Assert.True(Bowl.Begins(i, n).At.X < a.X - 8 && Bowl.After(i, n).At.X < a.X - 8);
        var r = Round.Begin(Bowl, [true, true])!;
        Assert.True(r.Closed);
        r.Step(Bowl.Counts);
        Assert.True(r.Closed);
        r.Gone(1);
        Assert.Equal((Stage.Over, false, Cause.Gone), (r.Stage, r.Closed, r.Why[1]));
    }

    [Fact]
    public void When_it_is_over_no_bar_is_shown_and_who_is_out_stays_a_wreck()
    {
        var r = Round.Begin(Bowl, [true, true, false])!;
        Assert.Equal([1f, 1f, -1f], Enumerable.Range(0, 3).Select(r.Shown));
        r.Step(Bowl.Counts);
        Hit(r, 0, new(Left, 1, Back, Fast));
        Assert.Equal([1 - Harm, 1f, -1f], Enumerable.Range(0, 3).Select(r.Shown));
        Assert.Equal([false, false, false], Enumerable.Range(0, 3).Select(r.Wreck));
        for (int i = 0; i < 10; i++) Hit(r, 1, new(Left, 0, Back, 30));
        Assert.Equal(Stage.Over, r.Stage);
        Assert.Equal([-1f, -1f, -1f], Enumerable.Range(0, 3).Select(r.Shown));       // of the winner, of who is out, of who only watches
        Assert.Equal([false, true, false], Enumerable.Range(0, 3).Select(r.Wreck));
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
            Assert.False(Bowl.Left(all[i].At));
            Assert.InRange(from.X * from.X / (41 * 41) + from.Y * from.Y / (61 * 61), .2f, .5f);
            // along the oval: the way it looks is across the way out of a circle that the oval is squeezed from
            var way = new Vector2(MathF.Cos(all[i].Heading), MathF.Sin(all[i].Heading));
            Assert.Equal(0, Vector2.Dot(way, new(from.X / (41 * 41), from.Y / (61 * 61))), 3);
            for (int j = 0; j < i; j++) Assert.True(Vector2.Distance(all[i].At, all[j].At) > 30);
            for (int j = 0; j < i; j++) Assert.True(Vector2.Distance(Bowl.After(i, players).At, Bowl.After(j, players).At) > 5);
            Assert.False(Bowl.Left(Bowl.After(i, players).At));
        }
    }

    [Fact]
    public void A_round_comes_out_of_its_bytes_as_it_went_in()
    {
        var r = On(3);
        Hit(r, 0, new(Left, 1, Back, Fast));
        for (int i = 0; i < 10; i++) Hit(r, 2, new(Left, 1, Back, 30));
        r.Step(12.3f);
        var read = Round.Read(r.Bytes(), [Bowl])!;
        Assert.Equal((r.Stage, r.Winner, r.Serial), (read.Stage, read.Winner, read.Serial));
        Assert.Equal(r.Why, read.Why);
        Assert.Equal(r.By, read.By);
        Assert.Equal((Cause.Hit, 1), (read.Why[2], read.By[2]));
        Assert.Equal(r.In, read.In);
        Assert.Equal(r.Out, read.Out);
        Assert.Equal(r.Clock, read.Clock, .06f);
        for (int i = 0; i < 3; i++) Assert.Equal(r.Health[i], read.Health[i], .0001f);
        Hit(r, 1, new(Left, Knock.Solid, default, 100));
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
        Assert.Null(Round.Read(With(6, 2 | 2 << 2), [Bowl]));           // out without taking part
        Assert.Null(Round.Read(With(6, 3), [Bowl]));                    // out without a reason
        Assert.Null(Round.Read(With(6, 1 | 2 << 2), [Bowl]));           // a reason without being out
        Assert.Null(Round.Read(With(6, 3 | 1 << 2), [Bowl]));           // hit by nobody
        Assert.Null(Round.Read(With(6, 3 | 7 << 2), [Bowl]));           // no such reason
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
        Hit(r, 1, Knock.Read(seen[host][1].Data)!.Value);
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

    // the piles and the single boxes stay in the bowl, but a car that is put on a thing is shoved off its place
    [Fact]
    public void Nothing_loose_of_the_playground_stands_where_the_derby_puts_a_car()
    {
        var bowl = new Derby(CityCelTest.Playground.Derby, CityCelTest.Playground.DerbyWide, CityCelTest.Playground.DerbyLong);
        var things = CityCelTest.Things.InPlayground().ToArray();
        Assert.Equal(411, things.Count(t => Vector2.Distance(t.Position, CityCelTest.Playground.Derby) < 70));          // all of them are still in the bowl
        var wrong = new List<string>();
        for (int of = 2; of <= CityCelTest.Playground.DerbyCars; of++)
            for (int slot = 0; slot < of; slot++)
                foreach (var (name, place) in new[] { ("begins", bowl.Begins(slot, of)), ("after", bowl.After(slot, of)) })
                    foreach (var t in things)
                        if (Vector2.Distance(t.Position, place.At) < CityCelTest.Playground.DerbyClear)
                            wrong.Add($"{of} players, {name} {slot} at {place.At - CityCelTest.Playground.Derby}: {t.Kind} at {t.Position - CityCelTest.Playground.Derby}, {Vector2.Distance(t.Position, place.At):F1} m");
        Assert.True(wrong.Count == 0, $"{wrong.Count}:\n" + string.Join('\n', wrong.Distinct().Take(40)));
        Assert.True(Online.Party.Players <= CityCelTest.Playground.DerbyCars);
        // and the pillars, which no car moves
        Assert.All(CityCelTest.Playground.DerbyPillars, p => Assert.All(Enumerable.Range(2, CityCelTest.Playground.DerbyCars - 1), of => Assert.All(Enumerable.Range(0, of),
            slot => Assert.True(Math.Min(Vector2.Distance(p + CityCelTest.Playground.Derby, bowl.Begins(slot, of).At), Vector2.Distance(p + CityCelTest.Playground.Derby, bowl.After(slot, of).At)) > CityCelTest.Playground.DerbyClear + 1.2f))));
    }

    static readonly IEqualityComparer<(float, float)> Close = EqualityComparer<(float, float)>.Create((x, y) => MathF.Abs(x.Item1 - y.Item1) < 1e-5f && MathF.Abs(x.Item2 - y.Item2) < 1e-5f);
}
