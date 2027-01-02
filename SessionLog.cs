using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Text.Unicode;
using CarPhysics;
using Damage;

namespace CityCelTest;

/// <summary>One step of the physics: what the driver did, and the car after it. Two that are equal are equal in every bit that matters.</summary>
public readonly record struct SessionStep(int Number, DriverInput Input, Vector2 Position, float Height, float Heading, float Pitch, float Roll,
    CarMotion Motion, int Gear, Vector4 Loads, Vector4 Wheels, (Surface A, Surface B, Surface C, Surface D) On, Vector2 Origin = default, Vector2 Stands = default, float Held = 0)
{
    public static SessionStep Of(int number, DriverInput input, Car car)
    {
        var s = car.Latest;
        var c = car.Contacts;
        return new(number, input, s.Position, s.Height, s.Heading, s.Pitch, s.Roll, car.Motion, s.Gear,
            new(c[0].Load, c[1].Load, c[2].Load, c[3].Load), s.Wheels, (c[0].Surface, c[1].Surface, c[2].Surface, c[3].Surface), s.Origin, s.Stands, s.Held);
    }

    /// <summary>Whether a recorded step is this one. The first recordings didn't say how the wheels are drawn, and have NaN for Held.</summary>
    public bool Same(SessionStep recorded) => (float.IsNaN(recorded.Held) ? this with { Stands = recorded.Stands, Held = recorded.Held } : this) == recorded;

    /// <summary>From 0,0.</summary>
    public Vector2 InWorld => Origin + Position;
    /// <summary>The way from here to another step, which may count from another origin.</summary>
    public Vector2 To(SessionStep other) => other.Origin - Origin + other.Position - Position;

    /// <summary>As a line of the recording. Numbers have as many digits as it takes to read back exactly the same float.</summary>
    public int Write(Span<byte> line)
    {
        static char On(Surface s) => s switch { Surface.Road => 'r', Surface.Sidewalk => 's', _ => 'g' };
        var m = Motion;
        if (!Utf8.TryWrite(line, CultureInfo.InvariantCulture, $"{Number} t={Number * Car.Step:F4} input={Input.Throttle},{Input.Steer},{(Input.Direct ? 1 : 0) + (Input.Stop ? 2 : 0) + (Input.Hand ? 4 : 0)} at={Position.X},{Position.Y},{Height} heading={Heading} pitch={Pitch} roll={Roll} velocity={m.Velocity.X},{m.Velocity.Y},{m.Rising} turning={m.Turning} pitching={m.Pitching} rolling={m.Rolling} gear={Gear} loads={Loads.X},{Loads.Y},{Loads.Z},{Loads.W} wheels={Wheels.X},{Wheels.Y},{Wheels.Z},{Wheels.W} on={On(this.On.A)}{On(this.On.B)}{On(this.On.C)}{On(this.On.D)} origin={Origin.X},{Origin.Y} stands={Stands.X},{Stands.Y} held={Held}\n", out int written))
            throw new ArgumentException("the line is too short", nameof(line));
        return written;
    }
}

