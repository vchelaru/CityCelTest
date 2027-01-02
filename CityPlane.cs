using CarPhysics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using PlanePhysics;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>
/// The plane that the player can choose with G, as another car. It flies by PlanePhysics. The car is carried along, unseen, see Car.Carried: so the land, the traffic, the weather and the map go by the plane without knowing of it.
/// A crash is never shown: PlaneAhead sees it coming, the picture is black before, and then the plane stands whole on the nearest place from which it can take off, see PlaneAgain. PLANE.md has what was decided.
/// </summary>
public sealed partial class CityGame
{
    const float BlackBefore = .03f;                          // s that the picture is black before a crash. When it gets dark: PlaneAhead.Darkens
    const float StaysBlack = .4f, PlaneComesBack = .8f;      // s
    const float MostWind = 8;                                // m/s that the plane feels: in a storm it would be blown away where it stands
    const float Highest = 4000;                              // m, above the sea. Other computers refuse what is over 5000, see Online.Pose
    const float PlaneDistance = 13.5f, PlaneHigh = 3.4f;     // m of the camera behind it, and above its wheels
    const float Idles = 9, Turns = 30;                       // radians per second of the propeller as it is drawn: a real one only flickers

    sealed class Flight(Airplane plane)
    {
        public readonly Airplane Plane = plane;
        public readonly PlaneAhead Ahead = new(plane.Values);
        public EasyPilot Pilot;
        public PlaneKeys Keys;
        public Stick Stick;                                             // what they came to in the last step
        public (Flat Position, float Heading, float Height) Home;       // where the plane stood last, in the world: there it stands again after a crash when no place is found
        public (Flat Position, float Heading, float Height) CarLeft;    // where the player left the car
        public long Steps;
        public int Helps;                                               // lines "plane help" since the last line "plane at"
        public int Jumps;                                               // lines "plane eye" since the last line "plane at"
        public (float Heading, float Yaw, float Swing, float Above, float Share, float Lift) Saw;   // what the camera went by in the frame before
        public float Pushed;                                            // m that something solid wanted to move it in a step, the most since the last line of the recording
        public float Prop, PropBefore;
        public float Darkens;                                           // how much darker it gets in a second, once a crash is coming
        public float Black;                                             // s that it is black already
        public bool Gone;                                               // nobody sees it: between the crash and the new start
        public IEnumerator<bool>? Again;                                // looks for the place where it stands again, see AfterCrash
        public ((Flat Position, float Heading, float Height) Spot, string Said) Next;      // in the world: what it found, and its line in the recording
        public double Took;                                             // ms of work for it, and in how many frames
        public int Frames;
        public string Did = "";                                     // what was done by which second of black, for the recording
        public Flat? Over;                                              // in the world: where it looks now, if that is far from the crash. The land is made there
    }
    Flight? _flight;
    float _planeDark;                                                   // 0 to 1, as _dark
    readonly Dictionary<int, PlaneLook> _planeLooks = [];               // that are in the scene, by player. Own: the one of this computer
    const int Own = -1;
    Scene? _planeIn;                                                    // the scene that they are in
    CelModel[]? _planeModels;
    Palette? _planePalette;

    /// <summary>The player is in the plane.</summary>
    internal bool Flies => _flight != null;
    internal bool Searches => _planeSearch != null;
    internal Airplane? Plane => _flight?.Plane;
    /// <summary>For tests: how dark it is for a crash, and whether one is coming.</summary>
    internal (float Dark, bool Coming, string? What) PlaneFades => (_planeDark, _flight?.Darkens > 0, _flight?.Ahead.What);
    /// <summary>For tests: ms and frames that the search for its place took, m free ahead of it, and m from the car.</summary>
    internal (double Took, int Frames, float Free, float Away) PlaneFound;
    PlaneState PlaneNow => _flight!.Plane.At(_car.Share);
    /// <summary>m above the sea, of the wheels, for the dial: in level flight it stays, whatever the land below does.</summary>
    internal float PlaneOverSea => _flight is { } f ? PlaneNow.Height - f.Plane.Stands : 0;
    /// <summary>m above the ground, of the wheels.</summary>
    internal float PlaneHeight => _flight is { } f ? Math.Max(PlaneNow.Height - f.Plane.Stands - f.Plane.Below.Height, 0) : 0;

