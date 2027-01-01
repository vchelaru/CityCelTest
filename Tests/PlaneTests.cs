using System.Globalization;
using System.Numerics;
using CarPhysics;
using PlanePhysics;
using Xunit;
using Xunit.Abstractions;

/// <summary>
/// The plane over made-up ground. What it must reach is from the handbook of the Cessna 172P (POH, 1985) at 2400 lb, sea level, standard air and no
/// wind, or from physics that holds for every plane. Speeds are calibrated: the handbook's table turns what its dial shows into them.
/// </summary>
public class PlaneTests(ITestOutputHelper output)
{
    const float Knot = .514444f, Foot = .3048f, Degrees = MathF.PI / 180, G = 9.81f, Second = 1 / (float)Airplane.Step;
    const float GlideSpeed = 66 * Knot, LiftOffSpeed = 54 * Knot, ApproachSpeed = 62 * Knot, ClimbSpeed = 75.4f * Knot;       // 65, 51, 61 and 76 on the dial

    sealed class Ground(Surface surface = Surface.Road, Vector2 slope = default) : IWorld
    {
        public Vector2 PushOut(Vector2 c, float r) => Vector2.Zero;
        public (float, Surface) GroundAt(Vector2 p) => (Vector2.Dot(p, slope), surface);
        public GroundPoint GroundAt(Vector2 p, float below) => new(Vector2.Dot(p, slope), surface, slope);
    }

    static Airplane New(IWorld? world = null, Vector2 wind = default) => new(PlaneValues.Cessna172, world ?? new Ground()) { Wind = wind };

    /// <summary>Flies until the time is over or it is so. Returns the seconds.</summary>
    static float Fly(Airplane plane, float seconds, Func<Airplane, PilotInput> pilot, Func<Airplane, bool>? until = null)
    {
        for (int i = 0; i < seconds * Second; i++)
        {
            if (until?.Invoke(plane) == true) return i / Second;
            plane.Advance(pilot(plane), Airplane.Step);
        }
        Assert.True(until == null, $"not in {seconds} s: {plane.Latest}");
        return seconds;
    }

    /// <summary>How a pilot pulls to bring the nose to an angle.</summary>
    static float Nose(Airplane plane, float angle) => (angle - plane.Latest.NoseUp) * 20 + plane.Latest.Turning.Y * 3;
    /// <summary>And to stay at a height.</summary>
    static float Hold(Airplane plane, float height, float nose) => Nose(plane, nose + Math.Clamp((height - plane.Latest.Height) * .01f - plane.Latest.Velocity.Z * .03f, -.1f, .1f));

    static bool Flies(Airplane plane) => plane.Wheels[0].Load + plane.Wheels[1].Load + plane.Wheels[2].Load == 0;

    /// <summary>The handbook's short start: flaps 10, full throttle against the brakes, then the nose up in time to leave the ground at 51 knots on the dial. Meters it rolled.</summary>
    static float TakeOff(Airplane plane)
    {
        plane.Place(Vector2.Zero, 0);
        var input = new PilotInput(0, 0, 0, 1, Flaps: 1 / 3f);
        Fly(plane, 4, _ => input with { Brakes = 1 });
        float from = plane.Latest.Position.X;
        Fly(plane, 40, p => input with { Pitch = p.Air.Speed > 50 * Knot ? Nose(p, 11 * Degrees) : 0 }, p => Flies(p) && p.Air.Speed > 40 * Knot);
        Assert.Null(plane.Touch);                       // the tail stays off the runway
        return plane.Latest.Position.X - from;
    }

    /// <summary>POH 5-5: lifts off at 51 knots on the dial after 890 ft, and is 50 ft high after 1625. Nothing in the values was fitted to these distances. Guards thrust, rolling drag and lift near the ground together.</summary>
    [Fact]
    public void It_lifts_off_at_its_speed_after_the_run_of_the_handbook()
    {
        var plane = New();
        float run = TakeOff(plane);
        output.WriteLine($"{plane.Air.Speed / Knot:F1} knots, {run / Foot:F0} ft");
        Assert.InRange(plane.Air.Speed, LiftOffSpeed - 3 * Knot, LiftOffSpeed + 3 * Knot);
        Assert.InRange(run / Foot, 890 * .9f, 890 * 1.1f);
        float start = plane.Latest.Position.X - run;            // this nose angle gives the handbook's 56 knots on the dial at 50 ft
        Fly(plane, 15, p => new(Nose(p, 14 * Degrees), 0, 0, 1, 1 / 3f), p => p.Latest.Height > 50 * Foot + 1.3f);
        float clear = plane.Latest.Position.X - start;
        output.WriteLine($"50 ft up after {clear / Foot:F0} ft");
        Assert.InRange(clear / Foot, 1625 * .9f, 1625 * 1.1f);
    }

