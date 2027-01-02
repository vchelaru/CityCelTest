using System.Numerics;

namespace CarPhysics;

/// <summary>
/// Pedals and wheel. Throttle: -1 (back) to 1 (forward). Steer: -1 (right) to 1 (left). Direct: from a stick, which the hand already
/// moves gradually, so the wheels follow it at once. Stop: brakes to a halt and stands, on a slope too, whatever the pedals say.
/// Hand: the hand brake. It locks the rear wheels, so that the tail comes around while the front wheels still steer and, in a car that they drive, pull.
/// </summary>
public readonly record struct DriverInput(float Throttle, float Steer, bool Direct = false, bool Stop = false, bool Hand = false)
{
    /// <summary>From the raw values of a gamepad: triggers 0 to 1, stick -1 (left) to 1 (right).</summary>
    public static DriverInput FromPad(float gas, float brake, float stick, Handling h)
    {
        float turned = MathF.Pow(Live(MathF.Abs(stick)), h.StickCurve);
        return new(Live(gas) - Live(brake), stick > 0 ? -turned : turned, turned > 0);
        float Live(float x) => Math.Clamp((x - h.DeadZone) / (1 - h.DeadZone), 0, 1);       // starts from 0 at the edge of the dead zone
    }

    /// <summary>Keys win over the pad, for the pedals and the wheel each.</summary>
    public DriverInput Or(DriverInput pad) => new(Throttle != 0 ? Throttle : pad.Throttle, Steer != 0 ? Steer : pad.Steer, Steer == 0 && pad.Direct, Hand: Hand || pad.Hand);
}

/// <summary>
/// What the car drives on and bumps into. The game answers; the physics doesn't know where the answers come from. A level world without
/// bridges needs only the first two.
/// </summary>
public interface IWorld
{
    /// <summary>The shortest move that takes a circle out of every obstacle it touches, or zero.</summary>
    Vector2 PushOut(Vector2 center, float radius);

    /// <summary>Height in meters and kind of ground at a point.</summary>
    (float Height, Surface Surface) GroundAt(Vector2 point);

    /// <summary>The highest ground at a point that is not above this height: under a bridge the road, and on it the bridge.</summary>
    GroundPoint GroundAt(Vector2 point, float below)
    {
        var (height, surface) = GroundAt(point);
        return new(height, surface);
    }

    /// <summary>The surface of the water at a point that is open to the sky, and its slope. Null: there is none, or a bridge leads over it. Only for what falls on it: cars ask for the ground.</summary>
    (float Height, Vector2 Slope)? WaterAt(Vector2 point) => null;

    /// <summary>The same as PushOut for a car that stands at this height, so that a railing on a bridge stops nobody below.</summary>
    Vector2 PushOut(Vector2 center, float radius, float height) => PushOut(center, radius);

    /// <summary>The same for what may fly: a rail or a fence, which has no height for a car, is under it.</summary>
    Vector2 PushOutFlying(Vector2 center, float radius, float height) => PushOut(center, radius, height);

    /// <summary>The shortest way out of anything solid that a point is in, ground or obstacle, as a direction and meters. Zero meters: it is in nothing.</summary>
    (Vector3 Out, float Deep) Inside(Vector3 point)
    {
        const float under = .5f;                        // m: further below a surface it is not on its way through it, but beside or under what carries it
        var flat = new Vector2(point.X, point.Y);
        var ground = GroundAt(flat, point.Z + under);
        var push = PushOut(point);
        var normal = Vector3.Normalize(new(-ground.Slope.X, -ground.Slope.Y, 1));
        float up = Math.Max((ground.Height - point.Z) * normal.Z, 0), aside = push.Length();
        return up > 0 && (aside == 0 || up < aside) ? (normal, up) : aside > 0 ? (new(push / aside, 0), aside) : default;
    }

    /// <summary>The shortest move aside that takes a point out of every obstacle, or zero.</summary>
    Vector2 PushOut(Vector3 point) => PushOut(new Vector2(point.X, point.Y), .001f);

    /// <summary>Is there no building between two places?</summary>
    bool Sees(Vector2 from, Vector2 to) => true;

    /// <summary>How far one gets from one place toward another before a building stands in the way, as a share of the way: what keeps the wind off.</summary>
    float Sight(Vector2 from, Vector2 to) => 1;

    /// <summary>Sight from one place along each of these ways, 1 long, as far as reach. A world with many buildings looks for those around the place once.</summary>
    void Sights(Vector2 from, ReadOnlySpan<Vector2> ways, float reach, Span<float> free)
    {
        for (int k = 0; k < ways.Length; k++) free[k] = Sight(from, from + ways[k] * reach);
    }

    /// <summary>The same world with all points counted from here. A world that has details far from 0,0 answers this itself, without rounding.</summary>
    IWorld From(Vector2 origin) => origin == Vector2.Zero ? this : new Moved(this, origin);

    /// <summary>The same world without what gives way when it is hit, such as parked cars: Movables takes care of those.</summary>
    IWorld Fixed => this;

    /// <summary>Adds everything that gives way when it is hit and stands no farther than this from a point, counted from the origin as all points.</summary>
    void Standing(Vector2 at, float reach, List<Standing> to) { }

    /// <summary>The same world without those that were pushed away from their places. It looks into the set at every question.</summary>
    IWorld Without(HashSet<(double X, double Y)>? gone) => this;

    private sealed class Moved(IWorld world, Vector2 origin) : IWorld
    {
        public Vector2 PushOut(Vector2 center, float radius) => world.PushOut(origin + center, radius);
        public bool Sees(Vector2 from, Vector2 to) => world.Sees(origin + from, origin + to);
        public float Sight(Vector2 from, Vector2 to) => world.Sight(origin + from, origin + to);
        public void Sights(Vector2 from, ReadOnlySpan<Vector2> ways, float reach, Span<float> free) => world.Sights(origin + from, ways, reach, free);
        public (float Height, Surface Surface) GroundAt(Vector2 point) => world.GroundAt(origin + point);
        public GroundPoint GroundAt(Vector2 point, float below) => world.GroundAt(origin + point, below);
        public (float Height, Vector2 Slope)? WaterAt(Vector2 point) => world.WaterAt(origin + point);
        public Vector2 PushOut(Vector3 point) => world.PushOut(new Vector3(origin, 0) + point);
        public Vector2 PushOut(Vector2 center, float radius, float height) => world.PushOut(origin + center, radius, height);
        public Vector2 PushOutFlying(Vector2 center, float radius, float height) => world.PushOutFlying(origin + center, radius, height);
        public IWorld From(Vector2 more) => world.From(origin + more);
    }
}

/// <summary>
/// One tire on the ground after a step. Position, Height: the point under it. Load: 1 with the car at rest, 0 in the air. Sideways
/// (to its left) and Lengthwise (above 0: spinning, below 0: braking): how fast the rubber slides over the ground, m/s.
/// Rolls: the way the wheel points. Slope: of the ground there. Position counts from the car's Origin.
/// </summary>
public readonly record struct WheelContact(Vector2 Position, float Height, Surface Surface, Vector2 Rolls, float Load, float Sideways, float Lengthwise, Vector2 Slope = default)
{
    public bool Touches => Load > 0;
    public float Slide => MathF.Sqrt(Sideways * Sideways + Lengthwise * Lengthwise);
}

