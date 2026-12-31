using System.Numerics;

namespace Online;

/// <summary>The time and the weather of the host, for all. Much, Foot, Wind, Rain, Hail: the clouds and what falls. Drifted: how far the clouds have moved. Begins, Deep, Most: the haze. Damp, Washed: how much of the rain is in the air.</summary>
public readonly record struct Weather(float Hour, float Much, float Foot, Vector2 Wind, float Rain, bool Hail, Vector2 Drifted, float Begins, float Deep, float Most, float Damp, float Washed)
{
    public byte[] Bytes()
    {
        var bytes = new byte[13 * 4 + 1];
        var w = new Writer(bytes);
        foreach (float v in (ReadOnlySpan<float>)[Hour, Much, Foot, Wind.X, Wind.Y, Rain, Drifted.X, Drifted.Y, Begins, Deep, Most, Damp, Washed]) w.Float(v);
        w.Byte(Hail ? 1 : 0);
        return bytes;
    }

    /// <summary>Null when no weather is like that.</summary>
    public static Weather? Read(ReadOnlySpan<byte> bytes)
    {
        var r = new Reader(bytes);
        var w = new Weather(r.Float(24), r.Float(1), r.Float(5000), new(r.Float(2000), r.Float(2000)), r.Float(1), false, new(r.Float(50000), r.Float(50000)), r.Float(5000), r.Float(20000), r.Float(1), r.Float(1), r.Float(1));
        w = w with { Hail = r.Byte() != 0 };
        bool wrong = w.Hour is < 0 or >= 24 || w.Much < 0 || w.Foot < 50 || w.Wind.Length() < 1e-4f || w.Rain < 0 || w.Begins < 0 || w.Deep < 10 || w.Most < 0 || w.Damp < 0 || w.Washed < 0;
        return r.Ok && r.Left == 0 && !wrong ? w : null;
    }
}

/// <summary>A lightning of the host. Of: its seed. Where: in the world. Heart: where it is brightest, from there. Ground: how high the ground lies.</summary>
public readonly record struct Bolt(int Of, bool Asked, Vector2 Where, Vector3 Heart, float Ground)
{
    public byte[] Bytes()
    {
        var bytes = new byte[29];
        var w = new Writer(bytes);
        w.Int((uint)Of);
        w.Byte(Asked ? 1 : 0);
        foreach (float v in (ReadOnlySpan<float>)[Where.X, Where.Y, Heart.X, Heart.Y, Heart.Z, Ground]) w.Float(v);
        return bytes;
    }

    public static Bolt? Read(ReadOnlySpan<byte> bytes)
    {
        var r = new Reader(bytes);
        var b = new Bolt((int)r.Int(), r.Byte() != 0, new(r.Float(1e6f), r.Float(1e6f)), r.Vector(10000), r.Float(10000));
        return r.Ok && r.Left == 0 && b.Heart.Z - b.Ground > 10 ? b : null;
    }
}
