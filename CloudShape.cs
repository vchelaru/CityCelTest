using System.Numerics;

namespace CityCelTest;

/// <summary>
/// A model of a cloud: from a mesh, or balls that melt into each other over a flat foot. 1 is half its length. Made while loading, always the same. No graphics.
/// </summary>
public sealed class CloudShape
{
    public readonly record struct Ball(Vector3 At, float R);
    /// <summary>N.W: height in the cloud, 0 to 1.</summary>
    public struct Corner { public Vector3 P; public Vector4 N; }
    public sealed record Net(Corner[] Corners, int[] Indices);

    public const int Count = 3;
    /// <summary>Of a net, for close by, for a middle distance and for far away.</summary>
    static readonly float[] Cells = [.032f, .065f, .13f];

    /// <summary>What throws its shade, and tells whether a place is inside.</summary>
    public Ball[] Balls { get; }
    public float High { get; }
    /// <summary>From the finest to the simplest.</summary>
    public Net[] Levels { get; }

    public CloudShape(CloudPlan.Balls plan, int seed)
    {
        var rnd = new Random(seed);
        float R(float a, float b) => a + (b - a) * rnd.NextSingle();
        var balls = new List<Ball>();
        for (int i = 0; i < plan.Large; i++)
        {
            float x = plan.Large == 1 ? 0 : float.Lerp(-.58f, .58f, i / (plan.Large - 1f)) + R(-.08f, .08f), r = R(.28f, .40f) * (1.15f - .55f * MathF.Abs(x)) * (1 - plan.Gaps) * Math.Min(1, .5f + plan.Tall);
            balls.Add(new(new(x, R(-.36f, .36f) * plan.Wide, r * R(.3f, .65f) * Math.Min(plan.Tall, 1.2f)), r));
        }
        // towers rise from it, the higher the thinner
        for (float z = .42f, r = .32f; plan.Tall > .7f && z < .55f * plan.Tall + .1f; z += r * .75f, r *= .90f) balls.Add(new(new(R(-.16f, .16f), R(-.12f, .12f), z), r * R(.9f, 1.1f)));
        int first = balls.Count;
        Lumps(plan.Lumps, 0, .12f, .22f, -.02f);
        Lumps(plan.Small, plan.Lumps > 0 ? first : 0, .055f, .11f, 0);
        Balls = balls.Where(b => !balls.Any(o => o.R > b.R && Vector3.Distance(o.At, b.At) + b.R < o.R)).ToArray();        // the others lie inside of a larger one
        High = Balls.Max(b => b.At.Z + b.R);
        Levels = Cells.Select(Around).ToArray();

        void Lumps(int count, int from, float least, float most, float low)
        {
            int to = balls.Count;
            for (int i = 0; i < count; i++)
            {
                var on = balls[rnd.Next(from, to)];
                float turn = R(0, MathF.Tau), up = R(-.3f, 1), flat = MathF.Sqrt(1 - up * up);
                var at = on.At + new Vector3(MathF.Cos(turn) * flat, MathF.Sin(turn) * flat, up) * on.R * .89f;
                float r = Math.Min(R(least, most), on.R * .7f);
                if (at.Z > low) balls.Add(new(at, r));
            }
        }
    }

    /// <summary>From files, the finest first. far: the last one again for what is missing.</summary>
    public CloudShape(params Net[] nets)
    {
        High = nets[0].Corners.Max(c => c.P.Z);
        Levels = Enumerable.Range(0, Count).Select(i => nets[Math.Min(i, nets.Length - 1)]).Select(n => new Net(Array.ConvertAll(n.Corners, c => c with { N = c.N with { W = Math.Clamp(c.P.Z / High, 0, 1) } }), n.Indices)).ToArray();
        // balls right under its surface, and one row farther in, with none so close to another that it adds nothing
        var balls = new List<Ball>();
        foreach (float r in new[] { .26f, .13f })
            foreach (var c in nets[0].Corners)
            {
                var at = c.P - new Vector3(c.N.X, c.N.Y, c.N.Z) * r;
                if (at.Z > 0 && !balls.Any(b => Vector3.Distance(b.At, at) < Math.Max(b.R, r) * .6f) && nets[0].Corners.All(o => Vector3.Distance(o.P, at) > r * .9f)) balls.Add(new(at, r));
            }
        Balls = balls.ToArray();
    }

    /// <summary>The smaller one, with a round corner between them.</summary>
    static float Meet(float a, float b, float k)
    {
        float h = Math.Clamp(.5f + .5f * (b - a) / k, 0, 1);
        return float.Lerp(b, a, h) - k * h * (1 - h);
    }