/// <summary>
/// What to draw. Angles in radians, counterclockwise; heading 0 points along +x. Speed: along the nose. WheelSpin grows as the
/// car rolls forward. Rpm: engine speed. Gear: 1 and up, or -1 for reverse. Height: of the body above ground level 0, at rest on
/// it. Pitch: nose down. Roll: left side up. Wheels: height of each tire's contact, front left, front right, rear left, rear right.
/// Gas: what the engine gets, 0 to 1. SteerAngle: of the front wheels in the physics, which turns them less at speed and lets them
/// follow a slide. Origin: the point of the world that Position counts from, see Car.Near. WheelAngle: the way to draw them, where the driver steers them. Stands: pitch and roll of the ground below the car, and of the car itself while it flies.
/// Held: from 0, wheels that stand on the ground below a leaning body, to 1, wheels that move with the body, as in the air and when it tips over. Only for drawing.
/// </summary>
public readonly record struct CarState(Vector2 Position, float Heading, float Speed, float SteerAngle, float WheelSpin, float Rpm, int Gear,
    float Height, float Pitch, float Roll, Vector4 Wheels, float Gas, Vector2 Stands = default, float WheelAngle = 0, Vector2 Origin = default, float Held = 0)
{
    /// <summary>The position from 0,0, for maps and texts: far away it is only as fine as floats are there.</summary>
    public Vector2 InWorld => Origin + Position;

    /// <summary>
    /// Where to draw a wheel: front left, front right, rear left, rear right. Center: of the wheel. Angles as for the body, with the
    /// steering and the spin in them. The body leans over wheels that stand square to the ground, and one that tips over takes them along.
    /// A wheel moves only up and down in its well, and no farther than that has room; see Drawn. aside: m to the left that a hit has moved its well, see CarDamage.Arch.
    /// </summary>
    public (Vector3 Center, float Heading, float Pitch, float Roll) Wheel(int i, CarValues v, float aside = 0)
    {
        float x = (i < 2 ? v.Wheelbase : -v.Wheelbase) / 2 + v.AxlesAhead, y = ((i & 1) == 0 ? v.Track / 2 : -v.Track / 2) + aside;
        var ground = Axes(Stands.X, Stands.Y);
        var center = ground.Along * x + ground.Across * y + ground.Up * v.WheelRadius;
        center.Z = Wheels[i] + v.WheelRadius * ground.Up.Z;

        var drawn = Drawn(v);
        var body = Axes(drawn.Pitch, drawn.Roll);
        var foot = body.Along * x + body.Across * y + new Vector3(0, 0, drawn.Height);
        var onBody = foot + body.Up * (v.WheelRadius + Math.Clamp(Wheels[i] - foot.Z, -v.WheelDrop, WheelRoom));
        center = Vector3.Lerp(center, onBody, Held);
        var off = center - foot - body.Up * v.WheelRadius;
        float pressed = Vector3.Dot(off, body.Up), across = Vector3.Dot(off, body.Across);
        center += body.Up * (Math.Clamp(pressed, -v.WheelDrop, WheelRoom) - pressed) - body.Along * Vector3.Dot(off, body.Along) + body.Across * (Math.Clamp(across, -WheelAside, WheelAside) - across);

        // the wheel turns by its steering and its spin first, and then with what it is fixed to
        var on = Axes(Stands.X + MathF.IEEERemainder(drawn.Pitch - Stands.X, MathF.Tau) * Held, Stands.Y + MathF.IEEERemainder(drawn.Roll - Stands.Y, MathF.Tau) * Held);
        var (sa, ca) = MathF.SinCos(i < 2 ? WheelAngle : 0);
        var (ss, cs) = MathF.SinCos(WheelSpin);
        Vector3 rolls = on.Along * ca + on.Across * sa, axle = on.Across * ca - on.Along * sa;
        Vector3 ahead = rolls * cs - on.Up * ss, up = on.Up * cs + rolls * ss;
        var (sh, ch) = MathF.SinCos(Heading);
        return (new(Position.X + center.X * ch - center.Y * sh, Position.Y + center.X * sh + center.Y * ch, center.Z),
            Heading + MathF.Atan2(ahead.Y, ahead.X), MathF.Asin(Math.Clamp(-ahead.Z, -1, 1)), MathF.Atan2(axle.Z, up.Z));
    }

    /// <summary>m that a wheel is drawn up into its well at most, from where it rests. There the tire is still behind the lip of the well, on every model.</summary>
    public const float WheelRoom = .09f;
    /// <summary>m that a wheel on the ground is drawn beside its well at most, when the body leans over it. In a curve on level ground it is less; a car that rolls down a bank had its wheels beside it.</summary>
    public const float WheelAside = .10f;

    const float Rubber = .15f;                          // m that the stops of the springs give at the hardest landing

    /// <summary>
    /// How to draw the body: the corner over a wheel that is at the top of its well goes up with it. The springs of the physics give way farther
    /// than the wells have room, which makes curbs and landings soft. A wheel farther up than springs and rubber give has no say: in the physics one falls at 3 m/s at most and
    /// stays meters above a car that rolled down a bank, or is in the side of that bank. The body was drawn rolled over to reach it.
    /// </summary>
    public CarState Drawn(CarValues v)
    {
        var (ground, body) = (Axes(Stands.X, Stands.Y), Axes(Pitch, Roll));
        Span<Vector3> wheels = stackalloc Vector3[4];
        for (int i = 0; i < 4; i++)
        {
            float x = (i < 2 ? v.Wheelbase : -v.Wheelbase) / 2 + v.AxlesAhead, y = (i & 1) == 0 ? v.Track / 2 : -v.Track / 2;
            var hub = ground.Along * x + ground.Across * y + ground.Up * v.WheelRadius;
            hub.Z = Wheels[i] + v.WheelRadius * ground.Up.Z - Height;
            float up = Vector3.Dot(hub, body.Up) - v.WheelRadius, most = v.WheelTravel + Rubber;
            wheels[i] = new(x, y, up <= most ? up : Math.Max(2 * most - up, 0));           // little by little
        }
        var by = Fit(wheels, v.PitchInertia, v.RollInertia) * (1 - Tips(Pitch - Stands.X, Roll - Stands.Y));      // one that tips over takes its wheels along instead
        return by == Vector3.Zero ? this : this with { Height = Height + by.Z, Pitch = Pitch + by.X, Roll = Roll + by.Y };
    }

    /// <summary>
    /// What moves a body so that no wheel is higher in it than WheelRoom: pitch, roll and height. wheels: ahead, left, and how far each is up. As a push
    /// at that corner would, it tilts the body more than it lifts all of it.
    /// </summary>
    internal static Vector3 Fit(ReadOnlySpan<Vector3> wheels, float pitchInertia, float rollInertia)
    {
        Vector3 by = default;
        for (int round = 0; round < 12; round++)
        {
            bool fits = true;
            foreach (var w in wheels)
            {
                float over = w.Z - WheelRoom - (by.Z - by.X * w.X + by.Y * w.Y);
                if (over <= .0005f) continue;
                fits = false;
                over /= 1 + w.X * w.X / pitchInertia + w.Y * w.Y / rollInertia;
                by += new Vector3(-w.X / pitchInertia, w.Y / rollInertia, 1) * over;
            }
            if (fits) break;
        }
        return by;
    }

    /// <summary>The same pose in other angles: heading back, and rolled over by half a turn.</summary>
    public CarState TurnedOver() => this with { Heading = Heading + MathF.PI, Pitch = MathF.CopySign(MathF.PI, Pitch) - Pitch, Roll = MathF.IEEERemainder(Roll + MathF.PI, MathF.Tau) };

    /// <summary>Ahead, left and up of something with this pitch and roll, as its heading counts them.</summary>
    internal static (Vector3 Along, Vector3 Across, Vector3 Up) Axes(float pitch, float roll)
    {
        var (sp, cp) = MathF.SinCos(pitch);
        var (sr, cr) = MathF.SinCos(roll);
        return (new(cp, 0, -sp), new(sr * sp, cr, sr * cp), new(cr * sp, -sr, cr * cp));
    }

    /// <summary>From 0, a body that leans on its springs, to 1, one that tips over. pitch, roll: from the ground it stands on.</summary>
    internal static float Tips(float pitch, float roll) => Math.Clamp(Math.Max(MathF.Abs(pitch), MathF.Abs(roll)) * 5 - 1.5f, 0, 1);
}

/// <summary>How the car moves after a step. Velocity: of its center of mass, and Rising up. The others: radians per second, with the signs of heading, pitch and roll.</summary>
public readonly record struct CarMotion(Vector2 Velocity, float Rising, float Turning, float Pitching, float Rolling);

/// <summary>
/// A car whose engine drives the front wheels, the rear ones or all. It runs in fixed steps of 1/120 s whatever the frame rate is, so it always handles the same.
/// Two axles share the work: each has one budget of grip, from the weight on it, for driving, braking and cornering together.
/// The body rides on four springs. Against obstacles it is a row of circles.
/// All forces of the ground act in the plane that the car stands on: the springs push along its normal, and the tires pull along it.
/// So a hill holds the car back or speeds it up, and a car that leaves a ramp flies, without a rule for either.
/// Forces are per kilogram of car, so they read as accelerations.
/// </summary>
public sealed partial class Car(CarValues values, IWorld world, Handling handling)
{
    public const double Step = 1 / 120.0;
    const float Kmh = 1 / 3.6f, Degrees = MathF.PI / 180, Gravity = 9.81f;
    const float Rolling = .15f;                         // m/s2 that the tires take when nothing else holds the car
    const float DownFront = .25f;                       // share of the downforce on the front wheels. Most is on the rear ones, as from a wing, so the tail stays behind when it brakes in a bend
    const float Parks = .5f;                            // m/s below which a car without gas parks on a hill
    const float EaseOut = 1;                            // m/s at which an obstacle moves a car out that is inside it already
    const float EaseUp = 2, Inside = .15f;             // the same for the ground, and m into it from where on the car has got inside
    const float Fast = 5, Hard = .04f;                  // m/s from which on the ground comes at a place of the car too fast for its rubber stop alone, and m past that stop that it gets at most then: see Meets
    const float Bounce = 3;                             // m/s at which a part of the car may leave the ground in the step that stops it
    const float Spins = 9;                              // radians per second that the car rolls at most while the ground pushes it
    const float Settle = .05f;                          // seconds in which the plane follows the ground
    const float Give = .03f, GiveAtEdge = .07f;         // m that the bumpers bend before they carry the car, on the ground of its wheels and over a curb ahead of them

    const float Leans = .08f;                           // radians, more than in any bend, from which on the corners of the body are solid at a wall
    const float Rubs = .25f, Skin = .02f;                // friction of the body, and m that its corners stay inside what they lie on

