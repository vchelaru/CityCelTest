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
    public float GripAlong { get; init; } = .5f;
    public float GripAcross { get; init; } = .5f;
}

/// <summary>One thing where it begins. Position: from 0,0. Height: of what it stands on. Color: for whoever draws it.</summary>
public readonly record struct Placed(string Kind, Vector2 Position, float Height, float Heading, string Color = "-");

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
public sealed class Movables
{
    const float Gravity = 9.81f, Cell = 4;
    const int Rounds = 14, RoundsOut = 5;               // of looking for the pushes
    const float Hit = .8f;                              // m/s from which on something bounces
    const float Slack = .004f, FastestOut = 3;          // m that things may be inside each other, and m/s at which they leave
    const float Under = .5f;                            // the car touches something from above when it pushes this steeply down, 1 being straight
    const float Quiet = .07f, Rest = .5f;               // m/s below which something rests, and seconds until it sleeps
    const float Fastest = 30;                           // rad/s

    struct Body
    {
        public MovableKind Kind;
        public Vector2 Origin;
        public Vector3 At, Before, Velocity, Spin, Out, SpinOut;
        public Quaternion Turn, TurnBefore;
        public Turned Axes;
        public Vector3 Light, Loose;                    // 1 / mass for each direction; 1 / inertia around its own axes
        public float Still;
        public bool Awake, Fresh, Touched;
        public long Cell;
        public int Next, Previous;                      // in its cell
        public int Order;                               // in _awake
        public int Island;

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

    const int Ground = -1;
    readonly Placed[] _placed;
    readonly Body[] _bodies;                            // the last one is the car
    readonly int[] _awake;
    int _count;                                         // of those awake
    readonly Dictionary<long, int> _cells;              // the first body in each
    Contact[] _contacts = new Contact[1024], _old = new Contact[1024];
    int _found, _was;
    readonly Dictionary<long, int> _first = new(1024);  // of the old contacts with each key
    readonly float _widest;
    Vector2 _origin;
    IWorld _world = null!;

    public Movables(IEnumerable<Placed> placed, IReadOnlyDictionary<string, MovableKind> kinds)
    {
        _placed = placed.ToArray();
        _bodies = new Body[_placed.Length + 1];
        _awake = new int[_placed.Length];
        _cells = new(_placed.Length + 1);
        for (int i = 0; i < _placed.Length; i++) _bodies[i].Kind = kinds[_placed[i].Kind];
        _widest = _placed.Length == 0 ? 0 : _bodies.Take(_placed.Length).Max(b => b.Kind.Solid.Radius);
        Reset();
    }

    public int Count => _placed.Length;
    public int Awake => _count;
    public Placed Begins(int i) => _placed[i];
    public MovableKind Kind(int i) => _bodies[i].Kind;

    /// <summary>Everything back to where it began, asleep.</summary>
    public void Reset()
    {
        (_count, _found, _was) = (0, 0, 0);
        _first.Clear();
        _cells.Clear();
        for (int i = 0; i < _placed.Length; i++)
        {
            var p = _placed[i];
            var kind = _bodies[i].Kind;
            var origin = Car.Near(p.Position);
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, p.Heading);
            var at = new Vector3(p.Position - origin, p.Height) + Vector3.Transform(kind.Solid.Center, turn);
            _bodies[i] = new Body
            {
                Kind = kind, Origin = origin, At = at, Before = at, Turn = turn, TurnBefore = turn, Axes = Turned.Of(turn), Fresh = true,
                Light = new(1 / kind.Mass), Loose = Vector3.One / (kind.Solid.Inertia * kind.Mass),
            };
            Link(i);
        }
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

    public (Vector3 Velocity, Vector3 Spin) Motion(int i) => (_bodies[i].Velocity, _bodies[i].Spin);

    public bool IsAwake(int i) => _bodies[i].Awake;

    /// <summary>
    /// Moves one that sleeps for somebody who steers it, such as a car of the traffic: where its model stands, from an origin, and its speed. A
    /// hit wakes it, and from then on it moves by itself until it sleeps again.
    /// </summary>
    public void Drive(int i, Vector2 origin, Vector3 at, Quaternion turn, Vector3 velocity)
    {
        ref var b = ref _bodies[i];
        (b.Before, b.TurnBefore) = (b.At + new Vector3(b.Origin - origin, 0), b.Turn);
        (b.Origin, b.At, b.Turn, b.Axes, b.Velocity, b.Fresh) = (origin, at + Vector3.Transform(b.Kind.Solid.Center, turn), turn, Turned.Of(turn), velocity, true);
        if (Key(Index(b.Origin.X, b.At.X), Index(b.Origin.Y, b.At.Y)) == b.Cell) return;
        Unlink(i);
        Link(i);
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
        for (int i = 0; i < Count; i++) if (!_bodies[i].Awake) Wake(i, 0);
    }

    /// <summary>Sets one that is awake spinning, in radians per second.</summary>
    public void Turn(int i, Vector3 spin) => _bodies[i].Spin = spin;

    void Wake(int i, float dt)
    {
        ref var b = ref _bodies[i];
        (b.Awake, b.Still, b.Order) = (true, 0, _count);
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
        (b.Out, b.SpinOut, b.Touched) = (default, default, false);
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
        _world = near;
        (_old, _contacts, _was, _found) = (_contacts, _old, _found, 0);
        for (int k = 0; k < _count; k++)
        {
            ref var b = ref _bodies[_awake[k]];
            (b.Before, b.TurnBefore) = (b.At, b.Turn);
            Begin(ref b, dt);
        }
        if (car.Solid != null) Meet(car, dt);
        if (_count == 0) return false;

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
        Sleep(dt);

        bool touched = false;
        for (int i = 0; i < withCar; i++) touched |= _contacts[i].Push > 0 || _contacts[i].PushOut > 0;
        if (touched)
        {
            ref readonly var c = ref _bodies[Count];
            (car.Velocity, car.Turning, car.Out, car.TurningOut) = (c.Velocity, c.Spin.Z, new(c.Out.X, c.Out.Y), c.SpinOut.Z);
        }
        return touched;
    }

