using System.Numerics;
using CarPhysics;

namespace PlanePhysics;

/// <summary>
/// A small plane with one propeller, in steps of 1/120 s. Forces: lift, drag and side force of the air, thrust, weight and three wheels on the
/// ground of the cars' IWorld. The same inputs, wind and world give the same flight. PLANE.md says what is left out.
/// </summary>
public sealed partial class Airplane(PlaneValues values, IWorld world)
{
    public const double Step = Car.Step;
    const float Gravity = 9.81f;
    const float BackSpeed = 3;                          // m/s

    public PlaneValues Values { get; } = values;
    /// <summary>What blows, in m/s along x and y of the world, at all heights.</summary>
    public Vector2 Wind;

    /// <summary>The world, counted from 0,0.</summary>
    public IWorld World { get => _world; set => _near = (_world = value).From(_now.Origin); }
    IWorld _world = world;
    IWorld _near = world;                               // the same, counted from the origin of _now
    PlaneState _before, _now;
    double _due;
    readonly PlaneWheel[] _wheels = new PlaneWheel[3];

    /// <summary>Called after every fixed step.</summary>
    public Action<Airplane>? Stepped;

    /// <summary>The plane after the last step, and between the last two at the time of this frame.</summary>
    public PlaneState Latest => _now;
    public PlaneState State => At((float)(_due / Step));
    /// <summary>share: 0 before the last step, and 1 after it.</summary>
    public PlaneState At(float share) => PlaneState.Between(_before, _now, share);
    /// <summary>In the last step.</summary>
    public PlaneAir Air { get; private set; }
    /// <summary>Nose, left and right.</summary>
    public ReadOnlySpan<PlaneWheel> Wheels => _wheels;
    /// <summary>The part besides the wheels that hit the ground fastest in the last step, and how fast, in m/s. Null: none touches it.</summary>
    public (string Part, float Speed)? Touch { get; private set; }

    /// <summary>Goes on from a state: one that was kept, or one in the air.</summary>
    public void Place(PlaneState state)
    {
        // the rest of the origin goes into the position. One that is whole stays, also where Near would have none yet: a recording goes on from it to the last bit
        var whole = state.Origin.X % 1024 == 0 && state.Origin.Y % 1024 == 0 ? state.Origin : Car.Near(state.Origin);
        state = state with { Position = state.Position + (state.Origin - whole), Origin = whole };
        _due = 0;
        Keep(state);
        _before = _now;
        Array.Clear(_wheels);
        Air = default;
        Touch = null;
    }

    /// <summary>Puts it on its wheels. They settle in the first second.</summary>
    public void Place(Vector2 position, float heading, float height = 0, Vector2 origin = default)
    {
        float stands = Values.Wheels.Max(w => -w.Z) - Values.Mass * Gravity / Values.Spring.Sum();
        float ground = _world.From(origin).GroundAt(position, height + 1).Height;
        Place(new(position, ground + stands, PlaneState.Facing(heading), default, default, Origin: origin));
    }

    /// <summary>Advance by the time since the last frame.</summary>
    public void Advance(PilotInput input, double seconds)
    {
        _due += Math.Min(seconds, .25);                 // after a long pause, don't catch up on all of it
        while (_due >= Step - 1e-9)
        {
            _due -= Step;
            Next(input);
            Stepped?.Invoke(this);
        }
        _due = Math.Max(_due, 0);
    }

    /// <summary>One step, for whoever counts them.</summary>
    public void Next(PilotInput input)
    {
        _before = _now;
        Move(input, (float)Step);
    }

    void Keep(PlaneState state)
    {
        var by = Car.Near(state.Position);              // as the car: floats are fine close to the origin, so it follows the plane
        if (by != Vector2.Zero) state = state with { Position = state.Position - by, Origin = state.Origin + by };
        if (state.Origin != _now.Origin) _near = _world.From(state.Origin);
        _now = state;
    }