    public CarValues Values = values;
    public Handling Handling = handling;
    /// <summary>The world, counted from 0,0.</summary>
    public IWorld World { get => _world; set { _world = value.Without(_things?.Gone); _shelter.Clear(); Look(); } }
    /// <summary>At the ground where nothing stands, m/s along x and y. How hard it pushes is in Handling.</summary>
    public Vector2 Wind;
    readonly Shelter _shelter = new();
    /// <summary>What is left of Wind at a place among houses, for all that it moves. p: from the origin of Latest.</summary>
    public Lee LeeAt(Vector2 p) => _shelter.At(_near, _origin, p, Wind);
    /// <summary>What blows at a place, in m/s along x and y: Wind, less behind houses. p: from the origin of Latest.</summary>
    public Vector2 WindAt(Vector2 p) => LeeAt(p).Wind;
    /// <summary>What blows on the car.</summary>
    public Vector2 WindHere => WindAt(_position);
    /// <summary>The gas that the engine uses up. Null: it never runs dry.</summary>
    public Tank? Tank;
    IWorld _world = world, _near = world, _solid = world;       // near: the same, counted from _origin. solid: what of it stops the car, which is less when it has things to push
    Vector2 _origin;                                    // of the numbers below. Floats are fine close to it and coarse far away, so it follows the car
    Vector2 _position, _velocity;                       // middle of the car, from _origin; velocity of its center of mass
    float _heading, _turning, _steer, _spin;            // turning: radians per second
    float _held;                                        // how far the wheels are drawn as part of the body; no force depends on it
    float _drawn;                                       // the front wheels' angle on screen; no force depends on it
    float _rise, _riseSpeed, _pitch, _pitchSpeed, _roll, _rollSpeed;       // the body on its springs, at the center of mass
    readonly float[] _wheels = new float[4], _loads = new float[4], _grips = new float[4];
    readonly (Vector2 At, float Climbs)[] _stops = new (Vector2, float)[8];                  // places that the ground pushes in this step, and how fast its slope lifts them
    Vector2 _pull;                                      // acceleration from the tires in the last step: ahead, left
    float _climbs;                                      // what gravity does along the road, following it over two seconds: a ramp is over before
    float _shifted;                                     // weight moved to the front axle, following _pull with a short delay
    readonly float[] _under = new float[4], _slips = new float[2];         // ground height below each wheel; lengthwise slip of each axle
    readonly Surface[] _surfaces = new Surface[4];
    readonly WheelContact[] _contacts = new WheelContact[4];
    float _planePitch, _planeRoll;                      // the plane the car stands on. In the air, of the car itself
    Vector3 _along = Vector3.UnitX, _across = Vector3.UnitY, _up = Vector3.UnitZ;       // its directions: ahead, left and up as the heading counts them
    readonly Vector2[] _slopes = new Vector2[4];        // of the ground where each wheel touches it
    float _rests;                                       // what the bumpers carried in the last step, for each kilogram
    Vector2 _aside;                                     // the longest way out of an obstacle that a circle of the car had in this step
    bool _walled;                                       // it touched an obstacle, and leans since then
    bool _off;                                          // no wheel touches the ground
    float _gas;
    CarState _before, _now;
    double _due;
    int _gear = 1;
    float _rpm, _shifting;                              // engine speed, and seconds left until the new gear is in

    /// <summary>Called after every fixed step. What happens for one step only, such as the hit of a landing, shows in Contacts then.</summary>
    public Action<Car>? Stepped;

    /// <summary>The tires after the last step: front left, front right, rear left, rear right.</summary>
    public ReadOnlySpan<WheelContact> Contacts => _contacts;

    /// <summary>The car after the last step.</summary>
    public CarState Latest => _now;
    public CarMotion Motion => new(_velocity, _riseSpeed, _turning, _pitchSpeed, _rollSpeed);

    /// <summary>The car at this moment, blended between the last two steps so that it moves smoothly on screen.</summary>
    public CarState State
    {
        get
        {
            float f = (float)(_due / Step);
            CarState a = _before, b = _now;
            return new(Vector2.Lerp(a.Origin - b.Origin + a.Position, b.Position, f), Turn(a.Heading, b.Heading), Mix(a.Speed, b.Speed), Mix(a.SteerAngle, b.SteerAngle),
                Mix(a.WheelSpin, b.WheelSpin), Mix(a.Rpm, b.Rpm), b.Gear, Mix(a.Height, b.Height), Turn(a.Pitch, b.Pitch), Turn(a.Roll, b.Roll),
                Vector4.Lerp(a.Wheels, b.Wheels, f), b.Gas, Vector2.Lerp(a.Stands, b.Stands, f), Mix(a.WheelAngle, b.WheelAngle), b.Origin, Mix(a.Held, b.Held));
            float Mix(float a, float b) => a + (b - a) * f;
            float Turn(float a, float b) => a + MathF.IEEERemainder(b - a, MathF.Tau) * f;
        }
    }

    /// <summary>
    /// How far an origin must move so that a point counted from it is close to it again: zero up to 2 km away, then to the nearest whole
    /// kilometer of 1024 m, which floats hold and subtract without rounding.
    /// </summary>
    public static Vector2 Near(Vector2 position)
    {
        const float kilometer = 1024;
        return MathF.Abs(position.X) <= 2 * kilometer && MathF.Abs(position.Y) <= 2 * kilometer ? Vector2.Zero
            : new(MathF.Round(position.X / kilometer) * kilometer, MathF.Round(position.Y / kilometer) * kilometer);
    }

    void Look()
    {
        _near = _world.From(_origin);
        _solid = _things == null ? _near : _near.Fixed;
    }

    void MoveOrigin(Vector2 by)
    {
        if (by == Vector2.Zero) return;
        _origin += by;
        _position -= by;
        Look();
    }

    /// <summary>height: of the ground to stand on, where there is more than one. origin: what the position counts from.</summary>
    public void Place(Vector2 position, float heading, float height = 0, Vector2 origin = default)
    {
        var whole = Near(origin);                       // the rest of the origin goes into the position
        _origin = whole;
        position += origin - whole;
        Look();
        (_position, _heading, _velocity, _turning, _steer, _drawn, _held, _due) = (position, heading, Vector2.Zero, 0, 0, 0, 0, 0);
        MoveOrigin(Near(_position));
        (_gear, _rpm, _shifting, _pull, _shifted, _climbs) = (1, Values.Idle, 0, Vector2.Zero, 0, 0);
        (_gas, _walled) = (0, false);
        (_blow, _blowStep, _blowBy, _blowSteps) = (default, default, default, 0);
        (_rise, _riseSpeed, _pitch, _pitchSpeed, _roll, _rollSpeed) = (0, 0, 0, 0, 0, 0);
        Array.Fill(_wheels, height);
        Lie(0, 0);
        for (int pass = 0; pass < 3; pass++)            // on a slope the wheels stand elsewhere than on level ground
        {
            for (int i = 0; i < 4; i++) _wheels[i] = GroundUnder(i, out _grips[i]);
            var (pitch, roll) = Slope(_ => true);
            Lie(pitch, roll);
        }
        (_pitch, _roll) = (_planePitch, _planeRoll);
        for (int i = 0; i < 4; i++)
        {
            _wheels[i] = GroundUnder(i, out _grips[i]);
            _rise += (_wheels[i] - Plane(Corner(i))) / 4;
        }
        _before = _now = Snapshot(0);
    }

    /// <summary>Is there something solid where the car stands? Not when it only leans against it.</summary>
    public bool Blocked()
    {
        float radius = Values.Width / 2, reach = Values.Length / 2 - radius;
        int half = Math.Max((int)MathF.Ceiling(reach / (radius * 1.05f)), 1);
        return Enumerable.Range(-half, 2 * half + 1).Any(k => _near.PushOut(_position + Direction(_heading) * (reach * k / half), radius, _rise).Length() > .1f);
    }

    /// <summary>Advance by the time since the last frame.</summary>
    public void Advance(DriverInput input, double seconds)
    {
        _due += Math.Min(seconds, .25);                 // after a long pause, don't catch up on all of it
        while (_due >= Step - 1e-9)
        {
            _due -= Step;
            _before = _now;
            if (Carried is { } by) Carry(by((float)Step));
            else Move(input, (float)Step);
            Stepped?.Invoke(this);
        }
        _due = Math.Max(_due, 0);
    }

    float ToFront => Values.Wheelbase * (1 - Values.FrontWeight);          // from the center of mass to each axle
    float ToRear => Values.Wheelbase * Values.FrontWeight;
    float Ahead => ToRear - Values.Wheelbase / 2;                            // from the middle of the car to the center of mass
    float Inertia => ToFront * ToRear * Values.YawInertia;

    CarState Snapshot(float speed) => new(_position, _heading, speed, _steer, _spin, _rpm, _gear, Body(new(-Ahead, 0)), _pitch, _roll,
        new Vector4(_wheels[0], _wheels[1], _wheels[2], _wheels[3]), _gas, new(_planePitch, _planeRoll), _drawn, _origin, _held);

    // ------------------------------------------------------------ the plane the car stands on
    void Lie(float pitch, float roll)
    {
        (_planePitch, _planeRoll) = (pitch, roll);
        (_along, _across, _up) = CarState.Axes(pitch, roll);
    }

    /// <summary>Pitch and roll of the ground below some of the wheels.</summary>
    (float Pitch, float Roll) Slope(Func<int, bool> which)
    {
        var sum = Vector2.Zero;
        int n = 0;
        for (int i = 0; i < 4; i++)
            if (which(i)) (sum, n) = (sum + _slopes[i], n + 1);
        if (n == 0) return (_planePitch, _planeRoll);
        var ahead = Direction(_heading);
        float pitch = -MathF.Atan(Vector2.Dot(sum / n, ahead));
        return (pitch, MathF.Atan(Vector2.Dot(sum / n, Left(ahead)) * MathF.Cos(pitch)));
    }