    /// <summary>The run to a speed grows with its square, and the wind already gives a part of the speed.</summary>
    [Fact]
    public void A_headwind_shortens_the_start()
    {
        const float wind = 9 * Knot;
        float calm = TakeOff(New()), windy = TakeOff(New(wind: new(-wind, 0))), expected = MathF.Pow(1 - wind / LiftOffSpeed, 2);
        output.WriteLine($"{windy / calm:F3} of the run, expected {expected:F3}");
        Assert.InRange(windy / calm, expected - .05f, expected + .05f);
    }

    /// <summary>Nobody touches the controls: a balance of forces or moments that is off by little shows within a minute.</summary>
    [Fact]
    public void Trimmed_level_flight_holds_height_and_speed_for_a_minute()
    {
        var plane = New();
        var level = plane.Level(100 * Knot, 600);
        Assert.True(level.Settles);
        plane.Place(level, default, 600, .7f);
        Fly(plane, 60, p =>
        {
            Assert.InRange(p.Latest.Height, 595, 605);
            return new(0, 0, 0, level.Throttle, Trim: level.Elevator);
        });
        Assert.Equal(100 * Knot, plane.Air.Speed, .5f * Knot);
        Assert.Equal(.7f, plane.Latest.Heading, .01f);
    }

    /// <summary>Lanchester: a plane that is disturbed swings between height and speed in pi x root 2 x speed / g, whatever plane it is. Real ones are within a fifth of it. Guards that lift goes with the square of the speed and that the nose follows the way.</summary>
    [Fact]
    public void Disturbed_it_swings_as_slowly_as_planes_do()
    {
        var plane = New();
        var level = plane.Level(100 * Knot, 600);
        plane.Place(level with { Speed = 110 * Knot }, default, 600, 0);
        var tops = new List<float>();
        float time = 0, rose = 1;
        Fly(plane, 70, p =>
        {
            if (rose > 0 && p.Latest.Velocity.Z <= 0) tops.Add(time);
            (rose, time) = (p.Latest.Velocity.Z, time + (float)Airplane.Step);
            return new(0, 0, 0, level.Throttle, Trim: level.Elevator);
        });
        float expected = MathF.PI * MathF.Sqrt(2) * 100 * Knot / G, swing = tops[2] - tops[1];
        output.WriteLine($"{swing:F1} s, Lanchester {expected:F1} s");
        Assert.InRange(swing, expected * .8f, expected * 1.2f);
    }

    /// <summary>POH: 700 ft/min at 76 knots on the dial, and 123 knots at most. Flown, so that the steady flight that Steady calculates is one the plane really stays in.</summary>
    [Fact]
    public void It_climbs_and_runs_as_the_handbook_says()
    {
        var plane = New();
        var climb = plane.Steady(ClimbSpeed, 0, 1);
        plane.Place(climb, default, 50, 0);
        Fly(plane, 30, _ => new(0, 0, 0, 1, Trim: climb.Elevator));
        float rate = (plane.Latest.Height - 50) * 2 / Foot;
        plane.Place(plane.Level(110 * Knot, 100), default, 100, 0);
        Fly(plane, 90, p => new(Hold(p, 100, .01f), 0, 0, 1));
        output.WriteLine($"{rate:F0} ft/min, {plane.Air.Speed / Knot:F1} knots");
        Assert.InRange(rate, 700 * .95f, 700 * 1.05f);
        Assert.InRange(plane.Air.Speed / Knot, 121, 125);
    }

    /// <summary>POH: stalls at 51.5 knots with the flaps up and at 46 with them down, power off. Whoever goes on pulling loses lift, and the nose drops although the elevator is fully up.</summary>
    [Theory]
    [InlineData(0, 51.5f)]
    [InlineData(1, 46)]
    public void Pulling_past_the_stall_loses_lift_and_drops_the_nose(float flaps, float knots)
    {
        var plane = New();
        plane.Place(plane.Steady(70 * Knot, 1000, 0, flaps), default, 1000, 0, flaps);
        float slowest = float.MaxValue, load = 1;
        // it pulls as much as the height asks for, and gets slower, until that no longer helps
        Fly(plane, 60, p =>
        {
            if (p.Air.Load > .97f) slowest = Math.Min(slowest, p.Air.Speed * MathF.Sqrt(Airplane.Density(p.Latest.Height) / 1.225f));
            return new(Hold(p, 980, p.Latest.NoseUp + .02f), 0, 0, 0, flaps);
        }, p => p.Air.Stalled > .5f);
        float nose = plane.Latest.NoseUp, lowest = nose;
        Fly(plane, 5, p =>
        {
            (load, lowest) = (Math.Min(load, p.Air.Load), Math.Min(lowest, p.Latest.NoseUp));
            return new(1, 0, 0, 0, flaps);
        });
        output.WriteLine($"stalls at {slowest / Knot:F1} knots with the nose {nose / Degrees:F0} up, then carries {load:F2} of its weight and the nose goes to {lowest / Degrees:F0}");
        Assert.InRange(slowest / Knot, knots - 2, knots + 2);
        Assert.True(load < .8f);
        Assert.True(lowest < nose - 15 * Degrees);
    }

