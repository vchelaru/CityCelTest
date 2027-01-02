using System.Numerics;
using CityCelTest;
using Daylight;
using Xunit;

public class NightTests
{
    static float Free(HeadlightShade shade, float aside, float widest = HeadlightShade.Widest) => shade.Free[(int)((aside / widest + 1) / 2 * shade.Free.Length)] - HeadlightShade.Behind;

    [Fact]
    public void Headlights_end_at_a_car_and_go_past_it_beside()
    {
        foreach (var (columns, widest) in new[] { (HeadlightShade.Columns, HeadlightShade.Widest), (96, .36f) })                // of the own car, and of the others
        foreach (float heading in new[] { 0, 1.3f, -2.5f })
        {
            Vector2 at = new(20, -7), ahead = new(MathF.Cos(heading), MathF.Sin(heading));
            var shade = new HeadlightShade(columns, widest);
            shade.Begin(at, heading);
            shade.Box(at + ahead * 12, ahead, 2, .8f);
            Assert.InRange(Free(shade, 0, widest), 9.99f, 10.01f);                  // its near side
            Assert.True(Free(shade, .2f, widest) > 100 && Free(shade, -.2f, widest) > 100);
        }
    }

    /// <summary>A mark on a wall that the headlights left dark said nothing of them (mark 103).</summary>
    [Fact]
    public void A_mark_says_where_the_headlights_end_before_it()
    {
        var shade = new HeadlightShade();
        shade.Begin(new(20, -7), MathF.PI / 2);
        shade.Box(new(20, 5), Vector2.UnitY, 2, .8f);
        Assert.Equal(", headlights: 13.0 m ahead, they end after 10.0 m", shade.About(new(20, 6)));
        Assert.Equal("", shade.About(new(20, -9)));
        Assert.Equal("", shade.About(new(60, 6)));
    }

    [Fact]
    public void Light_ends_at_the_tail_of_a_car_ahead_and_at_the_nose_of_one_that_comes()
    {
        foreach (var kind in Traffic.CarKind.All)
        {
            var shade = new HeadlightShade();
            shade.Begin(Vector2.Zero, 0);
            shade.Car(new(12, 0), new(1, 0), kind);
            Assert.InRange(Free(shade, 0), 12 + kind.Tail - .01f, 12 + kind.Tail + .01f);
            shade.Begin(Vector2.Zero, 0);
            shade.Car(new(12, 0), new(-1, 0), kind);
            Assert.InRange(Free(shade, 0), 12 - kind.Nose - .01f, 12 - kind.Nose + .01f);
        }
    }

    [Fact]
    public void What_is_behind_or_farther_away_shades_nothing_more()
    {
        var shade = new HeadlightShade();
        shade.Begin(Vector2.Zero, 0);
        shade.Side(new(-5, -3), new(-5, 3));
        Assert.True(Free(shade, 0) > 100);
        shade.Side(new(8, -3), new(8, 3));
        shade.Side(new(20, -3), new(20, 3));
        Assert.InRange(Free(shade, 0), 7.99f, 8.01f);
    }

    [Fact]
    public void The_keys_reach_the_night()
    {
        string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
        var day = Day.Parse(Read("daylight.txt")).With(Day.Parse(Read("night.txt")));
        day.Whole = true;
        var hours = new List<double>();
        for (int i = 0; i < 6; i++) { day.Next(); hours.Add(day.Hour); }              // T, from 14:00
        Assert.Equal(20.25, hours[^1]);
        day.Set(18);
        for (int i = 0; i < 8; i++) { day.Shift(Day.Step); day.Advance(1); }           // the . key
        Assert.InRange(day.Hour, 21.99, 22.01);
        day.Set(23.5);
        day.Shift(Day.Step); day.Advance(1);                                           // over midnight
        Assert.InRange(day.Hour, 0, .01);
        day.Shift(-Day.Step); day.Advance(1);
        Assert.InRange(day.Hour, 23.49, 23.51);
    }

