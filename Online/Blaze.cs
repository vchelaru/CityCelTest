using System.Numerics;

namespace Online;

/// <summary>A wildfire of the host, for all, and what somebody asks the host for whose wreck sets a tree on fire. X, Y: four times the place in the world of the tree that burns first, and Trunk: which one there.
/// Wind: when it began. Age: s since then. Rain: the age at which rain began to put it out, or infinite. Trees: all that it ever takes, because the host may be far away and not have them.</summary>
public sealed record Blaze(int X, int Y, int Trunk, Vector2 Wind, float Age, float Rain, Blaze.Tree[] Trees)
{
    /// <summary>X, Y, Trunk: as those of the fire. Foot: from X / 4 and Y / 4, but its height is that in the world. At: the age at which it catches.</summary>
    public readonly record struct Tree(int X, int Y, int Trunk, Vector3 Foot, float High, float Wide, float At);

    /// <summary>Trees, and m from the first to any other.</summary>
    public const int Most = 40, Reach = 130;
    const int Size = 26, OfTree = 21;

    public byte[] Bytes()
    {
        var bytes = new byte[Size + Trees.Length * OfTree];
        var w = new Writer(bytes);
        w.Int((uint)X);
        w.Int((uint)Y);
        w.Byte(Trunk);
        foreach (float v in (ReadOnlySpan<float>)[Wind.X, Wind.Y, Age, float.IsFinite(Rain) ? Rain : -1]) w.Float(v);
        w.Byte(Trees.Length);
        foreach (var t in Trees)
        {
            w.Short((ushort)(short)(t.X - X));
            w.Short((ushort)(short)(t.Y - Y));
            w.Byte(t.Trunk);
            w.Small(t.Foot.X, 100);
            w.Small(t.Foot.Y, 100);
            w.Float(t.Foot.Z);                                          // whole: from the sea to the mountains is more than 16 bits of cm
            w.Small(t.High, 100);
            w.Small(t.Wide, 100);
            w.Float(t.At);
        }
        return bytes;
    }

    /// <summary>Null when no fire is like that.</summary>
    public static Blaze? Read(ReadOnlySpan<byte> bytes)
    {
        var r = new Reader(bytes);
        var b = new Blaze((int)r.Int(), (int)r.Int(), r.Byte(), new(r.Float(200), r.Float(200)), r.Float(1e6f), r.Float(1e6f), []);
        int n = r.Byte();
        if (!r.Ok || b.Trunk > 4 || b.Age < 0 || n is 0 or > Most || r.Left != n * OfTree) return null;
        var trees = new Tree[n];
        for (int i = 0; i < n; i++)
        {
            int x = (short)r.Short(), y = (short)r.Short();
            var t = trees[i] = new(b.X + x, b.Y + y, r.Byte(), new(r.Small(100), r.Small(100), r.Float(10000)), r.Small(100), r.Small(100), r.Float(1e4f));
            bool first = (x, y, t.Trunk, t.At) == (0, 0, b.Trunk, 0);
            if (!r.Ok || Math.Max(Math.Abs(x), Math.Abs(y)) > Reach * 4 || t.Trunk > 4 || new Vector2(t.Foot.X, t.Foot.Y).Length() > 20 || t.High is <= 0 or > 60 || t.Wide is <= 0 or > 30
                || (i == 0 ? !first : t.At < trees[i - 1].At)) return null;
        }
        return b with { Rain = b.Rain < 0 ? float.PositiveInfinity : b.Rain, Trees = trees };
    }
}
