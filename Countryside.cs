using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// A paddy valley between wooded hills, with dirt tracks to drive on. Made after photos that were only looked at:
/// the valley, its lane, the rice racks, the blue roofs and the lane cut through a ridge from Jike Furusato Village, Yokohama:
/// commons.wikimedia.org/wiki/File:寺家ふるさと村_-_panoramio_(6).jpg, the same with (4) and (9), and File:寺家ふるさと村_切り通し_-_panoramio.jpg;
/// the terraces and the scarecrow from Oyama Senmaida, Kamogawa: commons.wikimedia.org/wiki/File:大山千枚田_千葉県鴨川市_田植え直後_-_panoramio.jpg;
/// the grassy track with its wheel lines, the ditch and the bridge from Yokosawairi, Akiruno: www.yamakei-online.com/cl_record/detail.php?id=186828.
/// Everything counts in meters from its own 0,0. The ground is a grid of heights; Tile says what to draw of it. No graphics.
/// </summary>
public sealed class Countryside
{
    /// <summary>Its 0,0 in the city: on open land, far from every town and freeway.</summary>
    public static readonly Vector2 InCity = new(-1660, -3560);
    /// <summary>Where a click on the map puts the car: on the track along the ditch, looking up the valley.</summary>
    public static readonly (Vector2 Position, float Heading) Start = (new(-18.5f, -140), 1.75f);
    public const float Half = 200;                               // of the whole place
    const float Step = .5f;
    const int N = (int)(2 * Half / Step) + 1;
    const float Flat = 2.0f, Reach = 8;                          // half the width that a track levels, and how far from it anything is known of it
    const float Row = 19, Terrace = 8, Rise = .9f, Terraces = 52;          // length of a paddy along the valley; width and height of a terrace, and where the first begins

    public readonly Vector2 At;
    public HeightField Ground { get; private set; } = null!;
    /// <summary>The bridge.</summary>
    public readonly Terrain Terrain;
    public readonly List<Playground.Face> Faces = new();
    /// <summary>From pole to pole.</summary>
    public readonly List<(Vector3 A, Vector3 B)> Wires = new();
    Layout _layout = null!;
    /// <summary>The models of everything that stands here.</summary>
    public static readonly string[] Models = { "woods_1", "woods_2", "cedars", "bamboo", "hasa", "ripe", "young", "stubs", "scarecrow", "hokora", "shed", "woodpole", "stakes", "susuki", "bench",
        "house_86", "kura", "truck", "tree_1_10", "tree_2_10", "tree_1_14", "tree_2_14" };

    /// <summary>How much the wind bends what grows on the fields. From: rice that hangs on a rack swings below its bar, so high up.</summary>
    public static (float Bends, float From) Waves(string piece) => piece switch { "ripe" => (3, 0), "susuki" => (2, 0), "young" => (1.2f, 0), "hasa" => (1, 1.75f), _ => default };

    // ---- what is known at each point of the grid
    readonly float[] _h = new float[N * N];
    readonly float[] _near = new float[N * N];                   // meters to the nearest track, at most Reach
    readonly float[] _side = new float[N * N];                   // the same with a sign, to the left of its way
    readonly byte[] _track = new byte[N * N];
    readonly float[] _wet = new float[N * N];                    // height of water, or far below
    readonly float[] _crop = new float[N * N];                   // meters inside a paddy, or below 0
    readonly byte[] _kind = new byte[N * N];
    readonly float[] _wood = new float[N * N];                   // above 0: below trees
    static readonly string[] Crops = { "wheat", "stubble", "rice", "stubble", "soil" };               // the fourth stands in water
    const int Ripe = 0, Racks = 1, Green = 2, Flooded = 3;

    /// <summary>A track: points a meter apart, the height that it runs at, and what happens along it.</summary>
    public sealed class Track(string name, bool closed, Vector2[] through)
    {
        public readonly string Name = name;
        public readonly bool Closed = closed;
        public readonly Vector2[] Points = Curve(through, closed);
        public float[] Heights = Array.Empty<float>();
        public float Bridge = float.NaN;                         // meters along it

        public (Vector2 At, Vector2 Way) On(float s)
        {
            int n = Points.Length;
            int i = Closed ? (int)MathF.Floor(s) : Math.Clamp((int)MathF.Floor(s), 0, n - 2);         // an open one runs on straight beyond its ends
            Vector2 P(int k) => Points[Closed ? ((k % n) + n) % n : Math.Clamp(k, 0, n - 1)];
            return (Vector2.Lerp(P(i), P(i + 1), s - i), Vector2.Normalize(P(i + 2) - P(i - 1)));
        }

        public float Height(float s)
        {
            int n = Heights.Length, i = (int)MathF.Floor(s);
            float H(int k) => Heights[Closed ? ((k % n) + n) % n : Math.Clamp(k, 0, n - 1)];
            return H(i) + (H(i + 1) - H(i)) * (s - i);
        }

        /// <summary>Where along it is closest to a point.</summary>
        public int Closest(Vector2 p) => Enumerable.Range(0, Points.Length).MinBy(i => Vector2.DistanceSquared(Points[i], p));