    /// <summary>How far a place on the car, counted from the center of mass, is above it in this plane.</summary>
    float Plane(Vector2 at) => at.X * _along.Z + at.Y * _across.Z;

    /// <summary>Height of a place at the bottom of the body. It tilts by small angles from the plane, and a car that tips over by its real ones.</summary>
    float Body(Vector2 at)
    {
        float pitch = _pitch - _planePitch, roll = _roll - _planeRoll, far = Far();
        float height = _rise + Plane(at) - at.X * pitch / _up.Z + at.Y * roll / _up.Z;
        return far == 0 ? height : height + (_rise - at.X * MathF.Sin(_pitch) + at.Y * MathF.Sin(_roll) * MathF.Cos(_pitch) - height) * far;
    }

    /// <summary>From 0, a car whose places are where the plane and small angles from it say, to 1, where its real angles say: one that tips over or stands steeply.</summary>
    float Far()
    {
        float steep = Math.Max(Math.Max(MathF.Abs(_pitch), MathF.Abs(_roll)), Math.Max(MathF.Abs(_planePitch), MathF.Abs(_planeRoll)));
        return Math.Max(CarState.Tips(_pitch - _planePitch, _roll - _planeRoll), Math.Clamp(steep * 5 - 3, 0, 1));                 // near the vertical, the plane says little
    }

    float BodySpeed(Vector2 at) => _riseSpeed - at.X * _pitchSpeed + at.Y * _rollSpeed;

    /// <summary>Where a place on the car is seen from above, counted from the center of mass.</summary>
    Vector2 Arm(Vector2 at)
    {
        var ahead = Direction(_heading);
        return ahead * (at.X * _along.X + at.Y * _across.X) + Left(ahead) * (at.Y * _across.Y);
    }

    /// <summary>The velocity along the plane, ahead and left.</summary>
    Vector2 Moving()
    {
        var ahead = Direction(_heading);
        var v = new Vector3(Vector2.Dot(_velocity, ahead), Vector2.Dot(_velocity, Left(ahead)), _riseSpeed);
        return new(Vector3.Dot(v, _along), Vector3.Dot(v, _across));
    }

    static Vector2 Direction(float a) => new(MathF.Cos(a), MathF.Sin(a));
    static Vector2 Left(Vector2 v) => new(-v.Y, v.X);
    static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    static float Toward(float from, float to, float most) => from + Math.Clamp(to - from, -most, most);

    void Move(DriverInput input, float dt)
    {
        MoveOrigin(Near(_position));
        var h = Values;
        Vector2 ahead = Direction(_heading), left = Left(ahead);
        var (speed, sideways) = (Moving().X, Moving().Y);
        var hill = new Vector2(-_along.Z, -_across.Z) * Gravity;            // what gravity does along the plane
        var here = WindHere;
        var wind = Blown(new(Vector2.Dot(here, ahead), Vector2.Dot(here, left)), new(speed, sideways));
        bool runs = speed > 2;
        var pushed = hill + new Vector2(wind.X, runs ? 0 : wind.Y);         // what the brakes and the tires hold a car against. One that runs holds the wind from the side by its slip alone
        float throttle = input.Stop ? 0 : Math.Clamp(input.Throttle, -1, 1);
        bool dry = Tank is { Dry: true };
        if (dry && throttle * speed >= -.05f) throttle = 0;                // the engine is off, and only the brakes still work

        // ---- pedals
        _climbs += (hill.X - _climbs) * (1 - MathF.Exp(-dt / 2));
        float drive = 0, brake = 0, engineBrake = 0;
        // a hill or a wind that pushes the car against its gear turns no engine: the clutch is open then
        bool free = throttle == 0 && pushed.X * _gear < -Rolling && speed * _gear < .05f;
        if (throttle == 0) engineBrake = free ? Rolling : h.Coasting;
        else if (throttle * speed < -.05f) brake = h.Braking * MathF.Abs(throttle);
        else
        {
            if (throttle < 0 != _gear < 0) (_gear, _shifting) = (throttle < 0 ? -1 : 1, 0);
            if (_shifting <= 0) drive = Pull(_gear, speed) * throttle;
        }
        if (input.Stop) brake = h.Braking * .7f;
        // the air presses the car onto its tires, and the brakes make use of that
        float fast = Math.Min(MathF.Abs(speed) / (h.AirSpeed * Kmh), 1), pressed = h.Downforce * fast * fast;
        brake *= 1 + pressed;
        // On a hill, a car that has all but stopped parks until the engine pulls more than the hill does. The brakes hold what is left of the hill,
        // and each axle brakes for the weight on it, as each holds its share
        bool weak = throttle == 0 || drive * pushed.X < 0 && MathF.Abs(drive) < MathF.Abs(pushed.X);
        bool parks = weak && MathF.Abs(pushed.X) > Rolling && Moving().Length() < Parks;
        if (parks) (hill.X, pushed.X, brake) = (hill.X + drive, pushed.X + drive, h.Braking);
        float toFront = parks ? h.FrontWeight : h.BrakeFront;
        _gas = drive != 0 ? MathF.Abs(throttle) : 0;
        Shift(speed, dt);
        if (dry) _rpm = Math.Min(_rpm, Turns(_gear, speed));               // only the wheels still turn it
        float air = free ? -MathF.Sign(speed) * Air(MathF.Abs(speed)) : -Air(speed);        // in reverse gear Air is the engine's limit too

        // ---- steering: less lock the faster it goes; the wheels also turn a little into a slide by themselves
        float lockAngle = float.Lerp(h.SteerSlow, h.SteerAtSpeed, Math.Clamp(MathF.Sqrt(MathF.Abs(speed) / Math.Max(h.SteerSpeed * Kmh, .1f)), 0, 1)) * Degrees;
        float slide = runs ? MathF.Atan2(sideways - ToRear * _turning, speed) : 0;
        bool hand = input.Hand && !input.Stop;
        // the hand brake brings the tail around, and the driver then holds the slide instead of steering further into it
        float asked = Math.Clamp(input.Steer, -1, 1) * lockAngle * (hand && input.Steer * slide < 0 ? 1 - Caught(MathF.Abs(slide)) : 1);
        float target = Math.Clamp(asked + slide * h.Caster, -h.SteerSlow * Degrees, h.SteerSlow * Degrees);
        _steer = Turned(_steer, target);
        _drawn = Turned(_drawn, Math.Clamp(input.Steer, -1, 1) * h.SteerSlow * Degrees);
        float Turned(float angle, float to)
        {
            bool returning = MathF.Abs(to) < MathF.Abs(angle) || to * angle < 0;
            return Toward(angle, to, (returning || input.Direct ? h.SteerBack : h.SteerIn) * Degrees * dt);
        }

        // ---- tires
        _shifted += (-_pull.X * h.MassHeight / Values.Wheelbase - _shifted) * (1 - MathF.Exp(-dt / .06f));
        float rearHolds = 1.17f - .16f * h.RearSlide;
        var front = Axle(0, Gravity * h.FrontWeight + _shifted, new Vector2(speed, sideways + ToFront * _turning), _steer,
            h.RearDrive > 0 ? drive * (1 - h.RearDrive) : drive, brake * toFront + engineBrake, 1, pushed, brake > 0 ? h.FrontWeight : 1, Gravity * DownFront * pressed, dt);
        var rear = Axle(2, Gravity * (1 - h.FrontWeight) - _shifted, new Vector2(speed, sideways - ToRear * _turning), 0,
            h.RearDrive > 0 ? drive * h.RearDrive : 0, brake * (1 - toFront), rearHolds, pushed, 1 - h.FrontWeight, Gravity * (1 - DownFront) * pressed, dt, hand);
        _pull = front + rear;
        float uphill = throttle > 0 && speed >= 0 ? Uphill(hill.X) * throttle : 0;
        Tank?.Burn(h, dry ? 0 : MathF.Abs(drive) + uphill, speed, dt);
        var push = _along * (_pull.X + air + uphill + wind.X) + _across * (_pull.Y + wind.Y);
        _velocity += (ahead * push.X + left * push.Y) * dt;
        _riseSpeed += push.Z * dt;
        _turning += (front.Y * ToFront - rear.Y * ToRear) / Inertia * dt;
        // The wind pushes where it drives the car aside without turning it. That is far back when the front wheels follow a slide by themselves, and so hold little of it
        float onFront = Math.Clamp(h.FrontWeight + _shifted / Gravity, .1f, .9f);
        float frontHolds = onFront * (runs ? 1 - h.Caster : 1), backHolds = (1 - onFront) * (runs ? rearHolds : 1);
        _turning += wind.Y * (frontHolds * ToFront - backHolds * ToRear) / (frontHolds + backHolds) / Inertia * dt;
        Ride(dt);

        // ---- the middle of the car moves with the center of mass and swings around it
        _heading += _turning * dt;
        _position += (_velocity - Left(Direction(_heading)) * Ahead * _turning) * dt;
        _knock = default;
        Collide(dt);
        Lean(dt);
        Hit(dt);
        EndBlow();

        speed = Moving().X;
        _spin += speed / Values.WheelRadius * dt;
        Touch();
        _now = Snapshot(speed);
    }