    void Move(PilotInput input, float dt)
    {
        var s = _now;
        var v = Values;
        s = s with
        {
            Throttle = Toward(s.Throttle, Math.Clamp(input.Throttle, 0, 1), dt / v.ThrottleTime),
            Elevator = Toward(s.Elevator, Math.Clamp(input.Pitch + input.Trim, -1, 1), dt / v.ControlTime),
            Aileron = Toward(s.Aileron, Math.Clamp(input.Roll, -1, 1), dt / v.ControlTime),
            Rudder = Toward(s.Rudder, Math.Clamp(input.Yaw, -1, 1), dt / v.ControlTime),
            Flaps = Toward(s.Flaps, Math.Clamp(input.Flaps, 0, 1), dt / v.FlapTime),
        };

        var (force, moment) = InAir(s);
        force.Z -= v.Mass * Gravity;
        var tires = OnWheels(s, Math.Clamp(input.Brakes, 0, 1), dt, ref force, ref moment);
        OnParts(s, dt, ref force, ref moment);
        if (input.Back > 0 && _wheels[1].Load + _wheels[2].Load > 0) force -= s.Ahead * (Math.Clamp(input.Back, 0, 1) * v.Mass * Math.Clamp(Vector3.Dot(s.Velocity, s.Ahead) + BackSpeed, 0, 1.2f));
        if (input.Help > 0) force += s.Ahead * (input.Help * v.Mass * s.Throttle);
        else if (input.Help < 0 && _wheels[1].Load + _wheels[2].Load > 0) force += s.Ahead * (input.Help * v.Mass * Math.Clamp(Vector3.Dot(s.Velocity, s.Ahead) / 3, 0, 1));
        else if (input.Help < 0 && _wheels[1].Load + _wheels[2].Load > 0) force += s.Ahead * (input.Help * v.Mass * Math.Clamp(Vector3.Dot(s.Velocity, s.Ahead) / 3, 0, 1));

        var velocity = s.Velocity + force / v.Mass * dt;
        var turning = s.Turning + (moment - Vector3.Cross(s.Turning, v.Inertia * s.Turning)) / v.Inertia * dt;
        float angle = turning.Length() * dt;
        var attitude = angle < 1e-9f ? s.Attitude : Quaternion.Normalize(s.Attitude * Quaternion.CreateFromAxisAngle(turning / turning.Length(), angle));
        Keep(s with
        {
            Position = s.Position + new Vector2(velocity.X, velocity.Y) * dt,
            Height = s.Height + velocity.Z * dt,
            Attitude = attitude, Velocity = velocity, Turning = turning,
            Nose = tires.Nose, Left = tires.Left, Right = tires.Right,
        });
    }

    static float Toward(float from, float to, float most) => from + Math.Clamp(to - from, -most, most);

    // ------------------------------------------------------------ air

    /// <summary>Density, kg/m3: the standard atmosphere.</summary>
    public static float Density(float height) => 1.225f * MathF.Pow(Math.Clamp(1 - 2.25577e-5f * height, .3f, 1.1f), 4.2559f);

    /// <summary>Of the full throttle, in N. The engine loses a bit more with height than the air does (Gagg and Ferrar).</summary>
    public float Thrust(float throttle, float speed, float density) =>
        throttle * Math.Max(Values.ThrustStatic - Values.ThrustFalls * speed * speed, 0) * Math.Max(1.132f * density / 1.225f - .132f, 0);

    /// <summary>A value that is given for 0, 10, 20 and 30 degrees.</summary>
    static float AtFlaps(float[] values, float flaps)
    {
        float at = Math.Clamp(flaps, 0, 1) * (values.Length - 1);
        int i = Math.Min((int)at, values.Length - 2);
        return float.Lerp(values[i], values[i + 1], at - i);
    }

    /// <summary>Radians, edge down: what the coefficients count.</summary>
    float ElevatorAngle(float elevator) => elevator > 0 ? -elevator * Values.ElevatorUp : -elevator * Values.ElevatorDown;

    /// <summary>
    /// Lift and drag at an angle of attack. Until the stall lift rises with the angle. Past it the wing is a flat plate; between them the
    /// share of each goes over smoothly (Beard and McLain, Small Unmanned Aircraft). near: what the ground leaves of the drag by lift.
    /// </summary>
    (float Lift, float Drag, float Stalled) Wing(float attack, float flaps, float near)
    {
        var v = Values;
        float below = MathF.Exp(Math.Clamp(-v.StallSharp * (attack - v.StallAngle), -40, 40)), above = MathF.Exp(Math.Clamp(v.StallSharp * (attack + v.StallAngle), -40, 40));
        float stalled = (1 + below + above) / ((1 + below) * (1 + above));
        var (sin, cos) = MathF.SinCos(attack);
        float follows = v.Lift + v.LiftSlope * attack + AtFlaps(v.FlapLift, flaps);
        float lift = float.Lerp(follows, 2 * v.StalledLift * sin * cos, stalled);
        float drag = v.Drag + AtFlaps(v.FlapDrag, flaps) + float.Lerp(v.DragByLift * near * follows * follows, 2 * sin * sin, stalled);
        return (lift, drag, stalled);
    }