    /// <summary>In a turn without slipping the bank alone says how fast it turns, g x tan(bank) / speed, and that the wing carries 1 / cos(bank). Guards the signs of everything beside the symmetric flight.</summary>
    [Theory]
    [InlineData(30)]
    [InlineData(-45)]
    public void A_coordinated_turn_holds_height_and_turns_by_its_bank(float degrees)
    {
        const float speed = 95 * Knot;
        float bank = degrees * Degrees, integral = 0;
        var plane = New();
        plane.Place(plane.Level(speed, 600), default, 600, 0);
        PilotInput Turn(Airplane p)
        {
            integral += (speed - p.Air.Speed) * .0005f;
            return new(Hold(p, 600, 5 * Degrees / MathF.Cos(bank)) + .3f, (bank - p.Latest.BankLeft) * 3 + p.Latest.Turning.X, -p.Air.Slip * 8, .75f + (speed - p.Air.Speed) * .1f + integral);
        }
        Fly(plane, 25, Turn);
        float height = plane.Latest.Height, turned = 0, last = plane.Latest.Heading, flown = 0;
        const int seconds = 20;
        Fly(plane, seconds, p =>
        {
            turned += MathF.IEEERemainder(p.Latest.Heading - last, MathF.Tau);
            (last, flown) = (p.Latest.Heading, flown + p.Air.Speed / Second);
            Assert.InRange(p.Latest.Height, height - 3, height + 3);
            Assert.InRange(p.Air.Slip, -Degrees, Degrees);
            Assert.InRange(p.Air.Load, 1 / MathF.Cos(bank) - .05f, 1 / MathF.Cos(bank) + .05f);
            return Turn(p);
        });
        float expected = G * MathF.Tan(bank) / (flown / seconds) * seconds;
        output.WriteLine($"turned {turned / Degrees:F0} degrees, expected {expected / Degrees:F0}, load {plane.Air.Load:F3}");
        Assert.Equal(1, turned / expected, .03f);
    }

    /// <summary>POH 3-1: 65 knots on the dial glide farthest, and a 172 goes 9 ft for each ft down. Hands off for a minute.</summary>
    [Fact]
    public void With_the_throttle_cut_it_glides_nine_to_one()
    {
        float Glide(float speed)
        {
            var plane = New();
            var glide = plane.Steady(speed, 600, 0);
            plane.Place(glide, default, 600, 0);
            Fly(plane, 60, _ => new(0, 0, 0, 0, Trim: glide.Elevator));
            return plane.Latest.InWorld.X / (600 - plane.Latest.Height);
        }
        // the same pressure of the air at 600 m takes this much more speed
        float thin = MathF.Sqrt(1.225f / Airplane.Density(600)), best = Glide(GlideSpeed * thin), slower = Glide(GlideSpeed * thin * .85f), faster = Glide(GlideSpeed * thin * 1.2f);
        output.WriteLine($"{best:F2}, slower {slower:F2}, faster {faster:F2}");
        Assert.InRange(best, 9 * .95f, 9 * 1.05f);
        Assert.True(best > slower && best > faster);
    }

