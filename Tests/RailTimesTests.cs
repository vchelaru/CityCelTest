using CityGen;
using Xunit;

/// <summary>The trains of a railway over the land, on the rail world of rail_world.txt: a loop that four trains share, and a line with two ends.</summary>
public class RailTimesTests
{
    static string Text(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Tests", file));
    static readonly string Towns = Text("rail_world.txt") is var t ? t[..t.IndexOf("rails Kanjo")] : "", Ground = Text("rail_world_land.txt");
    static (Region? Region, IReadOnlyList<Mistake> Mistakes) Make(string rails) => (PlanCheck.Run(Towns + rails + "\n", null, out var region, land: new Landscape(new Land(Ground))) is var m ? region : null, m);
    static Lazy<RailLine> Line(string rails) => new(() => Make(rails) is { Region: { } r, Mistakes.Count: 0 } ? r.Rails.Single() : throw new InvalidOperationException(string.Join("\n", Make(rails).Mistakes)));

    // three double parts, the last one long enough for two places, so that there is an even number
    static readonly Lazy<RailLine> Loop = Line("rails Kanjo 環状線 both trains=local,freight,express,local Asa -> double=500 Hiru -> double=500 Yoru -> double=600 Asa");
    static readonly Lazy<RailLine> Ends = Line("rails Hama 浜線 both trains=local,freight Hiru -> 2600,700 -> double 3200,800 -> 3900,600");
    // three that are each too short for two places, so that one is left out
    static readonly Lazy<RailLine> Odd = Line("rails Kanjo 環状線 both trains=local,local Asa -> double=200 Hiru -> double=200 Yoru -> double=200 Asa");
    static RailLine Of(string line) => (line == "loop" ? Loop : line == "odd" ? Odd : Ends).Value;

    /// <summary>Where a train begins and ends on the line, by its middle.</summary>
    static (double From, double To) Body(RailTimes times, int train, double t) => times.At(train, t).S is var s && times.Trains[train].Kind.Length / 2 is var half ? (s - half, s + half) : default;

    /// <summary>The way that the report names as the one to shorten takes the whole pulse at full speed, and a train of that kind runs it from one pulse to the next.</summary>
    [Theory]
    [InlineData("loop"), InlineData("ends")]
    public void The_slowest_way_is_the_one_that_sets_the_pulse(string which)
    {
        var times = Of(which).Times!;
        var (from, to, kind, seconds) = times.Longest();
        Assert.Equal(times.Pulse, Math.Ceiling(seconds - 1e-6));
        var line = Of(which);
        bool Near(double a, double b) => Math.Abs(line.Within(a) - line.Within(b)) < .1;
        Assert.Contains(Enumerable.Range(0, (int)Math.Round(times.Period / times.Pulse)), k => Enumerable.Range(0, times.Trains.Count).Any(t => times.Trains[t].Kind == kind
            && Near(times.At(t, k * times.Pulse + 1e-3).S, from) && Near(times.At(t, (k + 1) * times.Pulse - 1e-3).S, to)));
    }

    /// <summary>Every frame and every step of the physics asks for each car of each train, so what that leaves for the collector adds up to a pause.</summary>
    [Theory]
    [InlineData("loop"), InlineData("ends")]
    public void Where_the_cars_are_leaves_nothing_for_the_collector(string which)
    {
        var times = Of(which).Times!;
        double sum = 0;
        void Frame(double t) { for (int i = 0; i < times.Trains.Count; i++) for (int n = 0; n < times.Trains[i].Kind.Cars.Length; n++) sum += times.Car(i, n, t).X; }
        for (int f = 0; f < 200; f++) Frame(f * 1.7);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int f = 0; f < 200; f++) Frame(f * 1.7);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.NotEqual(0, sum);
    }