    /// <summary>How far a point is from the surface, less than 0 inside.</summary>
    public static float Out(ReadOnlySpan<Ball> balls, Vector3 p)
    {
        const float round = .035f, foot = .012f;
        float d = 9;
        foreach (var b in balls)
        {
            float e = Vector3.Distance(p, b.At) - b.R;
            if (e < d + round) d = Meet(d, e, round);
        }
        return -Meet(-d, p.Z - foot, .05f);
    }

    /// <summary>A net over the surface: one corner in each cell that it passes, moved onto it (surface nets). Only the blocks of cells near the surface are looked at.</summary>
    Net Around(float cell)
    {
        const int block = 8;
        int nx = ((int)(2.8f / cell) / block + 1) * block, nz = ((int)((High + .15f) / cell + 4) / block + 1) * block;
        var zero = new Vector3(-nx * cell / 2, -nx * cell / 2, -2 * cell);
        int Of(int x, int y, int z) => (z * nx + y) * nx + x;
        int BlockOf(int x, int y, int z) => (z / block * (nx / block) + y / block) * (nx / block) + x / block;
        var far = new float[nx * nx * nz];
        Array.Fill(far, 1);
        var some = new List<Ball>();
        var near = new Ball[]?[nx / block * (nx / block) * (nz / block)];           // the balls that matter in each block
        for (int z = 0; z < nz; z += block)
            for (int y = 0; y < nx; y += block)
                for (int x = 0; x < nx; x += block)
                {
                    var middle = zero + new Vector3(x + block / 2f, y + block / 2f, z + block / 2f) * cell;
                    float reach = block * cell * .9f + .08f, d = Out(Balls, middle);
                    if (d > reach) continue;
                    some.Clear();
                    foreach (var b in Balls) if (Vector3.Distance(middle, b.At) - b.R < d + 2 * reach) some.Add(b);
                    var mine = near[BlockOf(x, y, z)] = some.ToArray();
                    for (int c = 0; c < block * block * block; c++)
                    {
                        int i = x + c % block, j = y + c / block % block, k = z + c / block / block;
                        far[Of(i, j, k)] = d < -reach ? -1 : Out(mine, zero + new Vector3(i, j, k) * cell);
                    }
                }
        var number = new int[far.Length];
        var corners = new List<Corner>();
        var indices = new List<int>();
        for (int z = 0; z < nz - 1; z++)
            for (int y = 0; y < nx - 1; y++)
                for (int x = 0; x < nx - 1; x++)
                {
                    int inside = 0;
                    for (int c = 0; c < 8; c++) if (far[Of(x + (c & 1), y + (c >> 1 & 1), z + (c >> 2))] < 0) inside++;
                    if (inside is 0 or 8) continue;
                    var mine = near[BlockOf(x, y, z)] ?? Balls;
                    var p = zero + new Vector3(x + .5f, y + .5f, z + .5f) * cell;
                    var way = Vector3.UnitZ;
                    for (int i = 0; i < 3; i++)
                    {
                        const float e = .006f;
                        float here = Out(mine, p);
                        way = new Vector3(Out(mine, p + new Vector3(e, 0, 0)), Out(mine, p + new Vector3(0, e, 0)), Out(mine, p + new Vector3(0, 0, e))) - new Vector3(here);
                        way = way.LengthSquared() > 1e-12f ? Vector3.Normalize(way) : Vector3.UnitZ;
                        p -= way * here * .85f;
                    }
                    number[Of(x, y, z)] = corners.Count;
                    corners.Add(new() { P = p, N = new(way, Math.Clamp(p.Z / High, 0, 1)) });
                }
        for (int z = 1; z < nz - 1; z++)
            for (int y = 1; y < nx - 1; y++)
                for (int x = 1; x < nx - 1; x++)
                {
                    bool here = far[Of(x, y, z)] < 0;
                    if (here != far[Of(x + 1, y, z)] < 0) Quad(!here, Of(x, y - 1, z - 1), Of(x, y, z - 1), Of(x, y, z), Of(x, y - 1, z));
                    if (here != far[Of(x, y + 1, z)] < 0) Quad(here, Of(x - 1, y, z - 1), Of(x, y, z - 1), Of(x, y, z), Of(x - 1, y, z));
                    if (here != far[Of(x, y, z + 1)] < 0) Quad(!here, Of(x - 1, y - 1, z), Of(x, y - 1, z), Of(x, y, z), Of(x - 1, y, z));
                }
        return new(corners.ToArray(), indices.ToArray());

        void Quad(bool turned, int a, int b, int c, int d)
        {
            if (turned) (b, d) = (d, b);
            indices.AddRange([number[a], number[b], number[c], number[a], number[c], number[d]]);
        }
    }
}
