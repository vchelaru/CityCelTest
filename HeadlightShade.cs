using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>What stands in the light of the headlights: for each direction the distance to the first thing, seen from above. The shader leaves the light away behind it. Costs no draws.</summary>
public sealed class HeadlightShade
{
    public const int Columns = 512;
    public const float Widest = 1.1f, Behind = 1;      // sideways per meter ahead at the last column; the point that the directions start from lies this far behind the lamps
    public readonly float[] Free;                      // meters ahead of that point, for each column
    readonly float _widest;
    Vector2 _at, _ahead;

    public HeadlightShade(int columns = Columns, float widest = Widest) => (Free, _widest) = (new float[columns], widest);

    /// <summary>at: between the lamps.</summary>
    public void Begin(Vector2 at, float heading)
    {
        _ahead = new(MathF.Cos(heading), MathF.Sin(heading));
        _at = at - _ahead * Behind;
        Array.Fill(Free, 1000);
    }

    /// <summary>One of the traffic. at: its place, which is not its middle. The tail of its kind is below 0.</summary>
    public void Car(Vector2 at, Vector2 ahead, Traffic.CarKind kind) => Box(at + ahead * (kind.Nose + kind.Tail) / 2, ahead, kind.Length / 2, kind.Half);

    public void Box(Vector2 middle, Vector2 ahead, float half, float wide)
    {
        Vector2 a = ahead * half, b = new Vector2(-ahead.Y, ahead.X) * wide;
        Side(middle + a + b, middle + a - b);
        Side(middle + a - b, middle - a - b);
        Side(middle - a - b, middle - a + b);
        Side(middle - a + b, middle + a + b);
    }

    public void Side(Vector2 p, Vector2 q)
    {
        const float least = Behind + .05f;
        p -= _at;
        q -= _at;
        p = new(Vector2.Dot(p, _ahead), p.Y * _ahead.X - p.X * _ahead.Y);
        q = new(Vector2.Dot(q, _ahead), q.Y * _ahead.X - q.X * _ahead.Y);
        if (p.X < least && q.X < least) return;
        if (p.X < least) p = Vector2.Lerp(p, q, (least - p.X) / (q.X - p.X));
        if (q.X < least) q = Vector2.Lerp(q, p, (least - q.X) / (p.X - q.X));
        float t0 = p.Y / p.X, t1 = q.Y / q.X;
        int from = Math.Max((int)MathF.Ceiling(Column(Math.Min(t0, t1))), 0), to = Math.Min((int)MathF.Floor(Column(Math.Max(t0, t1))), Free.Length - 1);
        var d = q - p;
        for (int i = from; i <= to; i++)
        {
            float t = Way(i + .5f), way = d.Y - t * d.X;
            float u = MathF.Abs(way) < 1e-6f ? 0 : Math.Clamp((t * p.X - p.Y) / way, 0, 1);
            Free[i] = Math.Min(Free[i], p.X + d.X * u);
        }
    }

    /// <summary>For a mark: how far ahead of the lamps a place is, and how far the light gets on its way there. Nothing for a place that the lamps don't point at.</summary>
    public string About(Vector2 place)
    {
        var d = place - _at;
        float ahead = Vector2.Dot(d, _ahead), way = (d.Y * _ahead.X - d.X * _ahead.Y) / ahead;
        if (ahead <= Behind || MathF.Abs(way) >= _widest) return "";
        return FormattableString.Invariant($", headlights: {ahead - Behind:F1} m ahead, they end after {Free[(int)((way / _widest + 1) / 2 * Free.Length)] - Behind:F1} m");
    }

    float Column(float t) => (t / _widest + 1) / 2 * Free.Length - .5f;
    /// <summary>Sideways per meter ahead.</summary>
    public float Way(float column) => (column / Free.Length * 2 - 1) * _widest;
}

public sealed partial class World
{
    readonly HashSet<(WorldArea, int)> _asked = new();

    /// <summary>All that stops light at the height of a lamp and lies in its reach. Fences let it through.</summary>
    public void Shade(HeadlightShade to, Vector2 at, float height, Vector2 ahead, float reach)
    {
        void Turned(Plot turned)
        {
            var (x0, x1, y0, y1) = (turned.Box.X0, turned.Box.X1, turned.Box.Y0, turned.Box.Y1);
            var (mx, my) = turned.ToLand((x0 + x1) / 2, (y0 + y1) / 2);
            to.Box(new WorldArea.Point(mx, my).From(_origin), new((float)turned.Cos, (float)turned.Sin), (float)(x1 - x0) / 2, (float)(y1 - y0) / 2);
        }
        _asked.Clear();
        const float step = 8;
        for (float x = 0; x <= reach; x += step)
            for (float y = -MathF.Ceiling((x * .4f + 4) / step) * step; y <= x * .4f + 4 + step; y += step)
            {
                var p = at + ahead * x + new Vector2(-ahead.Y, ahead.X) * y;
                double wx = (double)p.X + _origin.X, wy = (double)p.Y + _origin.Y;
                foreach (var area in Near(wx, wy))
                {
                    var (solids, walls) = area.Near(wx, wy);
                    foreach (int i in solids)
                    {
                        if (area.Misses(i, height) || area.LightPasses(i) || !_asked.Add((area, i)) || area.ParkedAs[i] is >= 0 and var car && _gone != null && _gone.Contains(area.Parked[car].Key)) continue;
                        if (area.StopsLight(i) is { } parts)
                        {
                            foreach (var part in parts) Turned(part);
                            continue;
                        }
                        if (area.IsTurned(i, out var turned))
                        {
                            Turned(turned);
                            continue;
                        }
                        var b = Near(area.Solids[i]);
                        to.Box((b.Min + b.Max) / 2, Vector2.UnitX, (b.Max.X - b.Min.X) / 2, (b.Max.Y - b.Min.Y) / 2);
                    }
                    foreach (int i in walls)
                    {
                        ref readonly var w = ref area.Walls[i];
                        if (w.Half > .09f && _asked.Add((area, ~i))) to.Side(w.A.From(_origin), w.B.From(_origin));
                    }
                }
            }
    }
}