    // ------------------------------------------------------------ changing
    /// <summary>The plane was chosen, see CarChoice.cs.</summary>
    void ToPlane()
    {
        if (_flight != null) return;
        if (EventOff(Online.Held.Car)) return;
        if (_story.Playing != null) { Notify("First finish this quest, or leave it with Esc", "plane quest"); return; }
        if (_planeSearch != null) return;
        _planeSearch = PlaceForPlane().GetEnumerator();                 // see StepPlane
    }

    IEnumerator<object?>? _planeSearch;
    const double SearchesEach = 6;                                      // ms in a frame

    /// <summary>Looks for a place in the next frames, some ms in each, and then the player is in the plane.</summary>
    IEnumerable<object?> PlaceForPlane()
    {
        var (s, origin, near, scene) = (_car.Latest, _origin, _near, _scene);
        var began = _car.Latest.InWorld;
        double took = 0;
        int frames = 0;
        (Flat Position, float Heading, float Height)? spot = null;
        using (var search = PlaneSpot.Search(near, _car.Things, origin, s.Position, s.Heading, s.Height, PlaneValues.Cessna172, OtherPlaces()).GetEnumerator())
            for (bool more = true; more;)
            {
                long from = System.Diagnostics.Stopwatch.GetTimestamp();
                while ((more = search.MoveNext()) && System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds < SearchesEach) spot = search.Current;
                if (more) spot = search.Current;
                took += System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds;
                frames++;
                yield return null;
                // another place, a quest or an event since: the player can press again
                if (_scene != scene || _jump != null || Flat.Distance(began, _car.Latest.InWorld) > 100 || _story.Playing != null || InEvent) yield break;
            }
        if (spot is not { } found)
        {
            Notify("No room for the plane here", "plane no room");
            yield break;
        }
        var left = _car.Latest;
        ShowCars(false);
        // a hit that isn't shown yet is the car's: what falls off lies beside it and not below the plane
        Finish();
        if (_hits.Count > 0) { Dress(); Finish(); }
        _flight = new(new(PlaneValues.Cessna172, _car.World)) { CarLeft = (left.InWorld, left.Heading, left.Height) };
        StandPlane((found.Position + (origin - _origin), found.Heading, found.Height));
        _car.Carried = Carry;
        PlaneLookOf(Own);
        _dashboard.Build(_car.Values, true);
        float away = Flat.Distance(left.InWorld, _flight.Home.Position);
        if (away > 100) Notify($"The plane stands {away:0} m from your car");
        PlaneFound = (took, frames, PlaneSpot.Free(_near, _flight.Home.Position - _origin, found.Heading, found.Height), away);
        Session?.Note(FormattableString.Invariant($"plane on took={took:F0} frames={frames} at={left.InWorld.X:F1},{left.InWorld.Y:F1} stands={_flight.Home.Position.X:F1},{_flight.Home.Position.Y:F1} heading={found.Heading:F2} free={PlaneFound.Free:F0}"));
    }

    /// <summary>Puts it on its wheels at a place that counts from _origin.</summary>
    void StandPlane((Flat Position, float Heading, float Height) spot)
    {
        var f = _flight!;
        f.Plane.World = _car.World;
        f.Plane.Place(spot.Position, spot.Heading, spot.Height, _origin);
        (f.Pilot, f.Keys, f.Stick, f.Darkens, f.Black, f.Gone) = (default, default, default, 0, 0, false);
        (f.Again, f.Over, f.Took, f.Frames, f.Did) = (null, null, 0, 0, "");         // the engine is off
        f.Home = (f.Plane.Latest.InWorld, spot.Heading, spot.Height);
        _put++;
        _effects.Clear();
        var p = f.Plane.Latest;
        float low = p.Height - f.Plane.Stands;
        _rise.Place(low, 0);
        _lookYaw = spot.Heading;
        // not by Orbit: the car comes here only with the next step, and a mountain where it still is would lift the eye as high
        _planeCamera.Turn(_near, spot.Position, low, default, -new Flat(MathF.Cos(spot.Heading), MathF.Sin(spot.Heading)), PlaneDistance, PlaneHigh, 0, float.PositiveInfinity);
        _ride.Placed();
        _rays.Jump();
    }

