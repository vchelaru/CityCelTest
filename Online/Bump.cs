using System.Numerics;

namespace Online;

/// <summary>A hit that a car took, as CarPhysics.Blow says it. All others bend the car by the same ones, in the same order, and get the same dents.</summary>
public readonly record struct Bump(Vector3 At, Vector3 Way, float Speed, float Wide, float High, Vector3? Slides)
{
    public const int Size = 49;

    public byte[] Bytes()
    {
        var bytes = new byte[Size];
        var w = new Writer(bytes);
        w.Vector(At);
        w.Vector(Way);
        foreach (float v in (ReadOnlySpan<float>)[Speed, Wide, High]) w.Float(v);
        w.Byte(Slides == null ? 0 : 1);
        w.Vector(Slides ?? default);
        return bytes;
    }

    /// <summary>Null when no car can be hit like that.</summary>
    public static Bump? Read(ReadOnlySpan<byte> bytes)
    {
        var r = new Reader(bytes);
        var b = new Bump(r.Vector(20), r.Vector(1.01f), r.Float(200), r.Float(100), r.Float(100), r.Byte() == 0 ? null : default(Vector3));
        var slides = r.Vector(200);
        if (!r.Ok || r.Left > 0 || b.Speed < 0 || b.Wide < 0 || b.High < 0 || MathF.Abs(b.Way.Length() - 1) > .01f) return null;
        return b.Slides == null ? b : b with { Slides = slides };
    }
}