    /// <summary>The force in the world and the moment around the plane's own directions.</summary>
    (Vector3 Force, Vector3 Moment) InAir(PlaneState s)
    {
        var v = Values;
        var through = Vector3.Transform(s.Velocity - new Vector3(Wind, 0), Quaternion.Conjugate(s.Attitude));
        float speed = through.Length(), density = Density(s.Height);
        var thrust = new Vector3(Thrust(s.Throttle, Math.Max(through.X, 0), density), 0, 0);
        if (speed < .01f)
        {
            Air = new(speed, 0, 0, 0, 0);
            return (Vector3.Transform(thrust, s.Attitude), default);
        }

        // as books on flight count: ahead, right, down, and turning right wing down, nose up, nose right
        float attack = MathF.Atan2(-through.Z, through.X), slip = MathF.Asin(Math.Clamp(-through.Y / speed, -1, 1));
        float p = s.Turning.X, q = -s.Turning.Y, r = -s.Turning.Z;
        float elevator = ElevatorAngle(s.Elevator), aileron = -s.Aileron * v.Aileron, rudder = s.Rudder * v.Rudder;
        float pressure = .5f * density * speed * speed * v.WingArea, rate = .25f * density * speed * v.WingArea;      // rate: with a turning speed times a length, for what goes with both

        // near the ground the wing makes less drag for its lift (McCormick)
        float over = Math.Max(s.Height - _near.GroundAt(s.Position, s.Height + .5f).Height + v.WingHeight, 0) * 16 / v.Span;
        var (lift, drag, stalled) = Wing(attack, s.Flaps, over * over / (1 + over * over));
        lift = pressure * (lift + v.LiftElevator * elevator) + rate * v.Chord * v.LiftPitching * q;
        float slips = MathF.Sin(slip), rolls = float.Lerp(1, v.StalledRoll, stalled);
        drag = pressure * (drag + v.DragAside * MathF.Abs(slips) + v.DragWindmill * (1 - s.Throttle));
        float side = pressure * (v.SideSlip * slips + v.SideRudder * rudder) + rate * v.Span * (v.SideRolling * p + v.SideYawing * r);

        var (sin, cos) = MathF.SinCos(attack);
        var force = thrust - through / speed * drag + new Vector3(sin, 0, cos) * lift - Vector3.UnitY * side;

        // how fast the angle of attack changes, by these forces and the weight
        var down = Vector3.Transform(-Vector3.UnitZ, Quaternion.Conjugate(s.Attitude));
        var gains = force / v.Mass + down * Gravity - Vector3.Cross(s.Turning, through);
        float changes = (-gains.Z * through.X + through.Z * gains.X) / Math.Max(through.X * through.X + through.Z * through.Z, 100);

        float roll = pressure * v.Span * (v.RollSlip * slips + rolls * v.RollAileron * aileron + v.RollRudder * rudder)
            + rate * v.Span * v.Span * (rolls * v.RollDamping * p + (v.RollYawing + v.RollYawingByAngle * Math.Clamp(attack, -.1f, .3f)) * r);
        float pitch = pressure * v.Chord * (v.Pitch + v.PitchSlope * MathF.Sin(attack) + AtFlaps(v.FlapPitch, s.Flaps) + v.PitchElevator * elevator)
            + rate * v.Chord * v.Chord * (v.PitchDamping * q + v.PitchLag * changes);
        float yaw = pressure * v.Span * (v.YawSlip * slips + v.YawAileron * aileron + v.YawRudder * rudder)
            + rate * v.Span * v.Span * (v.YawRolling * p + v.YawDamping * r);

        Air = new(speed, attack, slip, stalled, lift / (v.Mass * Gravity));
        return (Vector3.Transform(force, s.Attitude), new(roll, -pitch, -yaw));
    }

    // ------------------------------------------------------------ ground

    /// <summary>The ground at a place of the plane: how deep it is in it, and how the place moves.</summary>
    (Vector3 Arm, Vector3 Normal, float Deep, Vector3 Moves, GroundPoint Ground) Under(PlaneState s, Vector3 at)
    {
        var arm = Vector3.Transform(at, s.Attitude);
        float height = s.Height + arm.Z;
        var ground = _near.GroundAt(s.Position + new Vector2(arm.X, arm.Y), Math.Max(height, s.Height) + .5f);
        if (height > ground.Height) return (arm, default, 0, default, ground);
        var normal = Vector3.Normalize(new(-ground.Slope.X, -ground.Slope.Y, 1));
        return (arm, normal, (ground.Height - height) * normal.Z, s.Velocity + Vector3.Cross(Vector3.Transform(s.Turning, s.Attitude), arm), ground);
    }