    /// <summary>
    /// How much of a slide with the hand brake on is caught, from 0 to 1 as it gets deeper: the rear wheels roll and hold again, and the driver steers no further into it.
    /// So the brake can be held all the way through a turn, and no car spins. Wheels that stay locked turn it around within two seconds.
    /// </summary>
    static float Caught(float slide)
    {
        const float from = 15, to = 35;             // degrees between the nose and the way the rear goes
        return Math.Clamp((slide / Degrees - from) / (to - from), 0, 1);
    }

    /// <summary>
    /// Force of an axle on the car, ahead and left. wheel: number of its left wheel. moving: how its middle moves over the ground.
    /// hill: what gravity does along the ground, and stops: the share of it that the brakes of this axle hold.
    /// pressed: what the air adds to the weight on it. Only the tires feel it, the springs don't. locked: its wheels don't turn, so they hold against the way they slide and no longer to the side.
    /// </summary>
    Vector2 Axle(int wheel, float weight, Vector2 moving, float angle, float drive, float brake, float balance, Vector2 hill, float stops, float pressed, float dt, bool locked = false)
    {
        var h = Values;
        // wheels that are light over a bump carry less than their share, and hold less
        float carried = _loads[wheel] + _loads[wheel + 1];
        _slips[wheel / 2] = 0;
        // a car that sits on its underside, with a wheel over an edge, still gets away: at a crawl the driven wheels have the weight that rests there
        float rests = (wheel == 0 ? h.RearDrive < 1 : h.RearDrive > 0) && moving.LengthSquared() < 1 ? _rests : 0;
        if (carried + rests <= 0) return Vector2.Zero;
        float surface = (_loads[wheel] * _grips[wheel] + _loads[wheel + 1] * _grips[wheel + 1] + rests) / (carried + rests);
        carried += rests;
        float budget = h.Grip * balance * surface * (Math.Clamp(weight, 0, carried) + Math.Min(pressed, carried));

        Vector2 along = Direction(angle), across = Left(along);
        float rolling = Vector2.Dot(moving, along), slipping = Vector2.Dot(moving, across);
        // up to the peak, grip grows with the slip angle; past it the tire slides and holds a bit less
        float x = MathF.Atan2(MathF.Abs(slipping + Vector2.Dot(hill, across) * dt), MathF.Abs(rolling)) / (h.SlipPeak * Degrees), past = x - 1;
        float hold = x < 1 ? x * (2 - x) : 1 - h.GripLoss * past * past / (1 + past * past);
        // no force may do more than stop the motion it works against and hold the car on its hill, or the car would shiver at a crawl
        float share = wheel == 0 ? h.FrontWeight : 1 - h.FrontWeight;
        float slips = slipping * share * .7f / dt + Vector2.Dot(hill, across) * share, rolls = rolling * share / dt + Vector2.Dot(hill, along) * stops;
        float side = -MathF.Sign(slips) * Math.Min(budget * hold, MathF.Abs(slips));
        float pull = drive - MathF.Sign(rolls) * Math.Min(brake, MathF.Abs(rolls));

        float wanted = MathF.Sqrt(side * side + pull * pull);
        float fits = wanted > budget ? budget / wanted : 1;

        // Only for show: a tire that pulls or brakes slips a little, as it does sideways, and what it can't hold spins or locks the wheel.
        if (wanted > 0 && budget > 0)
        {
            float slip = (1 - MathF.Sqrt(1 - Math.Min(MathF.Abs(pull) / budget, 1))) * MathF.Tan(h.SlipPeak * Degrees) + (1 - fits) * MathF.Abs(pull) / wanted;
            _slips[wheel / 2] = drive != 0 ? slip * Math.Max(MathF.Abs(rolling), 3) * MathF.Sign(drive) : -slip * rolling;
        }
        if (locked)
        {
            var stop = new Vector2(rolling * share / dt + hill.X, slips);
            var slides = stop == default ? default : -stop * Math.Min(budget * (1 - h.GripLoss) / stop.Length(), 1);
            float caught = Caught(x * h.SlipPeak * Degrees);
            var force = Vector2.Lerp(slides, new Vector2(pull, side) * fits, caught);
            _slips[wheel / 2] = -rolling * (1 - caught);
            return along * force.X + across * force.Y;
        }
        return (along * pull + across * side) * fits;
    }

    Vector2 Corner(int i) => new(i < 2 ? ToFront : -ToRear, (i & 1) == 0 ? Values.Track / 2 : -Values.Track / 2);

    /// <summary>How high a round tire stands at its place: it meets a step before its middle does, and rolls up it.</summary>
    float GroundUnder(int i, out float grip)
    {
        var corner = Corner(i);
        var ahead = Direction(_heading);
        float r = Values.WheelRadius, below = _wheels[i] + r;                   // it climbs nothing higher than its middle
        var foot = _position + ahead * ((Ahead + corner.X) * _along.X + corner.Y * _across.X) + Left(ahead) * (corner.Y * _across.Y);
        var center = foot + (ahead * _up.X + Left(ahead) * _up.Y) * r;          // seen from above, a leaning wheel is not over its foot
        var rolls = Direction(_heading + (i < 2 ? _steer : 0));
        var under = _near.GroundAt(foot, below);
        (_under[i], _surfaces[i]) = (under.Height, under.Surface);
        grip = under.Surface == Surface.Sidewalk ? Handling.SidewalkGrip : under.Surface == Surface.Grass ? Handling.GrassGrip : 1;
        if (under.Surface != Surface.Road) grip = Math.Min(grip * Values.LooseGrip, 1);
        var touch = _near.GroundAt(center, below);
        (float height, _slopes[i]) = (touch.Height, touch.Slope);
        for (int k = -11; k <= 11; k++)
        {
            if (k == 0) continue;
            float s = r * .085f * k;
            var g = _near.GroundAt(center + rolls * s, below);
            float stands = g.Height + MathF.Sqrt(r * r - s * s) - r;
            if (stands > height) (height, _slopes[i]) = (stands, g.Slope);
        }
        return height + r * (1 - _up.Z);
    }