/// <summary>
/// Records everything that moves the car while someone plays, in out/sessions/, so that a drive can be looked at and repeated afterwards.
/// The game only adds to a list in memory. Another thread writes it to the file four times a second. "citycli session" reads it.
/// </summary>
public sealed class SessionLog : IDisposable
{
    const string Intro = """
        # A played session. "citycli session" reports what is in it, and repeats it.
        # A line per step of the physics, 1/120 s: its number, t: seconds of driving, input: throttle, steer (1: left) and 1 for a stick, 2 for a car that is held still while somebody talks, 4 for the hand brake, added up,
        # then the car after the step. at: x, y from the origin at the end of the line, height. heading, pitch (nose down), roll (left side up): radians. velocity: of the center of mass,
        # x, y and up, m/s. turning, pitching, rolling: radians per second. loads: of the wheels front left, front right, rear left, rear right, 1 at rest.
        # wheels: height of their contacts. on: r road, s sidewalk, g grass.
        # stands: pitch and roll of the ground below the car. held: how far the wheels are drawn as part of the body, 0 to 1.
        # "things": what can be pushed around, each with its x, y, height, heading and color, and "back": all of it back to there. "part": one of them fell off a car.
        # "below": a car of the traffic ("car", by its number) or something that was pushed ("thing", by its number among all things) is shown more than a meter below the ground here, once
        # each time it gets there. at: x, y in the world, height. ground: the height of the ground here at that place, or "none" where this computer's world has no ground, far from its car.
        # does: what the car does. by: the player who moves it, 0 the host. told: another computer calculates the traffic. A replay leaves it out.
        # "wreck": a car of the traffic, by its number, never drives again (is=1), or does. It follows from the hits, which a replay doesn't bend cars with.
        # "pay": a row of a quest paid. end=1: at the end of the quest, after its last drive, so the wrap-up lists it. "quest over": a quest was played to its end.
        # wrapup=1: the screen said what came of it, with these yen paid and these for repairs. Only what changed hands at the end is in them.
        # "circles": what the story has near the car from there on, looked at once a second. shown: each circle with "in" (Enter works now), "fast" (stop first), "closed", "level" (the car is above or below it),
        # "idle" (a talk runs) or "near", and its "if". used: spots where the car stands that have no circle, because what they are for was done and the car hasn't left. waits: the quests that wait where the car stands,
        # and what keeps each from beginning. A replay leaves it out.
        # "streets": no car of the traffic is there from there on (empty=1), or they come back, as a quest wants it.
        # "wind": how it blows at the ground from there on, m/s along x and y.
        # "signal": the blinker of the driven car from there on. side: 1 left, -1 right, 0 off. by: a tap of its key or button, steering to the other side, or the end of the turn that it was for. A replay leaves it out.
        # "gas": liters in the tank from there on. Recordings from before there was a tank have none, and their car never runs dry.
        # "weather": the day of the weather that changes by itself, what kind of day it is and its seed, and the state it is in from there on; "held" while a slider, a state or a mark holds the sky, "story" while a quest does.
        # "sky", "haze": the sliders of the panels on K and V from there on, and the sky where the weather has taken it. "strike": a lightning, by the storm or the button. A replay leaves these out, because the car doesn't feel them.
        # "box focus": a box for text got (on=1) or lost the keys. box: name, address, code or note. page: the page of the window of Esc it is on. shown=0: that page is not on the screen, and no box should have
        # the keys then. "box text": what is in it changed, by whatever key. letters: how many it has now. The name also as old and new, since a letter too many there is seen in every talk. A replay leaves both out.
        # "rain": gone: nearly no drop is in the picture though it rains on, as under a roof, until it is back. usual: how many there were before. land: seconds since a part of the land came or went.
        # "dials": the picture of the dials' faces and the key hints was drawn again. why: new (another car, the plane), size, or letters that Gum made anew. middles: the color and
        # the cover (ff: all) in the middle of each dial. shapes: the versions of the shader for shapes that have drawn, and after the / the sum of what was needed. broken: a middle lets the scene through.
        # "frames": of the last ten seconds, in ms. mean, the worst 1 % and the longest. present: until the screen took it, card: waited for the card, main: all else.
        # screen: ms that the screen shows one picture for. late: frames that took 1.5 of those or more, so a picture stayed twice. held: how many frames took so many pictures of the screen, rounded,
        # as 1:590,2:10; 0: a frame so short that its picture may never have shown. Waiting for the screen, all are 1. uneven: the mean of what a frame took more or less than the one before:
        # frames that swing between 12 and 21 ms have 9, and the camera turns in steps of that while the screen shows them evenly. unfocused: how many of the frames ran while the
        # window had no focus. The game sleeps in each of those for "sleeps" ms of the line "screen", so they read like late frames and say nothing about the computer.
        # gc: how often the garbage collector ran in them, for the generations 0/1/2; a run for an older one counts for the younger ones too. garbage: MB that all threads of the
        # game allocated in them, garbagemain: of those the thread that draws.
        # sharpness: as chosen in the window of Esc. A replay leaves it out.
        # "late": after "frames", when some of those were late but too short for a line "slow". frames: how many, others: the rest. ms: the mean of the late ones/of the others.
        # parts: as in "slow", the up to four that the late ones spent the most more in, each as its mean in the late ones/in the others. pause, paused: ms of the garbage collector in the
        # late ones, and in how many of them it ran. jit, compiled: the same for .NET compiling on the thread that draws. All 0 and only "present" or "card" longer: the wait for the screen
        # or the card. Only "between" longer: the system or MonoGame between two frames. A replay leaves it out.
        # "screen": once at the start. hz: of the screen that the window is on, 0 if it doesn't say (then "frames" counts against 60). size: of that screen. mode: window, borderless or
        # fullscreen. vsync: whether the game asked to wait for the screen. swap: what the driver does, 1 waits, 0 doesn't, -1 waits unless the picture is late. sleeps: ms that the game
        # sleeps in every frame while its window has no focus, 0 while playing together. card, vendor, driver: as OpenGL
        # names them. A game at 60 on a screen of 144 Hz has held=2:..,3:.. in "frames". A replay leaves it out.
        # Then the ride in those ten seconds, which is calm at 0: eye: cm, the most that the way from the car to the camera changed from one frame to the next. look: the same for the
        # height that the camera looks at, above the car's. hops: frames in which no wheel carried, of those with all wheels over road. lost: % of the steps with all
        # wheels over road in which one carried nothing. A car that chatters on a smooth road has lost far above 0, and a camera that jerks has eye and look of several cm.
        # What held the camera, the most of each: moved: m that a wall, a tunnel or the ground kept the eye from where it wants to be. around: degrees that it went around the car along a wall.
        # down: degrees that it looked down, 9 with nothing in its way.
        # "hit": of the driven car. speed: what it lost or gained, m/s, and one up to the limit is harmless. at, way: seen from the car, x ahead. wide, high: of what was hit, m.
        # "wheels": of a car that has come to lie on its side, roof or nose (why=lies), or one of whose wheels is drawn beside its arch (why=beside), once each time. car: own, player or thing, and its number
        # (of a thing among all things, as the cars of the traffic are). up: how far its top points up, 1 to -1. Then each wheel, front left, front right, rear left, rear right: where its middle
        # is drawn / where its arch is after the bend, both seen from the body, x ahead, y left, z up, m, or "off". beside: the most that one is away from where its arch takes it. A replay leaves it out.
        # "bent": the car is drawn with its damage. hits: how many are in it. after: ms since the first of them. waited: for the shape of earlier hits, prepared: for what the car needs to bend.
        # "rainskin": what the rain hits of the bent car was ready, and how many ms that took. The damage doesn't wait for it.
        # "slow": the steps right before it were in a frame of over 30 ms, and twice as long as usual. ms: of it, usual: of the frames before. parts: ms of each part of 1 or more, the longest
        # first; "present" also waits for the graphics card and the screen, and "between" is the time until the next frame. The first draw of a kind of thing, as of "shards", waits for the driver
        # to compile its shader. jit, methods: ms that .NET compiled on the thread that draws, and how many methods. jitbeside, methodsbeside: on all others. pause: ms of the garbage collector.
        # gc: how often it ran in that frame, for the generations 0/1/2 as in "frames".
        # cpu: ms of all threads of the game together. Much less than ms: it waited, for the card, the driver or other programs. beside: what its other threads made at that time.
        # A replay leaves these four out, too.
        # "jump": the car was put somewhere else under the dark cover, and the picture is back. to: the town, or - in open land. seconds: from the click on. Then its parts, each as
        # seconds/frames/ms that the jump itself worked in them: town, lanes: the road there is looked for. ground: the ground and the roads of the traffic there are made. fade: the cover
        # closes. shown: the first frames there. work: only where one thread does everything, as in a browser: the ms of all steps by what they made. A replay leaves it out.
        # "gamepad": one was plugged in or found at the start: its name and id as SDL gives them, and kind: whose names the hints give its buttons, Xbox or Nintendo (PadNames.cs).
        # "gamepad plugged", "gamepad gone": at: its place, 0 to 3. used: the game plays with the first one only. "gamepad first": the first thing that came from it. "gamepad silent": nothing came for
        # so many seconds, so the fault is before the game (the pad, its cable or the system), or nobody touched it. "gamepad ignored": something came, and the game didn't take it, with why (PadWatch.cs).
        # "gamepad button reported": on a Nintendo pad, the first time that MonoGame said A, B, X or Y went down. If that is not the letter printed on the button that was pressed,
        # SDL gives them by their place as on an Xbox pad, and the hints name the wrong ones. A replay leaves both out.
        # "crash": the last line when the game stopped with an error. All of the error is in out/crashes.
        # "host blocked": the port for hosting didn't open, when "Host a game" was chosen or at Start. "port holder": the program that has it, or why that is unknown. A replay leaves both out.
        # "search": what the list of "Join a game" asked, in which networks, and what came back. found: a game, with why it can't be joined. nothing: no game after some seconds. ends: how much was asked and answered.
        # At the host, "search answered", "search ignored", "join let in", "join refused": who asked, once each. home: whether that address is in the home network, whose "networks" the host has listed before.
        # "join asks", "join failed", "online over": a try to join, how the game was chosen, and why it is over. A replay leaves all of these out, and there are no names in them.
        # "online over" of a game that was joined: why: left (the player chose to), Lost (nothing came for 8 s), Closed (the host said so). channel: what the channel of a game over the internet
        # says then, "open" or why it ended. heard: s since the last packet of the host. "rtc channel ended": the channel said that it is over, before the game noticed. "joined ... follows= before=":
        # why the game before this one ended, and how many s ago. At the host "wire closed" has by=channel (the library said so: the other end closed it, or the connection failed) or by=silence,
        # heard: s since the last packet through it, lasted: s since it was added.
        # "traffic silent": at a guest, so many cars of the traffic within 900 m went in one step because nothing was heard of them for 2.5 s, though the host never said that they are gone: the host stood still, or its packets didn't come. heard: s since the last news, nearest: m to the closest of them, delay: ms to the host.
        # "rtc": a game through WebRTC channels (CityRtc.cs). At the host "offer read", "wire added", "answer written", "wire opens", and "wire closed" with why: the channel of one guest, whose made-up address
        # (240.0.0.1 and up) "join let in" names too. At whoever joins "join begins", "offer written", "answer read", "channel open", and "join failed by=rtc" with the step that didn't come. "joined" says the wire: rtc or udp.
        # "signal": meeting by the host's code through the signaling file (Online/Meeting.cs). At the host "room open", "room not open" or "room not heard" with why, then for each offer, by its number,
        # "offer taken" ("offer waits": as many channels as players are there), "answer made", "answer sent", and "channel open" or "channel failed". At whoever joins, for each of two tries, "join begins" ("join waits": the signaling has three joiners without an answer, and is asked again),
        # "offer made", "offer given", "answer heard", "channel open", or "try failed" with the step and why, and "join failed by=signal" at the end. addresses: how many of each kind the offer or answer names,
        # host (in its network), srflx (in the internet, told by the STUN server); whole=no: they took longer than 5 s. pair: the kinds that the channel goes through, here/there; prflx is one that the
        # other end only saw when it was called. No address, code, secret or ticket is written. "find": looking for the game of a typed code at home first, "not this one" for each game there that has another.
        # "pushes": the car of another player, by its number, began to push the loose things of this computer, which lie a little differently on each. thing: the first one, by its number among
        # all things, kind: what it is, at: where it lay, x, y in the world, height. Once more after ten seconds without. A replay leaves it out.
        # "world": what it is made of after the start and after H, as three numbers: text (the files of the city, the cars and the weather), land (the ravines and roads as read or made then), code (what builds the
        # world). Whoever joins needs the same three. "differs" at a search, a join or "online other world" names those that are not, with the numbers here and there.
        # A line with ~ is the plane after the step with that number. nose, turn: the keys held, 1 up and left. pad: the same of the gamepad. stick: what came to the easy flying of it (climb, turn, power, slow). most: the bank
        # that it may have now, asks: the one it goes for, radians, left above 0. clear: m from the wheels to the ground. So a bank that goes back says whether the key was let go or the easy flying did it.
        # "plane eye": the eye went more than 0.3 m against the plane in one frame, at most 5 lines a second. from, to: the eye from the plane. Then what the camera goes by, in the frame before > in this one:
        # heading: of the plane as the camera got it. yaw: where the camera looks. swing: the look around. above: m that it aims over the plane. share: of its distance. lift: m by the ground. The one that changed is the cause.
        # by: what decides how steep the plane climbs: stick, holds (the height, stick at rest), gas (takes off by itself), rolls, slow (no steeper at this speed), skips (back onto its wheels after a landing), or ground (it sinks softer right above it).
        # wants: that climb, radians. floor: the least that the ground allows; "by=ground" is the step in which it is more than the rest asked for. "plane help": by changed, at most 5 lines a second.
        # A line with ! is something else that changed the car, before the step with that number: "placed" somewhere (height: of the ground there, if not 0), H, or the text files it
        # runs on from there. A file begins with "> " and its name, and each of its lines with "| ".

        """;
    const string Names = "yyyy-MM-dd_HH-mm-ss-fff";
    static readonly TimeSpan Kept = TimeSpan.FromMinutes(10);