    /// <summary>to: which car. On the ground it stands where the plane was. In the air, it is where the player left the one before.</summary>
    void ToCar(int to)
    {
        if (_planeDark > 0) return;                                     // a crash comes: the plane stands again first
        var f = _flight!;
        bool lands = PlaneHeight < 2;
        var s = f.Plane.Latest;
        Session?.Note(FormattableString.Invariant($"plane off at={s.InWorld.X:F1},{s.InWorld.Y:F1} height={PlaneHeight:F1} speed={s.Velocity.Length():F1}"));
        if (lands)
        {
            LeavePlane();
            var spot = CarSwap.Spot(_car, _cars[to].Values);
            if (to != _driven) TakeNoted(to);
            var (at, heading) = spot is { } free ? (free.Position, free.Heading) : LaneSpots.Nearest(Region, _world, _car.Values, s.InWorld);
            Put(at, heading, "plane", spot?.Height);
        }
        else BeginJump(ToLeftCar(f.CarLeft, to));
    }

    /// <summary>Under the dark cover of a jump: the land there may have to be made again. Something else may stand there by now.</summary>
    IEnumerable<(Flat Position, float Heading, float? Height)?> ToLeftCar((Flat Position, float Heading, float Height) left, int to)
    {
        while (!Comes(left.Position) || to != _driven && Cover < 1) yield return null;
        if (to != _driven) TakeNoted(to);                               // nobody sees the plane change its dials
        var there = new Car(_car.Values, _car.World, _car.Handling) { Things = _car.Things };
        there.Place(left.Position, left.Heading, left.Height);
        if (CarSwap.Spot(there, _car.Values) is { } spot) yield return (spot.Position, spot.Heading, spot.Height);
        else
        {
            var (at, heading) = LaneSpots.Nearest(RegionAt(left.Position), _world, _car.Values, left.Position);
            yield return (at, heading, null);
        }
    }

    /// <summary>The car is a car again, wherever it is put next.</summary>
    void LeavePlane()
    {
        if (_flight == null) return;
        (_flight, _planeDark, _car.Carried) = (null, 0, null);
        PlaneGone(Own);
        _dashboard.Build(_car.Values);
    }

    // ------------------------------------------------------------ flying
    /// <summary>The keys and the gamepad: S W and the stick pulled or pushed for the nose. Arrow up and down: the engine.</summary>
    static void Hold(ref PlaneKeys held, float lever, KeyboardState keys, KeyboardState last, GamePadState pad, float deadZone)
    {
        float Axis(Keys plus, Keys minus) => (keys.IsKeyDown(plus) ? 1 : 0) - (keys.IsKeyDown(minus) ? 1 : 0);
        float Stick(float v) => MathF.Abs(v) <= deadZone ? 0 : MathF.Sign(v) * (MathF.Abs(v) - deadZone) / (1 - deadZone);
        float Trigger(float v) => v < .05f ? 0 : v;
        if (keys.IsKeyDown(Keys.Up) && last.IsKeyUp(Keys.Up)) held.More();
        if (keys.IsKeyDown(Keys.Down) && last.IsKeyUp(Keys.Down)) held.Less(lever);
        held.Brakes = keys.IsKeyDown(Keys.Down);
        (held.Nose, held.Turn) = (Axis(Keys.S, Keys.W), Axis(Keys.A, Keys.D));
        held.Pad = new(-Stick(pad.ThumbSticks.Left.Y), -Stick(pad.ThumbSticks.Left.X), Trigger(pad.Triggers.Right), Trigger(pad.Triggers.Left));
    }