    /// <summary>The body on its four springs. It leans from the forces of the tires, and curbs push it up.</summary>
    void Ride(float dt)
    {
        var h = Values;
        float swing = 2 * MathF.PI * h.Spring, stiff = swing * swing, damp = 2 * h.Damping * swing;
        float lift = 0, pitch = -_pull.X * h.MassHeight, roll = _pull.Y * h.MassHeight;
        var (leans, pushed, turned) = (new Vector2(pitch, roll), Vector2.Zero, 0f);          // before the ground pushes, and what its slopes do
        int holds = 0;
        // There is no roof to land on. The ground stops a car that tips over but never throws it up, and swallows its spinning.
        bool flies = true, off = true, tips = Math.Max(MathF.Abs(_pitch - _planePitch), MathF.Abs(_roll - _planeRoll)) > .5f;
        float most = tips ? 12 * Gravity : float.MaxValue;
        var plane = Direction(_heading) * _up.X + Left(Direction(_heading)) * _up.Y;
        // An edge that a tipped car hangs from pushes square to its underside and not straight up, so the car slides off. It hangs from one
        // when the ground below its middle is lower. A car that got into a ramp has the surface of the ramp there, above its middle
        var under = CarState.Axes(_pitch, _roll).Up;
        Vector2 Edge(float height, Vector2 slope) =>
            !tips || under.Z <= .2f || height - _near.GroundAt(_position + Direction(_heading) * Ahead, Math.Max(_rise + h.WheelRadius, height + .5f)).Height < .5f ? slope
                : -(Direction(_heading) * under.X + Left(Direction(_heading)) * under.Y) / under.Z;
        Span<float> grounds = stackalloc float[4], meets = stackalloc float[4];
        Span<Vector2> slopes = stackalloc Vector2[4];
        for (int i = 0; i < 4; i++) (slopes[i], grounds[i]) = (_slopes[i], GroundUnder(i, out _grips[i]));
        for (int i = 0; i < 4; i++)
        {
            var c = Corner(i);
            float share = (i < 2 ? h.FrontWeight : 1 - h.FrontWeight) / 2;
            float body = Body(c), bodySpeed = BodySpeed(c);
            var sloped = slopes[i];
            float ground = grounds[i], was = _wheels[i];
            var arm = Arm(c);
            if ((i & 1) == 0)
            {
                // A wheel that is inside the ground already got there from the side, as into a ramp: the ramp does not come at it, and Most eases it out
                var beside = Corner(i + 1);
                float into = (ground - body) * _up.Z - h.WheelTravel, intoBeside = (grounds[i + 1] - Body(beside)) * _up.Z - h.WheelTravel;
                Both(into, intoBeside, c, beside, _velocity + Left(arm) * _turning, _velocity + Left(Arm(beside)) * _turning,
                    into < Inside ? _slopes[i] : default, intoBeside < Inside ? _slopes[i + 1] : default, out meets[i], out meets[i + 1]);
            }
            var moving = _velocity + Left(arm) * _turning;
            // A wheel drops at most 3 m/s, or as fast as the car falls, and hangs at most WheelDrop below the body. What the slope of the road takes it down
            // is no drop, as what it takes it up is no curb: at 215 km/h a road of 1 in 18 falls 3.1 m/s, and the wheels lost it twelve times a second.
            // Only a wheel that carried a step ago keeps it, and only as the road sloped then: over a crest, an edge or a beam it leaves as before
            float downhill = _loads[i] > 0 ? Math.Max(Math.Min(-Vector2.Dot(_slopes[i], moving), -Vector2.Dot(sloped, moving)), 0) : 0;
            float wheel = Math.Max(ground, Math.Max(was - (Math.Max(3, -bodySpeed) + downhill) * dt, body - h.WheelDrop));
            float climb = Math.Max(Math.Min(wheel, ground) - was, 0);              // a wheel hanging in the air climbs nothing
            float slope = Math.Clamp(Vector2.Dot(_slopes[i], moving) * dt, 0, climb), step = climb - slope;       // of it, up a slope, and up a curb
            _wheels[i] = wheel;
            off &= wheel > ground + .002f;
            flies &= wheel > ground + .002f && wheel < body - h.WheelDrop + .001f;
            float pressed = (wheel - body) * _up.Z, pressing = ((climb > 0 ? step * h.CurbKick + slope : wheel - was) / dt - bodySpeed) * _up.Z;
            _loads[i] = wheel > ground + .002f ? 0
                : Math.Max(share * (Gravity + stiff * pressed + damp * pressing + Stop(pressed - h.WheelTravel, pressing)), 0);
            _loads[i] = Math.Min(_loads[i], Math.Min(most * share, Most(Math.Max(pressed - h.WheelTravel, step), c, moving, _slopes[i])));
            // a tipped car that hangs from an edge is pushed off it sideways: there the ground only carries as before
            float soft = _loads[i];
            var pushes = Edge(ground, _slopes[i]);
            if (pushes == _slopes[i]) _loads[i] = Math.Max(soft, meets[i]);
            Carry(c, _loads[i], pushes, soft);

            // climbing a curb takes speed at that wheel, which also pulls the car toward its side
            if (step > 0) Push(arm, -moving * Math.Min(h.CurbDrag * h.CurbKick * step, .5f));
        }
        // ---- the bumpers, after a hard landing
        _rests = 0;
        float far = Far();
        Span<GroundPoint> below = stackalloc GroundPoint[4];
        Span<Vector2> ends = stackalloc Vector2[4], moves = stackalloc Vector2[4], steps = stackalloc Vector2[4];
        Span<float> lows = stackalloc float[4];
        for (int i = 0; i < 4; i++)
        {
            var c = ends[i] = new Vector2((i < 2 ? h.Length : -h.Length) / 2 - Ahead, (i & 1) == 0 ? h.Width / 2 : -h.Width / 2);
            var arm = Arm(c);
            float low = lows[i] = Body(c) + h.Clearance * _up.Z;
            // A car that stands steeply has its ends elsewhere than the plane says, and they swing ahead and back as it pitches
            var (place, swings) = (arm, Vector2.Zero);
            if (far > 0)
            {
                var ahead = Direction(_heading);
                place = Vector2.Lerp(arm, ahead * (c.X * MathF.Cos(_pitch)) + Left(ahead) * (c.Y * MathF.Cos(_roll)), far);
                swings = ahead * (-c.X * MathF.Sin(_pitch) * _pitchSpeed * far);
            }
            var moving = moves[i] = _velocity + Left(arm) * _turning + swings;
            var ground = _near.GroundAt(_position + Direction(_heading) * Ahead + place, _rise + h.WheelRadius);
            // An end of the car that is up, as its nose in a ramp that bends up, is higher than that, and finds the ground below the ramp. Where a ramp comes at it fast,
            // it asks again from its own height
            var reach = place - Arm(Corner(i));
            if (low > _rise + h.Clearance + .05f && _near.GroundAt(_position + Direction(_heading) * Ahead + place, low + h.WheelRadius) is var ramp
                && ramp.Height > ground.Height && Vector2.Dot(ramp.Slope, moving) > Fast && Joins(ramp)) ground = ramp;
            // Only the ground that its wheel stands on comes at it with the speed of the car. The side of a ramp that it hangs over, or a curb, is another
            // ground: that one stops a fall and no more, and the car is eased out of it as before
            below[i] = Joins(ground) ? ground : ground with { Slope = default };
            steps[i] = ground.Slope;
            bool Joins(GroundPoint g) => MathF.Abs(g.Height - _under[i] - Vector2.Dot((g.Slope + _slopes[i]) / 2, reach)) < .08f;
        }
        // m that a bumper is past where it begins to carry
        float Into(int i, Span<GroundPoint> below, Span<float> lows, Span<Vector2> ends) =>
            below[i].Height - lows[i] - (below[i].Height > _under[i] + Plane(ends[i]) - Plane(Corner(i)) + .01f ? GiveAtEdge : Give);
        for (int i = 0; i < 4; i++)
        {
            var (c, ground, low) = (ends[i], below[i] with { Slope = steps[i] }, lows[i]);
            var arm = Arm(c);
            if ((i & 1) == 0)
                Both(Into(i, below, lows, ends), Into(i + 1, below, lows, ends), c, ends[i + 1], moves[i], moves[i + 1], below[i].Slope, below[i + 1].Slope, out meets[i], out meets[i + 1]);
            var moving = moves[i];
            float into = Into(i, below, lows, ends);
            float force = Stop(into, -BodySpeed(c)) / 2;
            if (force <= 0 && meets[i] <= 0) continue;
            float soft = Math.Min(force, Math.Min(most / 4, Most(ground.Height - low, c, moving, ground.Slope)));
            var pushes = Edge(ground.Height, ground.Slope);
            force = pushes == ground.Slope ? Math.Max(soft, meets[i]) : soft;
            if (force <= 0) continue;
            _rests += force;
            Carry(c, force, pushes, soft);
            moving = _velocity + Left(arm) * _turning;
            Push(arm, -moving * Math.Min(.4f * force * dt / Math.Max(moving.Length(), .01f), .25f));               // it scrapes
        }
        _off = off;
        // All these places push without knowing of each other. In the step in which they stop a hard landing, they may throw no part of the car back faster than a small bounce
        float keeps = 1;
        for (int i = 0; i < holds; i++)
        {
            var (at, climbs) = _stops[i];
            float speed = BodySpeed(at), gains = (lift - at.X * (pitch - leans.X) / h.PitchInertia + at.Y * (roll - leans.Y) / h.RollInertia) * dt;
            if (speed < 0 && speed + gains > climbs + Bounce) keeps = Math.Min(keeps, (climbs + Bounce - speed) / gains);
        }
        if (keeps < 1)
        {
            (lift, pitch, roll) = (lift * keeps, leans.X + (pitch - leans.X) * keeps, leans.Y + (roll - leans.Y) * keeps);
            _velocity -= pushed * (1 - keeps);
            _turning -= turned * (1 - keeps);
        }
        if (tips && lift > 0)
        {
            float left = MathF.Exp(-8 * dt);
            (_pitchSpeed, _rollSpeed, _turning) = (_pitchSpeed * left, _rollSpeed * left, _turning * left);
        }
        float rising = _riseSpeed;
        _riseSpeed += (lift - Gravity) * dt;
        if (tips && lift > 0) _riseSpeed = Math.Min(_riseSpeed, Math.Max(rising, 1.5f));
        _pitchSpeed += pitch / h.PitchInertia * dt;
        _rollSpeed += roll / h.RollInertia * dt;
        if (lift > 0) _rollSpeed = Math.Clamp(_rollSpeed, -Spins, Spins);      // the rest of a hard fall on one side goes into the bodywork
        _rise += _riseSpeed * dt;
        _pitch += _pitchSpeed * dt;
        _roll += _rollSpeed * dt;
        if (MathF.Abs(_pitch) > 2) TurnOver();
        if (MathF.Abs(_roll) > MathF.PI) _roll = MathF.IEEERemainder(_roll, MathF.Tau);

        var (toPitch, toRoll) = flies ? (Math.Clamp(_pitch, -1.2f, 1.2f), Math.Clamp(_roll, -1.2f, 1.2f)) : Slope(i => _loads[i] > 0);
        float part = 1 - MathF.Exp(-dt / Settle);
        Lie(Near(_planePitch, toPitch), Near(_planeRoll, toRoll));
        // In the air the body takes the wheels along, and after a landing it hands them back to the ground little by little
        _held = Math.Max(CarState.Tips(_pitch - _planePitch, _roll - _planeRoll), Math.Clamp(_held + (off ? dt / .1f : -dt / .25f), 0, 1));
        float Near(float from, float to) => MathF.Abs(to - from) < 1e-5f ? to : from + (to - from) * part;

        // The ground pushes at a place of the car, along its normal. turns: as much of the force as also turns the car around, which is all of it but what
        // Both adds: that stops a fall in one step, and would spin a car that lands on a slope as suddenly
        void Carry(Vector2 at, float force, Vector2 slope, float turns)
        {
            var normal = Vector3.Normalize(new Vector3(-slope.X, -slope.Y, 1));
            var flat = new Vector2(normal.X, normal.Y);
            lift += force * normal.Z;
            pitch -= force * at.X;
            roll += force * at.Y;
            Vector2 push = flat * (force * dt);
            float turn = Cross(Arm(at), flat - plane) * turns / Inertia * dt;     // a ramp under one side only
            _velocity += push;
            _turning += turn;
            (pushed, turned) = (pushed + push, turned + turn);
            if (force > 0) _stops[holds++] = (at, Math.Max(Vector2.Dot(slope, _velocity), 0));
        }

        // Where the car got into the ground, deeper than its stops bend or by a step higher than any curb, the ground only stops the fall and lifts it a little faster than the
        // slope rises. So nothing is shot out of a ramp that it got into from the side
        float Most(float into, Vector2 at, Vector2 moving, Vector2 slope) => into < Inside ? float.MaxValue
            : Math.Max(Math.Max(Vector2.Dot(slope, moving), 0) + EaseUp - BodySpeed(at), 0) / (dt * (1 + at.X * at.X / h.PitchInertia + at.Y * at.Y / h.RollInertia));

        // Ground that comes at a place of the car so fast that it would be past its stop after this step, by more than Hard: after a fall, and where a ramp bends up
        // steeply at speed. The rubber is too soft for that, so here the ground takes as much of that speed as it takes to be no further than that. The places before
        // this one have pushed already, and it takes only what is still left. into: m past the stop, below 0 the way that is left to it, also for a wheel in the air.
        // Returns the speed to take, m/s, and how much of it a push of 1 here takes in a second.
        (float Takes, float Own) Need(float into, Vector2 at, Vector2 moving, Vector2 slope)
        {
            float room = Math.Max(Hard - into, 0), closing = Vector2.Dot(slope, moving) - BodySpeed(at);
            // along the normal of a slope, a push lifts less and also slows the car toward it
            float steep = slope.LengthSquared(), own = (1 + steep + at.X * at.X / h.PitchInertia + at.Y * at.Y / h.RollInertia) / MathF.Sqrt(1 + steep);
            if (closing <= Fast / 2 || closing * dt <= room) return (0, own);
            float share = Math.Min(closing / (Fast / 2) - 1, 1);                  // little by little from half of Fast on, so that two landings that are nearly the same stay so
            closing -= (lift - Gravity - at.X * pitch / h.PitchInertia + at.Y * roll / h.RollInertia) * dt;
            return (share * Math.Max(closing - room / dt, 0), own);
        }

        // The same for the two places of one end of the car, left and right, as one: what one of them pushes also lifts the other, and a car that comes down level
        // must not be rolled by the order in which they are asked
        void Both(float intoLeft, float intoRight, Vector2 left, Vector2 right, Vector2 movingLeft, Vector2 movingRight, Vector2 slopeLeft, Vector2 slopeRight, out float pushLeft, out float pushRight)
        {
            var (a, b) = (Need(intoLeft, left, movingLeft, slopeLeft), Need(intoRight, right, movingRight, slopeRight));
            (pushLeft, pushRight) = (0, 0);
            if (a.Takes <= 0 && b.Takes <= 0) return;
            float other = 1 + left.X * right.X / h.PitchInertia + left.Y * right.Y / h.RollInertia, all = a.Own * b.Own - other * other;
            if (all > 1e-4f) (pushLeft, pushRight) = ((a.Takes * b.Own - b.Takes * other) / (all * dt), (b.Takes * a.Own - a.Takes * other) / (all * dt));
            // one of them alone, where the other would have to pull
            if (all <= 1e-4f || pushLeft < 0 || pushRight < 0)
                (pushLeft, pushRight) = a.Takes * b.Own >= b.Takes * a.Own ? (a.Takes / (a.Own * dt), 0f) : (0f, b.Takes / (b.Own * dt));
        }

        // a hard stop of rubber: only pushes, and swallows most of the hit
        static float Stop(float into, float speed) => into <= 0 ? 0 : 1200 * into + 35 * Math.Max(speed, 0);
    }

