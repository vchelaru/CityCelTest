using System.Numerics;

namespace Online;

/// <summary>What a car of the traffic does. Lies: it was hit, and moves no more.</summary>
public enum Does : byte { Drives, Parked, Hit, Lies }

/// <summary>
/// One car of the traffic at one moment. Signal: 1 left, -1 right, 0 none. Came: another number after every time that it came into the world. By: the player whose computer moves it,
/// 0 for the host, and only told of one that was hit. Of one that was hit, Signal counts how often that player's computer began to move it: -1, 0, 1, -1 and so on. X, Y: in the world. Steer: of its front wheels.
/// </summary>
public readonly record struct Moving(int Number, Does Does, int Signal, int Came, int By, double X, double Y, float Height, float Heading, float Pitch, float Roll, Vector3 Velocity, float Turning, float Steer)
{
    public const int Short = 16, Long = 24;             // bytes, of one that drives or stands on its wheels, and of one that was hit
    const float Fastest = 100;

    bool Hit => Does is Does.Hit or Does.Lies;
    public int Size => Hit ? Long : Short;

    /// <summary>What all cars in a packet share: when it was, in ms of the clock there, the steps of the traffic, and a place near all of them.</summary>
    public readonly record struct Head(uint Stamp, uint Step, int X, int Y, int Height)
    {
        public const int Size = 18;

        public void Write(ref Writer to)
        {
            to.Int(Stamp);
            to.Int(Step);
            to.Int((uint)X);
            to.Int((uint)Y);
            to.Short((ushort)(short)Height);
        }

        public static Head Read(ref Reader from) => new(from.Int(), from.Int(), (int)from.Int(), (int)from.Int(), (short)from.Short());
    }

    const double Cm = 100;
    const int Farthest = (1 << 23) - 1;                 // that 3 bytes hold, in mm

    public void Write(ref Writer to, in Head head)
    {
        to.Byte(Number);
        to.Byte((int)Does | Signal + 1 << 2 | (Came & 3) << 4);
        Three(ref to, X - head.X);
        Three(ref to, Y - head.Y);
        to.Short((ushort)(short)Math.Clamp(Math.Round((Height - head.Height) * Cm), short.MinValue, short.MaxValue));
        to.Angle(Heading);
        // on its wheels it goes where it looks
        if (!Hit)
        {
            to.Byte((sbyte)Math.Clamp(MathF.Round(Pitch * 200), -127, 127));
            to.Small(Velocity.X * MathF.Cos(Heading) + Velocity.Y * MathF.Sin(Heading), 100);
            to.Byte((sbyte)Math.Clamp(MathF.Round(Steer * 100), -127, 127));
            return;
        }
        to.Angle(Pitch);
        to.Angle(Roll);
        foreach (float v in (ReadOnlySpan<float>)[Velocity.X, Velocity.Y, Velocity.Z]) to.Small(v, 100);
        to.Byte((sbyte)Math.Clamp(MathF.Round(Turning * 10), -127, 127));
        to.Byte(By);                                    // a whole byte: two bits beside Came held no more than four players

        static void Three(ref Writer to, double v)
        {
            int mm = (int)Math.Clamp(Math.Round(v * 1000), -Farthest, Farthest);
            to.Byte(mm);
            to.Short((ushort)(mm >> 8));
        }
    }

    /// <summary>wheelbase: of car n, or 0 when there is none with that number.</summary>
    public static Moving Read(ref Reader from, in Head head, Func<int, float> wheelbase)
    {
        int number = from.Byte(), state = from.Byte();
        double x = head.X + Three(ref from), y = head.Y + Three(ref from);
        float height = head.Height + (float)((short)from.Short() / Cm), heading = from.Angle(), length = wheelbase(number);
        var m = new Moving(number, (Does)(state & 3), (state >> 2 & 3) - 1, state >> 4 & 3, 0, x, y, height, heading, 0, 0, default, 0, 0);
        if (m.Hit) m = m with { Pitch = from.Angle(), Roll = from.Angle(), Velocity = new(from.Small(100), from.Small(100), from.Small(100)), Turning = (sbyte)from.Byte() / 10f, By = from.Byte() };
        else
        {
            m = m with { Pitch = (sbyte)from.Byte() / 200f };
            float speed = from.Small(100), steer = (sbyte)from.Byte() / 100f;
            m = m with { Steer = steer, Turning = length == 0 ? 0 : speed * MathF.Tan(steer) / length, Velocity = new(MathF.Cos(heading) * speed, MathF.Sin(heading) * speed, -MathF.Sin(m.Pitch) * speed) };
        }
        if (length == 0 || m.Signal > 1 || state > 63 || m.By >= Party.Players || m.Velocity.Length() > Fastest) from.Wrong();
        return m;

        static double Three(ref Reader from) => ((from.Byte() | from.Short() << 8) << 8 >> 8) / 1000.0;
    }

    /// <summary>As a car that is shown smoothly.</summary>
    public Pose Pose => new(X, Y, Height, Heading, Pitch, Roll, default, Velocity, Turning, Steer, 0, default, 0, false, (byte)Came);
}