    /// <summary>POH 5-11: flaps down, power off, 61 knots on the dial over 50 ft, then full brakes: 540 ft on the ground. Guards the wheels: no bounce back into the air, no swerve, nothing but tires touches.</summary>
    [Fact]
    public void It_lands_rolls_out_and_stands()
    {
        var plane = New();
        plane.Place(plane.Steady(ApproachSpeed, 30, 0, 1), default, 30, 0, 1);
        float sinks = 0;
        PilotInput Land(Airplane p)
        {
            float over = p.Latest.Height - 1.3f;
            float path = over > 7 ? (ApproachSpeed - p.Air.Speed) * -.02f - 4 * Degrees : 0;
            float pull = over > 7 ? Nose(p, path) : Nose(p, Math.Min(p.Latest.NoseUp + (-.15f - .2f * over - p.Latest.Velocity.Z) * .1f, 12 * Degrees));      // less and less sink, as long as the speed lasts
            return new(pull, 0, 0, 0, 1);
        }
        Fly(plane, 30, Land, p => !Flies(p));
        sinks = Math.Max(plane.Wheels[1].Sinks, plane.Wheels[2].Sinks);
        float from = plane.Latest.Position.X, speed = plane.Air.Speed;
        var highest = plane.Latest.Height;
        Fly(plane, 30, p =>
        {
            Assert.Null(p.Touch);
            highest = Math.Max(highest, p.Latest.Height);
            return new(p.Wheels[0].Load > 0 ? 1 : 0, 0, 0, 0, Brakes: 1);      // as the handbook has it: the nose down, flaps up, the elevator full up
        }, p => p.Latest.Velocity.Length() < .01f);
        float roll = plane.Latest.Position.X - from;
        output.WriteLine($"touches at {speed / Knot:F1} knots, sinking {sinks:F2} m/s, rolls {roll / Foot:F0} ft");
        Assert.True(sinks < 2, $"{sinks} m/s");
        Assert.True(highest < 1.7f, $"bounced to {highest} m");
        Assert.InRange(roll / Foot, 540 * .85f, 540 * 1.15f);
        Assert.InRange(plane.Latest.Position.Y, -1, 1);
        Fly(plane, 3, _ => new(0, 0, 0, 0, Brakes: 1));                                     // it rocks back from braking
        var stood = plane.Latest;
        Fly(plane, 5, _ => new(0, 0, 0, 0, Brakes: 1));
        Assert.True(Vector2.Distance(stood.Position, plane.Latest.Position) < .005f, $"{stood.Position} {plane.Latest.Position}");
    }

    /// <summary>Brakes that only slow the plane let it creep downhill, and without them it has to roll.</summary>
    [Fact]
    public void On_a_slope_the_brakes_hold_it_and_without_them_it_rolls()
    {
        var plane = New(new Ground(slope: new(-.08f, .03f)));
        plane.Place(Vector2.Zero, 0);
        Fly(plane, 3, _ => new(0, 0, 0, 0, Brakes: 1));
        var stood = plane.Latest.Position;
        Fly(plane, 10, _ => new(0, 0, 0, 0, Brakes: 1));
        Assert.True(Vector2.Distance(stood, plane.Latest.Position) < .005f, $"crept {Vector2.Distance(stood, plane.Latest.Position)} m");
        Fly(plane, 5, _ => default);
        Assert.True(plane.Latest.Position.X > stood.X + 3);
    }

    /// <summary>The air carries the plane along: seen from it, a flight in wind is the same flight.</summary>
    [Fact]
    public void Wind_only_carries_the_flight_along()
    {
        Vector2 wind = new(-6, 9);
        PlaneState Flown(Vector2 wind)
        {
            var plane = New(wind: wind);
            plane.Place(plane.Level(90 * Knot, 600), default, 600, 0);
            Fly(plane, 20, p => new(.1f, p.Latest.BankLeft < .3f ? .3f : 0, 0, .7f));
            return plane.Latest;
        }
        PlaneState calm = Flown(default), windy = Flown(wind);
        Assert.True(Vector2.Distance(calm.Position + wind * 20, windy.Position) < .1f, $"{calm.Position} and {windy.Position}");
        Assert.Equal(calm.Height, windy.Height, .05f);
    }

    /// <summary>Angles for heading, pitch and roll have no answer straight up. The plane flies through there in a loop, and comes out of it the way it went in.</summary>
    [Fact]
    public void It_flies_through_a_loop()
    {
        var plane = New();
        plane.Place(plane.Level(120 * Knot, 1000) with { Speed = 150 * Knot }, default, 1000, 1);
        float steepest = 0, turned = 0;
        bool over = false;
        Fly(plane, 20, p =>
        {
            turned -= p.Latest.Turning.Y / Second;
            steepest = Math.Max(steepest, p.Latest.NoseUp);
            over |= p.Latest.Up.Z < -.9f;
            return new(.6f, 0, 0, 1);
        }, _ => turned > MathF.Tau);
        Assert.True(over && steepest > 89 * Degrees, $"{steepest / Degrees}");
        Assert.Equal(1, plane.Latest.Heading, .01f);
        Assert.Equal(1, plane.Latest.Attitude.Length(), 1e-5f);
    }