        static Vector2 Between(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t) => (2 * b + t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)))) / 2;

        static Vector2[] Curve(Vector2[] c, bool closed)
        {
            int n = c.Length;
            Vector2 P(int i) => c[closed ? (i + n) % n : Math.Clamp(i, 0, n - 1)];
            var fine = new List<Vector2>();
            for (int i = 0; i < (closed ? n : n - 1); i++)
                for (int k = 0; k < 40; k++) fine.Add(Between(P(i - 1), P(i), P(i + 1), P(i + 2), k / 40f));
            fine.Add(closed ? c[0] : c[^1]);
            float length = 0;
            for (int i = 1; i < fine.Count; i++) length += Vector2.Distance(fine[i - 1], fine[i]);
            int count = (int)length;
            float pitch = length / count, next = pitch, gone = 0;
            var even = new List<Vector2> { fine[0] };
            for (int i = 1; i < fine.Count; i++)
            {
                float d = Vector2.Distance(fine[i - 1], fine[i]);
                while (next <= gone + d + 1e-4f && even.Count < (closed ? count : count + 1)) { even.Add(Vector2.Lerp(fine[i - 1], fine[i], (next - gone) / d)); next += pitch; }
                gone += d;
            }
            return even.ToArray();
        }
    }

    /// <summary>The loop first, then what branches off it.</summary>
    public readonly Track[] Tracks =
    {
        new("loop", true, new Vector2[] { new(-16, -148), new(-24, -118), new(-34, -80), new(-31, -40), new(-29, -5), new(-45, 21), new(-80, 25), new(-114, 43), new(-124, 80), new(-106, 116), new(-66, 128), new(-25, 116),
            new(8, 110), new(38, 94), new(53, 64), new(78, 43), new(112, 40), new(143, 22), new(151, -15), new(140, -52), new(112, -77), new(78, -88), new(50, -103), new(40, -130), new(22, -157), new(-3, -165) }),
        new("across", false, new Vector2[] { new(-31, -42), new(-14, -41), new(12, -38), new(36, -34), new(47, -14), new(49, 20), new(52, 45), new(53.5f, 63) }),
        new("ridge", false, new Vector2[] { new(-34, -78), new(-52, -73), new(-82, -76), new(-112, -52), new(-126, -10), new(-122, 22), new(-116, 41) }),
    };
    Track Loop => Tracks[0];
    int _ditchFrom, _ditchTo, _ford;                              // along the loop

    public Countryside(Vector2 at) : this(at, new Terrain(at)) { foreach (var _ in Make()) { } }
    Countryside(Vector2 at, Terrain terrain) => (At, Terrain) = (at, terrain);

    /// <summary>The same in short steps, see Beside.</summary>
    public static IEnumerable<Countryside?> Steps(Vector2 at)
    {
        var made = new Countryside(at, new Terrain(at));
        foreach (var _ in made.Make()) yield return null;
        yield return made;
    }

    IEnumerable<object?> Make()
    {
        var at = At;
        Array.Fill(_near, Reach);
        Array.Fill(_side, Reach);
        Array.Fill(_wet, -1000);
        Array.Fill(_track, (byte)255);
        yield return null;
        var lies = new (float[] Side, float[] Along)[Tracks.Length];
        for (int t = 0; t < Tracks.Length; t++)
        {
            lies[t] = (new float[N * N], new float[N * N]);
            yield return null;
            foreach (var _ in Lay(Tracks[t], lies[t].Side, lies[t].Along)) yield return null;
        }
        for (int t = Tracks.Length - 1; t >= 0; t--)
        {
            for (int i = 0; i < _near.Length; i++)
                if (MathF.Abs(lies[t].Side[i]) < _near[i]) (_near[i], _side[i], _track[i]) = (MathF.Abs(lies[t].Side[i]), lies[t].Side[i], (byte)t);
            yield return null;
        }
        Profiles();
        yield return null;
        var (loop, loopAt) = (Loop, lies[0]);
        (_ditchFrom, _ditchTo, _ford) = (Loop.Closest(new(-24, -122)), Loop.Closest(new(-29.5f, -9)), Loop.Closest(new(Middle(110), 110)));
        yield return null;
        foreach (var _ in Rows(j => { for (int i = 0; i < N; i++) Land(j * N + i, X(i), X(j), loopAt.Side[j * N + i], loopAt.Along[j * N + i]); })) yield return null;
        for (int t = Tracks.Length - 1; t >= 0; t--)
        {
            var (track, lie) = (Tracks[t], lies[t]);
            int number = t;
            foreach (var _ in Rows(j => { for (int i = j * N; i < (j + 1) * N; i++) Dig(track, number, i, lie.Side[i], lie.Along[i]); })) yield return null;
        }

        var surfaces = new Surface[N * N];
        for (int i = 0; i < surfaces.Length; i++) surfaces[i] = _near[i] < 1.7f ? Surface.Sidewalk : Surface.Grass;         // packed earth holds a little less than asphalt
        Ground = new HeightField(at, new(-Half), N, N, Step, _h, surfaces);
        yield return null;
        var land = new Rect(-Half, -Half, Half, Half);
        _layout = new Layout
        {
            Bounds = land, Start = (Start.Position.X, Start.Position.Y, Start.Heading),
            Tracks = Tracks.Select(t => new DirtTrack((t.Closed ? t.Points.Append(t.Points[0]) : t.Points).Where((_, i) => i % 3 == 0 || !t.Closed && i == t.Points.Length - 1 || t.Closed && i == t.Points.Length).Select(p => ((double)p.X, (double)p.Y)).ToArray(), 5)).ToList(),
        };
        foreach (var _ in OnMap(_layout.Add("ground").Marks)) yield return null;
        yield return null;
        Bridge(Tracks[1]);
        foreach (var _ in Things(_layout.Add("things").Pieces)) yield return null;
    }

    /// <summary>For every row of the grid, on all processors: at once, or where there is only one, a few rows in each step.</summary>
    static IEnumerable<object?> Rows(Action<int> row)
    {
        if (!Beside.Alone) Parallel.For(0, N, row);
        else
            for (int j = 0; j < N; j++)
            {
                row(j);
                yield return null;
            }
    }

    /// <summary>What stands for it among the hubs of a plan.</summary>
    public static Plan Plan(Vector2 at) => new() { Name = "Yatsuda", Title = "谷津田", X = at.X, Y = at.Y };

    /// <summary>Puts it into a city, as one more place on the land.</summary>
    public Region AddTo(Region region)
    {
        region.Plan.Hubs.Add(Plan(At));
        region.Hubs.Add(_layout.Moved(At.X, At.Y));
        region.Raise(region.Hubs.Count - 1);
        return region;
    }

    static float X(int i) => -Half + i * Step;
    static int Index(Vector2 p) => Math.Clamp((int)MathF.Round((p.Y + Half) / Step), 0, N - 1) * N + Math.Clamp((int)MathF.Round((p.X + Half) / Step), 0, N - 1);
    public float Height(Vector2 p) => Ground.Here((p.X + Half) / Step, (p.Y + Half) / Step).Height;
    public float ToTrack(Vector2 p) => _near[Index(p)];
    public bool Wooded(Vector2 p) => _wood[Index(p)] > 0;
    /// <summary>Is it a dirt track or a dry field? Not grass, the ground of a wood, green rice, or what stands in water.</summary>
    public bool Dusty(Vector2 p) => Index(p) is var i && _wet[i] <= _h[i] && (_near[i] < 1.55f || _crop[i] > 0 && _kind[i] is not (Green or Flooded));

    // ------------------------------------------------------------ shapes
    static float Smooth(float a, float b, float v) { v = Math.Clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); }
    static float Bump(float v, float half) => MathF.Abs(v) >= half ? 0 : .5f + .5f * MathF.Cos(v / half * MathF.PI);
    static float Hash(int x, int y)
    {
        uint h = (uint)x * 374761393u + (uint)y * 668265263u;
        h = (h ^ h >> 13) * 1274126177u;
        return ((h ^ h >> 16) & 0xffffff) / (float)0xffffff;
    }
    /// <summary>From -1 to 1, with a smooth bump about every meter.</summary>
    static float Noise(float x, float y)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y);
        float u = x - i, v = y - j;
        (u, v) = (u * u * u * (u * (u * 6 - 15) + 10), v * v * v * (v * (v * 6 - 15) + 10));
        float a = Hash(i, j), b = Hash(i + 1, j), c = Hash(i, j + 1), d = Hash(i + 1, j + 1);
        return (a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v) * 2 - 1;
    }
    static float Least(float a, float b, float round) { float h = Math.Max(round - MathF.Abs(a - b), 0) / round; return Math.Min(a, b) - h * h * round / 4; }
    static float Most(float a, float b, float round) => -Least(-a, -b, round);

    static float Middle(float y) => 6 + 9 * MathF.Sin((y + 40) / 62);                                   // of the valley, where the stream runs
    static float Edge(float x, float y) => Smooth(0, 42, Half - Math.Max(MathF.Abs(x), MathF.Abs(y)));     // down to the level land around
    static float Floor(float x, float y) => GroundMap.Curb + (1.0f + .019f * (y + Half)) * Edge(x, y);
    static readonly Vector2 Bowl = new(24, 74);                  // the terraces lie around it
    static float Around(float x, float y) => Vector2.Distance(new(x, y), Bowl) + 1.6f * Noise(x / 17, y / 17);
    static float InBowl(float x, float y) => Smooth(.62f, .45f, MathF.Abs(MathF.Atan2(y - Bowl.Y, Bowl.X - x))) * Smooth(142, 122, Vector2.Distance(new(x, y), Bowl)) * Smooth(44, 50, Vector2.Distance(new(x, y), Bowl));
    /// <summary>Meters from the foot of the hills on this side, inward above 0.</summary>
    static float Foot(float x, float y)
    {
        float u = x - Middle(y);
        float wide = u > 0 ? 44 + 5 * MathF.Sin(y / 31) : 42 + 4 * MathF.Sin(y / 27 + 2);
        return Least(wide - MathF.Abs(u), 137 - y, 12);
    }

    // places leveled for houses: middle, half sizes and height
    static readonly (float X, float Y, float HalfX, float HalfY, float Z)[] Pads = { (66, -8, 9, 17, 4.6f), (-46, -57, 5, 5, 4.4f) };

    /// <summary>The land without its paddies, water and tracks.</summary>
    static float Macro(float x, float y)
    {
        float floor = Floor(x, y), up = -Foot(x, y), high = x < Middle(y) ? 11 + 1.5f * MathF.Sin(y / 38) : 10.5f + 1.5f * MathF.Sin(y / 33 + 1);
        float hill = Smooth(0, 54, up) * high * Edge(x, y);
        float z = floor + hill;
        float bowl = InBowl(x, y);
        if (bowl > 0) z += (floor + Math.Max(Around(x, y) - Terraces, 0) / Terrace * Rise - z) * bowl;
        foreach (var (px, py, hx, hy, pz) in Pads)
        {
            float away = new Vector2(Math.Max(MathF.Abs(x - px) - hx, 0), Math.Max(MathF.Abs(y - py) - hy, 0)).Length();
            if (away < 25) z = Most(Least(z, pz + .8f * away, .4f), pz - .35f * away, .4f);
        }
        return z;
    }

    // ------------------------------------------------------------ tracks
    /// <summary>For every point of the grid near a track: how far to its left, and how far along it.</summary>
    static IEnumerable<object?> Lay(Track t, float[] side, float[] along)
    {
        Array.Fill(side, Reach);
        int n = t.Points.Length;
        for (int s = 0; s < (t.Closed ? n : n - 1); s++)
        {
            if (s % 20 == 0) yield return null;
            Vector2 a = t.Points[s], b = t.Points[(s + 1) % n], d = b - a;
            float length = d.Length();
            int i0 = (int)((Math.Min(a.X, b.X) - Reach + Half) / Step), i1 = (int)((Math.Max(a.X, b.X) + Reach + Half) / Step) + 1, j0 = (int)((Math.Min(a.Y, b.Y) - Reach + Half) / Step), j1 = (int)((Math.Max(a.Y, b.Y) + Reach + Half) / Step) + 1;
            for (int j = Math.Max(j0, 0); j <= Math.Min(j1, N - 1); j++)
                for (int i = Math.Max(i0, 0); i <= Math.Min(i1, N - 1); i++)
                {
                    var p = new Vector2(X(i), X(j)) - a;
                    float f = Math.Clamp(Vector2.Dot(p, d) / (length * length), 0, 1), far = (p - d * f).Length();
                    if (far >= MathF.Abs(side[j * N + i])) continue;
                    side[j * N + i] = d.X * p.Y - d.Y * p.X >= 0 ? far : -far;
                    along[j * N + i] = s + f;
                }
        }
    }

    /// <summary>Along the ground, without its small ups and downs, and with bumps, dips and jumps at chosen places.</summary>
    void Profiles()
    {
        foreach (var t in Tracks)
        {
            int n = t.Points.Length;
            var raw = t.Points.Select(p => Macro(p.X, p.Y) + .06f).ToArray();
            float At(int i) => raw[t.Closed ? ((i % n) + n) % n : Math.Clamp(i, 0, n - 1)];
            var cut = t == Loop ? t.Closest(new(98, 41)) : -1000;                                       // the lane through the ridge
            for (int i = 0; i < n; i++) raw[i] -= 4.6f * Bump(i - cut, 50);
            t.Heights = Enumerable.Range(0, n).Select(i =>
            {
                float sum = 0, all = 0;
                for (int k = -36; k <= 36; k++) { float w = MathF.Exp(-k * k / 392f); (sum, all) = (sum + At(i + k) * w, all + w); }
                return sum / all;
            }).ToArray();
            if (t.Closed) continue;
            foreach (int end in new[] { 0, n - 1 })                                                   // it meets the loop at the loop's height
            {
                float off = Loop.Heights[Loop.Closest(t.Points[end])] - t.Heights[end];
                for (int i = 0; i < n; i++) t.Heights[i] += off * Smooth(26, 3, Math.Abs(i - end));
            }
        }
        // crests that make the car light, and dips
        foreach (var (track, x, y, high, half) in new[] { (0, -33f, -98f, .32f, 7f), (0, -32f, -60f, -.22f, 7f), (0, -29f, -14f, .38f, 7.5f), (0, -62f, 22f, .3f, 7.5f), (0, -122f, 60f, .4f, 8f), (0, -48f, 124f, -.22f, 7f),
            (0, 49f, 78f, .25f, 7f), (0, 150f, 0f, .38f, 7.5f), (0, 147f, -36f, -.25f, 7f), (0, 72f, -90f, .25f, 7f), (0, 44f, -116f, -.22f, 7f), (1, 48f, 6f, .32f, 7f), (2, -98f, -66f, .35f, 7.5f), (2, -126f, -22f, .35f, 7f) })
        {
            var t = Tracks[track];
            int at = t.Closest(new(x, y));
            Add(t, at, d => high * Bump(d, half), half);
        }
        // jumps: the track rises to a lip and falls away behind it
        foreach (var (track, x, y, high) in new[] { (0, -86f, 123f, .55f), (0, 130f, -63f, .55f), (2, -118f, 12f, .45f) })
        {
            var t = Tracks[track];
            Add(t, t.Closest(new(x, y)), d => d < 0 ? high * MathF.Pow(Math.Clamp(1 + d / 6, 0, 1), 2) : high * Smooth(4.5f, 0, d), 7);
        }
        // through the water at the ford
        int ford = Loop.Closest(new(Middle(110), 110));
        Add(Loop, ford, d => (Floor(Middle(110), 110) - .72f - Loop.Heights[((ford + (int)d) % Loop.Points.Length + Loop.Points.Length) % Loop.Points.Length]) * Smooth(9, 1.5f, MathF.Abs(d)), 9);

        static void Add(Track t, int at, Func<float, float> shape, float half)
        {
            int n = t.Points.Length;
            var add = Enumerable.Range(0, 2 * (int)half + 3).Select(k => (I: at + k - (int)half - 1, By: shape(k - (int)half - 1))).ToArray();
            foreach (var (i, by) in add) if (t.Closed || i >= 0 && i < n) t.Heights[((i % n) + n) % n] += by;
        }
        Tracks[1].Bridge = Enumerable.Range(0, Tracks[1].Points.Length).MinBy(i => MathF.Abs(Tracks[1].Points[i].X - Middle(Tracks[1].Points[i].Y)));
    }

    /// <summary>Brings the ground to the height of a track, with banks beside it, and makes it uneven.</summary>
    void Dig(Track t, int number, int i, float side, float along)
    {
        float d = MathF.Abs(side);
        if (d >= Reach) return;
        float z = t.Height(along), before = _h[i];
        // two wheel lines, a crown between them, and bumps that differ from one side to the other
        float worn = -.055f * (MathF.Exp(-MathF.Pow((d - .62f) / .38f, 2))) + .02f * Bump(d, .5f);
        float bumps = .035f * Noise(along / 2.9f, number * 7 + side / 1.5f) + .01f * Noise(along / 1.9f, number * 7 + 50 + side / 1.5f);
        float level = z + (worn + bumps) * Smooth(Flat + .4f, 1.3f, d);
        float away = Math.Max(d - Flat, 0);
        float cut = Most(Least(before, level + 1.15f * away, .35f), level - .5f * away, .35f);
        float on = Smooth(Flat + .3f, Flat - .5f, d);
        cut += (level - cut) * on;
        cut += (before - cut) * Smooth(5.5f, Reach, d);              // where a bank would go on forever
        if (!float.IsNaN(t.Bridge)) cut = before + (cut - before) * Smooth(1.5f, 2.1f, MathF.Abs(along - t.Bridge));     // the stream stays open below it
        _h[i] = cut;
        if (d < 3 && number == 0 && MathF.Abs(along - _ford) < 9) _crop[i] = -1;
    }

    // ------------------------------------------------------------ paddies, water and woods
    void Land(int i, float x, float y, float loopSide, float loopAlong)
    {
        float z = Macro(x, y), floor = Floor(x, y), foot = Foot(x, y), u = x - Middle(y), bowl = InBowl(x, y), away = _near[i] - 4.6f;
        z += (.05f * Noise(x / 3.7f, y / 3.7f) + .015f * Noise(x / 1.9f, y / 1.9f)) * Smooth(1, 12, Half - Math.Max(MathF.Abs(x), MathF.Abs(y)));
        _crop[i] = -1;

        // ---- long level strips across the valley, each a step above the last
        float row = y + 3 * MathF.Sin(x / 19) + 3 * Hash(u > 0 ? 1 : 2, 77);
        int k = (int)MathF.Floor(row / Row);
        float inRow = row - k * Row;
        float across = Math.Min(Math.Min(away, MathF.Abs(u) - 3.4f), Math.Min(foot - 2, Math.Min(row + 145, 98 - row)));
        foreach (var p in Pads) across = Math.Min(across, Math.Max(MathF.Abs(x - p.X) - p.HalfX, MathF.Abs(y - p.Y) - p.HalfY) - 2);
        if (across > -1.5f) Paddy(across, inRow, Row, Level(k), Level(k + 1), k * 2 + (u > 0 ? 1 : 0), 0);
        float Level(int r) => GroundMap.Curb + 1.0f + .019f * ((r + .5f) * Row + Half) - .02f;

        // ---- terraces around the bowl
        if (bowl > 0)
        {
            float r = Around(x, y) - Terraces, angle = MathF.Atan2(y - Bowl.Y, Bowl.X - x);
            int t = (int)MathF.Floor(r / Terrace);
            float parts = .33f, a = angle / parts + Hash(t, 5) * .8f + 10;
            int part = (int)MathF.Floor(a);
            float beside = Math.Min(a - part, part + 1 - a) * parts * (r + Terraces) - .45f;
            float in_ = Math.Min(Math.Min(away, beside), Math.Min((.47f - MathF.Abs(angle)) * 60, Math.Min(r, 9 * Terrace - .5f - r)));
            float low = Floor(Middle(74), 74);
            if (r > -3.6f && r < 9 * Terrace + 3) Paddy(in_, r - t * Terrace, Terrace, low + (t + .5f) * Rise, low + (t + 1.5f) * Rise, 300 + t * 7 + part, 1);
        }

        // ---- the stream, and the ditch along the lane
        float end = Smooth(-186, -176, y) * Smooth(134, 124, y);
        float bed = floor - .8f;
        if (end > 0) z += (Least(z, bed + .72f * Math.Max(MathF.Abs(u) - .7f, 0) - .06f * Bump(u, 1), .3f) - z) * end;
        if (MathF.Abs(u) < 5 && end > .9f) _wet[i] = bed + .16f;
        int from = _ditchFrom, to = _ditchTo;
        if (loopAlong > from && loopAlong < to && loopSide < 0 && loopSide > -Reach)
        {
            float ditch = Smooth(from, from + 5, loopAlong) * Smooth(to, to - 5, loopAlong);
            z -= .5f * ditch * Smooth(.95f, .3f, MathF.Abs(loopSide + 3.3f));
        }

        // ---- woods on the hills, with a mown slope at their foot
        float wood = Math.Min(Math.Min(-foot - 6 + 2 * Noise(x / 9, y / 9), _near[i] - 2.6f), Math.Min(Half - 9 - Math.Max(MathF.Abs(x), MathF.Abs(y)), 3));
        if (bowl > .02f) wood = -1;
        foreach (var p in Pads) wood = Math.Min(wood, Math.Max(MathF.Abs(x - p.X) - p.HalfX, MathF.Abs(y - p.Y) - p.HalfY) - 3);
        _wood[i] = wood;
        _h[i] = z;

        // inside: meters to its sides. on: meters from its lower edge. A step up to the next one lies at its end, with a ridge on top
        void Paddy(float inside, float on, float length, float level, float next, int number, int high)
        {
            float bank = high == 1 ? 2.6f : 1.3f;
            float top = level + (next + .13f - level) * Smooth(length - bank, length - .25f, on);
            if (on < .8f) top = level + .13f * Smooth(.75f, .25f, on);
            float edge = Math.Min(inside, Math.Min(on - .75f, length - bank - on));
            int kind = Kind(number, high);
            top = Math.Max(top, level + .13f * Smooth(.5f, .05f, inside));
            top -= (kind is Flooded or Green ? .09f : .05f) * Smooth(0, .45f, edge);
            z += (top - z) * Smooth(high == 1 ? -3.5f : -1.5f, 0, inside);
            if (edge <= 0) return;
            (_crop[i], _kind[i]) = (edge, (byte)kind);
            if (kind is Flooded) _wet[i] = level - .025f;
        }
    }

    static int Kind(int number, int high)
    {
        float v = Hash(number, 31);
        return high == 1 ? v < .6f ? Flooded : v < .8f ? Ripe : Racks : v < .34f ? Ripe : v < .74f ? Racks : v < .86f ? Green : Flooded;
    }

    /// <summary>Three beams' width of planks over the stream.</summary>
    void Bridge(Track t)
    {
        const float half = 1.5f, reach = 2.9f, thick = .22f;
        Vector3 On(float along, float side, float up)
        {
            var (p, way) = t.On(t.Bridge + along);
            p += new Vector2(-way.Y, way.X) * side;
            return new(p, up);
        }
        float left = t.Height(t.Bridge - reach), right = t.Height(t.Bridge + reach);
        float Z(float a) => float.Lerp(left, right, (a + reach) / (2 * reach)) + .05f - .09f * Smooth(reach - .9f, reach, MathF.Abs(a));
        int parts = 20;
        for (int k = 0; k < parts; k++)
        {
            float a = -reach + 2 * reach * k / parts, b = -reach + 2 * reach * (k + 1) / parts;
            Vector3 p = On(a, -half, Z(a)), q = On(b, -half, Z(b)), r = On(b, half, Z(b)), s = On(a, half, Z(a));
            Terrain.Surface(p, q, r, s);
            Faces.Add(new(p, q, r, s, k % 2 == 0 ? "wood" : "crate"));
            Vector3 down = -Vector3.UnitZ * thick;
            Faces.Add(new(p + down, q + down, q, p, "wood_dark"));
            Faces.Add(new(r + down, s + down, s, r, "wood_dark"));
        }
        Terrain.Side(On(-1.5f, half, Z(0)), On(1.5f, half, Z(0)), Z(0) - thick);
        Terrain.Side(On(1.5f, -half, Z(0)), On(-1.5f, -half, Z(0)), Z(0) - thick);
    }

    // ------------------------------------------------------------ what stands there
    IEnumerable<object?> Things(List<Piece> pieces)
    {
        void Put(string name, Vector2 p, float degrees, params string[] paint) => pieces.Add(new(name, p.X, p.Y, Height(p) - GroundMap.Curb - .02f, (int)MathF.Round(degrees), paint));
        float R(int a, int b) => Hash(a, b);

        // ---- woods
        const float wide = 8.5f;
        for (int i = (int)(-Half / wide); i <= Half / wide; i++)
            for (int j = (int)(-Half / wide); j <= Half / wide; j++)
            {
                var p = new Vector2((i + .25f + .5f * R(i + 500, j)) * wide, (j + .25f + .5f * R(i, j + 900)) * wide);
                if (MathF.Abs(p.X) > Half - 8 || MathF.Abs(p.Y) > Half - 8) continue;
                if (_wood[Index(p)] < .3f || ToTrack(p) < 6.6f) continue;
                bool bamboo = Vector2.Distance(p, new(104, 26)) < 19 || Vector2.Distance(p, new(-74, -92)) < 13;
                bool cedar = Noise(p.X / 45 + 9, p.Y / 45) > .12f;
                Put(bamboo ? "bamboo" : cedar ? "cedars" : $"woods_{1 + (int)(R(i, j) * 1.99f)}", p, (int)(R(j, i) * 360), bamboo ? [] : cedar ? [] : [R(i + 7, j + 7) switch { < .4f => "leaf_dark", < .8f => "hill", _ => "leaf" }]);
            }

        yield return null;

        // ---- the farm at the foot of the eastern hill, facing the valley, and a shed across it
        Put("house_86", new(62, -14), 270, "wall_cream", "roof_blue");
        Put("kura", new(63, -1), 270);
        Put("shed", new(61.5f, 6.5f), 270);
        Put("truck", new(56.5f, 1.5f), 80);
        Put("shed", new(-45, -57), 90);
        Put("tree_1_10", new(58, -22.5f), 20, "leaf");

        // ---- where tracks meet: a small shrine under a tree
        Put("hokora", new(-37.5f, -47), 90);
        Put("tree_2_14", new(-41, -51), 0, "leaf_dark");
        Put("tree_1_14", new(17.8f, 63), 0, "leaf");
        Put("tree_2_10", new(1.2f, -103), 0, "leaf");
        Put("hokora", new(58.5f, 70), 250);
        Put("bench", new(-126.5f, 88), 90);

        // ---- the paddies
        var racks = new Dictionary<int, int>();
        for (int i = 0; i < N; i += 2)
        {
            if (i % 80 == 0) yield return null;
            for (int j = 0; j < N; j += 2)
            {
                int at = j * N + i;
                if (_crop[at] < .55f || i % 4 != 0 || j % 4 != 0) continue;
                string? patch = _kind[at] switch { Ripe => "ripe", Green => "young", Racks or Flooded => "stubs", _ => null };
                if (patch != null) Put(patch, new(X(i), X(j)), Row9(X(i), X(j)));
            }
        }
        yield return null;
        static float Row9(float x, float y) => InBowl(x, y) > .3f ? MathF.Atan2(y - Bowl.Y, x - Bowl.X) * 180 / MathF.PI + 90 : 0;
        // racks along the middle of harvested ones, as long as they are
        for (int k = -9; k < 6; k++)
            foreach (int side in new[] { -1, 1 })
                foreach (float part in new[] { .32f, .7f })
                    for (float x = 0; x < 46; x += 6.2f)
                    {
                        float px = (4.5f + x) * side, y = 0;
                        for (int pass = 0; pass < 3; pass++) { float wx = px + Middle(y); y = (k + part) * Row - 3 * MathF.Sin(wx / 19) - 3 * Hash(side > 0 ? 1 : 2, 77); }
                        var p = new Vector2(px + Middle(y), y);
                        bool Fits(Vector2 q) => MathF.Abs(q.X) < Half && MathF.Abs(q.Y) < Half && _crop[Index(q)] > .8f && _kind[Index(q)] == Racks;
                        if (Fits(p) && Fits(p + new Vector2(3.1f, 0)) && Fits(p - new Vector2(3.1f, 0))) Put("hasa", p, -MathF.Atan(3 * MathF.Cos(p.X / 19) / 19) * 180 / MathF.PI);
                    }
        foreach (var (x, y, turn) in new[] { (-14f, -96f, 200f), (20f, -58f, 150f), (-60f, 70f, 80f), (26f, 38f, 190f) }) Put("scarecrow", new(x, y), turn);

        // ---- beside the tracks
        void Along(string name, Track t, float from, float to, float pitch, float side, float turn, float loose = 0)
        {
            for (float s = from; s < to; s += pitch)
            {
                var (p, way) = t.On(s + loose * R((int)s, 3));
                p += new Vector2(-way.Y, way.X) * (side + MathF.Sign(side) * loose * .2f * R((int)s, 4));
                if (ToTrack(p) < MathF.Abs(side) - .3f || _wet[Index(p)] > Height(p)) continue;
                Put(name, p, MathF.Atan2(way.Y, way.X) * 180 / MathF.PI + turn + loose * 40 * R((int)s, 5));
            }
        }
        int ditch0 = Loop.Closest(new(-26, -112)), ditch1 = Loop.Closest(new(-31, -50));
        Along("stakes", Loop, ditch0, ditch1, 6, -2.35f, 0);
        foreach (var t in Tracks) Along("susuki", t, 5, t.Points.Length - 5, 23, 2.9f, 0, 14);
        foreach (var t in Tracks) Along("susuki", t, 9, t.Points.Length - 5, 31, -4.4f, 0, 20);
        int e0 = Tracks[1].Closest(new(44, -22));
        var tops = new List<Vector3>();
        foreach (var p in new Vector2[] { new(-37.5f, -142), new(-40.5f, -108), new(-38.5f, -64), new(-37, -36), new(-6, -47), new(27, -42), new(53, -24), new(54, 9), new(57.5f, 40) })
        {
            Put("woodpole", p, 0);
            tops.Add(new(p, Height(p)));
        }
        for (int i = 0; i + 1 < tops.Count; i++)
        {
            foreach (var (side, high) in new[] { (-.55f, 7.15f), (.55f, 7.15f), (0f, 6.2f) })
            {
                var at = new Vector3(side, 0, high);
                Wires.Add((tops[i] + at, tops[i + 1] + at));
            }
        }
    }

    /// <summary>For the map: a mark for each square of 5 m, in the color of what is there.</summary>
    IEnumerable<object?> OnMap(List<Mark> marks)
    {
        const float size = 5;
        for (float x = -Half; x < Half; x += size)
        {
            if (x % 50 == 0) yield return null;
            for (float y = -Half; y < Half; y += size)
            {
                int i = Index(new(x + size / 2, y + size / 2));
                string kind = _wet[i] > _h[i] ? "land_water" : _crop[i] > 0 ? _kind[i] == Green ? "land_green" : "land_crop" : _wood[i] > 0 ? "land_wood" : "land_grass";
                marks.Add(new(kind, new(x, y, x + size, y + size)));
            }
        }
    }

    // ------------------------------------------------------------ what is drawn of the ground
    public const int Tiles = 20;                                 // in each direction
    const int Block = 8, Blocks = (N - 1) / Tiles / Block;         // steps of the grid in a block, and blocks in a tile

    public readonly record struct Corner(Vector3 At, Vector3 Normal);
    struct Point { public Vector3 At, Normal; public float Wet, Side, Crop, Wood, Steep; }

    /// <summary>
    /// The ground of one tile in flat shapes, counterclockwise from above, each with its color. Fine near tracks and edges, coarser where that
    /// changes no height by more than 2.5 cm, or 6 cm in the woods. Colors end where they do in the grid and not at its lines: the shapes are cut there.
    /// </summary>
    public IEnumerable<(Corner[] Shape, string Color)> Tile(int tx, int ty)
    {
        for (int bx = 0; bx < Blocks; bx++)
            for (int by = 0; by < Blocks; by++)
            {
                int i0 = (tx * Blocks + bx) * Block, j0 = (ty * Blocks + by) * Block, size = Size(i0, j0);
                int Beside(int di, int dj) => Math.Max(size, Size(i0 + di * Block, j0 + dj * Block));
                int left = Beside(-1, 0), right = Beside(1, 0), down = Beside(0, -1), up = Beside(0, 1);
                Point P(int i, int j)
                {
                    // an edge follows the coarser of its two sides, so no gap opens
                    int coarse = i == 0 ? left : i == Block ? right : size, other = j == 0 ? down : j == Block ? up : size;
                    if ((i == 0 || i == Block) && j % coarse != 0) return Mix(Node(i0 + i, j0 + j / coarse * coarse), Node(i0 + i, j0 + j / coarse * coarse + coarse), j % coarse / (float)coarse);
                    if ((j == 0 || j == Block) && i % other != 0) return Mix(Node(i0 + i / other * other, j0 + j), Node(i0 + i / other * other + other, j0 + j), i % other / (float)other);
                    return Node(i0 + i, j0 + j);
                }
                for (int i = 0; i < Block; i += size)
                    for (int j = 0; j < Block; j += size)
                    {
                        Point a = P(i, j), b = P(i + size, j), c = P(i + size, j + size), d = P(i, j + size);
                        string crop = Crops[_kind[Best(i0 + i, j0 + j, size)]];
                        // along the diagonal that bends less
                        bool ac = MathF.Abs(a.At.Z + c.At.Z - b.At.Z - d.At.Z) < 1e-6f || MathF.Abs(a.At.Z - c.At.Z) <= MathF.Abs(b.At.Z - d.At.Z);
                        foreach (var s in Paint(ac ? new() { a, b, c } : new() { a, b, d }, crop)) yield return s;
                        foreach (var s in Paint(ac ? new() { a, c, d } : new() { b, c, d }, crop)) yield return s;
                    }
            }
    }

    readonly Dictionary<(int, int), int> _sizes = new();

    /// <summary>How many steps of the grid the triangles of a block may span.</summary>
    int Size(int i0, int j0)
    {
        if (i0 < 0 || j0 < 0 || i0 >= N - 1 || j0 >= N - 1) return 1;
        if (_sizes.TryGetValue((i0, j0), out int known)) return known;
        int size = Block;
        for (; size > 1; size /= 2) if (Fits(size)) break;
        return _sizes[(i0, j0)] = size;

        bool Fits(int s)
        {
            int Of(int i, int j) => (j0 + j) * N + i0 + i;
            float most = _wood[Of(0, 0)] > 0 ? .06f : .025f;
            bool wet = _wet[Of(0, 0)] > _h[Of(0, 0)], crop = _crop[Of(0, 0)] > 0, wood = _wood[Of(0, 0)] > 0;
            for (int i = 0; i <= Block; i++)
                for (int j = 0; j <= Block; j++)
                {
                    int at = Of(i, j);
                    if (_near[at] < 2.5f || _wet[at] > _h[at] != wet || _crop[at] > 0 != crop || _wood[at] > 0 != wood && s > 2) return false;
                    int a = i / s * s, b = j / s * s;
                    if (a == Block) a -= s;
                    if (b == Block) b -= s;
                    float u = (i - a) / (float)s, v = (j - b) / (float)s;
                    float z00 = _h[Of(a, b)], z10 = _h[Of(a + s, b)], z01 = _h[Of(a, b + s)], z11 = _h[Of(a + s, b + s)];
                    float one = u > v ? z00 + (z10 - z00) * u + (z11 - z10) * v : z00 + (z11 - z01) * u + (z01 - z00) * v;
                    float two = u + v < 1 ? z00 + (z10 - z00) * u + (z01 - z00) * v : z11 + (z01 - z11) * (1 - u) + (z10 - z11) * (1 - v);
                    if (MathF.Abs(one - _h[at]) > most || MathF.Abs(two - _h[at]) > most) return false;
                }
            return true;
        }
    }

    int Best(int i, int j, int size) => new[] { j * N + i, j * N + i + size, (j + size) * N + i, (j + size) * N + i + size }.MaxBy(k => _crop[k]);

    Point Node(int i, int j)
    {
        int at = j * N + i;
        var slope = Ground.Here(i, j).Slope;
        float side = _near[at] >= Reach ? 99 : _side[at] + .16f * Noise(X(i) / 1.4f, X(j) / 1.4f);
        return new Point { At = new(X(i), X(j), _h[at]), Normal = Vector3.Normalize(new(-slope.X, -slope.Y, 1)), Wet = _wet[at] - _h[at], Side = side, Crop = _crop[at], Wood = _wood[at], Steep = slope.Length() - .42f };
    }

    static Point Mix(in Point a, in Point b, float f) => new()
    {
        At = Vector3.Lerp(a.At, b.At, f), Normal = Vector3.Normalize(Vector3.Lerp(a.Normal, b.Normal, f)), Wet = float.Lerp(a.Wet, b.Wet, f), Side = float.Lerp(a.Side, b.Side, f),
        Crop = float.Lerp(a.Crop, b.Crop, f), Wood = float.Lerp(a.Wood, b.Wood, f), Steep = float.Lerp(a.Steep, b.Steep, f),
    };

    /// <summary>Cuts a triangle where one thing ends and another begins.</summary>
    static List<(Corner[], string)> Paint(List<Point> shape, string crop)
    {
        var all = new List<(Corner[], string)>();
        void Out(List<Point> p, string color) { if (p.Count > 2) all.Add((p.Select(c => new Corner(c.At, c.Normal)).ToArray(), color)); }
        var (wet, rest) = Cut(shape, p => p.Wet);
        if (wet.Count > 2) all.Add((wet.Select(p => new Corner(p.At + Vector3.UnitZ * p.Wet, Vector3.UnitZ)).ToArray(), "water"));
        if (rest.Count < 3) return all;
        if (rest.Exists(p => MathF.Abs(p.Side) < 1.6f) && rest.TrueForAll(p => MathF.Abs(p.Side) < 4))
        {
            // from the left edge to the right one: worn grass, wheel line, grass, wheel line, worn grass
            bool mixed = rest.Max(p => p.Side) - rest.Min(p => p.Side) > 1.4f;                    // where two tracks meet
            foreach (var (edge, color) in new[] { (1.55f, ""), (1.02f, "verge"), (.26f, "dirt"), (-.26f, mixed ? "dirt" : "verge"), (-1.02f, "dirt"), (-1.55f, "verge") })
            {
                var (more, less) = Cut(rest, p => p.Side - edge);
                if (color == "") Land(more); else Out(more, color);
                rest = less;
                if (rest.Count < 3) return all;
            }
        }
        Land(rest);
        return all;

        void Land(List<Point> p)
        {
            if (p.Count < 3) return;
            var (field, other) = Cut(p, q => q.Crop);
            Out(field, crop);
            var (wood, open) = Cut(other, q => q.Wood);
            Out(wood, "litter");
            var (steep, flat) = Cut(open, q => q.Steep);
            Out(steep, "bank");
            Out(flat, "grass");
        }
    }

    /// <summary>The part of a convex shape where a number is above 0, and the rest.</summary>
    static (List<Point> Above, List<Point> Below) Cut(List<Point> shape, Func<Point, float> of)
    {
        List<Point> above = new(), below = new();
        for (int i = 0; i < shape.Count; i++)
        {
            Point p = shape[i], q = shape[(i + 1) % shape.Count];
            float a = of(p), b = of(q);
            (a > 0 ? above : below).Add(p);
            if (a > 0 == b > 0) continue;
            // from the same end whichever way round, so that neighbors cut at the same point
            var cut = a > b ? Mix(p, q, a / (a - b)) : Mix(q, p, b / (b - a));
            above.Add(cut);
            below.Add(cut);
        }
        return (above, below);
    }
}
