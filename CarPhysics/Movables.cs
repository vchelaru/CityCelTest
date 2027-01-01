using System.Numerics;

namespace CarPhysics;

/// <summary>What can be pushed around, such as a crate. Its solid is in the coordinates of its model, which stands on the ground.</summary>
public sealed record MovableKind(string Name, float Mass, Solid Solid)
{
    /// <summary>Grip on the ground and on others, compared with its weight.</summary>
    public float Grip { get; init; } = .5f;
    /// <summary>How much of the speed of a hit comes back, 0 to 1.</summary>
    public float Bounce { get; init; } = .3f;
    /// <summary>How far a hit by the car goes upward instead of ahead: 0 not at all, 1 by 45 degrees.</summary>
    public float Lift { get; init; }
    /// <summary>Share of its speed that the air takes per second.</summary>
    public float Drag { get; init; } = .1f;
    /// <summary>Where its tires stand, for a car. They hold less along the car than across it.</summary>
    public Vector3[] Wheels { get; init; } = [];
    public float WheelRadius { get; init; }
    public float GripAlong { get; init; } = .5f;
    public float GripAcross { get; init; } = .5f;
    /// <summary>Of a car: how often its body swings on its springs in a second, when a hit or its sliding tires make it lean. 0: it is stiff.</summary>
    public float Spring { get; init; }
    /// <summary>Of a car on its wheels: how much harder the wind pushes it than others of its size, as with a tall flat side.</summary>
    public float Catches { get; init; } = 1;
    /// <summary>Nothing moves it: a train. It is only where Drive puts it, pushes what is in its way, and never wakes.</summary>
    public bool Fixed { get; init; }
    /// <summary>A small thing that fell off a car: it makes no car move that nothing else has hit, and traffic drives over it.</summary>
    public bool Slight { get; init; }
    /// <summary>It gets dents and is no car: hits on it are told to Broken.</summary>
    public bool Breaks { get; init; }
    /// <summary>It stands in the world as parked cars and vending machines do, see Standing, but is none of them.</summary>
    public bool Stands { get; init; }
    /// <summary>The car of another player, see SetGuests. The wind leaves it to that one's computer.</summary>
    public bool Guided { get; init; }
}

/// <summary>One thing where it begins. Position: from 0,0. Height: of what it stands on. Color: for whoever draws it.</summary>
public readonly record struct Placed(string Kind, Vector2 Position, float Height, float Heading, string Color = "-");

/// <summary>
/// One that stands in the world as a part of it, until something hits it: a parked car, a vending machine, or what stands loose before a house. X, Y: from 0,0, which nothing else has too. The world is
/// asked for those near something that moves, so no list has them all.
/// </summary>
public readonly record struct Standing(string Kind, double X, double Y, float Height, float Heading, string Color)
{
    public (double, double) Key => (X, Y);
}

/// <summary>What a car is to the things that it hits, for one step.</summary>
public struct Hitter
{
    public Solid Solid;
    /// <summary>The center of mass, from the origin.</summary>
    public Vector3 At;
    public Quaternion Turn;
    /// <summary>Kilograms, and resistance to turning for each of them.</summary>
    public float Mass, Inertia;
    /// <summary>Before and after the hits. Up and down the car is not moved.</summary>
    public Vector3 Velocity;
    public float Turning;
    /// <summary>How fast it is moved out of what it is inside of, without getting that speed.</summary>
    public Vector2 Out;
    public float TurningOut;
}

/// <summary>
/// Things that a car can push, knock over and shove around, and that push each other. They move in the steps of the car. What nobody
/// touches sleeps, and costs nothing. In one step: find where things touch, find the pushes there that together stop them from going
/// into each other, and move everything. A push acts on both sides alike, so momentum stays, but for what the ground and walls take.
/// Things that are awake count from the origin of the car, and one that sleeps from its own, so that all are exact far from 0,0.
/// </summary>
public sealed partial class Movables
{
    const float Gravity = 9.81f, Cell = 4;
    const int Rounds = 14, RoundsOut = 5;               // of looking for the pushes
    const float Hit = .8f;                              // m/s from which on something bounces
    const float Slack = .004f, FastestOut = 3;          // m that things may be inside each other, and m/s at which they leave
    const float Smooth = .05f;                          // grip of what lies on a car. The solid of a truck is a slope over its bed, where a box must not come to rest
    const float Under = .5f;                            // the car touches something from above when it pushes this steeply down, 1 being straight
    const float Quiet = .07f, Rest = .5f;               // m/s below which something rests, and seconds until it sleeps
    const float Held = .02f, Gives = .01f;              // share of its weight from which on something holds a thing that sleeps, and m that this may move before the thing wakes
    const float Leans = .5f;                            // m/s: what touches the car of another player slower than this only leans against it
    const float Fastest = 30;                           // rad/s
    const float Firm = .5f, Farthest = .26f;            // of the springs of a car: how firmly its shock absorbers hold, and radians until they are pressed together

    struct Body
    {
        public MovableKind Kind;
        public Vector2 Origin;
        public Vector3 At, Before, Velocity, Spin, Out, SpinOut;
        public Quaternion Turn, TurnBefore;
        public Turned Axes;
        public Vector3 Light, Loose;                    // 1 / mass for each direction; 1 / inertia around its own axes
        public Vector2 Lean, LeanBefore, LeanSpeed;     // of a car's body on its wheels, pitch and roll. No push depends on it
        public Vector2 Shoved, Held;                    // what others and what the ground did to its speed in this step, ahead and left
        public Vector3 Stopped;                         // what a car that somebody drove lost when it was hit, before the pushes
        public float Knocked;                           // the speed that others took or gave in this step
        public Struck Hit;
        public Fall Fall;
        public Jolt Jolt;
        public float Still;
        public Vector2 Rested;                          // the wind that gets it no farther
        public float Gets;                              // m/s along the wind over the last second or so, and at most 1
        public bool Awake, Fresh, Touched, Blown;
        public bool Carried, Left;                      // the wind has pushed it since it woke; the wind has others that are closer to the car
        public long Cell;
        public int Next, Previous;                      // in its cell
        public int Order;                               // in _awake
        public int Island;
        public bool Leaning;                            // it sleeps on or against something in _holds
        public bool Met;                                // of a guest: the driven car touched it, pushed it by this in kg m/s, around its middle by this, and at these places
        public Vector2 Gave, GaveAt;
        public float GaveTurn, GavePush;
        public bool Passes;                             // of a guest, see Pass
        public int Woke;                                // of a guest: one more than the number of a thing that it woke, see Woke

        public readonly Vector3 VelocityAt(Vector3 arm) => Velocity + Vector3.Cross(Spin, arm);
        public readonly Vector3 OutAt(Vector3 arm) => Out + Vector3.Cross(SpinOut, arm);
        public readonly Vector3 Turns(Vector3 v) => Axes.Out(Axes.In(v) * Loose);
        public void Push(Vector3 arm, Vector3 push)
        {
            Velocity += Light * push;
            Spin += Turns(Vector3.Cross(arm, push));
        }
        public void MoveOut(Vector3 arm, Vector3 push)
        {
            Out += Light * push;
            SpinOut += Turns(Vector3.Cross(arm, push));
        }
    }

