using System.Numerics;

namespace CarPhysics;

/// <summary>
/// Pedals and wheel. Throttle: -1 (back) to 1 (forward). Steer: -1 (right) to 1 (left). Direct: from a stick, which the hand already
/// moves gradually, so the wheels follow it at once.
/// </summary>
public readonly record struct DriverInput(float Throttle, float Steer, bool Direct = false)
{
    /// <summary>From the raw values of a gamepad: triggers 0 to 1, stick -1 (left) to 1 (right).</summary>
    public static DriverInput FromPad(float gas, float brake, float stick, Handling h)
    {
        float turned = MathF.Pow(Live(MathF.Abs(stick)), h.StickCurve);
        return new(Live(gas) - Live(brake), stick > 0 ? -turned : turned, turned > 0);
        float Live(float x) => Math.Clamp((x - h.DeadZone) / (1 - h.DeadZone), 0, 1);       // starts from 0 at the edge of the dead zone
    }

    /// <summary>Keys win over the pad, for the pedals and the wheel each.</summary>
    public DriverInput Or(DriverInput pad) => new(Throttle != 0 ? Throttle : pad.Throttle, Steer != 0 ? Steer : pad.Steer, Steer == 0 && pad.Direct);
}

public enum Surface { Road, Sidewalk, Grass }

/// <summary>What the car drives on and bumps into. The game answers; the physics doesn't know where the answers come from.</summary>
public interface IWorld
{
    /// <summary>The shortest move that takes a circle out of every obstacle it touches, or zero.</summary>
    Vector2 PushOut(Vector2 center, float radius);

    /// <summary>Height in meters and kind of ground at a point.</summary>
    (float Height, Surface Surface) GroundAt(Vector2 point);
}

/// <summary>
/// One tire on the ground after a step. Position, Height: the point under it. Load: 1 with the car at rest, 0 in the air. Sideways
/// (to its left) and Lengthwise (above 0: spinning, below 0: braking): how fast the rubber slides over the ground, m/s.
/// Rolls: the way the wheel points.
/// </summary>
public readonly record struct WheelContact(Vector2 Position, float Height, Surface Surface, Vector2 Rolls, float Load, float Sideways, float Lengthwise)
{
    public bool Touches => Load > 0;
    public float Slide => MathF.Sqrt(Sideways * Sideways + Lengthwise * Lengthwise);
}

/// <summary>
/// What to draw. Angles in radians, counterclockwise; heading 0 points along +x. Speed: along the nose. WheelSpin grows as the
/// car rolls forward. Rpm: engine speed. Gear: 1 and up, or -1 for reverse. Height: of the body above ground level 0, at rest on
/// it. Pitch: nose down. Roll: left side up. Wheels: height of each tire's contact, front left, front right, rear left, rear right.
/// Gas: what the engine gets, 0 to 1.
/// </summary>
public readonly record struct CarState(Vector2 Position, float Heading, float Speed, float SteerAngle, float WheelSpin, float Rpm, int Gear,
    float Height, float Pitch, float Roll, Vector4 Wheels, float Gas);

/// <summary>
/// A front-wheel drive car. It runs in fixed steps of 1/120 s whatever the frame rate is, so it always handles the same.
/// Two axles share the work: each has one budget of grip, from the weight on it, for driving, braking and cornering together.
/// The body rides on four springs. Against obstacles it is a row of circles.
/// Forces are per kilogram of car, so they read as accelerations.
/// </summary>
public sealed class Car(CarValues values, IWorld world, Handling handling)
{
    public const double Step = 1 / 120.0;
    const float Kmh = 1 / 3.6f, Degrees = MathF.PI / 180, Gravity = 9.81f;

    public CarValues Values = values;
    public Handling Handling = handling;
    public IWorld World = world;
    Vector2 _position, _velocity;                       // middle of the car; velocity of its center of mass
    float _heading, _turning, _steer, _spin;            // turning: radians per second
    float _rise, _riseSpeed, _pitch, _pitchSpeed, _roll, _rollSpeed;       // the body on its springs, at the center of mass
    readonly float[] _wheels = new float[4], _loads = new float[4], _grips = new float[4];
    Vector2 _pull;                                      // acceleration from the tires in the last step: ahead, left
    float _shifted;                                     // weight moved to the front axle, following _pull with a short delay
    readonly float[] _under = new float[4], _slips = new float[2];         // ground height below each wheel; lengthwise slip of each axle
    readonly Surface[] _surfaces = new Surface[4];
    readonly WheelContact[] _contacts = new WheelContact[4];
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