    /// <summary>Radians per second of the propeller as it is drawn. Without gas it stands, which the others see too: they are told the throttle.</summary>
    static float PropTurns(float throttle) => Idles * Math.Clamp(throttle * 10, 0, 1) + Turns * Math.Clamp(throttle, 0, 1);

    /// <summary>One step of the plane, in place of one of the car.</summary>
    Car.Carriage Carry(float dt)
    {
        var f = _flight!;
        var plane = f.Plane;
        if (plane.World != _car.World) plane.World = _car.World;
        if (!f.Gone)
        {
            plane.Wind = _car.Wind.Length() is var blows && blows > MostWind ? _car.Wind * (MostWind / blows) : _car.Wind;
            f.Stick = f.Keys.Next(plane.Rolls, plane.Latest.Velocity.Length(), f.Pilot.Lever, dt);
            var near = plane.World.From(plane.Latest.Origin);
            Func<PlaneState, bool>? meets = _car.Things is { } things && PlaneHeight < 12 ? s => s.Velocity.Length() > PlaneAhead.Hard && PlaneSpot.Meets(things, s, plane.Values) : null;
            if (f.Darkens == 0 && f.Steps % 4 == 0 && f.Ahead.Crash(plane, f.Pilot, f.Stick, near, meets) is { } comes) Crash(comes.Left, "ahead", comes);
            var ground = plane.Below;
            if (plane.Latest.Height > Highest) f.Stick = f.Stick with { Climb = Math.Min(f.Stick.Climb, -.1f) };
            var (by, nose) = (f.Pilot.By, plane.Latest.NoseUp);
            plane.Next(f.Pilot.Fly(plane, f.Stick, ground, dt));
            f.Steps++;
            if (f.Pilot.By != by && by != null && f.Helps++ < EyeJumps)
                Session?.Note(FormattableString.Invariant($"plane help by={by}>{f.Pilot.By} wants={f.Pilot.Climbs:F3} floor={f.Pilot.Floor:F3} clear={EasyPilot.Clear(plane, ground):F1} speed={plane.Air.Speed:F1} nose={nose:F3}>{plane.Latest.NoseUp:F3} stick={f.Stick.Climb:F1},{f.Stick.Turn:F1},{f.Stick.Power:F1}"));
            Session?.Flies(f.Keys, f.Stick, f.Pilot, plane);
            // what it didn't see coming, as when the stick is thrown about right before a wall: black at once, so that the picture never has it
            float sinks = 0;
            foreach (var w in plane.Wheels) sinks = Math.Max(sinks, w.Sinks);
            near = plane.World.From(plane.Latest.Origin);
            var aside = Flat.Zero;
            if (Math.Max(f.Ahead.Hit(plane.Latest, near, out aside) ?? 0, sinks) > PlaneAhead.Hard || meets?.Invoke(plane.Latest) == true || plane.Latest.Up.Z < .2f)
            {
                if (_planeDark < 1) Session?.Note(FormattableString.Invariant($"plane crash unseen what={f.Ahead.What.Replace(' ', '_')} dark={_planeDark:F2} sinks={sinks:F1}"));
                (_planeDark, f.Gone, f.Darkens) = (1, true, 1);
            }
            plane.Aside(aside);
            f.Pushed = Math.Max(f.Pushed, aside.Length());
            if (f.Darkens > 0 && (_planeDark = Math.Min(_planeDark + f.Darkens * dt, 1)) == 1) f.Gone = true;
            var s = plane.Latest;
            if (s.Velocity.Length() < .5f && plane.Wheels[1].Load > 0 && plane.Wheels[2].Load > 0 && f.Darkens == 0) f.Home = (s.InWorld, s.Heading, ground.Height);
            (f.PropBefore, f.Prop) = (f.Prop, f.Prop + PropTurns(s.Throttle) * dt);
            if (f.Steps % 120 == 0)
                Session?.Note(FormattableString.Invariant($"plane at={s.InWorld.X:F1},{s.InWorld.Y:F1},{s.Height:F1} speed={plane.Air.Speed:F1} climbs={s.Velocity.Z:F1} bank={s.BankLeft:F2} nose={s.NoseUp:F2} engine={f.Keys.Engine?.ToString().ToLowerInvariant() ?? "none"} lever={f.Pilot.Lever:F2} stick={f.Stick.Climb:F1},{f.Stick.Turn:F1},{f.Stick.Power:F1},{f.Stick.Slow:F1} clear={EasyPilot.Clear(plane, ground):F1} by={f.Pilot.By} wants={f.Pilot.Climbs:F3} floor={f.Pilot.Floor:F3} camera={_planeCamera.Held} eye={EyeFromCar.X:F1},{EyeFromCar.Y:F1},{EyeFromCar.Z:F1} pushed={f.Pushed:F2}"));
            if (f.Steps % 120 == 0) (f.Pushed, f.Jumps, f.Helps) = (0, 0, 0);
        }
        var now = plane.Latest;
        return new(now.Position, now.Origin, now.Height - plane.Stands, now.Heading, f.Gone ? default : now.Velocity, f.Gone ? 0 : Flat3.Transform(now.Turning, now.Attitude).Z);
    }

