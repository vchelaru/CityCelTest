using System.Numerics;
using Online;
using Xunit;

/// <summary>The race as plain data: the grid in the lanes, who has won and when it is over, and what of a round goes over the network for any event: places, times, the numbers of its kind, and a clock that all share.</summary>
public sealed class RaceTests
{
    static readonly Race Race = new();
    static readonly Derby Bowl = new(new(2310, -1910), 41, 61);
    static readonly Vector2 End = new(900, 40);

    /// <summary>Places a meter apart in the middle of lanes that run east and west, as LaneSpots gives them. lefts: of the lanes that run east, from the middle of the road; the others mirror them. gap: m of the road without any, a crossing.</summary>
    static List<Place> Road(float[] lefts, float from = -200, float to = 200, (float From, float To)? gap = null)
    {
        var lanes = new List<Place>();
        for (float x = from; x <= to; x++)
        {
            if (gap is var (a, b) && x > a && x < b) continue;
            foreach (float left in lefts)
            {
                lanes.Add(new(new(x, -left), 0));                       // traffic keeps left: eastward on the south side
                lanes.Add(new(new(x, left), MathF.PI));
            }
        }
        return lanes;
    }

    /// <summary>The host makes a race up in the window of Esc. Without this it had a circle at 0,0 all the same.</summary>
    [Fact]
    public void A_race_has_no_circle_in_the_world_and_the_derby_has_one() => Assert.Equal((0, 4), (Race.Radius, Bowl.Radius));

    static readonly float[] Main = [1.6f, 4.4f], Street = [1.7f], Quiet = [1.25f];

    [Theory]
    [InlineData(2), InlineData(3), InlineData(4), InlineData(5), InlineData(6), InlineData(7), InlineData(8)]
    public void Every_car_of_the_grid_stands_in_a_lane_along_the_road_behind_the_first_and_clear_of_the_others(int cars)
    {
        foreach (var lefts in new[] { Main, Street, Quiet })
        {
            var lanes = Road(lefts);
            var first = new Place(new(10, -lefts[0]), 0);
            var grid = Race.Grid(lanes, first, cars)!;
            Assert.Equal(cars, grid.Length);
            Assert.Equal(first, grid[0]);
            for (int i = 0; i < cars; i++)
            {
                Assert.Equal(0, grid[i].Heading);                       // all the way that the race leaves
                Assert.True(grid[i].At.X <= first.At.X + .01f, $"{grid[i]} is ahead of the first");
                Assert.Contains(lanes, l => Vector2.Distance(l.At, grid[i].At) < .6f && MathF.Abs(l.At.Y - grid[i].At.Y) < .01f);
                // no car is longer than 5 m or wider than 2
                for (int k = 0; k < i; k++) Assert.True(MathF.Abs(grid[i].At.X - grid[k].At.X) >= 6 || MathF.Abs(grid[i].At.Y - grid[k].At.Y) >= 2.5f, $"{grid[i]} and {grid[k]} overlap");
            }
            // beside each other where the road has lanes for it, and in one file where its lanes are too close
            int inFirstRow = grid.Count(p => MathF.Abs(p.At.X - first.At.X) < 1);
            Assert.Equal(Math.Min(cars, lefts == Quiet ? 1 : 2 * lefts.Length), inFirstRow);
        }
    }

    [Fact]
    public void A_row_that_would_stand_in_a_crossing_is_left_out_and_a_road_that_is_too_short_has_no_grid()
    {
        var first = new Place(new(10, -1.7f), 0);
        var grid = Race.Grid(Road(Street, gap: (-12, 5)), first, 6)!;
        Assert.DoesNotContain(grid, p => p.At.X is > -12 and < 5);
        Assert.Equal(6, grid.Length);
        Assert.Null(Race.Grid(Road(Street, from: 0), first, 6));             // two rows of two, and then the road ends
        Assert.NotNull(Race.Grid(Road(Street, from: 0), first, 4));
        Assert.Null(Race.Grid([], first, 1));
        // two who play, on a road with room for two rows of two: a grid for them and for two more who may come, though six can play
        var few = Race.Grid(Road(Street, from: 0), first, 6, least: 2)!;
        Assert.Equal(4, few.Length);
        Assert.Null(Race.Grid(Road(Street, from: 0), first, 6, least: 5));
        Assert.NotNull(Round.Begin(Race, [true, true], 1, few, Race.Setup(End)));
    }

