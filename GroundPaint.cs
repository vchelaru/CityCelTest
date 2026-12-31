using CarPhysics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// Wide ground isn't one flat color: patches of lighter, yellower and darker grass lie in it, and sand is pale, warm, rippled and damp along the water. The shader paints them
/// (Ground in Cel.fx) from the place in the world, so that they go on over every border between models. Which kind of ground it is stands in the alpha of the middle color.
/// </summary>
public sealed class GroundPaint
{
    // the numbers are those in Cel.fx
    static readonly Dictionary<string, byte> Kinds = new() { ["grass"] = 1, ["field"] = 1, ["rice"] = 2, ["wheat"] = 3, ["stubble"] = 3, ["verge"] = 4, ["sand"] = 5, ["water"] = 6, ["sea"] = 7 };
    const byte First = 100;
    /// <summary>In the same place, for a road in a tunnel: no hail lies there.</summary>
    public const byte Dry = 200;
    /// <summary>The corners of sand hold how far it is to the water, up to this many meters, where others say how far a decal floats.</summary>
    public const float Shore = 64;
    /// <summary>Along a river its picture repeats after so many meters.</summary>
    public const double River = 768;

    /// <summary>Where a corner of water is in a river, in place of its normal, see Land.Flow. along: up to a river and a bit.</summary>
    public static Vector3 Flowing(double along, double left, double flows) => new((float)(along / River / 2), (float)Math.Clamp(left / Shore, -1, 1), (float)flows);

    public static Color Marked(string color, Color mid)
    {
        if (Kinds.TryGetValue(color, out byte kind)) mid.A = (byte)(First + kind);
        return mid;
    }

    public static bool Is(Color mid) => mid.A is > First and < First + 50;

    // Each use of the texture has a size and a turn of its own, so that they don't repeat together: how many meters one shape is about wide
    static readonly (double Wide, double Turn)[] Uses = [(46, .4), (17, 1.9), (13, 2.7), (5.5, .9)];
    // The same for the water, whose picture also moves: so many meters a second to the way of its turn, and to the left of that. Slim: how much narrower than long a shape is.
    // Two layers that move apart, so that every shape changes slowly into another
    static readonly (double Wide, double Turn, double Slim, double Along, double Left)[] Waters = [(60, 1.25, 1.9, .8, .15), (170, .45, 1.4, -.6, .7), (11, 1.1, 1.6, .5, -.2)];
    /// <summary>Meters that a river flows in a second.</summary>
    const double Flows = 2.4;
    const int Size = 512, Cells = 16;
    readonly EffectParameter _at, _waters, _tides;
    readonly Vector4[] _uses = new Vector4[Uses.Length], _moved = new Vector4[Waters.Length];

    public GroundPaint(GraphicsDevice device, Effect fx)
    {
        (_at, _waters, _tides) = (fx.Parameters["GroundAt"], fx.Parameters["WaterAt"], fx.Parameters["Tides"]);
        var t = new Texture2D(device, Size, Size, true, SurfaceFormat.Color);
        var level = Paint();
        for (int l = 0, size = Size; size > 0; l++, size /= 2)
        {
            if (l > 0) level = Half(level, size);
            t.SetData(l, null, level, 0, level.Length);
        }
        fx.Parameters["GroundMap"].SetValue(t);
    }

    /// <summary>origin: the point of the world that the shaders count from. What it is in the texture is worked out here, where numbers are exact far from 0,0.</summary>
    /// <param name="time">Seconds of driving, see CarEffects.Time: the water stands still when they do.</param>
    public void Apply(Flat origin, double time)
    {
        for (int i = 0; i < Uses.Length; i++) _uses[i] = At(i, origin);
        _at.SetValue(_uses);
        for (int i = 0; i < Waters.Length; i++) _moved[i] = Moved(i, origin, time);
        _waters.SetValue(_moved);
        _tides.SetValue(Tides(time));
    }

