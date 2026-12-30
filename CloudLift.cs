using System.Numerics;

namespace CityCelTest;

/// <summary>
/// What mountains do to the clouds. Near them all clouds rise a little, neighbors alike, and one that would still touch the land gets smaller until it is gone, and larger again behind it.
/// Made once from the rough land, for every height of the clouds. No graphics.
/// </summary>
public sealed class CloudLift
{
    const float Cell = 128;
    /// <summary>Meters between the heights that it is made for: for the distance to higher land, and for how far clouds rise.</summary>
    const float Step = 25, Rough = 100;
    const float Highest = 2400;
    /// <summary>Meters that stay free between a cloud and the land: the fine land isn't quite as the rough one.</summary>
    const float Free = 35;
    /// <summary>Distances are counted along the squares and their diagonals, which makes them longer by this at most.</summary>
    const float Straight = .924f;

    readonly float _x0, _y0, _most, _shrink;
    readonly int _nx, _ny;
    readonly float[][] _far, _up;

    /// <summary>The middle of the land.</summary>
    public Vector2 Middle { get; }

    public CloudLift(HillShade land, CloudPlan plan)
    {
        float blur, step = (float)land.Step;
        (_most, blur, _shrink) = plan.Land;
        int each = (int)MathF.Round(Cell / step), pad = (int)MathF.Ceiling((blur + 600) / Cell);
        (_nx, _ny) = ((land.Nx - 1) / each + 1 + 2 * pad, (land.Ny - 1) / each + 1 + 2 * pad);
        (_x0, _y0) = ((float)land.X0 - pad * Cell, (float)land.Y0 - pad * Cell);
        Middle = new((float)land.X0 + (land.Nx - 1) * step / 2, (float)land.Y0 + (land.Ny - 1) * step / 2);
        // the highest land around each point, as far as the next one
        var top = new float[_nx * _ny];
        Array.Fill(top, -1e4f);
        for (int j = 0; j < land.Ny; j++)
            for (int i = 0; i < land.Nx; i++)
            {
                float z = land.Rough[j * land.Nx + i];
                for (int b = (j + each / 2) / each; b >= 0 && b * each >= j - each / 2; b--)
                    for (int a = (i + each / 2) / each; a >= 0 && a * each >= i - each / 2; a--)
                        if (b + pad < _ny && a + pad < _nx) top[(b + pad) * _nx + a + pad] = Math.Max(top[(b + pad) * _nx + a + pad], z);
            }
        _far = new float[(int)(Highest / Step) + 1][];
        _up = new float[(int)(Highest / Rough) + 1][];
        for (int k = 0; k < _far.Length; k++) _far[k] = Far(top, (k - 1) * Step - Free);                // of the height below, so that a height between two is never too far
        int wide = Math.Max((int)(blur / 4 / Cell), 1);
        for (int k = 0; k < _up.Length; k++)
        {
            var up = Array.ConvertAll(top, z => Math.Clamp(z + Free + 3 * Step - k * Rough, 0, _most));
            up = Around(up, 2 * wide + 3, true);                                                     // all of it already where the land begins, for most clouds
            up = Around(Around(up, wide, false), wide, false);
            _up[k] = up;
        }
    }

    /// <summary>Meters from each point to land that is higher.</summary>
    float[] Far(float[] top, float height)
    {
        var d = Array.ConvertAll(top, z => z > height ? 0 : 1e4f);
        const float across = 1.41422f;
        for (int turn = 0; turn < 2; turn++)
            for (int n = 0; n < d.Length; n++)
            {
                int at = turn == 0 ? n : d.Length - 1 - n, back = turn == 0 ? -1 : 1, x = at % _nx, y = at / _nx + back;
                float least = d[at];
                bool before = x + back >= 0 && x + back < _nx, after = x - back >= 0 && x - back < _nx;
                if (before) least = Math.Min(least, d[at + back] + 1);
                if (y >= 0 && y < _ny)
                {
                    int row = at + back * _nx;
                    least = Math.Min(least, d[row] + 1);
                    if (before) least = Math.Min(least, d[row + back] + across);
                    if (after) least = Math.Min(least, d[row - back] + across);
                }
                d[at] = least;
            }
        return Array.ConvertAll(d, x => Math.Clamp((x * Straight - 1) * Cell, 0, 30000));
    }

    /// <summary>The most or the mean of so many points to each side.</summary>
    float[] Around(float[] of, int wide, bool most)
    {
        foreach (int next in new[] { 1, _nx })
        {
            var to = new float[of.Length];
            for (int i = 0; i < of.Length; i++)
            {
                int at = next == 1 ? i % _nx : i / _nx, last = (next == 1 ? _nx : _ny) - 1;
                float all = 0;
                for (int k = -wide; k <= wide; k++)
                {
                    float x = of[i + (Math.Clamp(at + k, 0, last) - at) * next];
                    all = most ? Math.Max(all, x) : all + x;
                }
                to[i] = most ? all : all / (2 * wide + 1);
            }
            of = to;
        }
        return of;
    }

    /// <summary>most: what counts of each of the two heights around this one. So a hill that ends just below a cloud matters little by little.</summary>
    float Read(float[][] maps, float step, Vector2 at, float height, float most)
    {
        float u = (at.X - _x0) / Cell, v = (at.Y - _y0) / Cell, w = Math.Clamp(height / step, 0, maps.Length - 1.001f);
        int i = Math.Min((int)u, _nx - 2), j = Math.Min((int)v, _ny - 2), k = (int)w;         // right at the end u can be rounded up to the last point
        (u, v, w) = (u - i, v - j, w - k);
        int n = j * _nx + i;
        float One(float[] m) => Math.Min(float.Lerp(float.Lerp(m[n], m[n + 1], u), float.Lerp(m[n + _nx], m[n + _nx + 1], u), v), most);
        return float.Lerp(One(maps[k]), One(maps[k + 1]), w);
    }

    /// <summary>How far a cloud rises at a place in the world, and how much of its size is left. foot: of all clouds. own: how much higher this one begins. wide: from its middle to its farthest side.</summary>
    public (float Up, float Left) At(Vector2 at, float foot, float own, float wide)
    {
        if (!(at.X >= _x0 && at.Y >= _y0 && at.X < _x0 + (_nx - 1) * Cell && at.Y < _y0 + (_ny - 1) * Cell)) return (0, 1);
        float up = Read(_up, Rough, at, foot, _most);
        return (up, Read(_far, Step, at, foot + own + up, wide + _shrink) / (wide + _shrink));
    }
}
