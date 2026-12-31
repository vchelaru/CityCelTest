using System.Numerics;

namespace Online;

/// <summary>What one computer saw its own car do to that of another player: the speed that it gave, in the world, and where it hit, from the middle of the other car in its own directions.</summary>
public readonly record struct Shove(int To, Vector2 Change, Vector2 At)
{
    public byte[] Bytes()
    {
        var bytes = new byte[9];
        var w = new Writer(bytes);
        w.Byte(To);
        foreach (float v in (ReadOnlySpan<float>)[Change.X, Change.Y, At.X, At.Y]) w.Small(v, 100);
        return bytes;
    }

    public static Shove? Read(ReadOnlySpan<byte> bytes)
    {
        var r = new Reader(bytes);
        var s = new Shove(r.Byte(), new(r.Small(100), r.Small(100)), new(r.Small(100), r.Small(100)));
        return r.Ok && r.Left == 0 && s.At.Length() < 10 && s.Change.Length() > .01f ? s : null;
    }
}