    [Fact]
    public void The_night_holds_its_look_until_the_dawn_is_near()
    {
        string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
        var day = Day.Parse(Read("daylight.txt")).With(Day.Parse(Read("night.txt")));
        day.Set(20.25);
        var (sky, land, far) = (day.Look.Sky.ToArray(), day.Look.Light, day.Look.Mountain);
        day.Set(3.75);                                                                 // a time far away must not pull the whole night toward the dawn
        Assert.Equal(sky, day.Look.Sky);
        Assert.Equal(land, day.Look.Light);
        Assert.Equal(far, day.Look.Mountain);
        day.Set(23.5);
        var (deep, deepFar) = (day.Look.Sky.ToArray(), day.Look.Mountain);
        float Bright(Vector3 c) => c.X + c.Y + c.Z;
        for (int i = 0; i < sky.Length; i++) Assert.True(Bright(deep[i]) < Bright(sky[i]), $"sky {i}");   // deep night is darker than the evening
        foreach (double hour in new[] { 0, 2, 3 })                                     // and holds from 23:30 to 3:00
        {
            day.Set(hour);
            Assert.Equal(deep, day.Look.Sky);
            Assert.Equal(land, day.Look.Light);
            Assert.Equal(deepFar, day.Look.Mountain);
        }
    }

    [Fact]
    public void A_drawn_night_takes_a_third_of_the_day()
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "daylight.txt"));
        double Dark(bool drawn)
        {
            var day = Day.Parse(text);
            day.Whole = drawn;
            day.Set(12);
            double dark = 0;
            for (double s = 0; s < day.Minutes * 60; s++)
            {
                day.Advance(1);
                if (day.Hour < SunPath.Rise || day.Hour > SunPath.Set) dark++;
            }
            Assert.InRange(day.Hour, 11.99, 12.01);
            return dark / (day.Minutes * 60);
        }
        Assert.InRange(Dark(true), .32, .34);
        Assert.InRange(Dark(false), .015, .025);
    }

    [Fact]
    public void The_night_leaves_the_day_as_it_is()
    {
        string Read(string f) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, f));
        Day day = Day.Parse(Read("daylight.txt")), both = Day.Parse(Read("daylight.txt")).With(Day.Parse(Read("night.txt")));
        for (double hour = 6.2; hour < 17.8; hour += .1)       // between its first and last time
        {
            day.Set(hour);
            both.Set(hour);
            Assert.True(day.Look.Light == both.Look.Light, $"at {hour:F1}");
            Assert.Equal(day.Look.Sky, both.Look.Sky);
        }
    }

    /// <summary>The stars of the middle of the night, their band and the darker horizon are fully there from 0:00 to 3:00 and gone by day and in the evening (mark 145).</summary>
    [Fact]
    public void The_deep_night_is_whole_from_midnight_to_three_and_gone_by_day()
    {
        foreach (double hour in new[] { 0, 1, 2.5, 3 }) Assert.Equal(1, StarPlan.Deep(hour));
        foreach (double hour in new[] { 4, 6, 12, 18.5, 20, 22 }) Assert.Equal(0, StarPlan.Deep(hour));
        Assert.InRange(StarPlan.Deep(23), .2f, .8f);
        Assert.InRange(StarPlan.Deep(3.5), .2f, .8f);

        var plan = StarPlan.Parse("use deep\nlook deep\n  more 100 0.5\n  band 1\n  horizon 2\n  top 0.5\n");
        Assert.Equal((100, 1f), (plan.Use.More, plan.Use.Band));
        var painted = new Look();
        for (int k = 0; k < Look.Bands; k++) painted.Sky[k] = new Vector3(1 - k / 10f);          // lightest at the horizon, as at night
        var at1 = plan.Sky(painted, new Look(), 1);
        Assert.Equal(painted.Sky[2], at1.Sky[0]);                                               // the horizon has the color from two bands up
        Assert.Equal(painted.Sky[^1] * .5f, at1.Sky[^1]);
        for (int k = 1; k < Look.Bands; k++) Assert.True(at1.Sky[k].X <= at1.Sky[k - 1].X);
        Assert.Same(painted, plan.Sky(painted, new Look(), 12));                                // by day the sky is as painted
    }
}