    static readonly Func<int, PilotInput> Trip = second => new(second < 14 ? 0 : second < 17 ? .5f : .06f, second is > 22 and < 25 ? .3f : second is > 30 and < 33 ? -.4f : 0, second is > 22 and < 25 ? .1f : 0, 1, second < 20 ? 1 / 3f : 0);

    /// <summary>Near 100 km a float has steps of 8 mm, and a plane moves 400 mm in a step of time. A start, a climb and turns, counted from another origin, which moves along at other moments.</summary>
    [Fact]
    public void A_flight_100_km_away_is_the_same_flight()
    {
        PlaneState Flown(Vector2 origin, Vector2 at)
        {
            var plane = New();
            plane.Place(at, .5f, origin: origin);
            for (int i = 0; i < 60 * Second; i++) plane.Advance(Trip((int)(i / Second)), Airplane.Step);
            return plane.Latest;
        }
        Vector2 far = new(100_000, -60_000), at = new(301.37f, -77.13f);
        PlaneState here = Flown(default, at), there = Flown(far, at);
        float off = Vector2.Distance(here.InWorld, there.Origin - far + there.Position);
        output.WriteLine($"{Vector2.Distance(here.InWorld, at):F0} m away and {here.Height:F0} m up, {off * 1000:F2} mm apart");
        Assert.True(here.Height > 50 && Vector2.Distance(here.InWorld, at) > 1000, $"{here}");
        Assert.True(off < .05f, $"{off} m apart");
        Assert.Equal(here.Height, there.Height, .05f);
        Assert.True(MathF.Abs(there.Position.X) < 2100 && MathF.Abs(there.Position.Y) < 2100);
    }

    /// <summary>A recording keeps the inputs and the wind of each step as text, as SessionLog does. Played again they give the same state to the last bit, from the start and from a state in the middle.</summary>
    [Fact]
    public void A_recorded_flight_replays_to_the_same_state()
    {
        var plane = New();
        plane.Place(new(1990.3f, 20), .5f);
        var start = plane.Latest;
        PlaneState middle = default;
        var lines = new List<string>();
        for (int i = 0; i < 40 * Second; i++)
        {
            var input = Trip((int)(i / Second));
            plane.Wind = new(MathF.Sin(i * .01f) * 3, 2);
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"{input.Pitch} {input.Roll} {input.Yaw} {input.Throttle} {input.Flaps} {input.Brakes} {input.Trim} {plane.Wind.X} {plane.Wind.Y}"));
            plane.Advance(input, Airplane.Step);
            if (i == 2000) middle = plane.Latest;
        }
        Assert.True(plane.Latest.Height > 2 && plane.Latest.Origin != start.Origin, $"{plane.Latest}");
        Assert.Equal(plane.Latest, Again(start, 0));
        Assert.Equal(plane.Latest, Again(middle, 2001));

        PlaneState Again(PlaneState from, int line)
        {
            var again = New();
            again.Place(from);
            foreach (string text in lines.Skip(line))
            {
                var n = text.Split(' ').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
                again.Wind = new(n[7], n[8]);
                again.Advance(new(n[0], n[1], n[2], n[3], n[4], n[5], n[6]), Airplane.Step);
            }
            return again.Latest;
        }
    }

    /// <summary>A hard hit meets stiff springs at 60 m/s, where a step could throw the plane away or end in no number. The game has to hear how hard it was.</summary>
    [Theory]
    [InlineData(-60, 0)]
    [InlineData(-10, 90)]
    [InlineData(-5, 180)]
    public void Flown_into_the_ground_it_stays_there_and_says_how_hard_it_hit(float nose, float bank)
    {
        var plane = New(new Ground(Surface.Grass));
        plane.Place(new PlaneState(default, 40, PlaneState.Facing(0, nose * Degrees, bank * Degrees), new Vector3(MathF.Cos(nose * Degrees), 0, MathF.Sin(nose * Degrees)) * 60, default));
        float hardest = 0, highest = 0;
        bool touched = false;
        Fly(plane, 25, p =>
        {
            touched |= p.Touch != null;
            hardest = Math.Max(hardest, p.Touch?.Speed ?? 0);
            if (touched) highest = Math.Max(highest, p.Latest.Height);
            return new(0, 0, 0, 0, Brakes: 1);
        });
        output.WriteLine($"hit at {hardest:F1} m/s, up to {highest:F1} m, ends at {plane.Latest.Position} {plane.Latest.Height:F2}, {plane.Latest.Velocity.Length():F3} m/s");
        Assert.True(hardest > 5);
        Assert.InRange(plane.Latest.Height, 0, 4);
        Assert.True(highest < 15 && plane.Latest.Velocity.Length() < .5f);
    }
}