    const float EyeJump = .3f;               // m in a frame, against the plane: more than its turning, the look around and a house in the way move the eye by
    const int EyeJumps = 5;                  // lines of it in a second at most

    /// <summary>Writes into the recording when the eye jumped against the plane, with all that the camera goes by, in the frame before > in this one: the plane's heading as the camera got it, where the camera
    /// looks (yaw), the look around (swing), how far above the plane it aims, its share of the distance and what the ground lifts it by. The one that changed with it is the cause.</summary>
    void PlaneEye(Flight f, Flat3? was, Flat3 seen, float heading)
    {
        var now = (heading, _lookYaw, _swing.Angle, _rise.Z - _car.State.Height, _planeCamera.Share, _planeCamera.Lift);
        var old = f.Saw;
        f.Saw = now;
        if (was is not { } w || Flat3.Distance(w, seen) is not (> EyeJump and var by) || f.Jumps++ >= EyeJumps) return;
        Session?.Note(FormattableString.Invariant($"plane eye jumped={by:F2} from={w.X:F1},{w.Y:F1},{w.Z:F1} to={seen.X:F1},{seen.Y:F1},{seen.Z:F1} camera={_planeCamera.Held} heading={old.Heading:F3}>{heading:F3} yaw={old.Yaw:F3}>{_lookYaw:F3} swing={old.Swing:F3}>{_swing.Angle:F3} above={old.Above:F2}>{now.Item4:F2} share={old.Share:F2}>{_planeCamera.Share:F2} lift={old.Lift:F2}>{_planeCamera.Lift:F2} stick={f.Stick.Climb:F1},{f.Stick.Turn:F1} bank={f.Plane.Latest.BankLeft:F2}"));
    }

    internal void Crash(float left, string how, PlaneAhead.Coming? comes = null)
    {
        _flight!.Darkens = 1 / Math.Max(left - BlackBefore, (float)Airplane.Step);
        var s = _flight.Plane.Latest;
        Session?.Note(FormattableString.Invariant($"plane crash {how} what={_flight.Ahead.What.Replace(' ', '_')} in={left:F2} at={s.InWorld.X:F1},{s.InWorld.Y:F1},{s.Height:F1} speed={s.Velocity.Length():F1}")
            + (comes is { } c ? FormattableString.Invariant($" far={c.Far:F1} stick={c.Stick.Climb:F2},{c.Stick.Turn:F2} bank={s.BankLeft:F2} best={c.Best} gains={c.Gains:F2} short={c.Short:F1}") : ""));
    }

