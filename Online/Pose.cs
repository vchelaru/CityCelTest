using System.Numerics;

namespace Online;

/// <summary>
/// A car at one moment. X, Y: in the world. The angles are those of CarState, and so are Stands, WheelAngle, Spin and Held. Wheels: the height of each tire's contact, from Height.
/// Put: another number after every time that the car was put somewhere instead of driving there.
/// Signal: the side on which it blinks, 1 left, -1 right, 0 not at all. It travels in the byte of Brakes, in two bits that versions without it leave at 0 and don't read.
/// Flies: it is a plane, and in the same byte too. Height is then that of its wheels when it stands level, the angles are of its body, Stands holds elevator and ailerons, WheelAngle the rudder, Held the flaps and Spin the
/// power of its engine. Away: nobody sees it at the moment.
/// </summary>
public readonly record struct Pose(double X, double Y, float Height, float Heading, float Pitch, float Roll, Vector2 Stands, Vector3 Velocity, float Turning,
    float WheelAngle, float Spin, Vector4 Wheels, float Held, bool Brakes, byte Put)
{
    public int Signal { get; init; }
    public bool Flies { get; init; }
    public bool Away { get; init; }
    public const int Size = 47;
    const double Millimeters = 1000;
    const float Fastest = 100, Highest = 5000;                      // m/s, m: no car is faster or higher

    public void Write(ref Writer to)
    {
        to.Int((uint)(int)Math.Round(X * Millimeters));
        to.Int((uint)(int)Math.Round(Y * Millimeters));
        to.Int((uint)(int)Math.Round(Height * Millimeters));
        foreach (float a in (ReadOnlySpan<float>)[Heading, Pitch, Roll, Stands.X, Stands.Y, WheelAngle]) to.Angle(a);
        foreach (float v in (ReadOnlySpan<float>)[Velocity.X, Velocity.Y, Velocity.Z]) to.Small(v, 100);
        to.Small(Turning, 1000);
        to.Float(Spin);
        for (int i = 0; i < 4; i++) to.Small(Wheels[i], 1000);
        to.Byte((int)(Math.Clamp(Held, 0, 1) * 255));
        to.Byte((Brakes ? 1 : 0) | (Signal > 0 ? 2 : Signal < 0 ? 4 : 0) | (Flies ? 8 : 0) | (Away ? 16 : 0));
        to.Byte(Put);
    }

    public static Pose Read(ref Reader from)
    {
        double Far(ref Reader r) => (int)r.Int() / Millimeters;
        double x = Far(ref from), y = Far(ref from);
        float height = (float)Far(ref from);
        var pose = new Pose(x, y, height, from.Angle(), from.Angle(), from.Angle(), new(from.Angle(), from.Angle()), WheelAngle: from.Angle(),
            Velocity: new(from.Small(100), from.Small(100), from.Small(100)), Turning: from.Small(1000), Spin: from.Float(1e9f),
            Wheels: new(from.Small(1000), from.Small(1000), from.Small(1000), from.Small(1000)), Held: from.Byte() / 255f, Brakes: false, Put: 0);
        int lamps = from.Byte();
        pose = pose with { Brakes = (lamps & 1) != 0, Signal = (lamps >> 1 & 3) switch { 1 => 1, 2 => -1, _ => 0 }, Flies = (lamps & 8) != 0, Away = (lamps & 16) != 0, Put = (byte)from.Byte() };
        if (pose.Velocity.Length() > Fastest || MathF.Abs(height) > Highest) from.Wrong();
        return pose;
    }

    /// <summary>The same car in the other angles that say so: heading back, and rolled over by half a turn. Close to b's heading this one or that one is.</summary>
    Pose As(in Pose b) => MathF.Abs(MathF.IEEERemainder(Heading - b.Heading, MathF.Tau)) < MathF.PI / 2 || MathF.Abs(MathF.IEEERemainder(Roll - b.Roll, MathF.Tau)) < MathF.PI / 2 ? this
        : this with { Heading = Heading + MathF.PI, Pitch = MathF.CopySign(MathF.PI, Pitch) - Pitch, Roll = Roll + MathF.PI };

    /// <summary>Between two moments that are this many seconds apart, as smooth as the car moved. share: from 0, a, to 1, b.</summary>
    public static Pose Between(in Pose a, in Pose b, float seconds, float share)
    {
        var to = b.As(a);
        float t = share, t2 = t * t, t3 = t2 * t, out0 = (t3 - 2 * t2 + t) * seconds, out1 = (t3 - t2) * seconds, all = 3 * t2 - 2 * t3;
        float Mix(float p, float q) => p + (q - p) * t;
        float Turn(float p, float q) => p + MathF.IEEERemainder(q - p, MathF.Tau) * t;
        return to with
        {
            X = a.X + (b.X - a.X) * all + a.Velocity.X * out0 + b.Velocity.X * out1, Y = a.Y + (b.Y - a.Y) * all + a.Velocity.Y * out0 + b.Velocity.Y * out1, Height = Mix(a.Height, b.Height),
            Heading = Turn(a.Heading, to.Heading), Pitch = Turn(a.Pitch, to.Pitch), Roll = Turn(a.Roll, to.Roll), Stands = new(Turn(a.Stands.X, b.Stands.X), Turn(a.Stands.Y, b.Stands.Y)),
            Velocity = Vector3.Lerp(a.Velocity, b.Velocity, t), Turning = Mix(a.Turning, b.Turning), WheelAngle = Turn(a.WheelAngle, b.WheelAngle), Spin = Mix(a.Spin, b.Spin),
            Wheels = Vector4.Lerp(a.Wheels, b.Wheels, t), Held = Mix(a.Held, b.Held),
        };
    }

    /// <summary>Where it is after some more seconds, if it goes on as it does. radius: of its wheels.</summary>
    public Pose Later(float seconds)
    {
        const float radius = .28f;
        var (sin, cos) = MathF.SinCos(Turning * seconds / 2);
        var by = new Vector2(Velocity.X * cos - Velocity.Y * sin, Velocity.X * sin + Velocity.Y * cos) * seconds;
        float rolls = (Velocity.X * MathF.Cos(Heading) + Velocity.Y * MathF.Sin(Heading)) * seconds;
        return this with { X = X + by.X, Y = Y + by.Y, Height = Height + Velocity.Z * seconds, Heading = Heading + Turning * seconds, Spin = Flies ? Spin : Spin + rolls / radius };
    }
}