    /// <summary>A whole period and a bit more, so that its end runs into its beginning. Two trains never come closer than two tracks lie apart, and never have the same single part.</summary>
    [Theory]
    [InlineData("loop", 4), InlineData("ends", 2), InlineData("odd", 2)]
    public void Two_trains_never_get_the_same_single_part(string which, int trains)
    {
        var (line, times) = (Of(which), Of(which).Times!);
        Assert.Equal(trains, times.Trains.Count);
        // one track, and the turnouts, where two are still too close
        int Single(double s)
        {
            s = line.Within(s);
            if (line.Aside(s) >= RailRules.Apart / 2 - 1e-6) return -1;
            return line.Doubles.Count(d => d.From + RailRules.Parts < s + .01) % (line.Plan.Loop ? line.Doubles.Count : 99);
        }
        var bodies = new (double X, double Y)[trains][];
        for (double t = 0; t < times.Period + 10; t += .5)
        {
            var taken = new Dictionary<int, int>();
            for (int i = 0; i < trains; i++)
            {
                var (from, to) = Body(times, i, t);
                for (double s = from; s < to + 9; s += 10)
                    if (Single(Math.Min(s, to)) is >= 0 and var part) Assert.True(taken.TryAdd(part, i) || taken[part] == i, $"trains {taken[part]} and {i} are both on single part {part} at {t:0.0} s");
                bodies[i] = Enumerable.Range(0, times.Trains[i].Kind.Cars.Length).Select(c => times.Car(i, c, t) is var p ? (p.X, p.Y) : default).ToArray();
            }
            for (int i = 0; i < trains; i++)
                for (int j = 0; j < i; j++)
                    foreach (var a in bodies[i]) foreach (var b in bodies[j])
                        Assert.True((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) > 3.7 * 3.7, $"trains {i} and {j} meet at {a.X:0},{a.Y:0} at {t:0.0} s");
        }
    }

    /// <summary>Every car goes as far as its speed says, and its speed changes no faster than its kind can. Also over each pulse, and from the end of the period into the next one.</summary>
    [Theory]
    [InlineData("loop"), InlineData("ends")]
    public void No_train_jumps(string which)
    {
        const double step = .1;
        var times = Of(which).Times!;
        for (int i = 0; i < times.Trains.Count; i++)
        {
            var kind = times.Trains[i].Kind;
            foreach (int car in new[] { 0, kind.Cars.Length - 1 })
            {
                var old = times.Car(i, car, 0);
                for (double t = step; t < times.Period + 10; t += step)
                {
                    var now = times.Car(i, car, t);
                    double far = Math.Sqrt(Math.Pow(now.X - old.X, 2) + Math.Pow(now.Y - old.Y, 2) + Math.Pow(now.Z - old.Z, 2)), went = Math.Abs(now.Speed + old.Speed) / 2 * step;
                    Assert.True(Math.Abs(far - went) < .03, $"car {car} of train {i} goes {far:0.00} m instead of {went:0.00} m at {t:0.0} s");
                    Assert.True(Math.Abs(now.Speed - old.Speed) < Math.Max(kind.Start, kind.Brake) * step * 1.01, $"train {i} goes from {old.Speed:0.0} to {now.Speed:0.0} m/s at {t:0.0} s");
                    Assert.True(now.WayX * old.WayX + now.WayY * old.WayY + now.WayZ * old.WayZ > .999, $"car {car} of train {i} turns at {t:0.0} s");
                    old = now;
                }
            }
        }
    }

    /// <summary>At each pulse all of a train is between the two turnouts of its double part, on the left, or at an end of the line.</summary>
    [Theory]
    [InlineData("loop"), InlineData("ends")]
    public void A_train_that_waits_fits_between_the_turnouts(string which)
    {
        var (line, times) = (Of(which), Of(which).Times!);
        for (double t = 0; t < times.Period - 1; t += times.Pulse)
            for (int i = 0; i < times.Trains.Count; i++)
            {
                var (from, to) = Body(times, i, t);
                Assert.Equal(0, times.At(i, t).Speed);
                if (!line.Plan.Loop && (from < 250 || to > line.Length - 10)) continue;
                for (double s = from; s <= to; s += 5) Assert.Equal(RailRules.Apart / 2, line.Aside(s), .0001);
                Assert.Equal(RailRules.Apart / 2, line.Aside(to), .0001);
                var car = times.Car(i, 0, t);
                var left = line.At(line.Line.Near(car.X, car.Y, line.Within((from + to) / 2)), times.At(i, t).Dir);
                Assert.True(Math.Abs(left.X - car.X) + Math.Abs(left.Y - car.Y) < .5);
            }
    }

    /// <summary>A bend, a turnout and the kind of train each set how fast it may be. A train that stops at stations stands at each, where the town's own train does.</summary>
    [Fact]
    public void Trains_keep_to_their_speed_and_stop_at_stations()
    {
        var (line, times) = (Loop.Value, Loop.Value.Times!);
        for (int i = 0; i < times.Trains.Count; i++)
        {
            var kind = times.Trains[i].Kind;
            var stood = new HashSet<int>();
            for (double t = 0; t < times.Period; t += .5)
            {
                var (s, speed, _) = times.At(i, t);
                double most = Math.Min(Math.Min(kind.Top, line.Plan.Speed), Math.Abs(line.Bend(s)) is > 1e-5 and var b ? RailRules.SpeedIn(1 / b) : 999);
                Assert.True(Math.Abs(speed) * 3.6 < most * 1.03, $"a {kind.Name} train is {Math.Abs(speed) * 3.6:0} km/h fast at {s:0} m, where {most:0} are allowed");
                if (speed == 0 && line.Towns.FindIndex(a => line.Within(s) > a.From && line.Within(s) < a.To) is >= 0 and var town) stood.Add(town);
            }
            Assert.Equal(kind.Stops ? 3 : 0, stood.Count);
        }
    }