    /// <summary>In every frame: the black after a crash, and the picture that comes back.</summary>
    void StepPlane(float seconds)
    {
        if (_planeSearch?.MoveNext() == false) _planeSearch = null;
        if (_flight is not { } f)  { _planeDark = 0; return; }
        float step = Math.Min(seconds, 1 / 15f);
        if (!f.Gone)
        {
            if (f.Darkens == 0 && _planeDark > 0) _planeDark = Math.Max(_planeDark - step / PlaneComesBack, 0);
            return;
        }
        f.Black += step;
        f.Again ??= AfterCrash(f).GetEnumerator();
        // nobody sees these frames, but the others in a game together wait for them
        long from = System.Diagnostics.Stopwatch.GetTimestamp();
        bool more;
        while ((more = f.Again.MoveNext()) && !f.Again.Current && System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds < SearchesEach) { }
        f.Took += System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds;
        f.Frames++;
        if (more || f.Black < StaysBlack) return;
        var (spot, said) = f.Next;
        f.Over = null;
        PlaneStoodAgain = FormattableString.Invariant($"{said} took={f.Took:F0} frames={f.Frames} black={f.Black:F1}{(f.Did == "" ? "" : " done=" + f.Did[1..])}");
        StandPlane((spot.Position - _origin, spot.Heading, spot.Height));
        Session?.Note("plane again " + PlaneStoodAgain);
    }

    /// <summary>For tests: the line of the recording about the last place after a crash.</summary>
    internal string? PlaneStoodAgain;
    const int Elsewhere = 4;                                            // places of each kind around which it looks when there is none near the crash
    const float AroundField = 200;                                     // m
    const float SearchesMost = 5;                                       // s of black after which it begins with no other place, and goes back to where it stood last

    /// <summary>Looks for the place after a crash, in short steps, and leaves it in Next. True: no more in this frame, the land is being made.
    /// Around the crash first. Then around the closest land that is level by its plan, then around the closest roads. At last where the plane stood before.</summary>
    IEnumerable<bool> AfterCrash(Flight f)
    {
        var s = f.Plane.Latest;
        var crash = s.InWorld;
        bool Land(Flat origin, Flat p) => _source.Regions.Any(r => r.Land.Grow(-12).Contains((double)p.X + origin.X, (double)p.Y + origin.Y));
        IEnumerable<PlaneAgain.Place?> Around(Flat origin, Flat at) =>
            PlaneAgain.Search(_car.World, _car.Things, origin, at, s.Heading, f.Plane.Values, f.Plane.Wind, [.. OtherPlaces().Select(o => o + (_origin - origin))], p => Land(origin, p));
        void Did(string what) => f.Did += FormattableString.Invariant($",{what.Replace(' ', '_')}:{f.Black:F1}");
        bool Take(PlaneAgain.Place? found, Flat origin, string step)
        {
            if (found is not { } p) return false;
            var at = origin + p.Position;
            f.Next = ((at, p.Heading, p.Height), FormattableString.Invariant($"crash={crash.X:F1},{crash.Y:F1} at={at.X:F1},{at.Y:F1} away={Flat.Distance(crash, at):F0} free={p.Free:F0} step={step}{p.Step}{(p.Road ? " road" : "")}"));
            return true;
        }
        // where it isn't there yet the land looks level and empty
        while (!_surroundings!.Comes(new(crash, 0))) yield return true;
        foreach (var place in Around(s.Origin, s.Position))
        {
            if (Take(place, s.Origin, "")) yield break;
            yield return false;
        }
        Did("near");
        foreach (string kind in new[] { "field", "road" })
        {
            var looked = new List<Flat> { crash };
            foreach (var places in kind == "field" ? LevelLand(f, crash, s.Heading) : Spots(crash).Select(found => found == null ? null : Array.ConvertAll([.. found.OrderBy(p => p.Far)], p => p.Spot.Position)))
            {
                if (f.Black > SearchesMost) break;
                if (places == null) { yield return true; continue; }
                Did($"{kind}s {places.Length}");
                foreach (var there in places)
                {
                    if (looked.Count > Elsewhere || f.Black > SearchesMost) break;
                    if (kind == "road" && looked.Any(l => Flat.Distance(l, there) < PlaneAgain.Reach * .8f)) continue;
                    looked.Add(there);
                    f.Over = there;
                    while (!_surroundings!.Comes(new(there, 0))) yield return true;
                    Did("land");
                    var origin = CarPhysics.Car.Near(there);
                    foreach (var place in Around(origin, there - origin))
                    {
                        if (Take(place, origin, FormattableString.Invariant($"{kind}{looked.Count - 1}-"))) yield break;
                        yield return false;
                    }
                    Did($"{kind}{looked.Count - 1}");
                }
            }
        }
        var (at, heading, height) = f.Home;
        f.Over = at;
        while (!_surroundings!.Comes(new(at, 0))) yield return true;
        var from = CarPhysics.Car.Near(at);
        var stands = PlaneSpot.Find(_car.World.From(from), _car.Things, from, at - from, heading, height, f.Plane.Values, [.. OtherPlaces().Select(o => o + (_origin - from))]) ?? (at - from, heading, height);
        var back = from + stands.Position;
        f.Next = ((back, stands.Heading, stands.Height), FormattableString.Invariant($"crash={crash.X:F1},{crash.Y:F1} at={back.X:F1},{back.Y:F1} away={Flat.Distance(crash, back):F0} free={PlaneSpot.Free(_car.World.From(from), stands.Position, stands.Heading, stands.Height):F0} step=back"));
    }

