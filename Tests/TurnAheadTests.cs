using System.Numerics;
using CityCelTest;
using Traffic;
using Xunit;

/// <summary>The next turn on the line, with made-up lines: east along y = 0 to a corner at x = 200, around it with a radius of 6 m, and on.</summary>
public class TurnAheadTests
{
    const float Seconds = 8, AtLeast = 80, AtMost = 250, Past = 6, Radius = 6;

    /// <summary>A line: its points, the meters along it to each, and the crossings where it turns.</summary>
    sealed class Line
    {
        public readonly List<Vector2> Points = [new(0, 0)];
        public readonly List<float> Far = [0];
        public readonly List<WayTurn> Turns = [];
        float _heading;

        void Add(Vector2 p) { Far.Add(Far[^1] + Vector2.Distance(Points[^1], p)); Points.Add(p); }

        public Line Straight(float meters)
        {
            var way = new Vector2(MathF.Cos(_heading), MathF.Sin(_heading));
            for (float gone = 4; gone < meters; gone += 4) Add(Points[^1] + way * 4);
            Add(Points[^1] + way * (meters - 4 * MathF.Ceiling(meters / 4 - 1)));
            return this;
        }

        /// <summary>degrees: left is positive. crossing: the driver has to choose a road there. Without it the road only bends.</summary>
        public Line Bend(float degrees, bool crossing = true)
        {
            float angle = degrees * MathF.PI / 180, side = MathF.Sign(angle);
            Vector2 begins = Points[^1], middle = begins + new Vector2(-MathF.Sin(_heading), MathF.Cos(_heading)) * side * Radius;
            for (int i = 1, n = 6; i <= n; i++)
            {
                float a = _heading + angle * i / n - side * MathF.PI / 2;
                Add(middle + new Vector2(MathF.Cos(a), MathF.Sin(a)) * Radius);
            }
            _heading += angle;
            if (crossing) Turns.Add(new(begins, Points[^1], angle, 0));
            return this;
        }

        /// <summary>Meters along the line to where a turn begins.</summary>
        public float Begins(int turn) => Far[Points.IndexOf(Turns[turn].Begins)];
        public float Ends(int turn) => Far[Points.IndexOf(Turns[turn].Ends)];

        /// <summary>The car this far along the line, as Route says it: where it is, and the next point of the line.</summary>
        public (Vector2 Start, int First) At(float along)
        {
            int first = Math.Clamp(Far.FindIndex(f => f > along), 1, Points.Count - 1);
            if (along >= Far[^1]) first = Points.Count - 1;
            return (Vector2.Lerp(Points[first - 1], Points[first], Math.Clamp((along - Far[first - 1]) / (Far[first] - Far[first - 1]), 0, 1)), first);
        }
    }

    static TurnAhead New() => new(Seconds, AtLeast, AtMost, Past);

    static TurnAhead.Turn? Shown(TurnAhead ahead, Line line, float along, float speed = 11, int laid = 1)
    {
        var (start, first) = line.At(along);
        ahead.Follow(line.Points, first, start, line.Turns, laid, speed);
        return ahead.Shown;
    }

