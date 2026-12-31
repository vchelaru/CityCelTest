using System.Numerics;

namespace CityCelTest;

/// <summary>
/// The closed layer over the clouds: a map of the square of CloudField that says for each place how closed the sky must be for the layer to be there, and how far its underside hangs down.
/// The layer grows around the clouds until the gaps between them are gone. That number goes evenly from 0 to 1, so half a closed sky covers half of it. No graphics.
/// </summary>
public sealed class CloudCover
{
    /// <summary>Points to a side of the map, 24 m apart.</summary>
    public const int N = 1024;
    /// <summary>The layer reaches this much farther than its share, so that a closed sky has no gap anywhere.</summary>
    public const float Over = 1.1f;
    const float Step = CloudField.Tile / N;

    /// <summary>X: closed so far, the layer is there. Y: how far it hangs down, in km.</summary>
    public Vector2[] Map { get; } = new Vector2[N * N];

    public CloudCover(CloudPlan plan, CloudField.Cloud[] clouds)
    {
        const float bent = 200;                             // meters at the most: straight seams between lumps would look cut
        var from = clouds.Where(c => c.Reach >= 200).ToArray();
        var rnd = new Random(plan.Seed);
        Vector3[] Lumps(int count, float small, float large) => Enumerable.Range(0, count).Select(_ => new Vector3(rnd.NextSingle() * CloudField.Tile, rnd.NextSingle() * CloudField.Tile, small + (large - small) * rnd.NextSingle() * rnd.NextSingle())).ToArray();
        Vector3[] wide = Lumps(1100, 500, 1600), small = Lumps(6000, 140, 480);
        Parallel.For(0, N, j =>
        {
            var row = Map.AsSpan(j * N, N);
            var at = new Vector2[N];
            for (int i = 0; i < N; i++)
            {
                float x = i * MathF.Tau / N, y = j * MathF.Tau / N;
                at[i] = new Vector2(i, j) * Step + bent / 2 * new Vector2(MathF.Sin(17 * y + 5 * x) + MathF.Sin(31 * y - 14 * x + 2), MathF.Sin(19 * x - 6 * y + 1) + MathF.Sin(29 * x + 16 * y + 4));
            }
            row.Fill(new(100, 0));
            foreach (var c in from)
                for (var (i, end) = Reach(c.At.X, c.At.Y, 4200); i <= end; i++)
                    row[i & N - 1].X = Math.Min(row[i & N - 1].X, Away(i, c.At.X, c.At.Y) / c.Reach + c.Needs * 2.5f);
            foreach (var b in wide)
                for (var (i, end) = Reach(b.X, b.Y, b.Z); i <= end; i++)
                    row[i & N - 1].Y = Math.Max(row[i & N - 1].Y, High(i, b));
            // small ones on them, and out of the edge
            var on = new float[N];
            foreach (var b in small)
                for (var (i, end) = Reach(b.X, b.Y, b.Z); i <= end; i++) on[i & N - 1] = Math.Max(on[i & N - 1], High(i, b));
            for (int i = 0; i < N; i++) row[i] += new Vector2(-1.2f, .5f) * on[i];

            float Away(int i, float x, float y) => new Vector2(CloudField.Closest(at[i & N - 1].X - x), CloudField.Closest(at[i & N - 1].Y - y)).Length();
            float High(int i, Vector3 b) => Math.Max(1 - MathF.Pow(Away(i, b.X, b.Y) / b.Z, 2), 0) * b.Z / 1000;
            // the points of this row that may be in a disc
            (int From, int To) Reach(float x, float y, float r)
            {
                float off = Math.Max(MathF.Abs(CloudField.Closest(j * Step - y)) - bent, 0);
                if (off >= r) return (0, -1);
                float half = MathF.Sqrt(r * r - off * off) + bent;
                return ((int)MathF.Ceiling((x - half) / Step), (int)MathF.Floor((x + half) / Step));
            }
        });

        // each number turns into the share of the map that has smaller ones
        const int steps = 1 << 14;
        float low = Map.Min(m => m.X), range = Map.Max(m => m.X) - low;
        var below = new float[steps + 2];
        foreach (var m in Map) below[(int)((m.X - low) / range * steps) + 1]++;
        for (int i = 1; i < below.Length; i++) below[i] += below[i - 1];
        foreach (ref var m in Map.AsSpan())
        {
            float at = (m.X - low) / range * steps;
            int k = (int)at;
            m.X = float.Lerp(below[k], below[k + 1], at - k) / Map.Length;
        }
    }

    /// <summary>Whether the layer is over a place of the field. closed: 0 to 1, see CloudPlan.Closed.</summary>
    public bool At(Vector2 field, float closed)
    {
        float x = CloudField.Wrap(field.X) / Step, y = CloudField.Wrap(field.Y) / Step;
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y);
        float Of(int a, int b) => Map[(b & N - 1) * N + (a & N - 1)].X;
        float needs = float.Lerp(float.Lerp(Of(i, j), Of(i + 1, j), x - i), float.Lerp(Of(i, j + 1), Of(i + 1, j + 1), x - i), y - j);
        return closed > 0 && needs < closed * Over;
    }
}