    /// <summary>The closest place out of reach, by the plan of the land and then by its ground and trees alone, without what is drawn there. Beside the game: getting all of the land somewhere takes 2 s, so it is done once for a place that is good.
    /// None where the world has no such plan.</summary>
    IEnumerable<Flat[]?> LevelLand(Flight f, Flat crash, float heading)
    {
        if (_around.Regions.Select(r => r.Built).MinBy(r => Surroundings.Distance(r.Region.Land.Bounds, crash)) is not { Tiles.Look.Ground: { } land } built) yield break;
        float? At(Flat p)
        {
            if (!land.Bounds.Grow(-PlaneAgain.Run).Contains(p.X, p.Y) || land.InTown(p.X, p.Y)) return null;
            var shape = land.Natural(p.X, p.Y);
            return shape.Water > shape.Z ? null : (float)shape.Z;
        }
        var wind = f.Plane.Wind;
        var kinds = new float[LandLook.Values];
        bool Open(Flat p)
        {
            foreach (var _ in built.Tiles.Look.Lie(p.X, p.Y, 1, 1, 1, kinds)) { }
            return kinds[LandLook.Woods] + LandLook.Loose < -.25f;                 // see LandTrees.Grows
        }
        IEnumerable<Flat[]?> Steps()
        {
            foreach (var fields in PlaneAgain.Fields(At, crash, Open))
            {
                yield return null;
                if (fields != null) f.Did += FormattableString.Invariant($",fields_{fields.Length}:{f.Black:F1}");
                foreach (var there in fields ?? [])
                {
                    if (f.Black > SearchesMost) break;
                    var origin = CarPhysics.Car.Near(there);
                    var world = new World(WorldArea.LandAround(built, there, Surroundings.Solid));
                    world.Make([.. from x in new[] { -1, 0, 1 } from y in new[] { -1, 0, 1 } select there + new Flat(x, y) * PlaneAgain.Looks]);
                    f.Did += FormattableString.Invariant($",ground:{f.Black:F1}");
                    foreach (var place in PlaneAgain.Search(world, null, origin, there - origin, heading, f.Plane.Values, wind, null, p => At(origin + p) != null, AroundField))
                    {
                        if (place is { } p) { yield return [origin + p.Position]; yield break; }
                        yield return null;
                    }
                }
            }
            yield return [];
        }
        var finds = CityGen.Beside.Do(Steps());
        while (!finds.IsCompleted) { CityGen.Beside.Step(); yield return null; }
        yield return finds.GetAwaiter().GetResult();
    }

