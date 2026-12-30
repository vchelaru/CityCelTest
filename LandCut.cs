using CityGen;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// Cuts the triangles of the ground along the lines where one kind of ground meets another. Each corner has values that are above 0 where a kind
/// is; between corners they are straight, so a border is a line through the triangles and not a row of squares. The same edge is cut in the same places
/// from both sides. No graphics.
/// </summary>
sealed class LandCut(LandLook look)
{
    /// <summary>Of a corner: place, the way it faces, the meters to the water, and the kinds of LandLook.</summary>
    public const int Shore = 6, First = 7;
    public static readonly int Size = First + LandLook.Kinds.Length;

    /// <summary>A flat piece of ground with some corners.</summary>
    public sealed class Piece
    {
        public float[] V = new float[24 * Size];
        public int Count;
        public Span<float> this[int i] => V.AsSpan(i * Size, Size);
        public Span<float> Add() => V.AsSpan(Count++ * Size, Size);
        public Vector3 At(int i) => new(V[i * Size], V[i * Size + 1], V[i * Size + 2]);
        public Vector3 Facing(int i) => Vector3.Normalize(new(V[i * Size + 3], V[i * Size + 4], V[i * Size + 5]));
    }

    readonly Stack<Piece> _free = new();
    public Piece Take() { var p = _free.Count > 0 ? _free.Pop() : new(); p.Count = 0; return p; }
    public void Give(Piece p) => _free.Push(p);
    readonly float[] _d = new float[24];

    /// <summary>The parts of a piece where the value is above 0 and where it is not. Either can be empty.</summary>
    public void Split(Piece p, ReadOnlySpan<float> d, Piece above, Piece below)
    {
        for (int i = 0; i < p.Count; i++)
        {
            int k = (i + 1) % p.Count;
            p[i].CopyTo((d[i] > 0 ? above : below).Add());
            if (d[i] > 0 == d[k] > 0) continue;
            // always from the same end, so that the neighbor finds the same place
            var (a, b) = p.V[i * Size] < p.V[k * Size] || p.V[i * Size] == p.V[k * Size] && p.V[i * Size + 1] < p.V[k * Size + 1] ? (i, k) : (k, i);
            float t = d[a] / (d[a] - d[b]);
            Span<float> from = p[a], to = p[b], one = above.Add();
            for (int n = 0; n < Size; n++) one[n] = from[n] + (to[n] - from[n]) * t;
            one.CopyTo(below.Add());
        }
    }

    /// <summary>Gives each part of a piece with its kind.</summary>
    public void Kinds(Piece whole, Action<Piece, string> put) => Kinds(whole, 0, put);

    void Kinds(Piece whole, int first, Action<Piece, string> put)
    {
        var p = Take();
        whole.V.AsSpan(0, whole.Count * Size).CopyTo(p.V);
        p.Count = whole.Count;
        for (int f = first; f < LandLook.Kinds.Length && p.Count > 2; f++)
        {
            int over = 0;
            for (int i = 0; i < p.Count; i++) if ((_d[i] = p.V[i * Size + First + f]) > 0) over++;
            if (over == 0) continue;
            if (f == LandLook.Rock) { Crags(p, put); p.Count = 0; break; }
            if (over == p.Count) { Put(p, f, put); p.Count = 0; break; }
            Piece above = Take(), below = Take();
            Split(p, _d, above, below);
            if (above.Count > 2) Put(above, f, put);
            Give(above); Give(p);
            p = below;
        }
        if (p.Count > 2) put(p, "grass");
        Give(p);
    }

    void Put(Piece p, int f, Action<Piece, string> put)
    {
        if (f != LandLook.Farm) put(p, LandLook.Kinds[f]);
        else Farm(p, put);
    }

    // ---- the rock of the mountains: large faces along two families of lines that slant up the slopes, as in the cuts beside the roads. Each face begins at a value
    // of its own, so the rock ends in steps and corners, with grass between
    readonly float[] _e = new float[24];
    static float Across(float x, float y, float z) => (x * .83f + y * .41f + z * .55f) / 23;
    static float Up(float x, float y, float z) => (y * .9f - x * .38f - z * .7f) / 33;

    void Crags(Piece whole, Action<Piece, string> put)
    {
        var p = Take();
        whole.V.AsSpan(0, whole.Count * Size).CopyTo(p.V);
        p.Count = whole.Count;
        while (p.Count > 2)
        {
            var (strip, a, rest) = Next(p, false);
            Give(p); p = rest;
            while (strip.Count > 2)
            {
                var (face, b, more) = Next(strip, true);
                Give(strip); strip = more;
                Crag(face, a, b, put);
                Give(face);
            }
            Give(strip);
        }
        Give(p);
    }