    struct Contact
    {
        public int A, B;                                // B: Ground, or the number of bodies for the car
        public long Key;
        public Vector3 ArmA, ArmB, Normal, Along, Across, Own;             // the normal pushes A away. Own: the place in A's own directions
        public float Apart, Leave, GripAlong, GripAcross;                  // Leave: the least speed apart after the step
        public float Mass, MassAlong, MassAcross, Push, PushAlong, PushAcross, PushOut;
        public bool Below;                              // under the car: it only moves out
    }

    /// <summary>What holds one that sleeps, and where that was then.</summary>
    readonly record struct Hold(int One, int By, Solid Solid, Vector2 Origin, Vector3 At, Quaternion Turn);

    const int Ground = -1;
    readonly Placed[] _placed;
    readonly IReadOnlyDictionary<string, MovableKind> _kinds;
    Body[] _bodies;                                     // those placed, then the car, then those that stood in the world until they were hit
    int[] _awake;
    int _all;                                           // of the bodies
    const int Spare = 64;                               // bodies that there is room for before a step: more never get hit in one
    readonly List<Standing> _hit = new(), _standing = new();             // of the bodies behind the car; and those near something that moves
    readonly HashSet<(double, double)> _gone = new();
    int _count;                                         // of those awake
    readonly Dictionary<long, int> _cells;              // the first body in each
    Contact[] _contacts = new Contact[1024], _old = new Contact[1024];
    int _found, _was;
    readonly Dictionary<long, int> _first = new(1024);  // of the old contacts with each key
    readonly List<Hold> _holds = new();                 // what each one that sleeps lies on or leans against, but for the ground
    readonly int[] _fixed;                              // those that nothing moves. They are in no cell, since they are few and large
    readonly float _widestPlaced, _widestKind;
    float _widest;
    Vector2 _origin;
    IWorld _world = null!, _whole = null!;              // without what gives way, and with it

    public Movables(IEnumerable<Placed> placed, IReadOnlyDictionary<string, MovableKind> kinds)
    {
        _placed = placed.ToArray();
        _kinds = kinds;
        _bodies = new Body[_placed.Length + 1 + Spare];
        _awake = new int[_bodies.Length];
        _cells = new(_placed.Length + 1);
        for (int i = 0; i < _placed.Length; i++) _bodies[i].Kind = kinds[_placed[i].Kind];
        _fixed = Enumerable.Range(0, _placed.Length).Where(i => _bodies[i].Kind.Fixed).ToArray();
        _widestPlaced = _bodies.Take(_placed.Length).Where(b => !b.Kind.Fixed).Select(b => b.Kind.Solid.Radius).DefaultIfEmpty(0).Max();
        _widestKind = kinds.Values.Where(k => !k.Fixed).Select(k => k.Solid.Radius).DefaultIfEmpty(0).Max();
        (_lightest, _lightestStanding) = (Least(kinds.Values.Where(k => !k.Fixed)), Least(kinds.Values.Where(k => k.Wheels.Length > 0 || k.Breaks || k.Stands)));
        Reset();
    }

    /// <summary>Of those that were placed. Their numbers begin at 0, and those of the pushed ones at Pushed(0).</summary>
    public int Count => _placed.Length;
    public int Awake => _count;
    public Placed Begins(int i) => i < Count ? _placed[i] : _hit[i - Count - 1] is var s ? new(s.Kind, new((float)s.X, (float)s.Y), s.Height, s.Heading, s.Color) : default;

    /// <summary>How many that stood in the world were hit since the beginning, in that order, and the number of one of them.</summary>
    public int PushedCount => _hit.Count;
    public int Pushed(int k) => Count + 1 + k;
    public Standing Stood(int k) => _hit[k];
    /// <summary>Where those stood. For IWorld.Without.</summary>
    public HashSet<(double X, double Y)> Gone => _gone;
    public MovableKind Kind(int i) => _bodies[i].Kind;

    /// <summary>How often everything began again.</summary>
    public int Resets { get; private set; }

    /// <summary>Everything back to where it began, asleep.</summary>
    public void Reset()
    {
        Resets++;
        (_count, _found, _was, _all, _widest, _steps, _asked) = (0, 0, 0, Count + 1, _widestPlaced, 0, (double.MaxValue, 0));
        _hit.Clear();
        _gone.Clear();
        _first.Clear();
        _cells.Clear();
        _holds.Clear();
        for (int i = 0; i < _placed.Length; i++)
        {
            var p = _placed[i];
            var origin = Car.Near(p.Position);
            _bodies[i] = Asleep(_bodies[i].Kind, origin, new(p.Position - origin, p.Height), p.Heading);
            if (!_bodies[i].Kind.Fixed) Link(i);
        }
        GuestsBack();
    }

