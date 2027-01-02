using System.Numerics;

namespace CarPhysics;

public sealed partial class Car
{
    const float Heavy = .5f;                            // m: height of the center of mass, for things
    internal const float Frame = .2f;                   // m that its frame is below that. It takes the push of a hit, wherever the bodywork touches
    const float Folds = 4;                              // radians per second that a hit never swings the body with: more and more of a harder one goes into the bodywork
    Vector2 _knock;
    CarValues? _bodyOf;
    Solid _body = null!;

    /// <summary>What it can push around, or null.</summary>
    public Movables? Things
    {
        get => _things;
        set
        {
            if (_things == value) return;
            _things = value;
            if (_world != null) World = _world;         // what stands in it gives way from now on, or no more
        }
    }
    Movables? _things;

    /// <summary>The speed that hits took or gave in the last step, by walls and by things, in m/s. For whoever draws; nothing here depends on it.</summary>
    public float Knocked => _knock.Length();

    /// <summary>How far State is between the last two steps, 0 to 1.</summary>
    public float Share => (float)(_due / Step);

    /// <summary>Its solid corners, and straight down from the lower ones to the ground, so that nothing gets below it. low: or so far above the ground.</summary>
    internal static Solid Outline(CarValues v, float low = 0)
    {
        var upper = Array.ConvertAll(v.Corners, c => new Vector3(c.X * v.Length / 2, c.Y * v.Width / 2, c.Z));       // on each side: roof rear and front, tail, nose
        int[][] faces = [[1, 0, 2, 3], [5, 4, 6, 7], [3, 2, 8, 9], [7, 6, 10, 11], [0, 1, 5, 4], [1, 3, 7, 5], [0, 2, 6, 4], [3, 9, 11, 7], [2, 8, 10, 6], [8, 9, 11, 10]];
        return new([.. upper, upper[2] with { Z = low }, upper[3] with { Z = low }, upper[6] with { Z = low }, upper[7] with { Z = low }], faces, new(v.Wheelbase * v.FrontWeight - v.Wheelbase / 2, 0, Heavy));
    }

    /// <summary>Something else has the player's place in the world: the car is nowhere itself, and all that goes by where it is, as the traffic and the land, goes by this. It is asked for every step. Null: it drives.</summary>
    public Func<float, Carriage>? Carried;
    /// <summary>height: of its lowest place. The position counts from the origin.</summary>
    public readonly record struct Carriage(Vector2 Position, Vector2 Origin, float Height, float Heading, Vector3 Velocity, float Turning);

    void Carry(in Carriage by)
    {
        if (by.Origin != _origin)
        {
            _origin = by.Origin;
            Look();
        }
        (_position, _heading, _rise, _velocity, _riseSpeed, _turning) = (by.Position, by.Heading, by.Height, new(by.Velocity.X, by.Velocity.Y), by.Velocity.Z, by.Turning);
        (_pitch, _pitchSpeed, _roll, _rollSpeed, _steer, _gas, _rpm, _gear, _knock) = (0, 0, 0, 0, 0, 0, 0, 1, default);
        Lie(0, 0);
        Array.Fill(_wheels, by.Height);
        Array.Clear(_contacts);
        (Scrape, _fall) = (null, default);              // what the car did in its last step is over
        if (Things is { } things)
        {
            var hitter = Hitter();                      // what lies around gives way. It doesn't feel it
            (things.Wind, things.Shelter, things.Air, things.Unloads) = (Wind, _shelter, Handling.WindThings, Handling.WindBoxes);
            things.Step((float)Step, _near, _origin, ref hitter);
        }
        _now = Snapshot(by.Velocity.Length());
    }

    /// <summary>Hits what stands in its way, and loses the speed that this gets.</summary>
    void Hit(float dt)
    {
        if (Things == null) return;
        var hitter = Hitter();
        (Things.Wind, Things.Shelter, Things.Air, Things.Unloads) = (Wind, _shelter, Handling.WindThings, Handling.WindBoxes);
        if (!Things.Step(dt, _near, _origin, ref hitter)) return;
        StruckByThings();
        var after = new Vector2(hitter.Velocity.X, hitter.Velocity.Y);
        Kick(after - _velocity);
        (_velocity, _turning) = (after, hitter.Turning);
        _heading += hitter.TurningOut * dt;
        _position += (hitter.Out - Left(Direction(_heading)) * Ahead * hitter.TurningOut) * dt;
    }

    /// <summary>
    /// What a hit that changes the speed like this does to the body on its springs. It pushes at the frame, below the center of mass, so the nose
    /// dives at a wall, and a car that is hit from the right leans to the right.
    /// </summary>
    void Kick(Vector2 change)
    {
        _knock += change;
        Vector3 ahead = new(Direction(_heading), 0), left = new(-ahead.Y, ahead.X, 0);
        var (along, _, up) = CarState.Axes(_pitch, _roll);
        var lever = Vector3.Cross((ahead * up.X + left * up.Y + Vector3.UnitZ * up.Z) * -Frame, new(change, 0));
        var axis = ahead * along.X + left * along.Y + Vector3.UnitZ * along.Z;
        var swing = new Vector2(Vector3.Dot(lever, left) / Values.PitchInertia, Vector3.Dot(lever, axis) / Values.RollInertia);
        swing = Swung(new(_pitchSpeed, _rollSpeed), swing);
        (_pitchSpeed, _rollSpeed) = (swing.X, swing.Y);
    }

    /// <summary>How fast a body swings after a hit, in pitch and roll. was: before it.</summary>
    internal static Vector2 Swung(Vector2 was, Vector2 hit)
    {
        var swing = was + hit / MathF.Sqrt(1 + hit.LengthSquared() / (Folds * Folds));
        // the second one adds no more than that, as when the tail follows the nose into a wall
        float most = Math.Max(Folds, was.Length());
        return swing.Length() > most ? swing * (most / swing.Length()) : swing;
    }

    /// <summary>Is it inside something that it can push, or will something that moves be here in these seconds?</summary>
    public bool InThings(float soon = 0) => Things != null && Things.Holds(Hitter(), _origin, soon);

    Hitter Hitter()
    {
        if (_bodyOf != Values) (_bodyOf, _body) = (Values, Outline(Values));
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, _heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, _pitch) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, _roll);
        return new()
        {
            Solid = _body, At = new Vector3(_position + Direction(_heading) * Ahead, _rise) + Vector3.Transform(new Vector3(0, 0, Heavy), turn), Turn = turn,
            Mass = Values.Mass, Inertia = Inertia, Velocity = new(_velocity, _riseSpeed), Turning = _turning,
        };
    }
}