    /// <summary>The car at this moment, blended between the last two steps so that it moves smoothly on screen.</summary>
    public CarState State
    {
        get
        {
            float f = (float)(_due / Step);
            CarState a = _before, b = _now;
            return new(Vector2.Lerp(a.Position, b.Position, f), Mix(a.Heading, b.Heading), Mix(a.Speed, b.Speed), Mix(a.SteerAngle, b.SteerAngle),
                Mix(a.WheelSpin, b.WheelSpin), Mix(a.Rpm, b.Rpm), b.Gear, Mix(a.Height, b.Height), Mix(a.Pitch, b.Pitch), Mix(a.Roll, b.Roll),
                Vector4.Lerp(a.Wheels, b.Wheels, f), b.Gas);
            float Mix(float a, float b) => a + (b - a) * f;
        }
    }

    public void Place(Vector2 position, float heading)
    {
        (_position, _heading, _velocity, _turning, _steer, _due) = (position, heading, Vector2.Zero, 0, 0, 0);
        (_gear, _rpm, _shifting, _pull, _shifted) = (1, Values.Idle, 0, Vector2.Zero, 0);
        _gas = 0;
        (_rise, _riseSpeed, _pitch, _pitchSpeed, _roll, _rollSpeed) = (0, 0, 0, 0, 0, 0);
        for (int i = 0; i < 4; i++)
        {
            _wheels[i] = GroundUnder(i, out _grips[i]);
            _rise += _wheels[i] / 4;
        }
        _before = _now = Snapshot(0);
    }

    /// <summary>Is there something solid where the car stands? Not when it only leans against it.</summary>
    public bool Blocked()
    {
        float radius = Values.Width / 2, reach = Values.Length / 2 - radius;
        int half = Math.Max((int)MathF.Ceiling(reach / (radius * 1.05f)), 1);
        return Enumerable.Range(-half, 2 * half + 1).Any(k => World.PushOut(_position + Direction(_heading) * (reach * k / half), radius).Length() > .1f);
    }

    /// <summary>Advance by the time since the last frame.</summary>
    public void Advance(DriverInput input, double seconds)
    {
        _due += Math.Min(seconds, .25);                 // after a long pause, don't catch up on all of it
        while (_due >= Step - 1e-9)
        {
            _due -= Step;
            _before = _now;
            Move(input, (float)Step);
            Stepped?.Invoke(this);
        }
        _due = Math.Max(_due, 0);
    }

    float ToFront => Values.Wheelbase * (1 - Values.FrontWeight);          // from the center of mass to each axle
    float ToRear => Values.Wheelbase * Values.FrontWeight;
    float Ahead => ToRear - Values.Wheelbase / 2;                            // from the middle of the car to the center of mass
    float Inertia => ToFront * ToRear * Values.YawInertia;

    CarState Snapshot(float speed) => new(_position, _heading, speed, _steer, _spin, _rpm, _gear, _rise + Ahead * _pitch, _pitch, _roll,
        new Vector4(_wheels[0], _wheels[1], _wheels[2], _wheels[3]), _gas);

    static Vector2 Direction(float a) => new(MathF.Cos(a), MathF.Sin(a));
    static Vector2 Left(Vector2 v) => new(-v.Y, v.X);
    static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    static float Toward(float from, float to, float most) => from + Math.Clamp(to - from, -most, most);

    void Move(DriverInput input, float dt)
    {
        var h = Values;
        Vector2 ahead = Direction(_heading), left = Left(ahead);
        float speed = Vector2.Dot(_velocity, ahead), sideways = Vector2.Dot(_velocity, left);
        float throttle = Math.Clamp(input.Throttle, -1, 1);

        // ---- pedals
        float drive = 0, brake = 0, engineBrake = 0;
        if (throttle == 0) engineBrake = h.Coasting;
        else if (throttle * speed < -.05f) brake = h.Braking * MathF.Abs(throttle);
        else
        {
            if (throttle < 0 != _gear < 0) (_gear, _shifting) = (throttle < 0 ? -1 : 1, 0);
            if (_shifting <= 0) drive = Pull(_gear, speed) * throttle;
        }
        _gas = drive != 0 ? MathF.Abs(throttle) : 0;
        Shift(speed, dt);
        float air = -Air(speed);

        // ---- steering: less lock the faster it goes; the wheels also turn a little into a slide by themselves
        float lockAngle = float.Lerp(h.SteerSlow, h.SteerAtSpeed, Math.Clamp(MathF.Sqrt(MathF.Abs(speed) / Math.Max(h.SteerSpeed * Kmh, .1f)), 0, 1)) * Degrees;
        float slide = speed > 2 ? MathF.Atan2(sideways - ToRear * _turning, speed) : 0;
        float target = Math.Clamp(Math.Clamp(input.Steer, -1, 1) * lockAngle + slide * h.Caster, -h.SteerSlow * Degrees, h.SteerSlow * Degrees);
        bool returning = MathF.Abs(target) < MathF.Abs(_steer) || target * _steer < 0;
        _steer = Toward(_steer, target, (returning || input.Direct ? h.SteerBack : h.SteerIn) * Degrees * dt);

        // ---- tires
        _shifted += (-_pull.X * h.MassHeight / Values.Wheelbase - _shifted) * (1 - MathF.Exp(-dt / .06f));
        var front = Axle(0, Gravity * h.FrontWeight + _shifted, new Vector2(speed, sideways + ToFront * _turning), _steer,
            drive, brake * h.BrakeFront + engineBrake, 1, dt);
        var rear = Axle(2, Gravity * (1 - h.FrontWeight) - _shifted, new Vector2(speed, sideways - ToRear * _turning), 0,
            0, brake * (1 - h.BrakeFront), 1.17f - .16f * h.RearSlide, dt);
        _pull = front + rear;
        _velocity += (ahead * (_pull.X + air) + left * _pull.Y) * dt;
        _turning += (front.Y * ToFront - rear.Y * ToRear) / Inertia * dt;
        Ride(dt);

        // ---- the middle of the car moves with the center of mass and swings around it
        _heading += _turning * dt;
        _position += (_velocity - Left(Direction(_heading)) * Ahead * _turning) * dt;
        Collide(dt);

        speed = Vector2.Dot(_velocity, Direction(_heading));
        _spin += speed / Values.WheelRadius * dt;
        Touch();
        _now = Snapshot(speed);
    }

