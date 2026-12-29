using CityGen;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// Cuts the triangles of the ground along the lines where one kind of ground meets another. Each corner has values that are above 0 where a kind
/// is; between corners they are straight, so a border is a line through the triangles and not a row of squares. The same edge is cut in the same places
/// from both sides. No graphics.
/// </summary>
sealed class LandCut(LandLook look, bool near)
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
    public void Kinds(Piece whole, Action<Piece, string> put)
    {
        var p = Take();
        whole.V.AsSpan(0, whole.Count * Size).CopyTo(p.V);
        p.Count = whole.Count;
        for (int f = 0; f < LandLook.Kinds.Length && p.Count > 2; f++)
        {
            int over = 0;
            for (int i = 0; i < p.Count; i++) if ((_d[i] = p.V[i * Size + First + f]) > 0) over++;
            if (over == 0) continue;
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

    const float Lane = 2.2f;
    readonly List<Spot> _villages = new();
    (double, double) _around = (1e9, 0);

    /// <summary>Of what lies on one side of a line: keeps the part where the value is above 0, and gives the other to put when it has a kind.</summary>
    Piece Keep(Piece p, Func<float, float, float> value, Action<Piece, string>? put = null, string? kind = null)
    {
        for (int i = 0; i < p.Count; i++) _d[i] = value(p.V[i * Size], p.V[i * Size + 1]);
        Piece above = Take(), below = Take();
        Split(p, _d, above, below);
        if (kind != null && below.Count > 2) put!(below, kind);
        Give(p); Give(below);
        return above;
    }

    /// <summary>The land of the villages, each with its own fields, and with lanes between them.</summary>
    void Farm(Piece whole, Action<Piece, string> put)
    {
        double x = whole.V[0], y = whole.V[1];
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
        for (int i = 1; i < whole.Count; i++) reach = Math.Max(reach, Math.Abs(whole.V[i * Size] - x) + Math.Abs(whole.V[i * Size + 1] - y));
        if (Math.Sqrt(second) - Math.Sqrt(first) > 2 * (reach + Lane)) { Crops(whole, own, put); return; }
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
                for (int i = 0; i < whole.Count; i++) { float d = Inside(v, other, whole.V[i * Size], whole.V[i * Size + 1]); least = Math.Min(least, d); most = Math.Max(most, d); }
                if (most <= 0) { any = true; break; }
                if (least < Lane) close.Add(other);
            }
            if (any) continue;
            var p = Take();
            whole.V.AsSpan(0, whole.Count * Size).CopyTo(p.V);
            p.Count = whole.Count;
            foreach (var other in close) p = Keep(p, (a, b) => Inside(v, other, a, b));
            if (near) foreach (var other in close) p = Keep(p, (a, b) => Inside(v, other, a, b) - Lane, put, "dirt");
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
        const double lane = 1.6;
        var (turn, wide, high) = look.Fields(v);
        double c = Math.Cos(turn), s = Math.Sin(turn), u0 = 1e9, u1 = -1e9, w0 = 1e9, w1 = -1e9;
        for (int i = 0; i < whole.Count; i++)
        {
            double x = whole.V[i * Size], y = whole.V[i * Size + 1], u = x * c + y * s, w = y * c - x * s;
            (u0, u1, w0, w1) = (Math.Min(u0, u), Math.Max(u1, u), Math.Min(w0, w), Math.Max(w1, w));
        }
        int a0 = (int)Math.Floor(u0 / wide), a1 = (int)Math.Floor(u1 / wide), b0 = (int)Math.Floor(w0 / high), b1 = (int)Math.Floor(w1 / high);
        if (a0 == a1 && b0 == b1 && !(near && w0 < b0 * high + lane))
        {
            double mu = (a0 + .5) * wide, mw = (b0 + .5) * high;
            put(whole, look.Crop(v, a0, b0, mu * c - mw * s, mu * s + mw * c));
            return;
        }
        Crossed(whole, v, put, (a0, a1, b0, b1), w0, c, s, wide, high);
    }

    void Crossed(Piece whole, Spot v, Action<Piece, string> put, (int A0, int A1, int B0, int B1) on, double w0, double c, double s, double wide, double high)
    {
        const double lane = 1.6;
        var (a0, a1, b0, b1) = on;
        for (int b = b0; b <= b1; b++)
            for (int a = a0; a <= a1; a++)
            {
                double mu = (a + .5) * wide, mw = (b + .5) * high;
                string crop = look.Crop(v, a, b, mu * c - mw * s, mu * s + mw * c);
                var p = Take();
                whole.V.AsSpan(0, whole.Count * Size).CopyTo(p.V);
                p.Count = whole.Count;
                if (a > a0) p = Keep(p, (x, y) => (float)(x * c + y * s - a * wide));
                if (a < a1) p = Keep(p, (x, y) => (float)((a + 1) * wide - x * c - y * s));
                if (b > b0) p = Keep(p, (x, y) => (float)(y * c - x * s - b * high));
                if (b < b1) p = Keep(p, (x, y) => (float)((b + 1) * high - y * c + x * s));
                if (near && w0 < b * high + lane) p = Keep(p, (x, y) => (float)(y * c - x * s - b * high - lane), put, "dirt");
                if (p.Count > 2) put(p, crop);
                Give(p);
            }
    }
}
