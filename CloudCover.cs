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
        var from = clouds.Where(c => c.Reach >= 200).ToArray();
        var rnd = new Random(plan.Seed);
        var lumps = Enumerable.Range(0, 1100).Select(_ => new Vector3(rnd.NextSingle() * CloudField.Tile, rnd.NextSingle() * CloudField.Tile, 500 + 1100 * rnd.NextSingle() * rnd.NextSingle())).ToArray();
        Parallel.For(0, N, j =>
        {
            var row = Map.AsSpan(j * N, N);
            row.Fill(new(100, 0));
            foreach (var c in from)
                for (var (i, end, y) = Reach(c.At.X, c.At.Y, 4200, j); i <= end; i++)
                {
                    ref var m = ref row[i & N - 1];
                    m.X = Math.Min(m.X, MathF.Sqrt((i * Step - c.At.X) * (i * Step - c.At.X) + y * y) / c.Reach + c.Needs * 2.5f);
                }
            foreach (var b in lumps)
                for (var (i, end, y) = Reach(b.X, b.Y, b.Z, j); i <= end; i++)
                {
                    ref var m = ref row[i & N - 1];
                    m.Y = Math.Max(m.Y, (1 - ((i * Step - b.X) * (i * Step - b.X) + y * y) / (b.Z * b.Z)) * b.Z / 1000);
                }
        });

        // each number turns into the share of the map that has smaller ones
        const int steps = 1 << 14;
        float low = Map.Min(m => m.X), wide = Map.Max(m => m.X) - low;
        var below = new float[steps + 2];
        foreach (var m in Map) below[(int)((m.X - low) / wide * steps) + 1]++;
        for (int i = 1; i < below.Length; i++) below[i] += below[i - 1];
        foreach (ref var m in Map.AsSpan())
        {
            float at = (m.X - low) / wide * steps;
            int k = (int)at;
            m.X = float.Lerp(below[k], below[k + 1], at - k) / Map.Length;
        }

        // the points of a row in a disc, and how far the row is from its middle
        static (int From, int To, float Away) Reach(float x, float y, float r, int row)
        {
            float away = CloudField.Closest(row * Step - y), half = MathF.Sqrt(Math.Max(r * r - away * away, -1));
            return half >= 0 ? ((int)MathF.Ceiling((x - half) / Step), (int)MathF.Floor((x + half) / Step), away) : (0, -1, 0);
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