    [Fact]
    public void A_lane_of_another_road_nearby_or_across_the_barrier_is_not_part_of_the_grid()
    {
        var lanes = Road(Street);
        lanes.AddRange(Road(Street).Select(l => l with { At = l.At + new Vector2(0, 9) }));          // a street beside it, 9 m away
        var grid = Race.Grid(lanes, new(new(10, -1.7f), 0), 4)!;
        Assert.All(grid, p => Assert.InRange(p.At.Y, -2, 2));
    }

    /// <summary>All who are there, on their grid, after the countdown.</summary>
    static Round On(params bool[] there)
    {
        int n = there.Count(t => t);
        var places = Enumerable.Range(0, n).Select(i => new Place(new(100 - 8 * i, 50), .5f)).ToArray();
        var r = Round.Begin(Race, there, 1, places, Race.Setup(End))!;
        Assert.Equal(Stage.Ready, r.Stage);
        r.Step(Race.Counts);
        Assert.Equal(Stage.On, r.Stage);
        return r;
    }

    [Fact]
    public void The_first_at_the_end_has_won_and_the_others_have_the_grace_to_arrive()
    {
        var r = On(true, true, true);
        r.Step(40);
        r.Drives(1, End + new Vector2(Race.Arrives + 1, 0));
        Assert.Equal(0, r.Time[1]);                                       // not there yet
        r.Drives(1, End + new Vector2(Race.Arrives - 1, 0));
        Assert.Equal((40f, Stage.On, 1, Race.Grace), (r.Time[1], r.Stage, r.First, r.Clock));
        r.Step(5);
        r.Drives(1, End);                                                 // it stays there: its time stands
        r.Drives(2, End);
        Assert.Equal((40f, 45f, Stage.On), (r.Time[1], r.Time[2], r.Stage));
        r.Step(Race.Grace);
        Assert.Equal((Stage.Over, 1, 0f), (r.Stage, r.Winner, r.Time[0]));
    }

    [Fact]
    public void It_is_over_at_once_when_all_are_there_and_nobody_waits_for_somebody_who_left_the_game()
    {
        var r = On(true, true, true);
        r.Step(30);
        r.Drives(2, End);
        r.Gone(1);
        Assert.Equal(Stage.On, r.Stage);
        r.Step(2);
        r.Drives(0, End);
        Assert.Equal((Stage.Over, 2, Race.Shows), (r.Stage, r.Winner, r.Clock));
    }

    [Fact]
    public void Alone_it_begins_and_when_nobody_arrives_in_time_or_the_host_stops_it_nobody_has_won()
    {
        var alone = On(true);
        alone.Step(Race.Lasts);
        Assert.Equal((Stage.Over, Round.Unwon), (alone.Stage, alone.Winner));
        var stopped = On(true, true);
        stopped.Stop();
        Assert.Equal((Stage.Over, Round.Unwon), (stopped.Stage, stopped.Winner));
        Assert.NotNull(Round.Read(stopped.Bytes(), [Race]));
        Assert.False(stopped.Step(Race.Shows));                           // and then it is gone
    }

    [Fact]
    public void Nobody_arrives_while_it_counts_down_and_a_race_needs_its_end_and_a_place_for_everybody()
    {
        var r = Round.Begin(Race, [true, true], 1, [new(default, 0), new(new(3, 0), 0)], Race.Setup(End))!;
        r.Drives(0, End);
        r.Finish(0);
        Assert.Equal(0, r.Time[0]);
        Assert.Null(Round.Begin(Race, [true, true], 1, [new(default, 0)], Race.Setup(End)));
        Assert.Null(Round.Begin(Race, [true, true], 1, [new(default, 0), new(new(3, 0), 0)]));
        Assert.Null(Round.Begin(Race, [true, true], 1, [new(default, 0), new(new(3, 0), 0)], [1, 2, 3]));
    }

    [Fact]
    public void Everybody_reads_the_places_the_end_and_the_times_of_a_race_with_as_many_players_as_can_play()
    {
        var r = On([.. Enumerable.Repeat(true, Party.Players)]);
        int last = Party.Players - 1;
        r.Step(12.345f);
        r.Drives(last, End);
        var read = Round.Read(r.Bytes(), [Bowl, Race])!;
        Assert.Same(Race, read.Of);
        Assert.Equal(End, Race.End(read));
        Assert.Equal(End, Race.Leads(read));
        Assert.Equal(Party.Players, read.Count);
        for (int i = 0; i < Party.Players; i++)
        {
            Assert.Equal(r.Places[i].At, read.Begins(i).At);
            Assert.Equal(.5f, read.Begins(i).Heading, .001f);
            Assert.Equal(i == last ? 12.345f : 0, read.Time[i], .001f);
        }
        Assert.Equal((last, Stage.On), (read.First, read.Stage));
        Assert.Equal(12.345f, read.Ran, .001f);                           // without a shared clock: as it is said
    }