    /// <summary>What lies before the first line through a piece, the number of its strip, and the rest.</summary>
    (Piece, int, Piece) Next(Piece p, bool up)
    {
        float least = float.MaxValue, most = float.MinValue;
        for (int i = 0; i < p.Count; i++)
        {
            float x = p.V[i * Size], y = p.V[i * Size + 1], z = p.V[i * Size + 2], v = _e[i] = up ? Up(x, y, z) : Across(x, y, z);
            (least, most) = (Math.Min(least, v), Math.Max(most, v));
        }
        // what a cut left lies on the line, a little to either side
        int strip = (int)MathF.Floor(least + .001f);
        Piece rest = Take(), first = Take();
        if (most <= strip + 1.001f) { p.V.AsSpan(0, p.Count * Size).CopyTo(first.V); first.Count = p.Count; return (first, strip, rest); }
        for (int i = 0; i < p.Count; i++) _e[i] -= strip + 1;
        Split(p, _e, rest, first);
        return (first, strip, rest);
    }

    void Crag(Piece face, int a, int b, Action<Piece, string> put)
    {
        if (face.Count < 3) return;
        float from = .25f + .9f * (float)LandLook.Hash(a * 3 + 5, b);
        // and that value rises across the face, so its edge there is about straight
        float right = ((float)LandLook.Hash(a + 7, b * 3) - .5f) * 1.8f, up = ((float)LandLook.Hash(a * 5, b + 8) - .5f) * 1.8f;
        for (int i = 0; i < face.Count; i++)
        {
            float x = face.V[i * Size], y = face.V[i * Size + 1], z = face.V[i * Size + 2];
            _d[i] = face.V[i * Size + First + LandLook.Rock] - Math.Max(from + right * (Across(x, y, z) - a - .5f) + up * (Up(x, y, z) - b - .5f), .05f);
        }
        Piece rock = Take(), rest = Take();
        Split(face, _d, rock, rest);
        if (rest.Count > 2) Kinds(rest, LandLook.Rock + 1, put);
        if (rock.Count > 2)
        {
            float turn = (float)(LandLook.Hash(a, b * 7 + 1) - .5) * 1.9f, lean = (float)(LandLook.Hash(b, a * 5 + 2) - .5) * .9f;
            for (int i = 0; i < rock.Count; i++)
            {
                var n = rock.Facing(i);
                n = Vector3.Normalize(n + new Vector3(-n.Y, n.X, 0) * turn + Vector3.UnitZ * lean);
                var v = rock[i];
                (v[3], v[4], v[5]) = (n.X, n.Y, n.Z);
            }
            double sort = LandLook.Hash(a * 3 + 9, b + 4);
            put(rock, sort < .5 ? "rock" : sort < .86 ? "stone" : "ballast");
        }
        Give(rock); Give(rest);
    }

    readonly List<Spot> _villages = new();
    (double, double) _around = (1e9, 0);

    readonly float[] _x = new float[24], _y = new float[24];
    /// <summary>Where a corner is on the land that the fields are laid out on.</summary>
    static (float X, float Y) Bent(Piece p, int i) => LandLook.Bent(p.V[i * Size], p.V[i * Size + 1]) is var (x, y) ? ((float)x, (float)y) : default;

    /// <summary>The part where the value is above 0, in place of the piece. The value is of a place as Bent gives it.</summary>
    Piece Keep(Piece p, Func<float, float, float> value)
    {
        for (int i = 0; i < p.Count; i++) { var (x, y) = Bent(p, i); _d[i] = value(x, y); }
        Piece above = Take(), below = Take();
        Split(p, _d, above, below);
        Give(p); Give(below);
        return above;
    }

    /// <summary>The land of the villages, each with its own fields. No lanes between them: from a road rice, meadow and grass are the same green, and a lane there is a line that leads nowhere.</summary>
    void Farm(Piece whole, Action<Piece, string> put)
    {
        for (int i = 0; i < whole.Count; i++) (_x[i], _y[i]) = Bent(whole, i);
        double x = _x[0], y = _y[0];
        var cell = (Math.Floor(x / 180), Math.Floor(y / 180));
        if (cell != _around) { look.Villages((cell.Item1 + .5) * 180, (cell.Item2 + .5) * 180, _villages); _around = cell; }
        // most ground lies well inside the land of one village
        double first = 1e18, second = 1e18, reach = 0;
        Spot own = default;
        foreach (var v in _villages)
        {
            double d = (v.X - x) * (v.X - x) + (v.Y - y) * (v.Y - y);
            if (d < first) (second, first, own) = (first, d, v); else if (d < second) second = d;
        }
        for (int i = 1; i < whole.Count; i++) reach = Math.Max(reach, Math.Abs(_x[i] - x) + Math.Abs(_y[i] - y));
        if (Math.Sqrt(second) - Math.Sqrt(first) > 2 * reach) { Crops(whole, own, put); return; }
        Border(whole, put);
    }

