using System.Numerics;
using CarPhysics;

namespace CityCelTest;

/// <summary>Ground that is not level. It is solid all the way down, so nothing is ever below it. Null outside of it.</summary>
public interface IRough
{
    GroundPoint? At(double x, double y);
    /// <summary>The same where several levels lie above each other: the highest one that is not above this height.</summary>
    GroundPoint? At(double x, double y, float below) => At(x, y);
    /// <summary>The lowest deck over a place whose underside is above this height: its top and its underside.</summary>
    (float Top, float Bottom)? Over(double x, double y, float above) => null;
    /// <summary>The surface of the water there, also where the ground is higher.</summary>
    (float Height, Vector2 Slope)? WaterAt(double x, double y) => null;
    /// <summary>As IWorld.PushOut.</summary>
    Vector2 PushOut(double x, double y, float radius, float height) => Vector2.Zero;
    /// <summary>At finds nothing outside of it.</summary>
    CityGen.Rect Land { get; }
}

/// <summary>
/// Smooth uneven ground: heights at the points of a fine square grid, and between them one curved surface through all of them (Catmull-Rom),
/// whose slope has no jumps. So a car feels bumps and no joints. All numbers count from its own 0,0, which lies at at. water: its surface at the same points, or far below.
/// </summary>
public sealed class HeightField(Vector2 at, Vector2 corner, int nx, int ny, float step, float[] heights, Surface[] surfaces, float[]? water = null) : IRough
{
    public CityGen.Rect Land => new(at.X + corner.X, at.Y + corner.Y, (double)at.X + corner.X + (nx - 1) * step, (double)at.Y + corner.Y + (ny - 1) * step);

    public GroundPoint? At(double x, double y)
    {
        float u = (float)(x - at.X - corner.X) / step, v = (float)(y - at.Y - corner.Y) / step;
        if (!(u >= 0 && v >= 0 && u <= nx - 1 && v <= ny - 1)) return null;
        var (h, slope) = Here(u, v);
        return new(h, surfaces[(int)(v + .5f) * nx + (int)(u + .5f)], slope);
    }

    public (float Height, Vector2 Slope)? WaterAt(double x, double y)
    {
        float u = (float)(x - at.X - corner.X) / step, v = (float)(y - at.Y - corner.Y) / step;
        if (water == null || !(u >= 0 && v >= 0 && u <= nx - 1 && v <= ny - 1)) return null;
        int i = Math.Min((int)u, nx - 2), j = Math.Min((int)v, ny - 2);
        float a = water[j * nx + i], b = water[j * nx + i + 1], c = water[(j + 1) * nx + i], d = water[(j + 1) * nx + i + 1];
        if (Math.Min(Math.Min(a, b), Math.Min(c, d)) < -100) return null;
        (u, v) = (u - i, v - j);
        var slope = new Vector2(float.Lerp(b - a, d - c, v), float.Lerp(c - a, d - b, u));
        return (a + (b - a) * u + slope.Y * v, slope / step);
    }

    /// <summary>u, v: in steps of the grid.</summary>
    public (float Height, Vector2 Slope) Here(float u, float v)
    {
        int i = Math.Min((int)u, nx - 2), j = Math.Min((int)v, ny - 2);
        Span<float> a = stackalloc float[4], da = stackalloc float[4], b = stackalloc float[4], db = stackalloc float[4];
        Weights(u - i, a, da);
        Weights(v - j, b, db);
        float h = 0, hx = 0, hy = 0;
        for (int l = 0; l < 4; l++)
        {
            int row = Math.Clamp(j - 1 + l, 0, ny - 1) * nx;
            float r = 0, dr = 0;
            for (int k = 0; k < 4; k++)
            {
                float z = heights[row + Math.Clamp(i - 1 + k, 0, nx - 1)];
                r += z * a[k];
                dr += z * da[k];
            }
            h += r * b[l];
            hx += dr * b[l];
            hy += r * db[l];
        }
        return (h, new(hx / step, hy / step));
    }

    static void Weights(float t, Span<float> w, Span<float> d)
    {
        w[0] = t * (t * (2 - t) - 1) / 2;
        w[1] = (t * t * (3 * t - 5) + 2) / 2;
        w[2] = t * (t * (4 - 3 * t) + 1) / 2;
        w[3] = t * t * (t - 1) / 2;
        d[0] = (t * (4 - 3 * t) - 1) / 2;
        d[1] = t * (9 * t - 10) / 2;
        d[2] = (t * (8 - 9 * t) + 1) / 2;
        d[3] = t * (3 * t - 2) / 2;
    }
}
