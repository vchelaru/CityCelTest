using System.Numerics;

namespace Online;

/// <summary>
/// The demolition derby in an oval bowl. A hit into the side or the back of a car harms that car, by the speed at which the two met. Front against front harms both. Whoever hits something
/// solid is harmed by it. Whoever leaves the bowl is out. middle: of the bowl, in the world. wide, length: half the size of its floor, east to west and north to south.
/// </summary>
public sealed class Derby(Vector2 middle, float wide, float length) : Event
{
    /// <summary>m/s below which a hit does nothing, and the share of its health that a car loses for each m/s above it.</summary>
    public const float Harmless = 2, PerSpeed = .018f;
    const float OnOval = .55f;                                          // of the floor's size: where they begin
    const float Apart = 7;                                              // m between two who stand beside each other afterwards
    const float Bank = 15, Above = 9;                                   // m that the bank reaches out from the floor, and over it: beyond is outside

    public override byte Number => 1;
    public override string Name => "Demolition derby";
    public override Vector2 Circle => middle;

    /// <summary>Spread evenly over an oval, each along it, all the same way round.</summary>
    public override Place Begins(int slot, int of)
    {
        var (sin, cos) = MathF.SinCos(MathF.PI / 2 + slot * MathF.Tau / of);
        return new(middle + new Vector2(wide * cos, length * sin) * OnOval, MathF.Atan2(length * cos, -wide * sin));
    }

    /// <summary>Beside each other in the middle, toward the way out in the east.</summary>
    public override Place After(int slot, int of) => new(middle + new Vector2(0, (slot - (of - 1) / 2f) * Apart), 0);

    public override bool Left(Vector2 at, float high)
    {
        var from = (at - middle) / new Vector2(wide + Bank, length + Bank);
        return from.LengthSquared() > 1 || high > Above;
    }

    public override float Harm(in Knock k)
    {
        bool counts = k.By == Knock.Solid || FaceOf(k.Way) != Face.Front || FaceOf(k.Theirs) == Face.Front;
        return counts ? Math.Max(k.Speed - Harmless, 0) * PerSpeed : 0;
    }
}