    void Border(Piece whole, Action<Piece, string> put)
    {
        foreach (var v in _villages)
        {
            // how far each corner is inside the land of this village
            bool any = false;
            var close = new List<Spot>();
            foreach (var other in _villages)
            {
                if (other == v) continue;
                float least = 1e9f, most = -1e9f;
                for (int i = 0; i < whole.Count; i++) { float d = Inside(v, other, _x[i], _y[i]); least = Math.Min(least, d); most = Math.Max(most, d); }
                if (most <= 0) { any = true; break; }
                if (least < 0) close.Add(other);
            }
            if (any) continue;
            var p = Take();
            whole.V.AsSpan(0, whole.Count * Size).CopyTo(p.V);
            p.Count = whole.Count;
            foreach (var other in close) p = Keep(p, (a, b) => Inside(v, other, a, b));
            if (p.Count > 2) Crops(p, v, put);
            Give(p);
        }
        static float Inside(Spot v, Spot other, float x, float y)
        {
            double dx = other.X - v.X, dy = other.Y - v.Y, l = Math.Sqrt(dx * dx + dy * dy);
            return (float)(((v.X + other.X) / 2 - x) * dx / l + ((v.Y + other.Y) / 2 - y) * dy / l);
        }
    }

    void Crops(Piece whole, Spot v, Action<Piece, string> put)
    {
        var (turn, wide, high) = look.Fields(v);
        double c = Math.Cos(turn), s = Math.Sin(turn), u0 = 1e9, u1 = -1e9, w0 = 1e9, w1 = -1e9;
        for (int i = 0; i < whole.Count; i++)
        {
            var (x, y) = Bent(whole, i);
            double u = x * c + y * s, w = y * c - x * s;
            (u0, u1, w0, w1) = (Math.Min(u0, u), Math.Max(u1, u), Math.Min(w0, w), Math.Max(w1, w));
        }
        int a0 = (int)Math.Floor(u0 / wide), a1 = (int)Math.Floor(u1 / wide), b0 = (int)Math.Floor(w0 / high), b1 = (int)Math.Floor(w1 / high);
        if (a0 == a1 && b0 == b1)
        {
            Grown(whole, look.Crop(v, a0, b0), put);
            return;
        }
        Crossed(whole, v, put, (a0, a1, b0, b1), c, s, wide, high);
    }

    /// <summary>What is green has the same round patches as the grass around the fields: the edge of a field between two greens would be a straight line in a meadow.</summary>
    void Grown(Piece p, string crop, Action<Piece, string> put)
    {
        if (LandLook.Golden(crop)) { put(p, crop); return; }
        int over = 0;
        for (int i = 0; i < p.Count; i++) if ((_d[i] = p.V[i * Size + First + LandLook.Dark]) > 0) over++;
        if (over == 0 || over == p.Count) { put(p, over == 0 ? "rice" : "field"); return; }
        Piece dark = Take(), light = Take();
        Split(p, _d, dark, light);
        if (dark.Count > 2) put(dark, "field");
        if (light.Count > 2) put(light, "rice");
        Give(dark); Give(light);
    }

    void Crossed(Piece whole, Spot v, Action<Piece, string> put, (int A0, int A1, int B0, int B1) on, double c, double s, double wide, double high)
    {
        var (a0, a1, b0, b1) = on;
        for (int b = b0; b <= b1; b++)
            for (int a = a0; a <= a1; a++)
            {
                string crop = look.Crop(v, a, b);
                var p = Take();
                whole.V.AsSpan(0, whole.Count * Size).CopyTo(p.V);
                p.Count = whole.Count;
                if (a > a0) p = Keep(p, (x, y) => (float)(x * c + y * s - a * wide));
                if (a < a1) p = Keep(p, (x, y) => (float)((a + 1) * wide - x * c - y * s));
                if (b > b0) p = Keep(p, (x, y) => (float)(y * c - x * s - b * high));
                if (b < b1) p = Keep(p, (x, y) => (float)((b + 1) * high - y * c + x * s));
                if (p.Count > 2) Grown(p, crop, put);
                Give(p);
            }
    }
}