    readonly record struct Line(SessionStep Step, string? Text);
    readonly FileStream _file;
    readonly Thread _writer;
    readonly AutoResetEvent _ending = new(false);
    List<Line> _new = new(4096), _writing = new(4096);          // half a minute of driving, so that they never grow
    readonly Dictionary<string, string> _texts = new();
    volatile bool _ended;
    int _steps;

    /// <summary>What the driver does in the steps to come.</summary>
    public DriverInput Input;
    public string Path { get; }
    public static string Folder => System.IO.Path.Combine(CityFiles.Root, "out", "sessions");

    public SessionLog(string folder)
    {
        Directory.CreateDirectory(folder);
        CleanUp(folder, DateTime.UtcNow);
        var now = DateTime.Now;
        for (; ; now = now.AddMilliseconds(1))
        {
            Path = System.IO.Path.Combine(folder, now.ToString(Names, CultureInfo.InvariantCulture) + ".txt");
            try { _file = new FileStream(Path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete, 1 << 16); break; }
            catch (IOException) when (File.Exists(Path)) { }             // another game began in the same millisecond
        }
        Add(new(default, Intro + $"start={now.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture)} commit={Commit}\n"));
        _writer = new Thread(WriteAll) { IsBackground = true, Name = "session log" };
        _writer.Start();
    }