    /// <summary>Is any of them inside the car, or will it be within these seconds, when it moves on as it does?</summary>
    public bool Holds(in Hitter car, Vector2 origin, float soon = 0)
    {
        var axes = Turned.Of(car.Turn);
        Span<Solid.Touch> touches = stackalloc Solid.Touch[4];
        for (int i = 0; i < Count; i++)
        {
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
        ref var c = ref _bodies[Count];
        c = new Body
        {
            At = car.At, Velocity = car.Velocity, Spin = new(0, 0, car.Turning), Turn = car.Turn, Axes = new(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ),
            Light = new(1 / car.Mass, 1 / car.Mass, 0), Loose = new(0, 0, 1 / (car.Mass * car.Inertia)),
        };
        var axes = Turned.Of(car.Turn);
        Span<Solid.Touch> touches = stackalloc Solid.Touch[4];
        float pace = (car.Velocity.Length() + MathF.Abs(car.Turning) * car.Solid.Radius) * dt, reach = car.Solid.Radius + _widest + pace + .5f;
        for (int x = Index(_origin.X, car.At.X - reach); x <= Index(_origin.X, car.At.X + reach); x++)
            for (int y = Index(_origin.Y, car.At.Y - reach); y <= Index(_origin.Y, car.At.Y + reach); y++)
                for (int i = _cells.TryGetValue(Key(x, y), out int first) ? first : -1; i >= 0; i = _bodies[i].Next)
                {
                    ref var b = ref _bodies[i];
                    var to = car.At - b.At - new Vector3(b.Origin - _origin, 0);
                    float close = pace + b.Velocity.Length() * dt + .01f, far = b.Kind.Solid.Radius + car.Solid.Radius + close;
                    if (to.LengthSquared() > far * far) continue;
                    int n = Solid.Between(b.Kind.Solid, b.Axes, car.Solid, axes, to, close, touches);
                    if (n == 0) continue;
                    if (!b.Awake)
                    {
                        bool moves = false;
                        for (int k = 0; k < n; k++)
                            moves |= touches[k].Apart < -.01f || Vector3.Dot(c.VelocityAt(touches[k].Point - to) - b.Velocity, touches[k].Normal) * dt > Math.Max(touches[k].Apart, .0002f);
                        if (!moves) continue;
                        // one that somebody drives stops against the car, and doesn't shove it along
                        for (int k = 0; k < n; k++) b.Velocity -= touches[k].Normal * Math.Min(Vector3.Dot(b.Velocity, touches[k].Normal), 0);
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
        float pace = (b.Velocity.Length() + b.Spin.Length() * b.Kind.Solid.Radius) * dt, reach = b.Kind.Solid.Radius + _widest + pace + .5f;
        for (int x = Index(_origin.X, b.At.X - reach); x <= Index(_origin.X, b.At.X + reach); x++)
            for (int y = Index(_origin.Y, b.At.Y - reach); y <= Index(_origin.Y, b.At.Y + reach); y++)
                for (int i = _cells.TryGetValue(Key(x, y), out int first) ? first : -1; i >= 0; i = _bodies[i].Next)
                {
                    ref var o = ref _bodies[i];
                    if (i == a || o.Awake && o.Order < b.Order) continue;
                    var to = o.At - b.At + new Vector3(o.Origin - _origin, 0);
                    float close = Math.Min((o.Velocity - b.Velocity).Length() * dt, .25f) + .006f, far = b.Kind.Solid.Radius + o.Kind.Solid.Radius + close;
                    if (to.LengthSquared() > far * far) continue;
                    int n = Solid.Between(b.Kind.Solid, b.Axes, o.Kind.Solid, o.Axes, to, close, touches);
                    if (n == 0) continue;
                    if (!o.Awake) Wake(i, dt);
                    for (int k = 0; k < n; k++) Add(a, i, Key(a, i), touches[k], touches[k].Point - to, MathF.Sqrt(b.Kind.Grip * o.Kind.Grip));
                }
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
        return 1 / (c.B == Ground ? sum : sum + Of(ref _bodies[c.B], c.ArmB, way));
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

    /// <summary>Things that lie against each other go to sleep together, when none of them has moved for a while.</summary>
    void Sleep(float dt)
    {
        for (int k = 0; k < _count; k++)
        {
            ref var b = ref _bodies[_awake[k]];
            float turning = b.Spin.Length() * b.Kind.Solid.Radius;
            b.Still = b.Velocity.LengthSquared() + turning * turning < Quiet * Quiet ? b.Still + dt : 0;
            b.Island = _awake[k];
        }
        for (int i = 0; i < _found; i++)
        {
            ref readonly var c = ref _contacts[i];
            if (c.B == Ground || c.B == Count) continue;
            int x = Island(c.A), y = Island(c.B);
            if (x == y) continue;
            _bodies[y].Island = x;
            _bodies[x].Still = Math.Min(_bodies[x].Still, _bodies[y].Still);
        }
        int left = 0;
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
        }
        _count = left;

        int Island(int i)
        {
            while (_bodies[i].Island != i) i = _bodies[i].Island;
            return i;
        }
    }
}