    /// <summary>
    /// Force of an axle on the car, ahead and left. wheel: number of its left wheel. moving: how its middle moves over the ground.
    /// </summary>
    Vector2 Axle(int wheel, float weight, Vector2 moving, float angle, float drive, float brake, float balance, float dt)
    {
        var h = Values;
        // wheels that are light over a bump carry less than their share, and hold less
        float carried = _loads[wheel] + _loads[wheel + 1];
        _slips[wheel / 2] = 0;
        if (carried <= 0) return Vector2.Zero;
        float surface = (_loads[wheel] * _grips[wheel] + _loads[wheel + 1] * _grips[wheel + 1]) / carried;
        float budget = h.Grip * balance * surface * Math.Clamp(weight, 0, carried);

        Vector2 along = Direction(angle), across = Left(along);
        float rolling = Vector2.Dot(moving, along), slipping = Vector2.Dot(moving, across);
        // up to the peak, grip grows with the slip angle; past it the tire slides and holds a bit less
        float x = MathF.Atan2(MathF.Abs(slipping), MathF.Abs(rolling)) / (h.SlipPeak * Degrees), past = x - 1;
        float hold = x < 1 ? x * (2 - x) : 1 - h.GripLoss * past * past / (1 + past * past);
        // no force may do more than stop the motion it works against, or the car would shiver at a crawl
        float share = wheel == 0 ? h.FrontWeight : 1 - h.FrontWeight;
        float side = -MathF.Sign(slipping) * Math.Min(budget * hold, MathF.Abs(slipping) * share * .7f / dt);
        float pull = drive - MathF.Sign(rolling) * Math.Min(brake, MathF.Abs(rolling) * share / dt);

        float wanted = MathF.Sqrt(side * side + pull * pull);
        float fits = wanted > budget ? budget / wanted : 1;

        // Only for show: a tire that pulls or brakes slips a little, as it does sideways, and what it can't hold spins or locks the wheel.
        if (wanted > 0 && budget > 0)
        {
            float slip = (1 - MathF.Sqrt(1 - Math.Min(MathF.Abs(pull) / budget, 1))) * MathF.Tan(h.SlipPeak * Degrees) + (1 - fits) * MathF.Abs(pull) / wanted;
            _slips[wheel / 2] = drive != 0 ? slip * Math.Max(MathF.Abs(rolling), 3) * MathF.Sign(drive) : -slip * rolling;
        }
        return (along * pull + across * side) * fits;
    }

    Vector2 Corner(int i) => new(i < 2 ? ToFront : -ToRear, (i & 1) == 0 ? Values.Track / 2 : -Values.Track / 2);

    /// <summary>How high a round tire stands at its place: it meets a step before its middle does, and rolls up it.</summary>
    float GroundUnder(int i, out float grip)
    {
        var corner = Corner(i);
        var ahead = Direction(_heading);
        var center = _position + ahead * (Ahead + corner.X) + Left(ahead) * corner.Y;
        var rolls = Direction(_heading + (i < 2 ? _steer : 0));
        var (height, surface) = World.GroundAt(center);
        (_under[i], _surfaces[i]) = (height, surface);
        grip = surface == Surface.Sidewalk ? Handling.SidewalkGrip : surface == Surface.Grass ? Handling.GrassGrip : 1;
        float r = Values.WheelRadius;
        for (int k = -11; k <= 11; k++)
        {
            float s = r * .085f * k;
            if (k != 0) height = Math.Max(height, World.GroundAt(center + rolls * s).Height + MathF.Sqrt(r * r - s * s) - r);
        }
        return height;
    }