    /// <summary>The one that was built: the SDK puts it behind the version.</summary>
    public static string Commit { get; } = typeof(SessionLog).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+') is [_, var commit] ? commit : "unknown";

    /// <summary>All recordings of a folder, the last written one first.</summary>
    public static FileInfo[] All(string folder) => !Directory.Exists(folder) ? [] : new DirectoryInfo(folder).GetFiles("*.txt")
        .Where(f => DateTime.TryParseExact(System.IO.Path.GetFileNameWithoutExtension(f.Name), Names, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        .OrderByDescending(f => f.LastWriteTimeUtc).ToArray();

    /// <summary>Deletes the recordings that nobody wrote to for ten minutes, except the last one, those that a running game still has open, and those of a game that crashed: a player is asked to send them.</summary>
    public static void CleanUp(string folder, DateTime now)
    {
        foreach (var f in All(folder).Skip(1).Where(f => now - f.LastWriteTimeUtc > Kept && !EndsWithCrash(f)))
            try
            {
                using (f.Open(FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }          // fails while a game has it open
                f.Delete();
            }
            catch (IOException) { }
    }

    /// <summary>Whether its last line is the one of Crashed.</summary>
    static bool EndsWithCrash(FileInfo recording)
    {
        try
        {
            using var file = recording.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var end = new byte[Math.Min(file.Length, 16384)];
            file.Seek(-end.Length, SeekOrigin.End);
            file.ReadExactly(end);
            return Encoding.UTF8.GetString(end).TrimEnd('\n').Split('\n')[^1].Contains(" ! crash ");
        }
        catch (IOException) { return false; }
    }

    public void Step(Car car) => Add(new(SessionStep.Of(++_steps, Input, car), null));

    /// <summary>The same as in another recording.</summary>
    public void Take(Session.Event e)
    {
        if (e.Files.Count > 0) Uses(e.Kind, e.Files);
        else Note(e.Text.Split(" clock=")[0]);
    }

    /// <summary>The plane after the step that comes next: the car that it carries along writes its own after it.</summary>
    public void Flies(in PlanePhysics.PlaneKeys keys, in PlanePhysics.Stick stick, in PlanePhysics.EasyPilot pilot, PlanePhysics.Airplane plane)
    {
        var s = plane.Latest;
        Add(new(default, string.Create(CultureInfo.InvariantCulture, $"{_steps + 1} ~ nose={keys.Nose} turn={keys.Turn} pad={keys.Pad.Climb},{keys.Pad.Turn} stick={stick.Climb},{stick.Turn},{stick.Power},{stick.Slow} bank={s.BankLeft:F3} asks={pilot.Asks:F3} most={pilot.Most:F3} starts={pilot.Starts:F2} up={s.NoseUp:F3} heading={s.Heading:F3} height={s.Height:F2} clear={PlanePhysics.EasyPilot.Clear(plane, plane.Below):F2} air={plane.Air.Speed:F2} climbs={s.Velocity.Z:F2} lever={pilot.Lever:F2} by={pilot.By} wants={pilot.Climbs:F3} floor={pilot.Floor:F3}\n")));
    }

    /// <summary>Something other than driving, which comes before the next step.</summary>
    public void Note(string text) => Add(new(default, $"{_steps + 1} ! {text} clock={DateTime.Now:HH:mm:ss}\n"));

    public void Placed(string by, Vector2 position, float heading, float height = 0) => Note(PlacedText(by, position, heading, height));
    public static string PlacedText(string by, Vector2 position, float heading, float height) => string.Create(CultureInfo.InvariantCulture, $"placed by={by} at={position.X},{position.Y} heading={heading}{(height == 0 ? "" : $" height={height}")}");

    public static string PushesText(int player, Movables things, int thing)
    {
        var at = things.Place(thing, default).At;
        return string.Create(CultureInfo.InvariantCulture, $"pushes player={player} thing={thing} kind={things.Kind(thing).Name} at={at.X:0.0},{at.Y:0.0},{at.Z:0.0}");
    }

    public void Blows(Vector2 wind) => Note(WindText(wind));
    public static string WindText(Vector2 wind) => string.Create(CultureInfo.InvariantCulture, $"wind blows={wind.X},{wind.Y}");

    /// <summary>m that something may be below the ground before that is written down: more than a hard landing presses a car into it.</summary>
    public const float Sunk = 1;

    /// <summary>
    /// The line for something that is shown below the ground, or null when it is not. x, y: in the world. ground: the world counted from Car.Near of that place, null
    /// where this computer has none. Then it is written down when it is lower than it began, since nothing says how much too low.
    /// </summary>
    public static string? BelowText(string what, int number, double x, double y, float height, CarPhysics.IWorld? ground, float began, string more = "")
    {
        var near = CarPhysics.Car.Near(new((float)x, (float)y));
        float? under = ground?.GroundAt(new((float)(x - near.X), (float)(y - near.Y)), height + Sunk + .5f).Height;
        if (height > (under ?? began) - Sunk) return null;
        return string.Create(CultureInfo.InvariantCulture, $"below {what}={number} at={x:F1},{y:F1},{height:F2} ground={(under is { } g ? g.ToString("F2", CultureInfo.InvariantCulture) : "none")}{more}");
    }

    /// <summary>What is in the tank of the car now, in as many digits as it takes to go on exactly from there.</summary>
    public static string GasText(double liters) => string.Create(CultureInfo.InvariantCulture, $"gas liters={liters}");

    /// <summary>The text files that the car or the city is made of from now on. Nothing is written when they are the same as before.</summary>
    public void Uses(string what, IEnumerable<(string Name, string Text)> files)
    {
        var text = string.Concat(files.Select(f => $"> {f.Name}\n" + string.Concat(f.Text.Split('\n').Select(l => $"| {l}\n"))));
        if (_texts.GetValueOrDefault(what) == text) return;
        _texts[what] = text;
        Note(what);
        Add(new(default, text));
    }

    /// <summary>The driven car was hit. at: on the car, x ahead.</summary>
    public void Hit(string car, in Hit hit) => Note(string.Create(CultureInfo.InvariantCulture, $"hit car={car} speed={hit.Speed:0.0} at={hit.At.X:0.00},{hit.At.Y:0.00},{hit.At.Z:0.00} way={hit.Way.X:0.00},{hit.Way.Y:0.00},{hit.Way.Z:0.00} wide={hit.Wide:0.00} high={hit.High:0.00}{(hit.Slides != null ? " fell=yes" : "")} harmless={(hit.Speed > hit.Harmless ? "no" : "yes")} limit={hit.Harmless}"));

    /// <summary>The bent car is in the picture. All in milliseconds.</summary>
    public void Bent(string car, int hits, double after, double waited, double prepared, double bending, double model) =>
        Note(string.Create(CultureInfo.InvariantCulture, $"bent car={car} hits={hits} after={after:0} waited={waited:0} prepared={prepared:0} bending={bending:0} model={model:0}"));

    public void Skinned(string car, double took) => Note(string.Create(CultureInfo.InvariantCulture, $"rainskin car={car} took={took:0}"));

    void Add(Line line)
    {
        if (_ended) return;
        lock (_ending) _new.Add(line);
    }

    void WriteAll()
    {
        var bytes = new byte[2048];
        try
        {
            for (bool last = false; !last;)
            {
                last = _ending.WaitOne(250);
                lock (_ending) (_new, _writing) = (_writing, _new);
                foreach (ref readonly var line in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_writing))
                    if (line.Text != null) _file.Write(Encoding.UTF8.GetBytes(line.Text));
                    else _file.Write(bytes, 0, line.Step.Write(bytes));
                _writing.Clear();
                _file.Flush();
            }
        }
        catch (IOException) { _ended = true; }                  // a full disk ends the recording, not the game
    }

    public void Dispose() => Close("end");

    /// <summary>The game stops with an error, see Crash.</summary>
    public void Crashed(string error) => Close("crash " + error);

    void Close(string last)
    {
        if (_ended) return;
        Note(last);
        _ended = true;
        _ending.Set();
        _writer.Join();
        _file.Dispose();
    }
}
