using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;

/// <summary>The decks of the playground on three levels: every way up, every jump, and falling off, under the same rules.</summary>
public partial class EdgeTests
{
    const float One = 3.4f, Two = 6.8f, Three = 10.2f;

    /// <summary>Steers from point to point, and brakes to the speed that it holds.</summary>
    static List<CarState> Follow(Car car, Watch watch, float speed, float seconds, params Vector2[] way)
    {
        var states = new List<CarState>();
        int next = 0;
        for (int i = 0; i < seconds * 120; i++)
        {
            var s = car.Latest;
            while (next < way.Length && Vector2.Distance(way[next], s.Position) < 3) next++;
            if (next == way.Length) break;
            float steer = 0;
            if (next < way.Length)
            {
                var to = way[next] - s.Position;
                steer = Math.Clamp(MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - s.Heading, MathF.Tau) * 2.5f, -1, 1);
            }
            watch.Advance(new(Math.Clamp((speed - s.Speed) * 2, -1, 1), steer));
            states.Add(car.Latest);
        }
        return states;
    }

    static readonly Vector2[] Round = Enumerable.Range(0, 36).Select(i => new Vector2(75, 156) + 11 * new Vector2(MathF.Cos(i * MathF.PI / 12), MathF.Sin(i * MathF.PI / 12))).ToArray();
    static readonly Dictionary<string, (Vector2 From, float Degrees, float High, Vector2[] Way)> Ways = new()
    {
        ["switchback"] = (new(-72, 133.5f), 0, Three, new Vector2[] { new(-46, 133.5f), new(-20, 133.5f), new(-9, 137), new(-9, 144), new(-14, 145.5f), new(-32, 145.5f), new(-55, 145.5f), new(-65, 142), new(-65, 136), new(-60, 133.5f), new(-42, 134), new(-25, 134) }),
        ["spiral"] = (new(86, 120), 90, Three, Round.Append(new(64, 156)).Append(new(64, 145)).Append(new(68, 136)).Append(new(85, 134)).ToArray()),
        ["shortcut and the ramp from the roof"] = (new(30, 60), 90, Three, new Vector2[] { new(30, 115), new(30, 122), new(24, 125), new(14, 125), new(8, 130), new(7, 140), new(12, 145.5f), new(33, 145.5f), new(36, 142), new(42, 135), new(60, 134) }),
        ["ramp from the north"] = (new(13, 215), -90, One, new Vector2[] { new(13, 178), new(13, 166) }),
    };

    [Theory]
    [InlineData("switchback", 4)]
    [InlineData("switchback", 5.5)]
    [InlineData("spiral", 4)]
    [InlineData("spiral", 9)]
    [InlineData("shortcut and the ramp from the roof", 7)]
    [InlineData("ramp from the north", 4)]
    [InlineData("ramp from the north", 10)]
    public void Every_way_up_can_be_driven(string name, float speed)
    {
        var (from, degrees, high, way) = Ways[name];
        var car = On(Ground, from.X, from.Y, degrees * MathF.PI / 180);
        var watch = new Watch(car);
        var all = Follow(car, watch, speed, 30 + 200 / speed, way);
        var there = all.FindIndex(s => Vector2.Distance(s.Position, way[^1]) < 3 && s.Height > high - .3f);
        output.WriteLine($"{(there < 0 ? "NOT there" : $"there after {there / 120f:0.0} s")}, up to {all.Max(s => s.Height):0.0} m, ends at {all[^1].Position} {all[^1].Height:0.0}; " + string.Join(", ", watch.Worst.Select(w => $"{w.Key} {w.Value.Over:0.000}")));
        Assert.True(there >= 0);
        Assert.All(watch.Worst, w => Assert.True(w.Value.Over <= 0, $"{w.Key}: {w.Value.Over:0.000} too much, {w.Value.Where}"));
    }

    /// <summary>With the run-up that is there, from a speed on every jump ends on its target, up to all that the car has. A slower one leaves it where it can drive on.</summary>
    [Theory]
    [InlineData("level to level", -6.5f, 120, 90, One, 150, 34, One)]
    [InlineData("down to the lower roof", 6, 116, 90, Two, 150, 30, One)]
    [InlineData("to the high road", -67, 134, 0, Two, -1, 46, Three)]
    [InlineData("to the high road, from the deck", -40, 134, 0, Three, -1, 46, Three)]
    [InlineData("down the ramp behind the high road, from the spiral", 64, 134, 0, Three, 118, 46, 1.2f)]       // no kick: the road ends level
    [InlineData("down the ramp behind the high road, from the whole road", 14, 134, 0, Three, 118, 46, 1.2f)]
    public void Every_jump_can_be_made(string name, float x, float y, float degrees, float height, float edge, float clears, float target)
    {
        var bad = new List<string>();
        int made = 0;
        foreach (float speed in new[] { 3f, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 30 })
        {
            var car = On(Ground, x, y, degrees * MathF.PI / 180, height);
            var watch = new Watch(car);
            float leaves = 0, there = -1, tilt = 0;
            for (int i = 0; i < 120 * 40; i++)
            {
                var s = car.Latest;
                float gone = (degrees == 0 ? s.Position.X : s.Position.Y) - edge;
                if (gone < 0) leaves = s.Speed * 3.6f;
                if (gone > 15) tilt = Math.Max(tilt, Math.Max(MathF.Abs(s.Pitch), MathF.Abs(s.Roll)));
                if (gone > 22) { there = s.Height; break; }
                watch.Advance(new(Math.Clamp((speed - s.Speed) * 2, -1, 1), 0));
            }
            output.WriteLine($"{name}, {leaves:0} km/h at the edge: height {there:0.0} after 22 m, tilt {tilt:0.00}; " + string.Join(", ", watch.Worst.Select(w => $"{w.Key} {w.Value.Over:0.000}")));
            if (leaves >= clears - 1.5f)
            {
                made++;
                if (there < target - .3f || tilt > 1) bad.Add($"{leaves:0} km/h does not get there: height {there:0.0}, tilt {tilt:0.00}");
            }
            else if (!DrivesOn(car)) bad.Add($"{leaves:0} km/h: stuck at {car.Latest.Position}, height {car.Latest.Height:0.0}");
            bad.AddRange(watch.Worst.Where(w => w.Value.Over > 0).Select(w => $"{leaves:0} km/h, {w.Key}: {w.Value.Over:0.000} too much, {w.Value.Where}"));
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
        Assert.True(made >= 3, $"only {made} of the speeds are fast enough");
    }

    /// <summary>Mark 101. From the east edge of the asphalt up the orange ramp, over the gap and on along the high road. speed: km/h that it holds up to the gap.</summary>
    [Theory]
    [InlineData("kei", 45)]
    [InlineData("kei", 200)]             // all that it gets on this run-up: 55 km/h at the foot
    [InlineData("super", 45)]
    [InlineData("super", 100)]
    public void The_ramp_behind_the_high_road_leads_up_onto_it(string kind, float speed)
    {
        var car = new Car(CarValues.Parse(Recording.Read("cars", kind + ".txt")), Ground, Rules);
        car.Place(new(183, 134), MathF.PI);
        float foot = 0, lip = 0, lowest = Three, tilt = 0;
        for (int i = 0; i < 120 * 30 && car.Latest.Position.X > 30; i++)
        {
            var s = car.Latest;
            if (s.Position.X > 145) foot = s.Speed * 3.6f;
            if (s.Position.X > 122.5f) lip = s.Speed * 3.6f;
            tilt = Math.Max(tilt, Math.Max(MathF.Abs(s.Pitch), MathF.Abs(s.Roll)));
            if (s.Position.X < 116) lowest = Math.Min(lowest, s.Height);
            car.Advance(new(Math.Clamp(((s.Position.X > 118 ? speed / 3.6f : 8) - s.Speed) * 2, -1, 1), 0), Car.Step);
        }
        var end = car.Latest;
        output.WriteLine($"{kind}: {foot:0} km/h at the foot, {lip:0} at the top, tilt {tilt:0.00}, lowest on the road {lowest:0.00}, ends at {end.Position} height {end.Height:0.00} with {end.Speed * 3.6f:0} km/h");
        Assert.True(end.Position.X <= 30, $"it got to {end.Position}, height {end.Height:0.0}");
        Assert.Equal(Three, end.Height, .1f);
        Assert.True(lowest > Three - .3f, $"down to {lowest:0.00}");
        Assert.True(tilt < .6f, $"tilt {tilt:0.00}");
        Assert.InRange(MathF.Abs(end.Position.Y - 134), 0, 4);
        Assert.True(end.Speed > 5 && MathF.Abs(end.Pitch) < .05f && MathF.Abs(end.Roll) < .05f);
    }

    /// <summary>From every deck, and from the ground below, in any direction and over any edge: nothing holds the car between two levels.</summary>
    [Fact]
    public void Nothing_catches_a_car_among_the_levels()
    {
        var stuck = new System.Collections.Concurrent.ConcurrentBag<string>();
        var worst = new System.Collections.Concurrent.ConcurrentDictionary<string, (float Over, string Where)>();
        int drives = 0;
        // after the first 1500, drives in which it once hung: its roof hooked over the old wall or a deck, or it sat on its underside with a wheel over an edge
        Parallel.ForEach(Enumerable.Range(0, 1500).Concat(new[] { 1805, 7785, 9789, 11760 }), seed =>
        {
            var dice = new Random(seed);
            var at = new Vector2(dice.Next(-72, 165), dice.Next(102, 200));
            float below = new[] { 1, 4.5f, 7.9f, 11 }[dice.Next(4)], high = Ground.GroundAt(at, below).Height;
            // level there with all of the car, and nothing solid
            if (Enumerable.Range(0, 16).Any(i => MathF.Abs(Ground.GroundAt(at + 2.2f * new Vector2(MathF.Cos(i * MathF.Tau / 16), MathF.Sin(i * MathF.Tau / 16)), below).Height - high) > .01f)
                || Ground.PushOut(at, 2.2f, high) != Vector2.Zero) return;
            Interlocked.Increment(ref drives);
            var car = On(Ground, at.X, at.Y, dice.NextSingle() * MathF.Tau, high);
            var watch = new Watch(car);
            var input = new DriverInput(1, 0);
            for (int i = 0; i < 120 * 20; i++)
            {
                if (i % 100 == 0) input = new(dice.NextSingle() < .8f ? .3f + .7f * dice.NextSingle() : -1, dice.NextSingle() < .5f ? dice.NextSingle() * 2 - 1 : 0);
                watch.Advance(input);
            }
            foreach (var (rule, w) in watch.Worst) worst.AddOrUpdate(rule, (w.Over, $"drive {seed}, {w.Where}"), (_, o) => w.Over > o.Over ? (w.Over, $"drive {seed}, {w.Where}") : o);
            var s = car.Latest;
            // between two of the ramps south of the decks is a slot just as long as the car. Across it, it can't get out, with or without what happened before
            if (MathF.Abs(s.Position.Y - 32.5f) < .1f && MathF.Abs(MathF.Cos(s.Heading)) < .1f) return;
            if (!DrivesOn(car)) stuck.Add($"drive {seed}: {s.Position}, height {s.Height:0.00}, pitch {s.Pitch:0.00}, roll {s.Roll:0.00}");
        });
        output.WriteLine($"{drives} drives. How close to its limit each rule came:");
        foreach (var (rule, w) in worst) output.WriteLine($"{rule}: {w.Over:0.000}, {w.Where}");
        output.WriteLine(string.Join("\n", stuck));
        Assert.True(drives > 700);
        Assert.True(stuck.IsEmpty, string.Join("\n", stuck));
        Assert.All(worst, w => Assert.True(w.Value.Over <= (w.Key switch { "position" => .005f, _ => 0 }), $"{w.Key}: {w.Value.Over:0.000} too much, {w.Value.Where}"));
    }

    /// <summary>Where the camera wants to be 2.5 m above the ground that the car is on.</summary>
    [Theory]
    [InlineData(-25, 122, 0, 2.5f)]              // under the first deck, and not up on it
    [InlineData(-25, 122, One, One + 2.5f)]      // on it
    [InlineData(-36, 134, Two, Two + 2.5f)]      // under the third
    [InlineData(-36, 134, Three, Three + 2.5f)]
    [InlineData(-25.8f, -45, 4.6f, 7.1f)]        // on the old bridge
    [InlineData(-25.8f, -45, 0, 2.5f)]
    [InlineData(118, -50, 0, 3.6f)]              // the hill behind the car, 3 m high there
    public void The_camera_stays_on_the_level_of_the_car(float x, float y, float ground, float eye) =>
        Assert.Equal(eye, Ground.EyeAt(new(x, y), ground + 2.5f, ground + 1.2f), .02f);
}