    /// <summary>The body on its four springs. It leans from the forces of the tires, and curbs push it up.</summary>
    void Ride(float dt)
    {
        var h = Values;
        float swing = 2 * MathF.PI * h.Spring, stiff = swing * swing, damp = 2 * h.Damping * swing;
        float lift = 0, pitch = -_pull.X * h.MassHeight, roll = _pull.Y * h.MassHeight;
        for (int i = 0; i < 4; i++)
        {
            var c = Corner(i);
            float share = (i < 2 ? h.FrontWeight : 1 - h.FrontWeight) / 2;
            float body = _rise - c.X * _pitch + c.Y * _roll, bodySpeed = _riseSpeed - c.X * _pitchSpeed + c.Y * _rollSpeed;
            float ground = GroundUnder(i, out _grips[i]), was = _wheels[i];
            // a wheel drops at most 3 m/s and hangs at most WheelDrop below the body
            float wheel = Math.Max(ground, Math.Max(was - 3 * dt, body - h.WheelDrop));
            float climb = Math.Max(Math.Min(wheel, ground) - was, 0);              // a wheel hanging in the air climbs nothing
            _wheels[i] = wheel;
            _loads[i] = wheel > ground + .002f ? 0
                : Math.Max(share * (Gravity + stiff * (wheel - body) + damp * ((climb > 0 ? climb * h.CurbKick : wheel - was) / dt - bodySpeed)), 0);
            lift += _loads[i];
            pitch -= _loads[i] * c.X;
            roll += _loads[i] * c.Y;

            // climbing takes speed at that wheel, which also pulls the car toward its side
            if (climb > 0)
            {
                var ahead = Direction(_heading);
                var arm = ahead * c.X + Left(ahead) * c.Y;
                var moving = _velocity + Left(arm) * _turning;
                Push(arm, -moving * Math.Min(h.CurbDrag * h.CurbKick * climb, .5f));
            }
        }
        _riseSpeed += (lift - Gravity) * dt;
        _pitchSpeed += pitch / h.PitchInertia * dt;
        _rollSpeed += roll / h.RollInertia * dt;
        _rise += _riseSpeed * dt;
        _pitch += _pitchSpeed * dt;
        _roll += _rollSpeed * dt;
    }

    /// <summary>Notes how every tire stands on the ground, for whoever draws marks and smoke. Nothing here moves the car.</summary>
    void Touch()
    {
        var ahead = Direction(_heading);
        for (int i = 0; i < 4; i++)
        {
            var c = Corner(i);
            var arm = ahead * c.X + Left(ahead) * c.Y;
            var rolls = Direction(_heading + (i < 2 ? _steer : 0));
            float rest = (i < 2 ? Values.FrontWeight : 1 - Values.FrontWeight) / 2 * Gravity;
            _contacts[i] = new(_position + ahead * Ahead + arm, _under[i], _surfaces[i], rolls, _loads[i] / rest,
                Vector2.Dot(_velocity + Left(arm) * _turning, Left(rolls)), _slips[i / 2]);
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
    float Rpm(int gear, float speed) =>
        Math.Clamp(MathF.Abs(speed) / (2 * MathF.PI * Values.WheelRadius) * 60 * Ratio(gear) * Values.FinalDrive, Values.Idle, Values.Redline);

    /// <summary>Acceleration in a gear at full throttle. The engine is strongest in the middle of its range.</summary>
    float Pull(int gear, float speed)
    {
        float x = Rpm(gear, speed) / Values.Redline - .55f;
        return Values.Acceleration * Math.Max(Ratio(gear) / Ratio(1), Values.LeastPull) * (1 - .9f * x * x);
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
        bool touched = false;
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
                    var push = World.PushOut(circle, radius);
                    if (push == Vector2.Zero) continue;
                    free = false;
                    Stop(push, circle, radius);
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

    /// <summary>Takes away the speed with which a part of the car runs into the wall. Off center, that also turns the car.</summary>
    void Stop(Vector2 push, Vector2 circle, float radius)
    {
        if (push == Vector2.Zero) return;
        var n = Vector2.Normalize(push);
        var arm = circle - n * radius - (_position + Direction(_heading) * Ahead);
        float into = Vector2.Dot(_velocity + Left(arm) * _turning, n), lever = Cross(arm, n);
        if (into < 0) Push(arm, n * (-into * (1 + Handling.WallBounce) / (1 + lever * lever / Inertia)));
    }
}
