using CityGen;

namespace CityCelTest;

/// <summary>The rough land for far away, as a file keeps it: the height, meters to the sea or a lake, and the kinds of ground at each corner of its large squares. No graphics.</summary>
static class LandFar
{
    /// <summary>How far over their beds the rivers lie, and the ground beside them under those.</summary>
    public const float Over = .6f;
    /// <summary>How far down a wall goes at the edges of its squares, for where the fine land beside it is lower.</summary>
    public const float Wall = 24;

    public static byte[] Make(LandTiles tiles, Land land, int n)
    {
        const int per = (int)(LandTile.Size / LandLook.Rough);
        int nx = 0;
        while (nx < tiles.Count && tiles.At(nx).Y0 == tiles.At(0).Y0) nx++;
        int ny = tiles.Count / nx, w = nx * n + 1, rows = ny * n + 1, F = LandLook.Values, each = per / n;
        double step = LandTile.Size / n;
        var (x0, y0) = (tiles.At(0).X0, tiles.At(0).Y0);
        var look = tiles.Look;
        // a square is lower than what lies on it at all of its corners, also at those a square's diagonal away
        var most = new float[w * rows];
        Array.Fill(most, 1e9f);
        void Under(double x, double y, double z, double wide)
        {
            double far = wide + step * 1.42;
            for (int j = Math.Max((int)Math.Ceiling((y - far - y0) / step), 0); j <= Math.Min((y + far - y0) / step, rows - 1); j++)
                for (int i = Math.Max((int)Math.Ceiling((x - far - x0) / step), 0); i <= Math.Min((x + far - x0) / step, w - 1); i++)
                    if (Math.Pow(x0 + i * step - x, 2) + Math.Pow(y0 + j * step - y, 2) < far * far) most[j * w + i] = Math.Min(most[j * w + i], (float)z);
        }
        foreach (var s in land.Streams) foreach (var (at, level, half) in s.Points) Under(at.X, at.Y, level - 1, half);
        foreach (var f in look.Ground.Roads) for (double s = 0; s < f.Line.Length; s += 8) if (f.Over!.Kind(s) != "tunnel") Under(f.Line.At(s).X, f.Line.At(s).Y, f.Z(s) - 1.5, f.HalfAt(s) + Landscape.Verge);
        var bytes = new byte[w * rows * (3 + F)];
        Parallel.For(0, tiles.Count, t =>
        {
            var kinds = new float[(per + 1) * (per + 1) * F];
            foreach (var _ in look.Lie(tiles.At(t).X0, tiles.At(t).Y0, per + 1, per + 1, 1, kinds)) { }
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    int gi = t % nx * n + i, gj = t / nx * n + j;
                    if (i == n && gi < w - 1 || j == n && gj < rows - 1) continue;      // the next square has them
                    double x = x0 + gi * step, y = y0 + gj * step;
                    var (h, water, bank) = look.Ground.Natural(x, y, false);
                    var f = kinds.AsSpan((j * each * (per + 1) + i * each) * F, F);
                    double raised = h;
                    if (bank < 0) raised = water;
                    else
                    {
                        raised += 8 * Math.Clamp(f[LandLook.Woods] * 1.5, 0, 1) * Math.Clamp((bank - 10) / 30, 0, 1);
                        // roads, towns and rivers lie on it
                        if (look.Ground.InTown(x, y, 16)) raised -= 1.5;
                        raised = Math.Min(raised, most[gj * w + gi]);
                    }
                    var to = bytes.AsSpan((gj * w + gi) * (3 + F));
                    BitConverter.TryWriteBytes(to, (ushort)Math.Clamp((raised + 50) * 25, 0, 65535));
                    to[2] = Small(bank / 32);
                    for (int k = 0; k < F; k++) to[3 + k] = Small(f[k]);
                }
        });
        return bytes;
    }

    // exact close to 0, where the borders are
    static byte Small(double v) => (byte)(sbyte)Math.Round(v / (1 + Math.Abs(v)) * 127);
    static float Large(byte b) { float v = (sbyte)b / 127.5f; return v / (1 - Math.Abs(v)); }

    public static void Read(byte[] from, float[] z, float[] water, float[] kinds)
    {
        int F = kinds.Length / z.Length;
        for (int i = 0; i < z.Length; i++)
        {
            var at = from.AsSpan(i * (3 + F));
            z[i] = BitConverter.ToUInt16(at) / 25f - 50;
            water[i] = Large(at[2]);
            for (int k = 0; k < F; k++) kinds[i * F + k] = Large(at[3 + k]);
        }
    }
}