    [Theory]
    [InlineData(90)]
    [InlineData(-90)]
    [InlineData(35)]
    [InlineData(-150)]
    public void A_turn_shows_eight_seconds_before_it_begins_and_goes_six_meters_after_its_end(float degrees)
    {
        var line = new Line().Straight(200).Bend(degrees).Straight(200);
        var ahead = New();
        float begins = line.Begins(0), ends = line.Ends(0);
        // at 11 m/s from 88 m
        Assert.Null(Shown(ahead, line, begins - 92));
        Assert.NotNull(ahead.Next);
        var turn = Shown(ahead, line, begins - 87)!.Value;
        Assert.Equal(MathF.Sign(degrees), MathF.Sign(turn.Angle));
        Assert.Equal(degrees, turn.Angle * 180 / MathF.PI, 1f);
        Assert.Equal(87, turn.Meters, .1f);
        Assert.Equal(0, ahead.Near, .02f);
        // slower, it stays
        Assert.Equal(60, Shown(ahead, line, begins - 60, 2)!.Value.Meters, .1f);
        // the meters are 0 where it begins, and the arrow has turned all the way
        Assert.Equal(.5f, Shown(ahead, line, begins - .5f)!.Value.Meters, .05f);
        Assert.Equal(0, Shown(ahead, line, begins)!.Value.Meters, .01f);
        Assert.Equal(1, ahead.Near, .01f);
        Assert.Equal(0, Shown(ahead, line, (begins + ends) / 2)!.Value.Meters);
        Assert.NotNull(Shown(ahead, line, ends + 5.5f));
        Assert.Null(Shown(ahead, line, ends + 6.5f));
        Assert.Null(ahead.Next);
    }

    [Theory]
    [InlineData(0, 79, 81)]
    [InlineData(5, 79, 81)]
    [InlineData(20, 159, 161)]
    [InlineData(60, 249, 251)]
    public void It_shows_from_at_least_80_m_and_at_most_250_m(float speed, float shows, float not)
    {
        var line = new Line().Straight(400).Bend(90).Straight(50);
        Assert.Null(Shown(New(), line, line.Begins(0) - not, speed));
        Assert.NotNull(Shown(New(), line, line.Begins(0) - shows, speed));
    }

    [Theory]
    [InlineData(20)]
    [InlineData(-29)]
    public void A_crossing_where_the_way_turns_by_less_than_30_degrees_has_none(float degrees)
    {
        var line = new Line().Straight(100).Bend(degrees).Straight(100);
        var ahead = New();
        for (float along = 0; along < line.Far[^1]; along += 2) Assert.Null(Shown(ahead, line, along));
    }

    [Fact]
    public void A_road_that_bends_without_a_crossing_has_none()
    {
        var line = new Line().Straight(100).Bend(90, crossing: false).Straight(100);
        var ahead = New();
        for (float along = 0; along < line.Far[^1]; along += 2) Assert.Null(Shown(ahead, line, along));
        // and the turn after such a bend is found behind it
        line = new Line().Straight(100).Bend(90, crossing: false).Straight(60).Bend(-90).Straight(50);
        Assert.Equal(-MathF.PI / 2, Shown(New(), line, 100)!.Value.Angle, .01f);
    }

    [Fact]
    public void The_goal_has_none()
    {
        var line = new Line().Straight(120);
        var ahead = New();
        for (float along = 0; along <= 120; along += 2) Assert.Null(Shown(ahead, line, along));
        // nor has a line that ends in a turn which isn't on it
        line.Turns.Add(new(new(300, 300), new(306, 306), 1.5f, 0));
        for (float along = 0; along <= 120; along += 2) Assert.Null(Shown(ahead, line, along, laid: 2));
    }

    /// <summary>The second shows in the frame in which the first goes: never both, never none, and never the first again.</summary>
    [Theory]
    [InlineData(20)]
    [InlineData(8)]
    [InlineData(2)]
    public void Of_two_turns_close_together_the_second_shows_only_after_the_first_is_passed_without_a_flicker(float apart)
    {
        var line = new Line().Straight(150).Bend(90).Straight(apart).Bend(-90).Straight(150);
        var ahead = New();
        float first = line.Turns[0].Angle;
        int changes = 0;
        TurnAhead.Turn? before = null;
        for (float along = line.Begins(0) - 80; along < line.Ends(1) + Past; along += .25f)
        {
            var shown = Shown(ahead, line, along);
            Assert.True(shown != null, $"no sign {along - line.Ends(0):0.00} m after the end of the first");
            if (before is { } b && b.Angle != shown!.Value.Angle) changes++;
            // the first as long as the car isn't 6 m past its end, though the second begins before that
            Assert.Equal(along <= line.Ends(0) + Past ? first : -first, shown!.Value.Angle);
            if (shown.Value.Angle != first) Assert.Equal(MathF.Max(line.Begins(1) - along, 0), shown.Value.Meters, .05f);
            before = shown;
        }
        Assert.Equal(1, changes);
        Assert.Null(Shown(ahead, line, line.Ends(1) + Past + 1));
    }