    [Fact]
    public void In_a_derby_with_as_many_players_as_can_play_the_last_one_is_hit_by_the_one_before_and_all_read_it()
    {
        bool[] all = [.. Enumerable.Repeat(true, Party.Players)];
        var r = Round.Begin(Bowl, all)!;
        r.Step(Bowl.Counts);
        int last = Party.Players - 1, by = Party.Players - 2;
        for (int i = 0; i < 40 && !r.Out[last]; i++)
        {
            r.Knocked(last, new(new(0, 1), by, new(-1, 0), 60));
            r.Step(Round.Once);
        }
        var read = Round.Read(r.Bytes(), [Bowl])!;
        Assert.Equal((true, Cause.Hit, by), (read.Out[last], read.Why[last], read.By[last]));
        for (int i = 0; i < Party.Players; i++)
        {
            Assert.True(read.In[i]);
            Assert.Equal(Bowl.Begins(i, Party.Players).At, read.Begins(i).At);
            if (i != last) Assert.Equal((false, Knock.Solid), (read.Out[i], read.By[i]));
        }
        // by a player who is only in a later version: by something
        var bytes = r.Bytes();
        bytes[8 + 18 * last + 3] = (byte)Party.Players;
        Assert.Equal((true, Cause.Solid, Knock.Solid), Round.Read(bytes, [Bowl]) is { } other ? (other.Out[last], other.Why[last], other.By[last]) : default);
    }

    [Theory]
    [InlineData(0), InlineData(.9), InlineData(2.5)]
    public void The_countdown_ends_at_the_same_moment_of_the_shared_clock_however_late_the_message_comes(double late)
    {
        const double said = 1000;                                         // s of the shared clock when the host said it
        var r = Round.Begin(Race, [true, true], 1, [new(default, 0), new(new(3, 0), 0)], Race.Setup(End))!;
        r.Step(1);
        var read = Round.Read(r.Bytes(said), [Race], said + late)!;
        Assert.Equal(Stage.Ready, read.Stage);
        Assert.Equal(said + Race.Counts - 1, said + late + read.Clock, 3);
        // nobody waits for the host's word that it runs: at that moment everybody is let go, and a word of the countdown that comes later changes nothing
        read.Passes(read.Clock + .1f);
        Assert.Equal((Stage.On, Race.Lasts), (read.Stage, read.Clock));
        var old = Round.Read(r.Bytes(said), [Race], said + Race.Counts - 1 + .3)!;
        Assert.Equal(Stage.On, old.Stage);
        Assert.Equal(.3f, old.Ran, 3);
        // and while it runs, the time since "Go!" is the same everywhere
        r.Step(Race.Counts);
        r.Step(20);
        read = Round.Read(r.Bytes(said + 30), [Race], said + 30 + late)!;
        Assert.Equal(r.Ran + late, read.Ran, 3);
        Assert.Equal(r.Clock - late, read.Clock, 3);
        // somebody without that clock takes it as it is said
        Assert.Equal(r.Clock, Round.Read(r.Bytes(said + 30), [Race])!.Clock, .1f);
        Assert.Equal(r.Clock, Round.Read(r.Bytes(), [Race], said)!.Clock, .1f);
    }

    [Fact]
    public void A_message_with_numbers_that_no_race_has_is_not_read()
    {
        var good = On(true, true).Bytes();
        Assert.NotNull(Round.Read(good, [Race]));
        Assert.Null(Round.Read(good, [Bowl]));                            // an event that this game doesn't know
        Assert.Null(Round.Read(good.AsSpan(0, good.Length - 1), [Race]));
        Assert.NotNull(Round.Read([.. good, 0], [Race]));                 // a later version says more
        Assert.Null(Round.Read([.. good.AsSpan(0, good.Length - 9), 0], [Race]));       // without its end
        var nowhere = good.ToArray();
        BitConverter.TryWriteBytes(nowhere.AsSpan(nowhere.Length - 8), float.NaN);
        Assert.Null(Round.Read(nowhere, [Race]));
        var time = good.ToArray();                                        // a time of somebody who doesn't take part
        BitConverter.TryWriteBytes(time.AsSpan(8 + 18 * (Party.Players - 1) + 4), 5000u);
        Assert.Null(Round.Read(time, [Race]));
    }
}