    // ------------------------------------------------------------ what is seen
    CelModel[] PlaneModels()
    {
        if (_planeModels != null && _planePalette == _scene.Palette) return _planeModels;
        foreach (var m in _planeModels ?? []) m.Dispose();
        _planePalette = _scene.Palette;
        return _planeModels = Array.ConvertAll(CityFiles.Plane, m => new CelModel(work => work(GraphicsDevice), CityFiles.Model(m), _scene.Palette));
    }

    /// <summary>The plane of a player, in the scene from now on. Where nobody flies, nobody pays for it.</summary>
    PlaneLook PlaneLookOf(int player)
    {
        if (_planeIn != _scene) { _planeLooks.Clear(); _planeIn = _scene; }
        if (_planeLooks.TryGetValue(player, out var look)) return look;
        _planeLooks[player] = look = new(PlaneModels());
        _scene.Planes = [.. _planeLooks.Values.SelectMany(l => l.Batches)];
        Show(_around);
        return look;
    }

    void PlaneGone(int player)
    {
        if (_planeIn == _scene && _planeLooks.TryGetValue(player, out var look) && look.Seen) look.PutAway();
    }

    void FollowPlane()
    {
        if (_flight is not { } f) return;
        var look = PlaneLookOf(Own);
        if (f.Gone) { look.PutAway(); return; }
        var s = PlaneNow;
        look.Put(new(new(s.Position, s.Height), s.Attitude, s.Elevator, s.Aileron, s.Rudder, s.Flaps, float.Lerp(f.PropBefore, f.Prop, _car.Share)), PlanePaint(Me), _origin);
    }

    // ------------------------------------------------------------ playing together
    /// <summary>The number of the paint for what is red on the plane: that which tells the players from each other. The host's stays red.</summary>
    float PlanePaint(int player) => _party == null || player == 0 ? 0 : NumberOf(Paints[player]);

    /// <summary>What the others are told. A crash isn't for them either: the plane is gone for them before it is black here.</summary>
    Online.Pose PlaneTold()
    {
        var f = _flight!;
        var s = PlaneNow;
        return new((double)s.Origin.X + s.Position.X, (double)s.Origin.Y + s.Position.Y, s.Height - f.Plane.Stands, s.Heading, -s.NoseUp, -s.BankLeft, new(s.Elevator, s.Aileron), s.Velocity,
            Flat3.Transform(s.Turning, s.Attitude).Z, s.Rudder, s.Throttle, default, s.Flaps, false, _put) { Flies = true, Away = f.Gone || f.Darkens > 0 };
    }

    static readonly float PlaneStands = Airplane.StandsOn(PlaneValues.Cessna172);

    /// <summary>The plane of another player, where o.Now has it.</summary>
    void ShowPlaneOf(int number, Other o)
    {
        var p = o.Now;
        o.Prop = (o.Prop + PropTurns(p.Spin) * (float)Math.Clamp(_partyTime - o.PropAt, 0, .1)) % MathF.Tau;
        o.PropAt = _partyTime;
        var turn = System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitZ, p.Heading) * System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitY, p.Pitch) * System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitX, p.Roll);
        PlaneLookOf(number).Put(new(new((float)(p.X - _origin.X), (float)(p.Y - _origin.Y), p.Height + PlaneStands), turn, Math.Clamp(p.Stands.X, -1, 1), Math.Clamp(p.Stands.Y, -1, 1), Math.Clamp(p.WheelAngle, -1, 1), p.Held, o.Prop),
            PlanePaint(number), _origin);
    }

    /// <summary>Where the others are, counted from _origin: the plane stands beside none of them.</summary>
    Flat[] OtherPlaces() => _party == null ? [] : [.. _others.Values.Where(o => o.Pose != null).Select(o => new Flat((float)(o.Now.X - _origin.X), (float)(o.Now.Y - _origin.Y)))];

    /// <summary>How steep the plane climbs, for the camera: as the slope of a hill for a car.</summary>
    float PlaneClimbs => PlaneNow.Velocity is var v && v.Length() > 3 ? Math.Clamp(v.Z / Math.Max(new Flat(v.X, v.Y).Length(), 5), -.5f, .5f) : 0;
}