    // Everything that moves is a share of one turn or of one picture, so nothing jumps when it begins again
    internal static Vector4 Moved(int use, Flat origin, double time)
    {
        var (wide, turn, slim, along, left) = Waters[use];
        double c = Math.Cos(turn) / (wide * Cells), s = Math.Sin(turn) / (wide * Cells);
        double u = origin.X * c + origin.Y * s - along * time / (wide * Cells), v = (origin.Y * c - origin.X * s - left * time / (wide * Cells)) * slim;
        return new((float)c, (float)s, (float)(u - Math.Floor(u)), (float)(v - Math.Floor(v)));
    }

    /// <summary>How far a river has moved, as a share of River, and the three rhythms of the foam.</summary>
    internal static Vector4 Tides(double time) => new((float)(time * Flows / River % 1), (float)(time * .95 % Math.Tau), (float)(time * .74 % Math.Tau), (float)(time * .52 % Math.Tau));

    internal static Vector4 At(int use, Flat origin)
    {
        var (wide, turn) = Uses[use];
        double c = Math.Cos(turn) / (wide * Cells), s = Math.Sin(turn) / (wide * Cells), u = origin.X * c + origin.Y * s, v = origin.Y * c - origin.X * s;
        return new((float)c, (float)s, (float)(u - Math.Floor(u)), (float)(v - Math.Floor(v)));
    }

    /// <summary>Three smooth patterns around the middle, and in alpha flat crescents, one in each cell. It repeats after all cells.</summary>
    static Color[] Paint()
    {
        var data = new Color[Size * Size];
        Parallel.For(0, Size, j =>
        {
            for (int i = 0; i < Size; i++)
            {
                float x = (i + .5f) / Size * Cells, y = (j + .5f) / Size * Cells;
                float N(int s) => Math.Clamp(.5f + .62f * (Smooth(x, y, Cells, s) + .3f * Smooth(x * 2, y * 2, Cells * 2, s + 7)), 0, 1);
                data[j * Size + i] = new Color(N(1), N(2), N(3), Crescent(x, y));
            }
        });
        return data;
    }

    static Color[] Half(Color[] from, int size)
    {
        var to = new Color[size * size];
        for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                int k = (j * 2 * size + i) * 2;
                to[j * size + i] = new((from[k].ToVector4() + from[k + 1].ToVector4() + from[k + size * 2].ToVector4() + from[k + size * 2 + 1].ToVector4()) / 4);
            }
        return to;
    }

    static float Chance(int x, int y, int s, int wrap)
    {
        (x, y) = ((x % wrap + wrap) % wrap, (y % wrap + wrap) % wrap);
        uint h = (uint)(x * 374761393 + y * 668265263 + s * 974634777);
        h = (h ^ h >> 13) * 1274126177;
        h = (h ^ h >> 16) * 2246822519;
        return ((h ^ h >> 13) & 0xffffff) / 16777216f;
    }

    static float Smooth(float x, float y, int wrap, int s)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y);
        float u = x - i, v = y - j;
        float G(int a, int b)
        {
            var (sin, cos) = MathF.SinCos(Chance(i + a, j + b, s, wrap) * MathF.Tau);
            return cos * (u - a) + sin * (v - b);
        }
        float p = u * u * u * (u * (u * 6 - 15) + 10), q = v * v * v * (v * (v * 6 - 15) + 10);
        return MathHelper.Lerp(MathHelper.Lerp(G(0, 0), G(1, 0), p), MathHelper.Lerp(G(0, 1), G(1, 1), p), q) * 1.4f;
    }

    static float Crescent(float x, float y)
    {
        float most = 0;
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y);
        for (int b = -1; b <= 1; b++)
            for (int a = -1; a <= 1; a++)
            {
                float Of(int s) => Chance(i + a, j + b, s, Cells);
                float dx = x - (i + a + .3f + .4f * Of(21)), dy = y - (j + b + .3f + .4f * Of(22));
                dy += (.35f + .5f * Of(23)) * dx * dx;                                     // bent, all to the same side
                most = Math.Max(most, 1 - MathF.Sqrt(MathF.Pow(dx / (.45f + .3f * Of(24)), 2) + MathF.Pow(dy / (.13f + .06f * Of(25)), 2)) * .5f);
            }
        return most;
    }
}
