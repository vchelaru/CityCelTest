using System.Numerics;

namespace CityCelTest;

/// <summary>
/// How clouds climb over mountains: all have one level over low land, and rise as one piece, with their foot flat, where the land under any part of them would reach it.
/// Made once from the rough land. No graphics.
/// </summary>
public sealed class CloudLift
{
    const float Cell = 128;
    /// <summary>Clouds up to so many meters from the middle to the farthest side climb alike, so that a group stays together. Each next kind is as much wider as Wider says.</summary>
    const float Narrow = 600, Wider = 1.5f;
    /// <summary>So many meters below and above the point where a climb begins, it begins softly.</summary>
    const float Soft = 40;

    readonly float _x0, _y0, _gap;
    readonly int _nx, _ny;
    /// <summary>For each kind the height that its clouds clear.</summary>
    readonly List<float[]> _over = new();

    /// <summary>The middle of the land.</summary>
    public Vector2 Middle { get; }

    /// <summary>widest: from the middle to the farthest side of the largest cloud.</summary>
    public CloudLift(HillShade land, CloudPlan plan, float widest)
    {
        float way, step = (float)land.Step;
        (way, _gap) = plan.Land;
        int each = (int)MathF.Round(Cell / step), pad = (int)MathF.Ceiling((widest * Wider + way) / Cell) + 2;
        (_nx, _ny) = ((land.Nx - 1) / each + 1 + 2 * pad, (land.Ny - 1) / each + 1 + 2 * pad);
        (_x0, _y0) = ((float)land.X0 - pad * Cell, (float)land.Y0 - pad * Cell);
        Middle = new((float)land.X0 + (land.Nx - 1) * step / 2, (float)land.Y0 + (land.Ny - 1) * step / 2);
        // the highest land around each point, half way to the next one
        var top = new float[_nx * _ny];
        for (int j = 0; j < land.Ny; j++)
            for (int i = 0; i < land.Nx; i++)
            {
                float z = land.Rough[j * land.Nx + i];
                for (int b = (j + each / 2) / each; b >= 0 && b * each >= j - each / 2; b--)
                    for (int a = (i + each / 2) / each; a >= 0 && a * each >= i - each / 2; a--)
                        if (b + pad < _ny && a + pad < _nx) top[(b + pad) * _nx + a + pad] = Math.Max(top[(b + pad) * _nx + a + pad], z);
            }
        // mountains that the edge of the land cuts through go on down outside of it, or clouds would climb there as fast as a cliff is steep
        for (int y = 0; y < _ny; y++)
            for (int x = 0; x < _nx; x++)
            {
                int a = Math.Clamp(x, pad, _nx - 1 - pad), b = Math.Clamp(y, pad, _ny - 1 - pad);
                if (a != x || b != y) top[y * _nx + x] = Math.Max(top[y * _nx + x], top[b * _nx + a] - Cell * MathF.Sqrt((a - x) * (a - x) + (b - y) * (b - y)));
            }
        // under a whole cloud, and farther by as much as the way up takes away again
        float wide = Narrow, more = wide + way / 2 + Cell;
        while (true)
        {
            top = Highest(top, more);
            _over.Add(Smooth(Smooth(top, way / 2, 1), way / 2, _nx));
            if (wide >= widest) break;
            more = wide * (Wider - 1);
            wide *= Wider;
        }
    }

    /// <summary>The most within so many meters.</summary>
    float[] Highest(float[] of, float around)
    {
        int far = (int)MathF.Ceiling(around / Cell);
        var to = new float[of.Length];
        for (int b = -far; b <= far; b++)
        {
            int wide = (int)MathF.Ceiling(MathF.Sqrt(Math.Max(around * around / (Cell * Cell) - b * b, 0)));
            for (int y = Math.Max(0, -b); y < Math.Min(_ny, _ny - b); y++)
                for (int x = 0; x < _nx; x++)
                {
                    float most = to[y * _nx + x];
                    for (int i = (y + b) * _nx + Math.Max(x - wide, 0), end = (y + b) * _nx + Math.Min(x + wide, _nx - 1); i <= end; i++) most = Math.Max(most, of[i]);
                    to[y * _nx + x] = most;
                }
        }
        return to;
    }

    /// <summary>The mean of what lies along one way within so many meters, less of what is farther.</summary>
    float[] Smooth(float[] of, float around, int next)
    {
        int far = (int)MathF.Ceiling(around / Cell);
        var to = new float[of.Length];
        for (int i = 0; i < of.Length; i++)
        {
            int at = next == 1 ? i % _nx : i / _nx, last = (next == 1 ? _nx : _ny) - 1;
            float all = 0, sum = 0;
            for (int k = -far; k <= far; k++)
            {
                float much = k == 0 ? 1 : Math.Max(1 - Math.Abs(k) * Cell / around, 0);
                all += of[i + (Math.Clamp(at + k, 0, last) - at) * next] * much;
                sum += much;
            }
            to[i] = all / sum;
        }
        return to;
    }

    /// <summary>How far a cloud rises at a place in the world. foot: how high its underside is elsewhere. wide: from its middle to its farthest side.</summary>
    public float At(Vector2 at, float foot, float wide)
    {
        if (!(at.X >= _x0 && at.Y >= _y0 && at.X < _x0 + (_nx - 1) * Cell && at.Y < _y0 + (_ny - 1) * Cell)) return 0;
        int kind = 0;
        for (float w = Narrow; w < wide && kind < _over.Count - 1; w *= Wider) kind++;
        var m = _over[kind];
        float u = (at.X - _x0) / Cell, v = (at.Y - _y0) / Cell;
        int i = Math.Min((int)u, _nx - 2), j = Math.Min((int)v, _ny - 2), n = j * _nx + i;         // right at the end u can be rounded up to the last point
        (u, v) = (u - i, v - j);
        float up = float.Lerp(float.Lerp(m[n], m[n + 1], u), float.Lerp(m[n + _nx], m[n + _nx + 1], u), v) + _gap - foot;
        return up <= -Soft ? 0 : up >= Soft ? up : (up + Soft) * (up + Soft) / (4 * Soft);
    }
}