    /// <summary>The times that a level crossing asks for are those at which a train is really there.</summary>
    [Theory]
    [InlineData("loop"), InlineData("ends")]
    public void A_piece_of_the_line_knows_when_it_is_taken(string which)
    {
        var (line, times) = (Of(which), Of(which).Times!);
        foreach (double at in new[] { 3, line.Length * .3, line.Doubles[0].From + 200, line.Length - 60 })
        {
            var taken = times.Taken(at - 5, at + 5);
            Assert.NotEmpty(taken);
            for (double t = .25; t < times.Period; t += .5)
            {
                bool there = Enumerable.Range(0, times.Trains.Count).Any(i => Body(times, i, t) is var (from, to)
                    && (line.Plan.Loop ? new[] { -line.Length, 0, line.Length } : [0]).Any(turn => from + turn < at + 5 && to + turn > at - 5));
                bool close = taken.Exists(k => new[] { t, t + times.Period }.Any(u => Math.Abs(u - k.From) < .01 || Math.Abs(u - k.Until) < .01));
                if (!close) Assert.Equal(there, taken.Exists(k => t > k.From && t < k.Until || t + times.Period < k.Until));
            }
        }
    }

    /// <summary>After days it is still the same timetable, and one that is made anew on another computer too.</summary>
    [Fact]
    public void The_seconds_alone_say_where_a_train_is()
    {
        var (times, again) = (Loop.Value.Times!, Line("rails Kanjo 環状線 both trains=local,freight,express,local Asa -> double=500 Hiru -> double=500 Yoru -> double=600 Asa").Value.Times!);
        for (int i = 0; i < times.Trains.Count; i++)
            for (double t = 0; t < times.Period; t += 17)
            {
                Assert.Equal(times.Car(i, 1, t), again.Car(i, 1, t));
                var (now, later) = (times.Car(i, 1, t), times.Car(i, 1, t + 1000 * times.Period));
                Assert.True(Math.Abs(now.X - later.X) + Math.Abs(now.Y - later.Y) < .001);
            }
    }

    /// <summary>One train alone needs no double part, and can run past one.</summary>
    [Fact]
    public void One_train_goes_around_a_single_track()
    {
        var times = Line("rails Kanjo 環状線 passenger trains=local Asa -> Hiru -> Yoru -> Asa").Value.Times!;
        Assert.Equal((1, times.Pulse), (times.Places, times.Period));
        Assert.Equal(0, times.At(0, 0).Speed);
        // and one double part does not stop it
        Assert.Single(Line("rails Kanjo 環状線 passenger trains=local Asa -> double=200 Hiru -> Yoru -> Asa").Value.Times!.Trains);
    }

    /// <summary>A double part that is missing or too short is named, with what to write instead. Lengths: a local train has 43.5 m, a freight train 181.2 m.</summary>
    [Theory]
    [InlineData("both trains=local,tram Asa -> Hiru", "there is no train 'tram'. Trains: local, express, freight")]
    [InlineData("passenger trains=freight Asa -> Hiru", "is a line for passenger, and a freight train is not")]
    [InlineData("both trains=local,freight Asa -> double=250 Hiru", "a freight train of 181 m needs 310 m to wait there: write double=310 on the way to Hiru")]
    [InlineData("both trains=local,local Asa -> Hiru -> Yoru -> Asa", "has room for 1 train, and trains= names 2: add double=170 on the way to")]
    [InlineData("both trains=local,local Asa -> double=200 Hiru -> Yoru -> Asa", "has room for 1 train, and trains= names 2: add double=170 on the way to Asa, where 27")]
    [InlineData("both trains=local,local,local Asa -> double=200 Hiru", "has room for 2 trains, and trains= names 3")]
    [InlineData("both trains=local,local Hiru -> double 2600,700", "has two tracks up to its end at 2600,700")]
    public void A_double_part_that_is_missing_or_too_short_is_named(string rest, string says)
    {
        var told = Make("rails Kanjo 環状線 " + rest).Mistakes;
        Assert.True(told.Any(m => m.ToString().Contains(says) && m.Line.Line == Towns.Split('\n').Length), string.Join("\n", told));
    }
}