    /// <summary>
    /// A car that went over its nose or tail lies the same way as one that heads back and is rolled over by half a turn. Said like that, it stands
    /// upright when pitch and roll are 0, whichever way it got there.
    /// </summary>
    void TurnOver()
    {
        _heading += MathF.PI;
        (_pitch, _pitchSpeed) = (MathF.CopySign(MathF.PI, _pitch) - _pitch, -_pitchSpeed);
        _roll += MathF.PI;
        _planePitch = Math.Clamp(_pitch, -1.2f, 1.2f);
        _planeRoll = Math.Clamp(MathF.IEEERemainder(_roll, MathF.Tau), -1.2f, 1.2f);
        // the last step in the same words, so that what is drawn between the two does not spin around
        _before = _now = _now.TurnedOver() with { Stands = new(_planePitch, _planeRoll) };
    }

    /// <summary>Notes how every tire stands on the ground, for whoever draws marks and smoke. Nothing here moves the car.</summary>
    void Touch()
    {
        var ahead = Direction(_heading);
        for (int i = 0; i < 4; i++)
        {
            var c = Corner(i);
            var arm = Arm(c);
            var rolls = Direction(_heading + (i < 2 ? _steer : 0));
            float rest = (i < 2 ? Values.FrontWeight : 1 - Values.FrontWeight) / 2 * Gravity;
            _contacts[i] = new(_position + ahead * (Ahead * _along.X) + arm, _under[i], _surfaces[i], rolls, _loads[i] / rest,
                Vector2.Dot(_velocity + Left(arm) * _turning, Left(rolls)), _slips[i / 2], _slopes[i]);
        }
    }

    /// <summary>A sudden push at a point, given from the center of mass.</summary>
    void Push(Vector2 arm, Vector2 change)
    {
        _velocity += change;
        _turning += Cross(arm, change) / Inertia;
    }

    /// <summary>The gear that pulling up to a speed ends in.</summary>
    int GearAt(float speed)
    {
        int gear = 1;
        while (gear < Values.Gears.Length && Rpm(gear, speed) > Values.ShiftUp) gear++;
        return gear;
    }

    float Ratio(int gear) => gear < 0 ? Values.ReverseGear : Values.Gears[gear - 1];

    /// <summary>Engine speed that goes with a road speed in a gear.</summary>
    float Rpm(int gear, float speed) => Math.Clamp(Turns(gear, speed), Values.Idle, Values.Redline);

    /// <summary>What the wheels alone would turn the engine.</summary>
    float Turns(int gear, float speed) => MathF.Abs(speed) / (2 * MathF.PI * Values.WheelRadius) * 60 * Ratio(gear) * Values.FinalDrive;

    /// <summary>Acceleration in a gear at full throttle. The engine is strongest in the middle of its range.</summary>
    float Pull(int gear, float speed)
    {
        float x = Rpm(gear, speed) / Values.Redline - .55f;
        return Values.Acceleration * Math.Max(Ratio(gear) / Ratio(1), Values.LeastPull) * (1 - .9f * x * x);
    }

    /// <summary>
    /// What a hill takes less at full throttle: the share Climb of it, and nothing in first gear, so that pulling away is the same everywhere.
    /// It pushes the car itself. The front tires share their grip between pulling and steering, so through them it would go missing in every bend.
    /// It comes with the first seconds of a climb and fades out beyond the steepest roads: ramps and open hillsides are as hard as they look.
    /// </summary>
    float Uphill(float hill)
    {
        if (hill >= 0 || _gear < 2) return 0;
        const float steepest = .12f * Gravity;
        float stands = Math.Min(_loads.Sum() / Gravity, 1);
        return -Math.Clamp(_climbs, hill, 0) * Values.Climb * stands * Math.Clamp(3 + 2 * hill / steepest, 0, 1);
    }

    /// <summary>
    /// What the air takes from a speed. It grows with the square of the speed up to AirSpeed, whatever the top speed is. From there
    /// it grows so that it balances the engine just at the top speed. Backward it does that from the start.
    /// </summary>
    float Air(float speed)
    {
        float limit = Math.Max((speed > 0 ? Values.TopSpeed : Values.ReverseSpeed) * Kmh, .1f), most = Pull(speed > 0 ? GearAt(limit) : -1, limit);
        if (speed <= 0) return -most * speed * speed / (limit * limit);
        float even = Math.Min(Values.AirSpeed * Kmh, limit * .9f), x = speed / even;
        if (x <= 1) return Values.AirDrag * x * x;
        float past = (speed - even) / (limit - even);
        return Values.AirDrag + (most - Values.AirDrag) * MathF.Pow(past, 5);
    }

    /// <summary>
    /// What a wind changes, ahead and left. Drag grows with the square of the speed through the air, and this is what it is more or less than in still air, where Air has all of it.
    /// </summary>
    Vector2 Blown(Vector2 wind, Vector2 moving)
    {
        const float strong = 61, strongest = 90;             // m/s where EF3 begins, and EF5
        float taken = Values.WindTaken + Values.WindRise * Math.Clamp((wind.Length() - strong) / (strongest - strong), 0, 1);
        var through = wind - moving;
        return (through * through.Length() + moving * moving.Length()) * new Vector2(1, Handling.WindSide) * (Handling.WindPush / Values.Mass) * taken;
    }

    void Shift(float speed, float dt)
    {
        float rpm = Rpm(_gear, speed);
        if (_shifting > 0)
        {
            // the engine drops or rises to the new gear's speed by the time that gear is in
            _rpm += (rpm - _rpm) * Math.Min(dt / _shifting, 1);
            _shifting = Math.Max(_shifting - dt, 0);
            return;
        }
        _rpm = rpm;
        int next = _gear < 0 ? _gear : rpm >= Values.ShiftUp && _gear < Values.Gears.Length ? _gear + 1 : rpm <= Values.ShiftDown && _gear > 1 ? _gear - 1 : _gear;
        if (next != _gear) (_gear, _shifting) = (next, Values.ShiftTime);
    }

