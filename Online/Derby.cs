using System.Numerics;

namespace Online;

/// <summary>
/// The demolition derby in an oval bowl. A hit into the side or the back of a car harms that car, by the speed at which the two met. The front that rams takes nothing, and of a hit front against front
/// or against something solid it takes a share, see FrontShare and FrontSolid. Whoever leaves the bowl is out. middle: of the bowl, in the world. wide, length: half the size of its floor, east to west and north to south.
/// </summary>
public sealed class Derby(Vector2 middle, float wide, float length) : Event
{
    /// <summary>m/s below which a hit does nothing, and the share of its health that a car loses for each m/s above it.</summary>
    public const float Harmless = 2, PerSpeed = .018f;
    /// <summary>The share of the harm that a car takes at its front: from the front of another car, which is light for both, and from something solid. 0: none. 1: as anywhere else.</summary>
    public const float FrontShare = .25f, FrontSolid = 1;
    const float OnOval = .55f;                                          // of the floor's size: where they begin
    const float Apart = 8;                                              // m between two who stand beside each other afterwards
    /// <summary>m that the bank reaches out from the floor, and m from the floor beyond which a car has left the bowl: past the rim with all of it, and down on the outside.</summary>
    public const float Bank = 14.2f, Beyond = 19;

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

    /// <summary>
    /// Across the way in, in the east, as high as the rim: from the outer end of the bank on one side to that on the other, where the bank is as high as the wall. Nobody gets around it on the
    /// ground: at the edge of the floor the bank beside it is low enough to drive over its end.
    /// </summary>
    public override (Vector2 A, Vector2 B, float High)? Gate
    {
        get
        {
            var (sin, cos) = MathF.SinCos(GateHalf);
            // out of the oval there, as the bank leads
            var away = Vector2.Normalize(new(cos / wide, sin / length)) * Bank;
            return (middle + new Vector2(wide * cos + away.X, -length * sin - away.Y), middle + new Vector2(wide * cos + away.X, length * sin + away.Y), RimHigh);
        }
    }
    /// <summary>Half the angle of the oval that the bank leaves open, and m that its rim is over the floor.</summary>
    public const float GateHalf = 2 * MathF.Tau / 120, RimHigh = 5.86f;

    public override float Far(Vector2 at) => ((at - middle) / new Vector2(wide + Beyond, length + Beyond)).Length();

    public override float Harm(in Knock k)
    {
        bool front = FaceOf(k.Way) == Face.Front;
        // a nose that rams a side or a back is what the derby is for, and never harmed. Against another nose, and against something solid, it takes its share
        float share = !front ? 1 : k.By == Knock.Solid ? FrontSolid : FaceOf(k.Theirs) == Face.Front ? FrontShare : 0;
        return Math.Max(k.Speed - Harmless, 0) * PerSpeed * share;
    }
}