    [Fact]
    public void The_same_turn_on_a_new_line_stays_and_another_one_begins_anew()
    {
        var line = new Line().Straight(200).Bend(90).Straight(100);
        var ahead = New();
        Assert.NotNull(Shown(ahead, line, 150));
        int changed = ahead.Changed;
        // the car left the line and has a new one from where it is, to the same crossing: too slow now for a turn to show this far, but it showed already
        var again = new Line();
        again.Points[0] = new(150, 1);
        again.Straight(0);
        again.Points.Clear(); again.Far.Clear();
        again.Points.AddRange(line.Points.Skip(line.At(150).First));
        again.Points.Insert(0, new(150, 0));
        again.Far.Add(0);
        for (int i = 1; i < again.Points.Count; i++) again.Far.Add(again.Far[^1] + Vector2.Distance(again.Points[i - 1], again.Points[i]));
        again.Turns.AddRange(line.Turns);
        ahead.Follow(again.Points, 1, again.Points[0], again.Turns, 2, 0);
        Assert.NotNull(ahead.Shown);
        Assert.Equal(changed, ahead.Changed);
        // without a line none
        ahead.Follow(null, 0);
        Assert.Null(ahead.Shown);
        Assert.NotEqual(changed, ahead.Changed);
    }

    [Fact]
    public void The_chevrons_lie_along_the_line_from_20_m_before_the_middle_of_the_turn_to_15_m_after_it()
    {
        var line = new Line().Straight(200).Bend(90).Straight(100);
        var ahead = New();
        Shown(ahead, line, 150);
        var marks = new List<(Vector2 At, Vector2 Way)>();
        ahead.Marks(marks);
        Assert.Equal(8, marks.Count);
        float middle = (line.Begins(0) + line.Ends(0)) / 2;
        // the first on the road before the corner, pointing east; the last after it, pointing north
        Assert.Equal(middle - 20, marks[0].At.X, .1f);
        Assert.Equal(0, marks[0].At.Y, .01f);
        Assert.Equal(1, marks[0].Way.X, .01f);
        Assert.Equal(1, marks[^1].Way.Y, .01f);
        Assert.Equal(line.Points[^1].X, marks[^1].At.X, .01f);
        for (int i = 1; i < marks.Count; i++) Assert.InRange(Vector2.Distance(marks[i - 1].At, marks[i].At), 4.2f, 5.01f);
        // a line that begins in the turn has only those after its beginning
        var late = new Line().Straight(4).Bend(90).Straight(100);
        ahead = New();
        Shown(ahead, late, 1);
        ahead.Marks(marks);
        Assert.InRange(marks.Count, 4, 5);
    }

    /// <summary>On a straight way with a turn far ahead, and with none at all, a frame looks at no more of the line than the car has passed since the last one.</summary>
    [Fact]
    public void A_frame_allocates_nothing()
    {
        var line = new Line().Straight(3000).Bend(90).Straight(100);
        var ahead = New();
        for (float along = 0; along < 100; along += 1) Shown(ahead, line, along);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (float along = 100; along < 3100; along += .3f)
        {
            var (start, first) = line.At(along);
            ahead.Follow(line.Points, first, start, line.Turns, 1, 14);
        }
        long own = GC.GetAllocatedBytesForCurrentThread() - before;
        before = GC.GetAllocatedBytesForCurrentThread();
        for (float along = 100; along < 3100; along += .3f) line.At(along);
        Assert.InRange(own - (GC.GetAllocatedBytesForCurrentThread() - before), -64, 64);
    }
}
