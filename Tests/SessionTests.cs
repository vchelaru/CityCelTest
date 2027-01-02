using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;

public sealed class SessionTests : IDisposable
{
    readonly string _folder = Directory.CreateTempSubdirectory("sessions").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    static readonly string CarText = Recording.Read("cars", "kei.txt"), Rules = Recording.Read("handling.txt");
    static readonly Playground Ramps = new(Playground.InCity);

    /// <summary>The playground where it lies in the city, and nothing else.</summary>
    sealed class Land : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => default;
        public (float, Surface) GroundAt(Vector2 point) => (0, Surface.Road);
        public GroundPoint GroundAt(Vector2 p, float below) => Ramps.Terrain.Under(p, below) is { } t ? new(t.Height, Surface.Road, t.Slope) : new(0, Surface.Road);
        public Vector2 PushOut(Vector2 center, float radius, float height) => Ramps.Terrain.PushOut(center, radius, height);
        public Vector2 PushOut(Vector3 point) => Ramps.Terrain.PushOut(point);
    }

    /// <summary>As when several copies are started together.</summary>
    [Fact]
    public void Games_that_begin_in_the_same_millisecond_record_into_files_of_their_own()
    {
        using var together = new Barrier(8);
        var logs = new SessionLog[8];
        var all = Enumerable.Range(0, 8).Select(i => new Thread(() =>
        {
            together.SignalAndWait();
            try { logs[i] = new(_folder); } catch (IOException) { }
        })).ToArray();
        foreach (var t in all) t.Start();
        foreach (var t in all) t.Join();
        foreach (var l in logs) l?.Dispose();
        Assert.DoesNotContain(null, logs);
        Assert.Equal(8, logs.Select(l => l.Path).Distinct().Count());
    }

    [Fact]
    public void A_slow_frame_says_where_its_time_went_and_a_replay_leaves_it_out()
    {
        var steps = new List<SessionStep>();
        string path;
        double longest;                                                  // of the slow frame: a busy computer may stop it anywhere, for as long as it likes
        using (var log = new SessionLog(_folder))
        {
            path = log.Path;
            var car = new Car(CarValues.Parse(CarText), new Land(), Handling.Parse(Rules)) { Stepped = c => { log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); } };
            log.Uses("car", new[] { ("handling.txt", Rules), ("cars/kei.txt", CarText) });
            log.Uses("city", new[] { ("city.txt", "") });
            log.Input = new(1, .1f);
            void Frame(int ms, bool collects = false)
            {
                SlowFrames.Begin(log, 2, 1280, 720, 2560, 1440);
                car.Advance(log.Input, Car.Step);
                SlowFrames.Did(FramePart.Physics);
                if (collects) GC.Collect();
                Thread.Sleep(ms);
                SlowFrames.Did(FramePart.Shards);
            }
            for (int i = 0; i < 5; i++) Frame(1);
            using var made = new ManualResetEventSlim();
            var work = CityGen.Beside.Do(Wait());
            long before = Stopwatch.GetTimestamp();
            Frame(150, collects: true);
            made.Set();
            work.Wait();
            Frame(1);
            longest = Stopwatch.GetElapsedTime(before).TotalMilliseconds;                 // it ends where the next one begins
            SlowFrames.Begin(null, 2, 1280, 720, 2560, 1440);
            IEnumerable<string?> Wait() { made.Wait(); yield return "done"; }
        }
        var read = Session.Read(path);
        var slow = read.Events.Where(e => e.Kind == "slow" && e.Step == steps.Count).SingleOrDefault();       // right after the step of that frame, which is the last but one
        Assert.True(slow != null, "there should be a line about the slow frame");
        int ms = int.Parse(slow.Value("ms")!);
        Assert.InRange(ms, 145, longest + 1);
        Assert.InRange(int.Parse(slow.Value("parts")!.Split(',').Single(p => p.StartsWith("shards:"))["shards:".Length..]), 145, ms);
        Assert.Contains("String", slow.Value("beside"));
        foreach (var name in new[] { "usual", "jit", "methods", "jitbeside", "methodsbeside", "pause", "cpu" }) Assert.True(int.Parse(slow.Value(name)!) >= 0, name);
        Assert.True(slow.Value("gc")!.Split('/').Select(int.Parse).ToArray() is [>= 1, >= 1, >= 1], slow.Value("gc"));             // the garbage collector ran in it, for all generations
        Assert.Contains("# \"slow\"", File.ReadAllText(path));
        Assert.Equal(steps, read.Steps);
        Assert.Equal(steps, read.Replay(_ => new Land()));
    }

    [Fact]
    public void Without_a_recording_a_listener_hears_of_the_long_frames_only_and_the_part_of_a_frame_can_be_read_from_outside()
    {
        var told = new List<string>();
        long now = 0;
        (SlowFrames.Tells, SlowFrames.TellsFrom, SlowFrames.Clock) = (told.Add, 100, () => now);
        try
        {
            void Frame(int ms)
            {
                SlowFrames.Begin(null, 2, 1280, 720, 2560, 1440);
                SlowFrames.Did(FramePart.Input);
                now += ms * Stopwatch.Frequency / 1000;
                SlowFrames.Did(FramePart.Jump);
            }
            Frame(1);
            int frame = Marshal.ReadInt32(SlowFrames.At);
            for (int i = 0; i < 3; i++) Frame(40);                       // slow for a recording, not for this listener
            Assert.Empty(told);
            Frame(150);
            Assert.Equal((frame + 4, (int)FramePart.Jump + 1), (Marshal.ReadInt32(SlowFrames.At), Marshal.ReadInt32(SlowFrames.At, sizeof(int))));
            SlowFrames.Begin(null, 2, 1280, 720, 2560, 1440);
            Assert.Equal(0, Marshal.ReadInt32(SlowFrames.At, sizeof(int)));
            Assert.Contains("jump:150 ", Assert.Single(told));
            Assert.DoesNotContain("longest=", told[0]);
            // the longest step of a frame is named: a turn of loading is many, and one took 8 s in Firefox (#74)
            SlowFrames.Did(FramePart.Input);
            foreach (var (what, at, ms) in new[] { ("city", 612f, 20), ("Caster", float.NaN, 160), ("city", 613f, 5) })
            {
                long from = now;
                now += ms * Stopwatch.Frequency / 1000;
                SlowFrames.Step(what, at, from);
            }
            SlowFrames.Did(FramePart.Loading);
            Frame(120);
            Assert.EndsWith(" longest=Caster:160", told[1]);
            Frame(1);
            Assert.DoesNotContain("longest=", told[2]);
        }
        finally { (SlowFrames.Tells, SlowFrames.TellsFrom, SlowFrames.Clock) = (null, 0, Stopwatch.GetTimestamp); SlowFrames.Begin(null, 2, 1280, 720, 2560, 1440); }
    }

    [Fact]
    public void Frames_that_the_screen_shows_late_but_that_are_too_short_for_a_line_of_their_own_say_together_where_their_time_went()
    {
        var told = new List<string>();
        long now = 0;
        double screen = SlowFrames.Screen;
        var garbage = new Garbage();
        (SlowFrames.Tells, SlowFrames.TellsFrom, SlowFrames.Clock, SlowFrames.Screen, SlowFrames.Reads) = (told.Add, 0, () => now, 1000 / 60.0, () => garbage);
        try
        {
            void Frame(int main, int present, int between = 0)
            {
                SlowFrames.Begin(null, 2, 1280, 720, 2560, 1440);
                garbage += new Garbage(1, 0, 0, 40_000, 30_000);                                             // in every frame a run for the youngest generation and 40 kB, 30 of them on this thread
                now += main * Stopwatch.Frequency / 1000;
                SlowFrames.Did(FramePart.Solids);
                now += present * Stopwatch.Frequency / 1000;
                SlowFrames.Did(FramePart.Present);
                now += between * Stopwatch.Frequency / 1000;
            }
            Frame(6, 10);
            for (int i = 0; told.Count == 0; i++) Frame(6, i % 20 == 5 ? 20 : 10, i == 50 ? 12 : 0);         // 26 ms where the screen took a picture late, and once 28 ms between two frames
            Assert.True(2 == told.Count, string.Join("\n", told));
            Assert.Contains(" late=31 ", told[0]);
            Assert.Contains(" unfocused=0 gc=606/0/0 garbage=24.2 garbagemain=18.2 ", told[0]);
            Assert.StartsWith("late frames=31 others=575 ms=26.1/16.0 parts=present:19.7/10.0,between:0.4/0.0 pause=", told[1]);
            Assert.Matches(@" pause=\d+\.\d paused=\d+ jit=\d+\.\d compiled=\d+$", told[1]);
            for (told.Clear(); told.Count == 0;) Frame(6, 10);                                              // the last late one began before that line
            for (told.Clear(); told.Count == 0;) Frame(6, 10);
            Assert.StartsWith("frames ", Assert.Single(told));                                               // ten seconds without a late one have no such line
            Assert.Contains(" gc=625/0/0 garbage=25.0 garbagemain=18.8 ", told[0]);                          // of these ten seconds only
            told.Clear();
            (SlowFrames.Screen, SlowFrames.Focus) = (1000 / 144.0, false);
            for (int i = 0; told.Count == 0; i++) Frame(6, 10);
            Assert.Contains(" unfocused=625 ", told[0]);                                                     // what the game says of its window reaches the line
            SlowFrames.Focus = true;
            Assert.StartsWith("late frames=625 others=0 ms=16.0/0.0 parts=present:10.0/0.0,solids:6.0/0.0 pause=", told[1]);         // all are late on a fast screen: what they take
            told.Clear();
            for (int i = 0; !told.Any(t => t.StartsWith("frames ")); i++)
            {
                Frame(6, i == 5 ? 60 : 10);                                                                  // one of 66 ms has its own line, and is not in the sum
                if (i == 5) garbage += new Garbage(2, 1, 1, 0, 0);                                           // and in it the garbage collector ran for all generations
            }
            Assert.Matches(@" pause=\d+ gc=3/1/1 cpu=", told[0]);
            Assert.Equal(["slow", "frames", "late"], told.Select(t => t.Split(' ')[0]));
            Assert.Contains(" late=622 ", told[1]);                                                          // there it counts
            Assert.StartsWith("late frames=621 others=0 ms=16.0/", told[2]);
        }
        finally { (SlowFrames.Tells, SlowFrames.TellsFrom, SlowFrames.Clock, SlowFrames.Screen) = (null, 0, Stopwatch.GetTimestamp, screen); SlowFrames.Reads = Garbage.Read; SlowFrames.Begin(null, 2, 1280, 720, 2560, 1440); }
    }

    /// <summary>The line of the plane says what was held, what came of it and what the easy flying allowed (#90), and the car's steps are read as before.</summary>
    [Fact]
    public void Each_step_of_the_plane_is_written_down_with_its_keys()
    {
        string path;
        using (var log = new SessionLog(_folder))
        {
            path = log.Path;
            var plane = new PlanePhysics.Airplane(PlanePhysics.PlaneValues.Cessna172, new Land());
            plane.Place(plane.Level(50, 300), default, 300, 0);
            var pilot = PlanePhysics.EasyPilot.Flying(.6f);
            var keys = new PlanePhysics.PlaneKeys { Nose = -1, Turn = 1 };
            var car = new Car(CarValues.Parse(CarText), new Land(), Handling.Parse(Rules)) { Stepped = log.Step };
            for (int i = 0; i < 3; i++)
            {
                var stick = keys.Next(false, 50, pilot.Lever, (float)Car.Step);
                plane.Next(pilot.Fly(plane, stick, plane.Below, (float)Car.Step));
                log.Flies(keys, stick, pilot, plane);
                car.Advance(default, Car.Step);
                if (i == 1) keys.LetGo();
            }
        }
        var read = Session.Read(path);
        Assert.Equal(3, read.Steps.Count);
        Assert.Equal(3, read.Flown.Count);
        Assert.StartsWith("1 ~ nose=-1 turn=1 pad=0,0 stick=-1,1,0,0 bank=", read.Flown[0]);
        Assert.Contains(" asks=0.785 most=0.785 ", read.Flown[0]);
        Assert.StartsWith("3 ~ nose=0 turn=0 pad=0,0 stick=0,0,0,0 bank=", read.Flown[2]);
        Assert.Contains(" asks=0.000 most=0.785 ", read.Flown[2]);
    }

    /// <summary>A turn, then a placement before the big jump, and the jump with another car file. Returns the steps as they were driven.</summary>
    List<SessionStep> Drive(out Session read)
    {
        var steps = new List<SessionStep>();
        string path;
        using (var log = new SessionLog(_folder))
        {
            path = log.Path;
            var car = new Car(CarValues.Parse(CarText), new Land(), Handling.Parse(Rules));
            car.Stepped = c => { log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); };
            void Uses(string text) => log.Uses("car", new[] { ("handling.txt", Rules), ("cars/kei.txt", text) });
            void Place(Vector2 at, float heading) { log.Placed("test", Playground.InCity + at, heading); car.Place(Playground.InCity + at, heading); }
            void Go(DriverInput input, float seconds) { log.Input = input; for (float t = 0; t < seconds; t += 1 / 47f) car.Advance(input, 1 / 47f); }

            Uses(CarText);
            log.Uses("city", new[] { ("city.txt", "") });
            Place(new(60, 70), .3f);
            Go(new(1, 0), 2);
            Go(new(.7f, .123f, true), 1.5f);
            Go(new(0, 0, Stop: true), .5f);
            Go(new(1, .5f, true, Hand: true), .5f);
            Place(new(-60, 0), 0);
            Go(new(1, 0), 3);
            var heavier = System.Text.RegularExpressions.Regex.Replace(CarText, @"(?m)^(grip\s+)\S+", "${1}5");
            Assert.NotEqual(CarText, heavier);
            Uses(heavier);
            car.Values = CarValues.Parse(heavier);
            Go(new(1, .01f), 6);
        }
        read = Session.Read(path);
        return steps;
    }

    [Fact]
    public void A_recorded_drive_with_a_placement_in_the_middle_repeats_exactly()
    {
        var driven = Drive(out var read);
        Assert.True(driven.Max(s => s.Height) > 1, "it should jump");
        Assert.Equal(driven, read.Steps);
        Assert.Equal(driven, read.Replay(_ => new Land()));
    }

    [Fact]
    public void A_drive_into_a_part_that_fell_off_and_is_taken_away_later_repeats_exactly()
    {
        var steps = new List<SessionStep>();
        string path;
        using (var log = new SessionLog(_folder))
        {
            path = log.Path;
            var things = Things.Parts.ToArray();
            var car = new Car(CarValues.Parse(CarText), new Land(), Handling.Parse(Rules)) { Things = new(things, Things.Kinds), Stepped = c => { log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); } };
            log.Uses("car", new[] { ("handling.txt", Rules), ("cars/kei.txt", CarText) });
            log.Uses("city", new[] { ("city.txt", "") });
            log.Uses("things", new[] { ("things.txt", Things.ToText(things)) });
            log.Placed("test", new(300, 300), 0);
            car.Place(new(300, 300), 0);
            void Throw(Movables.Thrown t) { car.Things!.Throw(t); log.Note(Things.ToText(t)); }
            void Go(float gas, int count) { log.Input = new(gas, 0); for (int i = 0; i < count; i++) car.Advance(log.Input, Car.Step); }
            Go(1, 60);
            Throw(new(30, new(1.2f, 1.1f, .15f), 4, new(300, 300), new(14, .2f, .6f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, .3f), new(1, .5f, 2), new(2, 3, 1)));
            Go(1, 400);
            Go(0, 400);
            Assert.False(car.Things!.IsAwake(30));
            Assert.True(car.Things.Place(30, new(300, 300)).At.X > 16, "the car should push it");
            Throw(new(30, new(.06f), 1, default, new(0, 0, Movables.Nowhere), Quaternion.Identity, default, default));
            Go(1, 120);
        }
        var read = Session.Read(path);
        Assert.Equal(steps, read.Steps);
        Assert.Equal(steps, read.Replay(_ => new Land()));
    }

    [Fact]
    public void A_drive_over_a_move_of_the_origin_repeats_exactly_and_shows_no_jump()
    {
        var steps = new List<SessionStep>();
        string path;
        using (var log = new SessionLog(_folder))
        {
            path = log.Path;
            var car = new Car(CarValues.Parse(CarText), new Land(), Handling.Parse(Rules)) { Stepped = c => { log.Step(c); steps.Add(SessionStep.Of(steps.Count + 1, log.Input, c)); } };
            log.Uses("car", new[] { ("handling.txt", Rules), ("cars/kei.txt", CarText) });
            log.Uses("city", new[] { ("city.txt", "") });
            log.Placed("test", new(2030.3f, 99.9f), .1f);
            car.Place(new(2030.3f, 99.9f), .1f);
            log.Input = new(1, .1f);
            for (int i = 0; i < 600; i++) car.Advance(log.Input, Car.Step);
        }
        Assert.Equal(new[] { 0f, 2048 }, steps.Select(s => s.Origin.X).Distinct());
        var read = Session.Read(path);
        Assert.Equal(steps, read.Steps);
        Assert.Equal(steps, read.Replay(_ => new Land()));
        Assert.Empty(SessionMoments.Find(steps, read.Events));
    }

    /// <summary>The first recordings didn't say how the wheels are drawn. Here the car is on its side, where that matters most.</summary>
    [Fact]
    public void An_old_recording_still_reads_and_shows_no_wheel_that_pops()
    {
        var steps = Drive(out var read).Select((s, i) => s with { Roll = MathF.Min(i * .02f, 1.5f) }).ToList();
        var path = Path.Combine(_folder, "old.txt");
        var bytes = new byte[2048];
        File.WriteAllLines(path, steps.Select(s => System.Text.Encoding.UTF8.GetString(bytes, 0, s.Write(bytes)).Split(" stands=")[0]));
        var old = Session.Read(path).Steps;
        Assert.Equal(steps.Count, old.Count);
        Assert.All(steps.Zip(old), p => Assert.True(p.First.Same(p.Second)));
        Assert.False(steps[5].Same(old[6]));
        Assert.DoesNotContain(SessionMoments.Find(old, read.Events).SelectMany(m => m), f => f.Text.StartsWith("wheel"));
    }

    [Fact]
    public void Clean_up_deletes_old_recordings_but_not_the_last_one_or_anything_else()
    {
        var now = DateTime.UtcNow;
        string Make(string name, double minutes)
        {
            var path = Path.Combine(_folder, name);
            File.WriteAllText(path, "");
            File.SetLastWriteTimeUtc(path, now.AddMinutes(-minutes));
            return name;
        }
        string[] Left() => Directory.GetFiles(_folder).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal).ToArray();
        string note = Make("note.txt", 60), copy = Make("2026-01-01_10-00-00-000 copy.txt", 60), open = Make("2026-01-01_10-00-00-001.txt", 50);
        Make("2026-01-01_10-00-00-002.txt", 40);
        var last = Make("2026-01-01_10-00-00-003.txt", 30);
        using (new FileStream(Path.Combine(_folder, open), FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))       // by another game whose map is open
            SessionLog.CleanUp(_folder, now);
        Assert.Equal(new[] { copy, open, last, note }.Order(StringComparer.Ordinal), Left());

        string young = Make("2026-01-01_10-00-00-004.txt", 9), newest = Make("2026-01-01_10-00-00-005.txt", 1);
        SessionLog.CleanUp(_folder, now);
        Assert.Equal(new[] { copy, young, newest, note }.Order(StringComparer.Ordinal), Left());
    }

    [Theory]
    [InlineData("position")]
    [InlineData("height")]
    [InlineData("heading")]
    [InlineData("roll")]
    [InlineData("speed")]
    [InlineData("stopped")]
    [InlineData("turning")]
    [InlineData("wheel")]
    [InlineData("a value")]
    public void A_planted_jump_is_reported_at_its_step(string what)
    {
        var steps = Drive(out var read);
        Assert.Empty(SessionMoments.Find(steps, read.Events));                // a jump over a ramp and a placement are nothing special
        const int at = 700;
        for (int i = at - 1; i < steps.Count; i++)
        {
            var s = steps[i];
            steps[i] = what switch
            {
                "position" => s with { Position = s.Position + new Vector2(0, .4f) },
                "height" => s with { Height = s.Height + .4f },
                "heading" => s with { Heading = s.Heading + .2f },
                "roll" => s with { Roll = s.Roll - .2f },
                "speed" => s with { Motion = s.Motion with { Velocity = s.Motion.Velocity * 1.3f } },
                "stopped" => s with { Motion = s.Motion with { Velocity = s.Motion.Velocity * .5f } },
                "turning" => s with { Motion = s.Motion with { Turning = s.Motion.Turning + 2.5f } },
                "wheel" => s with { Stands = s.Stands + new Vector2(0, .5f), Held = 0 },
                _ => s with { Motion = s.Motion with { Turning = float.NaN } },
            };
        }
        var moment = Assert.Single(SessionMoments.Find(steps, read.Events));
        Assert.Contains(moment, f => f.Step.Number == at && f.Text.StartsWith(what));
        Assert.Equal(at, moment[0].Step.Number);
    }

    [Fact]
    public void A_car_that_is_stuck_or_lies_on_its_side_is_reported_from_where_it_began()
    {
        var steps = Drive(out var read).Take(400).ToList();
        for (int i = 0; i < 500; i++) steps.Add(steps[399] with { Number = 401 + i, Roll = 1.5f, Input = new(1, 0) });
        var texts = SessionMoments.Find(steps, read.Events.Where(e => e.Step < 400)).Where(m => m[0].Lasting).Select(m => (m[0].Step.Number, m[0].Text)).ToArray();
        Assert.Contains((401, "tipped over by more than 57 degrees, for 4.2 s"), texts);
        Assert.Contains(texts, t => t.Text.StartsWith("gas or brake held") && t.Number is > 300 and <= 401);
    }

    // as someone does who is stuck: some gas, some reverse, and pauses, none of them long
    [Fact]
    public void A_car_that_is_stuck_is_reported_also_when_the_gas_comes_in_short_tries()
    {
        var steps = Drive(out var read).Take(400).ToList();
        for (int i = 0; i < 720; i++) steps.Add(steps[399] with { Number = 401 + i, Input = new(i % 180 >= 120 ? 0 : i % 360 < 180 ? 1 : -1, 0) });
        var moment = Assert.Single(SessionMoments.Find(steps, read.Events.Where(e => e.Step < 400)), m => m[0].Lasting);
        Assert.StartsWith("gas or brake held", moment[0].Text);
        Assert.InRange(moment[0].Step.Number, 300, 401);
    }

    [Fact]
    public void A_roof_inside_a_ramp_is_reported_where_it_is_deepest()
    {
        var steps = Drive(out var read).Take(400).ToList();
        // on its left side beside the climb whose edge is at y = 31, with the roof toward it
        for (int i = 0; i < 40; i++)
            steps.Add(steps[399] with { Number = 401 + i, Origin = default, Position = Playground.InCity + new Vector2(0, 31.7f + MathF.Abs(i - 20) * .02f), Height = .8f, Heading = MathF.PI, Pitch = 0, Roll = -1.5f });
        var found = SessionMoments.Find(steps, read.Events, new Land()).SelectMany(m => m).Single(f => f.Text.StartsWith("body"));
        Assert.Equal((421, "body is 0.84 m inside something solid"), (found.Step.Number, found.Text));
        Assert.DoesNotContain(SessionMoments.Find(steps, read.Events).SelectMany(m => m), f => f.Text.StartsWith("body"));
    }

    /// <summary>What a car fell through is in the recording: where, how high the ground is there, and when this computer has none there.</summary>
    [Fact]
    public void Something_below_the_ground_gets_a_line()
    {
        var land = new Land();
        Assert.Null(SessionLog.BelowText("car", 19, 40, 50, -.6f, land, float.MinValue));             // a hard landing
        Assert.Equal("below car=19 at=40.0,50.0,-13.30 ground=0.00 does=Hit", SessionLog.BelowText("car", 19, 40, 50, -13.3f, land, float.MinValue, " does=Hit"));
        Assert.Equal("below thing=7 at=3000.0,50.0,-13.30 ground=none", SessionLog.BelowText("thing", 7, 3000, 50, -13.3f, null, 0));
        Assert.Null(SessionLog.BelowText("thing", 7, 3000, 50, -.3f, null, 0));
        Assert.Null(SessionLog.BelowText("car", 7, 3000, 50, -13.3f, null, float.MinValue));           // nothing says how high a road is there
    }

    /// <summary>A landing that presses the car far into the ground, or a ramp that it got into, and not the drive over the ramps before.</summary>
    [Fact]
    public void A_car_below_the_ground_is_reported_where_it_is_deepest()
    {
        var steps = Drive(out var read).Take(400).ToList();
        for (int i = 0; i < 9; i++)
            steps.Add(steps[399] with { Number = 401 + i, Origin = default, Position = Playground.InCity + new Vector2(-60, 40), Height = -.7f + MathF.Abs(i - 4) * .1f, Pitch = 0, Roll = 0 });
        var found = SessionMoments.Find(steps, read.Events, new Land()).SelectMany(m => m).Single(f => f.Text.StartsWith("below"));
        Assert.Equal((405, "below the ground: it is 0.70 m above the middle of the car's underside"), (found.Step.Number, found.Text));
    }
}