    static Body Asleep(MovableKind kind, Vector2 origin, Vector3 stands, float heading)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, heading);
        var at = stands + Vector3.Transform(kind.Solid.Center, turn);
        return new Body
        {
            Kind = kind, Origin = origin, At = at, Before = at, Turn = turn, TurnBefore = turn, Axes = Turned.Of(turn), Fresh = true,
            Light = kind.Fixed ? default : new(1 / kind.Mass), Loose = kind.Fixed ? default : Vector3.One / (kind.Solid.Inertia * kind.Mass),
        };
    }

    /// <summary>Did it move since the last time that somebody asked? Then it has to be drawn anew. tell: false to ask without being the one who draws.</summary>
    public bool Moved(int i, bool tell = true)
    {
        ref var b = ref _bodies[i];
        bool moved = b.Awake || b.Fresh;
        if (tell) b.Fresh = false;
        return moved;
    }

    /// <summary>Where the model stands, counted from an origin, and how it is turned. share: from the step before, 0, to the last one, 1.</summary>
    public (Vector3 At, Quaternion Turn) Place(int i, Vector2 origin, float share = 1)
    {
        ref readonly var b = ref _bodies[i];
        var turn = share >= 1 ? b.Turn : Quaternion.Slerp(b.TurnBefore, b.Turn, share);
        var at = share >= 1 ? b.At : Vector3.Lerp(b.Before, b.At, share);
        return (new Vector3(b.Origin - origin, 0) + at - Vector3.Transform(b.Kind.Solid.Center, turn), turn);
    }

    /// <summary>How far the body of a car leans on its springs, from its wheels: pitch, nose down, and roll, left side up.</summary>
    public Vector2 Lean(int i, float share = 1) => Vector2.Lerp(_bodies[i].LeanBefore, _bodies[i].Lean, share);

    /// <summary>Where to draw the body of a car that leans over its wheels. sag: how far it always does, as Lean. They, and all that has no springs, are at Place.</summary>
    public (Vector3 At, Quaternion Turn) Leaning(int i, Vector2 origin, float share = 1, Vector2 sag = default)
    {
        var (at, turn) = Place(i, origin, share);
        var lean = Lean(i, share) + sag;
        if (lean == Vector2.Zero) return (at, turn);
        // around its middle, as high as the wheels, so that none moves along in its well. Where one is at the top of that, the corner goes up
        var kind = _bodies[i].Kind;
        var middle = kind.Solid.Center with { Z = kind.WheelRadius };
        Span<Vector3> wheels = stackalloc Vector3[kind.Wheels.Length];
        for (int k = 0; k < wheels.Length; k++)
        {
            float x = kind.Wheels[k].X - middle.X, y = kind.Wheels[k].Y;
            wheels[k] = new(x, y, x * MathF.Sin(lean.X) - y * MathF.Sin(lean.Y));
        }
        var by = CarState.Fit(wheels, kind.Solid.Inertia.Y, kind.Solid.Inertia.X);
        var leans = Quaternion.CreateFromAxisAngle(Vector3.UnitY, lean.X + by.X) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, lean.Y + by.Y);
        return (at + Vector3.Transform(middle - Vector3.Transform(middle, leans) + Vector3.UnitZ * by.Z, turn), turn * leans);
    }

    /// <summary>m from the car that is driven, to one of them and to a place.</summary>
    public float FromCar(int i) => FromCar(_bodies[i].Origin, _bodies[i].At);
    public float FromCar(Vector2 origin, Vector3 at) => Vector3.Distance(at + new Vector3(origin - _origin, 0), _bodies[Count].At);

    /// <summary>What everything awake counts from now.</summary>
    public Vector2 Origin => _origin;

    public (Vector3 Velocity, Vector3 Spin) Motion(int i) => (_bodies[i].Velocity, _bodies[i].Spin);

    /// <summary>The speed that hits took from a car or gave to it in the last step, in m/s, if it is awake. For whoever draws; nothing here depends on it.</summary>
    public float Knocked(int i) => _bodies[i].Knocked;

    /// <summary>It is drawn anew, although it doesn't move.</summary>
    public void Again(int i) => _bodies[i].Fresh = true;

    public bool IsAwake(int i) => _bodies[i].Awake;

    /// <summary>The number of one of those awake, by its place among them.</summary>
    public int AwakeOne(int k) => _awake[k];

    /// <summary>
    /// The tires of a car after the last step, front left, front right, rear left, rear right, as those of the car that is driven. Ahead they roll,
    /// so only Sideways is their slide. False: it has none, or lies on its side or roof.
    /// </summary>
    public bool Tires(int i, Vector2 origin, Span<WheelContact> tires)
    {
        ref readonly var b = ref _bodies[i];
        var wheels = b.Kind.Wheels;
        if (!b.Awake || wheels.Length != tires.Length || b.Axes.Z.Z < .7f) return false;
        tires.Clear();
        var rolls = Vector2.Normalize(new(b.Axes.X.X, b.Axes.X.Y));
        var left = new Vector2(-rolls.Y, rolls.X);
        float rests = b.Kind.Mass * Gravity * (float)Car.Step / wheels.Length;       // what a wheel carries in a step at rest
        for (int n = 0; n < _found; n++)
        {
            ref readonly var c = ref _contacts[n];
            int wheel = ((int)c.Key & ~(1 << 30)) - 300;
            if (c.A != i || c.B != Ground || wheel < 0 || wheel >= wheels.Length || c.Push <= 0) continue;
            var arm = b.Axes.Out(wheels[wheel] - b.Kind.Solid.Center);
            var at = b.At + arm;
            var g = _world.GroundAt(new Vector2(at.X, at.Y), at.Z + .1f);
            var v = b.VelocityAt(arm);
            tires[wheel] = new(new Vector2(at.X, at.Y) + b.Origin - origin, g.Height, g.Surface, rolls, c.Push / rests, Vector2.Dot(new(v.X, v.Y), left), 0, g.Slope);
        }
        return true;
    }

    /// <summary>
    /// Moves one that sleeps for somebody who steers it, such as a car of the traffic: where its model stands, from an origin, and its speed. A
    /// hit wakes it, and from then on it moves by itself until it sleeps again.
    /// </summary>
    public void Drive(int i, Vector2 origin, Vector3 at, Quaternion turn, Vector3 velocity)
    {
        ref var b = ref _bodies[i];
        (b.Before, b.TurnBefore, b.LeanBefore) = (b.At + new Vector3(b.Origin - origin, 0), b.Turn, b.Lean);
        b.Leaning = false;
        b.Lean = b.Lean.LengthSquared() < 1e-8f ? default : b.Lean * .97f;                  // what was left of it on a slope
        (b.Origin, b.At, b.Turn, b.Axes, b.Velocity, b.Fresh, b.Rested) = (origin, at + Vector3.Transform(b.Kind.Solid.Center, turn), turn, Turned.Of(turn), velocity, true, default);
        if (b.Kind.Fixed || Key(Index(b.Origin.X, b.At.X), Index(b.Origin.Y, b.At.Y)) == b.Cell) return;
        Unlink(i);
        Link(i);
    }

    /// <summary>
    /// One that lay out of the world comes into it, or one that was used before once more: a box of this size and mass, which moves like this. At: the middle of its lower side, from an origin. Size 0: it keeps the size and mass of its kind.
    /// </summary>
    public readonly record struct Thrown(int Body, Vector3 Size, float Mass, Vector2 Origin, Vector3 At, Quaternion Turn, Vector3 Velocity, Vector3 Spin);

    /// <summary>The height of a thing that isn't there. One that lies still and is thrown there sleeps at once.</summary>
    public const float Nowhere = -1000;

    public void Throw(in Thrown t)
    {
        ref var b = ref _bodies[t.Body];
        var kind = t.Size == default ? b.Kind : b.Kind with { Mass = t.Mass, Solid = Solid.Box(t.Size.X, t.Size.Y, t.Size.Z), Slight = t.Size.X * t.Size.Y * t.Size.Z < .03f };
        var one = Asleep(kind, t.Origin, default, 0);
        (one.Turn, one.TurnBefore, one.Axes) = (t.Turn, t.Turn, Turned.Of(t.Turn));
        one.At = one.Before = t.At + Vector3.Transform(kind.Solid.Center, t.Turn);
        (one.Velocity, one.Spin) = (t.Velocity, t.Spin);
        Unlink(t.Body);
        if (b.Awake)
        {
            one.At = one.Before += new Vector3(one.Origin - _origin, 0);
            (one.Origin, one.Awake, one.Order) = (_origin, true, b.Order);
        }
        bool awake = b.Awake;
        b = one;
        Link(t.Body);
        if (!awake && t.At.Z > Nowhere) Wake(t.Body, 0);
    }

    /// <summary>Where the things are that move.</summary>
    public Vector2[] AwakeAt() => Array.ConvertAll(_awake[.._count], i => _bodies[i].Origin + new Vector2(_bodies[i].At.X, _bodies[i].At.Y));

    /// <summary>Energy of everything that is awake, in joules: of its height and its motion.</summary>
    public double Energy()
    {
        double sum = 0;
        for (int k = 0; k < _count; k++)
        {
            ref readonly var b = ref _bodies[_awake[k]];
            sum += b.Kind.Mass * (Gravity * b.At.Z + b.Velocity.LengthSquared() / 2) + Turning(b, b.Spin);
        }
        return sum;
    }

    static float Turning(in Body b, Vector3 spin)
    {
        var own = b.Axes.In(spin);
        return Vector3.Dot(own * own, b.Kind.Solid.Inertia) * b.Kind.Mass / 2;
    }

    // ------------------------------------------------------------ who is near
    static long Key(int x, int y) => ((long)x << 32) | (uint)y;
    static int Index(float origin, float at) => (int)(origin / Cell) + (int)MathF.Floor(at / Cell);

    void Link(int i)
    {
        ref var b = ref _bodies[i];
        b.Cell = Key(Index(b.Origin.X, b.At.X), Index(b.Origin.Y, b.At.Y));
        b.Previous = -1;
        b.Next = _cells.TryGetValue(b.Cell, out int first) ? first : -1;
        if (b.Next >= 0) _bodies[b.Next].Previous = i;
        _cells[b.Cell] = i;
    }

    void Unlink(int i)
    {
        ref var b = ref _bodies[i];
        if (b.Next >= 0) _bodies[b.Next].Previous = b.Previous;
        if (b.Previous >= 0) _bodies[b.Previous].Next = b.Next;
        else if (b.Next >= 0) _cells[b.Cell] = b.Next;
        else _cells.Remove(b.Cell);
    }

    /// <summary>Wakes everything, for tests: what stands well stays as it is.</summary>
    public void WakeAll(Vector2 origin = default)
    {
        MoveOrigin(origin);
        for (int i = 0; i < _all; i++) if (i != Count && !_bodies[i].Awake && !_bodies[i].Kind.Fixed) Wake(i, 0);
    }

    /// <summary>Sets one that is awake spinning, in radians per second.</summary>
    public void Turn(int i, Vector3 spin) => _bodies[i].Spin = spin;

    void Wake(int i, float dt)
    {
        ref var b = ref _bodies[i];
        (b.Awake, b.Still, b.Order, b.Gets, b.Carried, b.Left, b.Leaning) = (true, 0, _count, 1, false, false, false);
        b.At += new Vector3(b.Origin - _origin, 0);
        (b.Origin, b.Before, b.TurnBefore) = (_origin, b.At, b.Turn);
        _awake[_count++] = i;
        Begin(ref b, dt);
    }

    static void Begin(ref Body b, float dt)
    {
        b.Velocity.Z -= Gravity * dt;
        b.Velocity *= 1 - b.Kind.Drag * dt;
        b.Spin *= 1 - (b.Kind.Drag + .2f) * dt;
        (b.Out, b.SpinOut, b.Touched, b.Blown) = (default, default, false, false);
    }

    void MoveOrigin(Vector2 origin)
    {
        if (origin == _origin) return;
        for (int k = 0; k < _count; k++)
        {
            ref var b = ref _bodies[_awake[k]];
            var by = new Vector3(b.Origin - origin, 0);
            b.At += by;
            b.Before += by;
            b.Origin = origin;
        }
        _origin = origin;
    }

    // ------------------------------------------------------------ one step
    /// <summary>One step without a car.</summary>
    public void Step(float dt, IWorld near, Vector2 origin = default)
    {
        var none = new Hitter();
        Step(dt, near, origin, ref none);
    }

    /// <summary>near: the world, counted from origin. Returns whether the car touched anything, and its new motion is in car then.</summary>
    public bool Step(float dt, IWorld near, Vector2 origin, ref Hitter car)
    {
        MoveOrigin(origin);
        (_whole, _world) = (near, near.Fixed);
        if (_all + Spare > _bodies.Length)
        {
            Array.Resize(ref _bodies, _bodies.Length * 2 + Spare);
            Array.Resize(ref _awake, _bodies.Length);
        }
        (_old, _contacts, _was, _found) = (_contacts, _old, _found, 0);
        bool blows = Air * Wind.LengthSquared() > _lightest;
        if (_holds.Count > 0) Drop(car);
        if (blows) Lift(car.At);
        for (int k = 0; k < _count; k++)
        {
            ref var b = ref _bodies[_awake[k]];
            (b.Before, b.TurnBefore, b.LeanBefore) = (b.At, b.Turn, b.Lean);
            Begin(ref b, dt);
            if (blows) Blow(ref b, car.At, dt);
        }
        foreach (int i in _fixed)
        {
            ref var b = ref _bodies[i];
            b.At += new Vector3(b.Origin - _origin, 0);
            b.Origin = _origin;
            if (b.Velocity != default) Wakes(b, dt);
        }
        if (car.Solid != null) Meet(car, dt);
        if (_guestAt.Count > 0) GuestsWake(car, dt);
        if (_count + _found == 0) return false;

        _first.Clear();
        for (int i = _was - 1; i >= 0; i--) _first[_old[i].Key] = i;
        int withCar = _found;
        for (int k = 0; k < _count; k++)                // it grows as things wake each other
        {
            Stand(_awake[k], dt);
            Meet(_awake[k], dt);
        }
        for (int i = 0; i < _found; i++) Prepare(ref _contacts[i], dt);
        // the pushes of the step before are a good beginning
        for (int i = 0; i < _found; i++) Push(_contacts[i], _contacts[i].Normal * _contacts[i].Push + _contacts[i].Along * _contacts[i].PushAlong + _contacts[i].Across * _contacts[i].PushAcross);
        for (int round = 0; round < Rounds; round++)
            for (int i = 0; i < _found; i++) Solve(ref _contacts[i]);
        for (int round = 0; round < RoundsOut; round++)
            for (int i = 0; i < _found; i++) SolveOut(ref _contacts[i], dt);
        Move(dt);
        Swing(dt);
        Sleep(dt);

        bool touched = false;
        for (int i = 0; i < withCar; i++) touched |= _contacts[i].Push > 0 || _contacts[i].PushOut > 0;
        _blows.Clear();
        if (touched)
        {
            for (int i = 0; i < withCar; i++)
            {
                if (_contacts[i].Push <= 0) continue;
                _blows.Add((_contacts[i].ArmB, -_contacts[i].Normal * _contacts[i].Push, _contacts[i].A));
                Meets(_contacts[i]);
            }
            ref readonly var c = ref _bodies[Count];
            (car.Velocity, car.Turning, car.Out, car.TurningOut) = (c.Velocity, c.Spin.Z, new(c.Out.X, c.Out.Y), c.SpinOut.Z);
        }
        return touched;
    }

    readonly List<(Vector3 Arm, Vector3 Push, int Body)> _blows = new();
    /// <summary>What touched the car in the last step in which it touched anything: where, from its center of mass, how hard, in kg m/s, and which body.</summary>
    internal List<(Vector3 Arm, Vector3 Push, int Body)> Blows => _blows;

    internal Vector2 Middle(int i, Vector2 origin) => new Vector2(_bodies[i].At.X, _bodies[i].At.Y) + _bodies[i].Origin - origin;

    /// <summary>The way of a push into it, in its own directions ahead and left.</summary>
    internal Vector2 Pushed(int i, Vector2 push) => _bodies[i].Axes.In(new(push, 0)) is var own ? new(own.X, own.Y) : default;

    /// <summary>How far it reaches from its middle along this way, and how high it is.</summary>
    internal (float From, float To, float High) Across(int i, Vector2 way)
    {
        return Across(_bodies[i].Kind.Solid, _bodies[i].Axes, way);
    }

    static (float From, float To, float High) Across(Solid solid, in Turned axes, Vector2 way)
    {
        float from = 0, to = 0, low = 0, high = 0;
        foreach (var c in solid.Corners)
        {
            var p = axes.Out(c);
            float at = Vector2.Dot(new(p.X, p.Y), way);
            (from, to, low, high) = (Math.Min(from, at), Math.Max(to, at), Math.Min(low, p.Z), Math.Max(high, p.Z));
        }
        return (from, to, high - low);
    }

    /// <summary>Is any of them inside the car, or will it be within these seconds, when it moves on as it does? least: kg, lighter ones don't count.</summary>
    public bool Holds(in Hitter car, Vector2 origin, float soon = 0, float least = 0)
    {
        var axes = Turned.Of(car.Turn);
        Span<Solid.Touch> touches = stackalloc Solid.Touch[4];
        for (int i = 0; i < _all; i++)
        {
            if (i == Count || _bodies[i].Kind is { } kind && kind.Mass < least) continue;
            ref readonly var b = ref _bodies[i];
            var to = car.At - b.At - new Vector3(b.Origin - origin, 0);
            float far = b.Kind.Solid.Radius + car.Solid.Radius;
            bool moves = soon > 0 && b.Velocity.LengthSquared() > 1;
            for (float t = 0; t <= (moves ? soon : 0); t += .1f)
            {
                var then = to - b.Velocity * t;
                if (then.LengthSquared() > far * far) continue;
                int n = Solid.Between(b.Kind.Solid, b.Axes, car.Solid, axes, then, 0, touches);
                for (int k = 0; k < n; k++) if (touches[k].Apart < -.01f) return true;
            }
        }
        return false;
    }

    /// <summary>Where the car touches things. One that sleeps wakes when the car moves into it, and not when it only stands against it.</summary>
    void Meet(in Hitter car, float dt)
    {
        _hitter = car.Solid;
        ref var c = ref _bodies[Count];
        c = new Body
        {
            At = car.At, Velocity = car.Velocity, Spin = new(0, 0, car.Turning), Turn = car.Turn, Axes = new(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ),
            Light = new(1 / car.Mass, 1 / car.Mass, 0), Loose = new(0, 0, 1 / (car.Mass * car.Inertia)),
        };
        var axes = Turned.Of(car.Turn);
        Span<Solid.Touch> touches = stackalloc Solid.Touch[4];
        float pace = (car.Velocity.Length() + MathF.Abs(car.Turning) * car.Solid.Radius) * dt;
        for (int k = Around(car.At, car.Solid.Radius + pace) - 1; k >= 0; k--)
            if (Stands(_standing[k])) Keep(_standing[k], Touches(car, axes, _bodies[_all], pace, dt, touches, out _, out bool moves) > 0 && moves);
        float reach = car.Solid.Radius + _widest + pace + .5f;
        for (int x = Index(_origin.X, car.At.X - reach); x <= Index(_origin.X, car.At.X + reach); x++)
            for (int y = Index(_origin.Y, car.At.Y - reach); y <= Index(_origin.Y, car.At.Y + reach); y++)
                for (int i = _cells.TryGetValue(Key(x, y), out int first) ? first : -1; i >= 0; i = _bodies[i].Next) Meet(car, axes, i, pace, dt, touches);
        foreach (int i in _fixed) Meet(car, axes, i, pace, dt, touches);
    }

    void Meet(in Hitter car, in Turned axes, int i, float pace, float dt, Span<Solid.Touch> touches)
    {
        ref readonly var c = ref _bodies[Count];
        ref var b = ref _bodies[i];
        if (b.Passes) return;
        int n = Touches(car, axes, b, pace, dt, touches, out var to, out bool moves);
        if (n == 0) return;
        if (!b.Awake && !b.Kind.Fixed)
        {
            if (!moves) return;
            // one that somebody drives stops against the car, and doesn't shove it along
            var was = b.Velocity;
            for (int k = 0; k < n; k++) b.Velocity -= touches[k].Normal * Math.Min(Vector3.Dot(b.Velocity, touches[k].Normal), 0);
            b.Stopped = b.Velocity - was;
            Wake(i, dt);
        }
        bool below = false;
        for (int k = 0; k < n; k++)
        {
            var t = touches[k];
            if (t.Normal.Z < -Under)
            {
                below |= t.Apart < 0;
                continue;
            }
            // the slanted front of a car throws light things up
            if (b.Kind.Lift > 0 && MathF.Abs(t.Normal.Z) < .5f && Vector3.Dot(c.VelocityAt(t.Point - to) - b.VelocityAt(t.Point), t.Normal) > 2)
                t = t with { Normal = Vector3.Normalize(t.Normal + new Vector3(0, 0, b.Kind.Lift)) };
            Add(i, Count, Key(i, Count), t, t.Point - to, MathF.Min(b.Kind.Grip, .35f));
        }
        if (below) Add(i, Count, Key(i, Count), Beside(b, car.Solid, axes, to), -to, 0).Below = true;
    }

    /// <summary>What sleeps in the way of one that nothing moves wakes, and finds it itself.</summary>
    void Wakes(in Body b, float dt)
    {
        Span<Solid.Touch> touches = stackalloc Solid.Touch[4];
        float reach = b.Kind.Solid.Radius + _widest + .5f;
        for (int x = Index(_origin.X, b.At.X - reach); x <= Index(_origin.X, b.At.X + reach); x++)
            for (int y = Index(_origin.Y, b.At.Y - reach); y <= Index(_origin.Y, b.At.Y + reach); y++)
                for (int i = _cells.TryGetValue(Key(x, y), out int first) ? first : -1; i >= 0; i = _bodies[i].Next)
                    if (!_bodies[i].Awake && Touches(b, _bodies[i], dt, touches, out _) > 0) Wake(i, dt);
    }

    /// <summary>Where the car touches one, or may within this step. to: from it to the car. moves: the car moves into it, and doesn't only stand against it.</summary>
    int Touches(in Hitter car, in Turned axes, in Body b, float pace, float dt, Span<Solid.Touch> touches, out Vector3 to, out bool moves)
    {
        moves = false;
        to = car.At - b.At - new Vector3(b.Origin - _origin, 0);
        float close = pace + b.Velocity.Length() * dt + .01f, far = b.Kind.Solid.Radius + car.Solid.Radius + close;
        if (to.LengthSquared() > far * far) return 0;
        int n = Solid.Between(b.Kind.Solid, b.Axes, car.Solid, axes, to, close, touches);
        for (int k = 0; k < n; k++)
            moves |= touches[k].Apart < -.01f || Vector3.Dot(_bodies[Count].VelocityAt(touches[k].Point - to) - b.Velocity, touches[k].Normal) * dt > Math.Max(touches[k].Apart, .0002f);
        return n;
    }

    // ------------------------------------------------------------ what stands in the world until it is hit
    /// <summary>Finds those that something of this size may touch, and says how many there are.</summary>
    int Around(Vector3 at, float reach)
    {
        _standing.Clear();
        _whole.Standing(new(at.X, at.Y), reach + _widestKind + .5f, _standing);
        return _standing.Count;
    }

    /// <summary>Makes a body of one of them behind all others, to look at. False when it is one already.</summary>
    bool Stands(in Standing s)
    {
        if (_all == _bodies.Length || _gone.Contains(s.Key)) return false;
        var origin = Car.Near(new((float)s.X, (float)s.Y));
        _bodies[_all] = Asleep(_kinds[s.Kind], origin, new((float)(s.X - origin.X), (float)(s.Y - origin.Y), s.Height), s.Heading);
        return true;
    }

    /// <summary>From now on it is a thing like all others, asleep, and no part of the world any more. Or it stays one.</summary>
    void Keep(in Standing s, bool hit = true)
    {
        if (!hit) return;
        _hit.Add(s);
        _gone.Add(s.Key);
        _widest = Math.Max(_widest, _bodies[_all].Kind.Solid.Radius);
        Link(_all++);
    }

    /// <summary>
    /// The shortest way out to a side for something below the car. The car can't be lifted here and the ground can't give way, so pushes
    /// between them would grow without end, and their grip would hold the car.
    /// </summary>
    static Solid.Touch Beside(in Body b, Solid car, in Turned axes, Vector3 to)
    {
        var best = new Solid.Touch(default, Vector3.UnitX, float.MinValue);
        for (int k = 0; k < 6; k++)
        {
            var way = (k / 2) switch { 0 => axes.X, 1 => axes.Y, _ => axes.Z } * (k % 2 == 0 ? 1 : -1);
            way.Z = 0;
            if (way.LengthSquared() < .5f) continue;
            way = Vector3.Normalize(way);
            float mine = float.MaxValue, its = float.MinValue;
            foreach (var c in b.Kind.Solid.Corners) mine = Math.Min(mine, Vector3.Dot(b.Axes.Out(c), way));
            foreach (var c in car.Corners) its = Math.Max(its, Vector3.Dot(to + axes.Out(c), way));
            if (mine - its > best.Apart) best = new(default, way, mine - its);
        }
        return best;
    }

    /// <summary>Where a thing touches others. Each pair is looked at once, by the one that is earlier in the list.</summary>
    void Meet(int a, float dt)
    {
        ref var b = ref _bodies[a];
        Span<Solid.Touch> touches = stackalloc Solid.Touch[4];
        float pace = (b.Velocity.Length() + b.Spin.Length() * b.Kind.Solid.Radius) * dt;
        for (int k = Around(b.At, b.Kind.Solid.Radius + pace) - 1; k >= 0; k--)
            if (Stands(_standing[k])) Keep(_standing[k], Touches(b, _bodies[_all], dt, touches, out _) > 0);
        float reach = b.Kind.Solid.Radius + _widest + pace + .5f;
        for (int x = Index(_origin.X, b.At.X - reach); x <= Index(_origin.X, b.At.X + reach); x++)
            for (int y = Index(_origin.Y, b.At.Y - reach); y <= Index(_origin.Y, b.At.Y + reach); y++)
                for (int i = _cells.TryGetValue(Key(x, y), out int first) ? first : -1; i >= 0; i = _bodies[i].Next)
                {
                    ref var o = ref _bodies[i];
                    if (i == a || o.Passes || o.Awake && o.Order < b.Order) continue;
                    int n = Touches(b, o, dt, touches, out var to);
                    if (n == 0 || !o.Awake && b.Kind.Slight && o.Kind.Spring > 0) continue;
                    if (!o.Awake && o.Kind.Guided && b.Kind.Wheels.Length == 0)
                    {
                        Shoved(a, i, n, touches, to);
                        continue;
                    }
                    if (!o.Awake && !(o.Kind.Guided && (b.Velocity - o.Velocity).Length() < Leans)) Wake(i, dt);
                    bool load = b.Kind.Spring > 0 != o.Kind.Spring > 0;
                    for (int k = 0; k < n; k++) Add(a, i, Key(a, i), touches[k], touches[k].Point - to, load && MathF.Abs(touches[k].Normal.Z) > .5f ? Smooth : MathF.Sqrt(b.Kind.Grip * o.Kind.Grip));
                }
        foreach (int i in _fixed)
        {
            ref readonly var o = ref _bodies[i];
            int n = Touches(b, o, dt, touches, out var to);
            for (int k = 0; k < n; k++) Add(a, i, Key(a, i), touches[k], touches[k].Point - to, MathF.Sqrt(b.Kind.Grip * o.Kind.Grip));
        }
    }

    int Touches(in Body b, in Body o, float dt, Span<Solid.Touch> touches, out Vector3 to)
    {
        to = o.At - b.At + new Vector3(o.Origin - _origin, 0);
        float close = Math.Min((o.Velocity - b.Velocity).Length() * dt, .25f) + .006f, far = b.Kind.Solid.Radius + o.Kind.Solid.Radius + close;
        return to.LengthSquared() > far * far ? 0 : Solid.Between(b.Kind.Solid, b.Axes, o.Kind.Solid, o.Axes, to, close, touches);
    }

    ref Contact Add(int a, int b, long key, in Solid.Touch t, Vector3 armB, float grip)
    {
        if (_found == _contacts.Length)
        {
            Array.Resize(ref _contacts, _found * 2);
            Array.Resize(ref _old, _found * 2);
        }
        ref var c = ref _contacts[_found++];
        c = new Contact
        {
            A = a, B = b, Key = key, ArmA = t.Point, ArmB = armB, Normal = t.Normal, Apart = t.Apart, GripAlong = grip, GripAcross = grip, Own = _bodies[a].Axes.In(t.Point),
            Along = Vector3.Normalize(Vector3.Cross(t.Normal, MathF.Abs(t.Normal.X) < .7f ? Vector3.UnitX : Vector3.UnitY)),
        };
        return ref c;
    }

    /// <summary>Where a thing touches walls and the ground: with its corners, and a car with its tires too.</summary>
    void Stand(int i, float dt)
    {
        ref var b = ref _bodies[i];
        var solid = b.Kind.Solid;
        float pace = (b.Velocity.Length() + b.Spin.Length() * solid.Radius) * dt, close = Math.Min(pace, .3f) + .01f, low = 0;
        foreach (var c in solid.Corners) low = Math.Min(low, b.Axes.Out(c).Z);

        // ---- walls, as circles in its corners and one or more in the middle. A wall that rises less than 5 cm is a step on the ground
        const float over = -.25f;
        int walls = _found;
        if (solid.Radius > 1.2f || _world.PushOut(new(b.At.X, b.At.Y), solid.Radius + close, b.At.Z + low + over) != Vector2.Zero)
        {
            if (solid.Long > solid.Wide * 1.3f && b.Axes.Z.Z > .8f)
                for (int k = -1; k <= 1; k++) Beside(i, 100 + k, b.Axes.X * ((solid.Long - solid.Wide) * k), solid.Wide, low, close, over);
            else Beside(i, 100, default, solid.Inner, low, close, over);
            float corner = solid.Inner * .4f;
            for (int k = 0; k < solid.Corners.Length; k++)
            {
                var c = solid.Corners[k];
                Beside(i, 200 + k, b.Axes.Out(c - new Vector3(MathF.Sign(c.X), MathF.Sign(c.Y), MathF.Sign(c.Z)) * corner), corner, b.Axes.Out(c).Z, close, over);
            }
        }
        bool wall = _found > walls;

        // ---- the ground
        for (int k = 0; k < b.Kind.Wheels.Length; k++) Below(i, 300 + k, b.Kind.Wheels[k] - solid.Center, true, wall, close, dt);
        for (int k = 0; k < solid.Corners.Length; k++) Below(i, k, solid.Corners[k], false, wall, close, dt);
        Within(i, wall, close, dt);
    }

    void Beside(int i, int part, Vector3 at, float radius, float z, float close, float over)
    {
        ref var b = ref _bodies[i];
        var push = _world.PushOut(new(b.At.X + at.X, b.At.Y + at.Y), radius + close, b.At.Z + z + over);
        float length = push.Length();
        if (length < 1e-6f) return;
        var normal = new Vector3(push / length, 0);
        Add(i, Ground, Key(i, 1 << 30 | part), new(at - normal * radius, normal, close - length), default, b.Kind.Grip * .6f);
    }

    /// <summary>
    /// The crest of a bank or a ridge touches no corner of what lies across it, and came in up to the middle and further. So a ball around the
    /// middle touches the ground too. It has half the size of the largest one that fits, so that on even ground the corners alone carry the thing.
    /// </summary>
    void Within(int i, bool wall, float close, float dt)
    {
        ref var b = ref _bodies[i];
        float radius = b.Kind.Solid.Inner * .5f, inside = b.At.Z - radius + .05f + b.Velocity.Length() * dt;
        var g = _world.GroundAt(new Vector2(b.At.X, b.At.Y), wall ? inside : b.At.Z);
        var up = Vector3.Normalize(new Vector3(-g.Slope.X, -g.Slope.Y, 1));
        float apart = (b.At.Z - g.Height) * up.Z - radius;
        if (apart <= close) Add(i, Ground, Key(i, 1 << 30 | 400), new(-up * radius, up, apart), default, b.Kind.Grip);
    }

    void Below(int i, int part, Vector3 own, bool wheel, bool wall, float close, float dt)
    {
        ref var b = ref _bodies[i];
        var arm = b.Axes.Out(own);
        var at = b.At + arm;
        // It may be this far inside after a step. Where no wall is near, it can also be in deeper, below its middle
        float inside = at.Z + .05f + b.VelocityAt(arm).Length() * dt;
        var g = _world.GroundAt(new Vector2(at.X, at.Y), wall ? inside : Math.Max(inside, b.At.Z));
        var up = Vector3.Normalize(new Vector3(-g.Slope.X, -g.Slope.Y, 1));
        float apart = (at.Z - g.Height) * up.Z;
        if (apart > close) return;
        ref var c = ref Add(i, Ground, Key(i, 1 << 30 | part), new(arm, up, apart), default, b.Kind.Grip);
        if (!wheel) return;
        var ahead = b.Axes.X - up * Vector3.Dot(b.Axes.X, up);
        if (ahead.LengthSquared() < .1f) return;
        (c.Along, c.GripAlong, c.GripAcross) = (Vector3.Normalize(ahead), b.Kind.GripAlong, b.Kind.GripAcross);
    }

    // ------------------------------------------------------------ the pushes
    void Prepare(ref Contact c, float dt)
    {
        c.Across = Vector3.Cross(c.Normal, c.Along);
        (c.Mass, c.MassAlong, c.MassAcross) = (Mass(c, c.Normal), Mass(c, c.Along), Mass(c, c.Across));

        if (c.Below) return;
        // What hits within this step bounces now. What only comes close may do so
        float speed = Vector3.Dot(Between(c), c.Normal), own = _bodies[c.A].Kind.Bounce, bounce = c.B == Ground || c.B == Count ? own : Math.Min(own, _bodies[c.B].Kind.Bounce);
        c.Leave = speed < -Hit && c.Apart + speed * dt < 0 ? -bounce * speed : -Math.Max(c.Apart, 0) / dt;

        // the same place in the step before
        if (!_first.TryGetValue(c.Key, out int at)) return;
        int best = -1;
        float least = .03f * .03f;
        for (; at < _was && _old[at].Key == c.Key; at++)
            if (Vector3.DistanceSquared(_old[at].Own, c.Own) is var d && d < least) (least, best) = (d, at);
        if (best < 0) return;
        ref readonly var old = ref _old[best];
        if (Vector3.Dot(old.Normal, c.Normal) < .95f) return;
        c.Push = old.Push;
        var side = old.Along * old.PushAlong + old.Across * old.PushAcross;
        (c.PushAlong, c.PushAcross) = (Vector3.Dot(side, c.Along), Vector3.Dot(side, c.Across));
    }

    float Mass(in Contact c, Vector3 way)
    {
        float sum = Of(ref _bodies[c.A], c.ArmA, way);
        if (c.B != Ground) sum += Of(ref _bodies[c.B], c.ArmB, way);
        return sum > 0 ? 1 / sum : 0;                   // 0: neither can move that way, as the driven car and a train upwards
        static float Of(ref Body b, Vector3 arm, Vector3 way)
        {
            var turn = Vector3.Cross(arm, way);
            return Vector3.Dot(b.Light * way, way) + Vector3.Dot(turn, b.Turns(turn));
        }
    }

    /// <summary>How fast A moves away from B where they touch.</summary>
    Vector3 Between(in Contact c) => _bodies[c.A].VelocityAt(c.ArmA) - (c.B == Ground ? default : _bodies[c.B].VelocityAt(c.ArmB));

    void Push(in Contact c, Vector3 push)
    {
        _bodies[c.A].Push(c.ArmA, push);
        if (c.B != Ground) _bodies[c.B].Push(c.ArmB, -push);
    }

    void Solve(ref Contact c)
    {
        if (c.Below) return;
        // ---- grip, no more than the push allows
        var v = Between(c);
        float along = c.PushAlong - Vector3.Dot(v, c.Along) * c.MassAlong, across = c.PushAcross - Vector3.Dot(v, c.Across) * c.MassAcross;
        float used = MathF.Sqrt(along * along / (c.GripAlong * c.GripAlong) + across * across / (c.GripAcross * c.GripAcross));
        if (used > c.Push) (along, across) = (along * c.Push / used, across * c.Push / used);
        if (along != c.PushAlong || across != c.PushAcross) Push(c, c.Along * (along - c.PushAlong) + c.Across * (across - c.PushAcross));
        (c.PushAlong, c.PushAcross) = (along, across);

        float push = Math.Max(c.Push + (c.Leave - Vector3.Dot(Between(c), c.Normal)) * c.Mass, 0);
        if (push != c.Push) Push(c, c.Normal * (push - c.Push));
        c.Push = push;
    }

    /// <summary>What is inside something else moves out of it, without getting any speed from that.</summary>
    void SolveOut(ref Contact c, float dt)
    {
        if (c.Apart > -Slack) return;
        float wanted = Math.Min(-(c.Apart + Slack) * .2f / dt, FastestOut);
        var v = _bodies[c.A].OutAt(c.ArmA) - (c.B == Ground ? default : _bodies[c.B].OutAt(c.ArmB));
        float push = Math.Max(c.PushOut + (wanted - Vector3.Dot(v, c.Normal)) * c.Mass, 0);
        _bodies[c.A].MoveOut(c.ArmA, c.Normal * (push - c.PushOut));
        if (c.B != Ground) _bodies[c.B].MoveOut(c.ArmB, -c.Normal * (push - c.PushOut));
        c.PushOut = push;
    }

    void Move(float dt)
    {
        for (int i = 0; i < _found; i++)
        {
            ref readonly var c = ref _contacts[i];
            if (c.Push <= 0) continue;
            _bodies[c.A].Touched = true;
            if (c.B != Ground) _bodies[c.B].Touched = true;
        }
        for (int k = 0; k < _count; k++)
        {
            int i = _awake[k];
            ref var b = ref _bodies[i];
            if (b.Touched && b.Kind.Wheels.Length == 0) b.Spin *= 1 - 1.5f * dt;            // so that a barrel comes to rest
            if (b.Spin.LengthSquared() > Fastest * Fastest) b.Spin *= Fastest / b.Spin.Length();
            b.At += (b.Velocity + b.Out) * dt;
            var turning = b.Spin + b.SpinOut;
            float fast = turning.Length();
            if (fast > 1e-6f)
            {
                // While it tumbles it keeps its momentum, and not its spin
                var momentum = b.Axes.Out(b.Axes.In(b.Spin) / b.Loose);
                b.Turn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(turning / fast, fast * dt) * b.Turn);
                b.Axes = Turned.Of(b.Turn);
                b.Spin = b.Turns(momentum);
            }
            if (Key(Index(b.Origin.X, b.At.X), Index(b.Origin.Y, b.At.Y)) == b.Cell) continue;
            Unlink(i);
            Link(i);
        }
    }

    /// <summary>
    /// The bodies of cars on their springs, as that of the car that is driven: a hit pushes at the frame, and the tires hold at the ground. The
    /// car itself moves as a rigid one below them, so what touches it stays as steady as without.
    /// </summary>
    void Swing(float dt)
    {
        for (int i = 0; i < _found; i++)
        {
            ref readonly var c = ref _contacts[i];
            if (c.Push <= 0) continue;
            var push = c.Normal * c.Push + c.Along * c.PushAlong + c.Across * c.PushAcross;
            Take(ref _bodies[c.A], push, c.B == Ground && c.Normal.Z > .5f);
            if (c.B != Ground && c.B != Count) Take(ref _bodies[c.B], -push, false);
            if (Hurt != null) Strikes(c, push);
        }
        for (int k = 0; k < _count; k++)
        {
            ref var b = ref _bodies[_awake[k]];
            if (b.Kind.Breaks) EndJolt(_awake[k]);
            if (b.Kind.Spring == 0) continue;
            var inertia = b.Kind.Solid.Inertia;
            if (b.Axes.Z.Z > .7f)                       // on its wheels
            {
                var was = b.LeanSpeed;
                b.LeanSpeed = Car.Swung(was, new(-b.Shoved.X * Car.Frame / inertia.Y, b.Shoved.Y * Car.Frame / inertia.X));
                b.LeanSpeed += new Vector2(-b.Held.X / inertia.Y, b.Held.Y / inertia.X) * b.Kind.Solid.Center.Z;
            }
            float swing = MathF.Tau * b.Kind.Spring;
            b.LeanSpeed = (b.LeanSpeed - b.Lean * (swing * swing * dt)) / (1 + 2 * Firm * swing * dt);
            b.Lean += b.LeanSpeed * dt;
            if (b.Lean.Length() is var far && far > Farthest) (b.Lean, b.LeanSpeed) = (b.Lean * (Farthest / far), default);
            b.Knocked = (b.Shoved + new Vector2(Vector3.Dot(b.Stopped, b.Axes.X), Vector3.Dot(b.Stopped, b.Axes.Y))).Length();
            if (Hurt != null) EndBlow(_awake[k]);
            (b.Shoved, b.Held, b.Stopped) = (default, default, default);
        }

        static void Take(ref Body b, Vector3 push, bool ground)
        {
            if (b.Kind.Breaks) b.Jolt.Step += push / b.Kind.Mass;
            if (b.Kind.Spring == 0) return;
            var own = new Vector2(Vector3.Dot(push, b.Axes.X), Vector3.Dot(push, b.Axes.Y)) / b.Kind.Mass;
            if (ground) b.Held += own;
            else b.Shoved += own;
        }
    }

    /// <summary>Things that lie against each other go to sleep together, when none of them has moved for a while.</summary>
    void Sleep(float dt)
    {
        for (int k = 0; k < _count; k++)
        {
            ref var b = ref _bodies[_awake[k]];
            float turning = b.Spin.Length() * b.Kind.Solid.Radius;
            b.Still = b.Velocity.LengthSquared() + turning * turning + b.LeanSpeed.LengthSquared() < Quiet * Quiet ? b.Still + dt : 0;
            b.Island = _awake[k];
        }
        for (int i = 0; i < _found; i++)
        {
            ref readonly var c = ref _contacts[i];
            if (c.B == Ground || c.B == Count || _bodies[c.B].Kind.Fixed || !_bodies[c.B].Awake) continue;
            int x = Island(c.A), y = Island(c.B);
            if (x == y) continue;
            _bodies[y].Island = x;
            _bodies[x].Still = Math.Min(_bodies[x].Still, _bodies[y].Still);
        }
        int left = 0;
        bool slept = false;
        for (int k = 0; k < _count; k++)
        {
            int i = _awake[k];
            ref var b = ref _bodies[i];
            if (_bodies[Island(i)].Still < Rest)
            {
                b.Order = left;
                _awake[left++] = i;
                continue;
            }
            (b.Awake, b.Fresh, b.Velocity, b.Spin, b.Before, b.TurnBefore) = (false, true, default, default, b.At, b.Turn);
            (b.LeanBefore, b.LeanSpeed) = (b.Lean, default);
            if (b.Blown) b.Rested = Wind;
            slept = true;
        }
        _count = left;
        if (slept) Lay(dt);

        int Island(int i)
        {
            while (_bodies[i].Island != i) i = _bodies[i].Island;
            return i;
        }
    }

    /// <summary>Notes what holds those that fell asleep in this step.</summary>
    void Lay(float dt)
    {
        for (int i = 0; i < _found; i++)
        {
            ref readonly var c = ref _contacts[i];
            if (c.B == Ground || c.Push <= 0) continue;
            float push = (c.Normal * c.Push + c.Along * c.PushAlong + c.Across * c.PushAcross).Length();
            By(c.A, c.B, push);
            if (c.B != Count && !_bodies[c.B].Kind.Fixed) By(c.B, c.A, push);
        }

        void By(int one, int by, float push)
        {
            ref var b = ref _bodies[one];
            if (b.Awake || b.Kind.Guided || push < Held * b.Kind.Mass * Gravity * dt) return;
            b.Leaning = true;
            ref readonly var o = ref _bodies[by];
            var hold = new Hold(one, by, by == Count ? _hitter! : o.Kind.Solid, by == Count ? _origin : o.Origin, o.At, o.Turn);
            if (_holds.Count == 0 || _holds[^1] != hold) _holds.Add(hold);
        }
    }

    /// <summary>Wakes those that sleep on or against something that isn't there any more: a car that drove away, or one that was pushed aside.</summary>
    void Drop(in Hitter car)
    {
        int left = 0;
        for (int k = 0; k < _holds.Count; k++)
        {
            var h = _holds[k];
            if (!_bodies[h.One].Leaning) continue;      // it woke, or somebody steers it
            if (Moved(h, car)) Wake(h.One, 0);
            else _holds[left++] = h;
        }
        _holds.RemoveRange(left, _holds.Count - left);

        bool Moved(in Hold h, in Hitter car)
        {
            ref readonly var o = ref _bodies[h.By];
            var (origin, at, turn, solid) = h.By == Count ? (_origin, car.At, car.Turn, car.Solid) : (o.Origin, o.At, o.Turn, o.Kind.Solid);
            if (solid != h.Solid) return true;          // another car, or none
            float same = Quaternion.Dot(turn, h.Turn), turned = 2 * MathF.Sqrt(Math.Max(1 - same * same, 0)) * solid.Radius;
            return Vector3.Distance(at + new Vector3(origin - h.Origin, 0), h.At) + turned > Gives;
        }
    }
}