    /// <summary>The mass that a push in this direction at a place of the plane has to move. A step may not take more speed from it than it has.</summary>
    float Moved(PlaneState s, Vector3 arm, Vector3 way)
    {
        var turns = Vector3.Transform(Vector3.Cross(arm, way), Quaternion.Conjugate(s.Attitude));
        return 1 / (1 / Values.Mass + Vector3.Dot(turns, turns / Values.Inertia));
    }

    void Push(PlaneState s, Vector3 arm, Vector3 push, ref Vector3 force, ref Vector3 moment)
    {
        force += push;
        moment += Vector3.Transform(Vector3.Cross(arm, push), Quaternion.Conjugate(s.Attitude));
    }

    (Vector2 Nose, Vector2 Left, Vector2 Right) OnWheels(PlaneState s, float brakes, float dt, ref Vector3 force, ref Vector3 moment)
    {
        var v = Values;
        var (sin, cos) = MathF.SinCos(s.Rudder * v.NoseSteer);
        return (One(0, s.Nose, ref force, ref moment), One(1, s.Left, ref force, ref moment), One(2, s.Right, ref force, ref moment));

        Vector2 One(int i, Vector2 bent, ref Vector3 force, ref Vector3 moment)
        {
            var (arm, normal, deep, moves, ground) = Under(s, v.Wheels[i]);
            var place = s.Position + new Vector2(arm.X, arm.Y);
            float into = -Vector3.Dot(moves, normal), load = deep > 0 ? Math.Max(v.Spring[i] * deep + v.Damping[i] * into, 0) : 0;
            _wheels[i] = new(place, ground.Height, ground.Surface, load, false, Math.Max(into, 0));
            if (load <= 0) return default;

            var axle = Vector3.Transform(i == 0 ? new(-sin, cos, 0) : Vector3.UnitY, s.Attitude);
            var ahead = Vector3.Cross(axle, normal);
            if (ahead.LengthSquared() < .01f) return default;                   // it lies on its side
            ahead = Vector3.Normalize(ahead);
            var left = Vector3.Cross(normal, ahead);

            // a tire bends until it holds or slides, and straightens as it rolls on. So a plane with its brakes on stands still on a slope
            float rolls = Vector3.Dot(moves, ahead), slides = Vector3.Dot(moves, left);
            bool grass = ground.Surface == Surface.Grass;
            bent = new(bent.X + rolls * dt, (bent.Y + slides * dt) / (1 + MathF.Abs(rolls) * dt / v.TireLength));
            const float damping = 4000;                                         // N s/m, far less than what would stop the plane within a step
            float drag = (grass ? v.RollingGrass : v.Rolling) + (i == 0 ? 0 : brakes * (grass ? v.BrakingGrass : v.Braking));
            var (along, heldX) = Held(bent.X, rolls, drag * load);
            var (across, heldY) = Held(bent.Y, slides, v.Grip * load);
            _wheels[i] = _wheels[i] with { Slides = !heldY };
            Push(s, arm, normal * load + ahead * along + left * across, ref force, ref moment);
            return new(heldX ? bent.X : -along / v.TireStiff, heldY ? bent.Y : -across / v.TireStiff);

            (float Force, bool Held) Held(float bent, float moving, float most)
            {
                float wanted = -v.TireStiff * bent - damping * moving;
                return (Math.Clamp(wanted, -most, most), MathF.Abs(wanted) <= most);
            }
        }
    }

    void OnParts(PlaneState s, float dt, ref Vector3 force, ref Vector3 moment)
    {
        Touch = null;
        foreach (var (name, at) in Values.Parts)
        {
            var (arm, normal, deep, moves, _) = Under(s, at);
            if (deep <= 0) continue;
            float into = -Vector3.Dot(moves, normal);
            if (Touch is not { } t || into > t.Speed) Touch = (name, Math.Max(into, 0));
            float moved = Moved(s, arm, normal);
            float load = Math.Max(Math.Min(Values.PartSpring * deep, .25f * moved / dt) + .4f * moved / dt * into, 0);       // it gives way without throwing the plane back up
            var aside = moves + normal * into;
            float fast = aside.Length();
            var push = normal * load;
            if (fast > .001f) push -= aside / fast * Math.Min(Values.PartScrape * load, .4f * Moved(s, arm, aside / fast) * fast / dt);
            Push(s, arm, push, ref force, ref moment);
        }
    }
}