    /// <summary>The car is a row of circles, as many as it takes to leave no gap between them, and always one in the middle.</summary>
    void Collide(float dt)
    {
        float radius = Values.Width / 2, reach = Values.Length / 2 - radius;
        int half = Math.Max((int)MathF.Ceiling(reach / (radius * 1.05f)), 1);       // circles ahead of the middle one
        var (was, turning) = (_velocity, _turning);                                 // before any of it is stopped
        Span<float> pushed = stackalloc float[2 * half + 1];                        // meters, by circle
        bool touched = false;
        _aside = Vector2.Zero;
        Scrape = null;
        for (int pass = 0; pass < 3; pass++)
        {
            var ahead = Direction(_heading);
            Vector2 middle = _position, front = middle + ahead * reach, rear = middle - ahead * reach, frontPush = default, rearPush = default;
            bool free = true;
            for (int k = half; k >= 0; k--)                                         // from the ends to the middle
                for (int side = 1; side >= -1; side -= 2)
                {
                    if (k == 0 && side < 0) break;
                    var circle = middle + ahead * (reach * side * k / half);
                    var push = _solid.PushOut(circle, radius, _rise + (reach * side * k / half - Ahead) * _along.Z);
                    if (push == Vector2.Zero) continue;
                    free = false;
                    if (push.LengthSquared() > _aside.LengthSquared())
                    {
                        _aside = push;
                        Scrapes(circle, radius);
                    }
                    // It undoes the way into the obstacle, and no more: a car that got into something, or is on its way out of it, only eases out
                    var away = Vector2.Normalize(push);
                    float into = -Vector2.Dot(was + Left(ahead * (reach * side * k / half - Ahead)) * turning, away);
                    float length = Math.Min(push.Length(), Math.Max((Math.Max(into, 0) + EaseOut) * dt - pushed[half + side * k], 0));
                    pushed[half + side * k] += length;
                    Stop(push, circle, radius);
                    push = away * length;
                    if ((k == 0 || side > 0) && push.LengthSquared() >= frontPush.LengthSquared()) frontPush = push;
                    if ((k == 0 || side < 0) && push.LengthSquared() >= rearPush.LengthSquared()) rearPush = push;
                }
            if (free) break;
            touched = true;
            // moving the two ends apart from each other also turns the car, so its nose swings along a wall
            front += frontPush;
            rear += rearPush;
            _position = (front + rear) / 2;
            var d = front - rear;
            _heading += MathF.IEEERemainder(MathF.Atan2(d.Y, d.X) - _heading, 2 * MathF.PI);
        }
        if (!touched) return;
        _velocity *= MathF.Exp(-Handling.WallDrag * dt);
    }

    /// <summary>Where the body rubs on something solid in the last step, how fast it slides over that, and the way off it. Null: nowhere. For whoever draws; nothing here depends on it.</summary>
    public (Vector3 At, Vector3 Slides, Vector3 Off)? Scrape { get; private set; }

    /// <summary>_aside: the way out of the wall that this circle touches.</summary>
    void Scrapes(Vector2 circle, float radius)
    {
        var n = Vector2.Normalize(_aside);
        var at = circle - n * radius;
        var slides = _velocity + Left(at - (_position + Direction(_heading) * Ahead)) * _turning;
        Scrape = (new(at, _rise + Heavy), new(slides - n * Vector2.Dot(slides, n), 0), new(n, 0));
    }

    /// <summary>Takes away the speed with which a part of the car runs into the wall. Off center, that also turns the car.</summary>
    void Stop(Vector2 push, Vector2 circle, float radius)
    {
        if (push == Vector2.Zero) return;
        var n = Vector2.Normalize(push);
        var arm = circle - n * radius - (_position + Direction(_heading) * Ahead);
        float into = Vector2.Dot(_velocity + Left(arm) * _turning, n), lever = Cross(arm, n);
        if (into >= 0) return;
        var hit = n * (-into * (1 + Handling.WallBounce) / (1 + lever * lever / Inertia));
        Push(arm, hit);
        Kick(hit);
        if (Struck != null && hit.LengthSquared() > Presses * Presses)
        {
            var (from, to) = Extent(_solid, circle - n * radius, n, _rise);
            Strikes(arm, hit, from, to, Endless);
        }
    }

    /// <summary>
    /// The body in the air or tipped over: its corners are solid. What they touch takes the speed into it, rubs, and so turns the car or lets it lean.
    /// A car on its wheels has its springs, its bumpers and its circles instead, until it leans far at a wall: its roof stays out of that.
    /// </summary>
    void Lean(float dt)
    {
        float leans = Math.Max(MathF.Abs(_pitch - _planePitch), MathF.Abs(_roll - _planeRoll));
        _walled = leans > Leans && (_walled || _aside != Vector2.Zero);
        if (!_off && !_walled && CarState.Tips(leans, 0) == 0) return;
        Vector3 ahead = new(Direction(_heading), 0), left = new(-ahead.Y, ahead.X, 0);
        var (along, across, up) = CarState.Axes(_pitch, _roll);
        (along, across, up) = (Turned(along), Turned(across), Turned(up));
        Vector3 Turned(Vector3 v) => ahead * v.X + left * v.Y + Vector3.UnitZ * v.Z;
        var middle = new Vector3(_position, Body(new(-Ahead, 0)));
        var mass = new Vector3(_position + Direction(_heading) * Ahead, _rise);

        Span<(Vector3 Arm, Vector3 Out, float Deep, Vector3 Own)> hits = stackalloc (Vector3, Vector3, float, Vector3)[Values.Corners.Length];
        int count = 0;
        var free = Vector3.Zero;
        foreach (var c in Values.Corners)
        {
            var own = new Vector3(c.X * Values.Length / 2, c.Y * Values.Width / 2, c.Z);
            var at = middle + along * own.X + across * own.Y + up * own.Z;
            var (way, deep) = _solid.Inside(at);
            if (deep <= 0) continue;
            // hooked over an edge that the rest of the car is on the other side of: the edge only carries it there, and does not hold it, so it tips off
            var aside = new Vector2(way.X, way.Y);
            // got through a thin wall that the wheels stand beside: its far side doesn't hold it either
            if (!_off && way.Z == 0 && Vector2.Dot(aside, new(at.X - mass.X, at.Y - mass.Y)) > 0) continue;
            if (Vector2.Dot(aside, _aside) < 0)
            {
                if (way.Z > .2f) (way, deep) = (Vector3.UnitZ, deep * way.Z);
                else if (_aside.Length() > .1f) continue;
            }
            hits[count++] = (at - mass, way, deep, own);
        }
        if (count == 0) return;
        // a car that came to rest on its side or its roof rolls back onto its wheels
        if (up.Z < .3f && _velocity.Length() < 3 && MathF.Abs(_rollSpeed) < 1.5f) _rollSpeed -= MathF.Sign(_roll) * 30 * dt;
        for (int pass = 0; pass < 6; pass++)
            for (int i = 0; i < count; i++)
            {
                var (arm, way, _, own) = hits[i];
                float into = -Vector3.Dot(Speed(arm), way);
                if (into <= 0) continue;
                float hit = into / Yields(arm, way);
                Hit(arm, way * hit);
                var rubs = Speed(arm);
                rubs -= way * Vector3.Dot(rubs, way);
                if (Struck != null && way.Z > .5f) _fall.Add(own, Own(way), hit, Own(rubs));
                if (way.Z > .5f) Scrape = (mass + arm, rubs, way);
                float slides = rubs.Length();
                if (slides > 1e-4f) Hit(arm, rubs / slides * -Math.Min(Rubs * hit, slides / Yields(arm, rubs / slides)));
            }
        // what got inside eases out, by as much as the deepest corner on each side needs
        for (int i = 0; i < count; i++)
        {
            float needs = hits[i].Deep - Skin - Vector3.Dot(free, hits[i].Out);
            if (needs > 0) free += hits[i].Out * needs;
        }
        float far = free.Length();
        if (far == 0) return;
        free *= Math.Min(EaseOut * dt / far, .2f);
        _position += new Vector2(free.X, free.Y);
        _rise += free.Z;

        Vector3 Own(Vector3 v) => new(Vector3.Dot(v, along), Vector3.Dot(v, across), Vector3.Dot(v, up));
        Vector3 Speed(Vector3 arm) => new Vector3(_velocity, _riseSpeed) + Vector3.Cross(Vector3.UnitZ * _turning + left * _pitchSpeed + along * _rollSpeed, arm);
        // the speed that a push of 1 there gives to that place
        float Yields(Vector3 arm, Vector3 way)
        {
            var lever = Vector3.Cross(arm, way);
            float turn = lever.Z, pitch = Vector3.Dot(lever, left), roll = Vector3.Dot(lever, along);
            return 1 + turn * turn / Inertia + pitch * pitch / Values.PitchInertia + roll * roll / Values.RollInertia;
        }
        void Hit(Vector3 arm, Vector3 push)
        {
            var lever = Vector3.Cross(arm, push);
            _velocity += new Vector2(push.X, push.Y);
            _riseSpeed += push.Z;
            _turning += lever.Z / Inertia;
            _pitchSpeed += Vector3.Dot(lever, left) / Values.PitchInertia;
            _rollSpeed += Vector3.Dot(lever, along) / Values.RollInertia;
        }
    }
}
