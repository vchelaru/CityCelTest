using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// Slides the reflections on the windows of the driven car sideways as it turns: each pane's stripes stand toward the side the sun is on,
/// and are wider the more the pane faces it. They follow the sine and cosine of that angle, so they come around without a jump.
/// </summary>
public sealed class CarSheen
{
    const float Wider = .35f;                // and thinner on the side away from the sun, as a share of the width
    const float Margin = .03f;               // meters of glass left free beside them

    /// <summary>A corner of a stripe: the middle of the stripe at its height, and how far to the side of that it is.</summary>
    readonly record struct Corner(int Vertex, Vector3 Middle, float Side);
    /// <summary>The stripes of one pane. Out: level, away from the car. Side: level, along the glass. Center and Reach: how far they move along it, in meters.</summary>
    sealed record Pane(Vector3 Out, Vector3 Side, Corner[] Corners, float Center, float Reach);

    readonly CelModel _model;
    readonly Pane[] _panes;

    public CarSheen(CelModel model, Palette palette)
    {
        _model = model;
        var glass = new[] { palette["glass"].Shade, palette["glassdark"].Shade };
        var stripes = model.Parts(CelModel.IsReflection);
        _panes = model.Parts(v => glass.Contains(v.Shade)).Select(pane => Read(pane, stripes)).OfType<Pane>().ToArray();
    }

    /// <summary>Null when no stripes lie on this piece of glass.</summary>
    Pane? Read(int[] glass, List<int[]> stripes)
    {
        Vector3 At(int i) => _model.Corners[_model.Index[i]].Position;
        var normal = Vector3.Normalize(Vector3.Cross(At(glass[2]) - At(glass[0]), At(glass[1]) - At(glass[0])));
        var painted = _model.Corners[_model.Index[glass[0]]].Normal.ToVector4();
        if (Vector3.Dot(normal, new(painted.X, painted.Y, painted.Z)) < 0) normal = -normal;
        var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, normal));
        var up = Vector3.Cross(normal, side);
        // the free glass on both sides of a point, level with it; below 0 when it is not over this pane
        (float Left, float Right) Room(Vector3 p)
        {
            float height = Vector3.Dot(p - At(glass[0]), normal), left = float.PositiveInfinity, right = float.NegativeInfinity;
            if (height is < 0 or > .03f) return (-1, -1);
            for (int i = 0; i < glass.Length; i++)
            {
                Vector3 a = At(glass[i]) - p, b = At(glass[i % 3 == 2 ? i - 2 : i + 1]) - p;
                float u = Vector3.Dot(a, up), v = Vector3.Dot(b, up);
                if (u > 0 == v > 0) continue;
                float x = MathHelper.Lerp(Vector3.Dot(a, side), Vector3.Dot(b, side), u / (u - v));
                (left, right) = (Math.Min(left, x), Math.Max(right, x));
            }
            return (-left, right);
        }
        var corners = new List<Corner>();
        float left = float.PositiveInfinity, right = float.PositiveInfinity;
        foreach (var stripe in stripes)
        {
            var own = stripe.Select(i => _model.Index[i]).Distinct().ToArray();
            if (own.Any(v => Room(_model.Corners[v].Position) is { Left: < 0 } or { Right: < 0 })) continue;
            foreach (int v in own)
            {
                var p = _model.Corners[v].Position;
                var other = own.Where(o => o != v).Select(o => _model.Corners[o].Position).MinBy(o => MathF.Abs(o.Z - p.Z));
                var corner = new Corner(v, (p + other) / 2, Vector3.Dot(p - other, side) / 2);
                var room = Room(corner.Middle + side * corner.Side * (1 + Wider));
                (left, right) = (Math.Min(left, room.Left - Margin), Math.Min(right, room.Right - Margin));
                corners.Add(corner);
            }
        }
        return corners.Count == 0 ? null : new(Vector3.Normalize(new Vector3(normal.X, normal.Y, 0)), side, corners.ToArray(), (right - left) / 2, (right + left) / 2);
    }

    /// <summary>heading: of the car, in radians. sun: toward it.</summary>
    public void Turn(float heading, Vector3 sun)
    {
        if (_panes.Length == 0) return;
        var toward = Vector3.TransformNormal(Vector3.Normalize(new Vector3(sun.X, sun.Y, 0)), Matrix.CreateRotationZ(-heading));      // as the car sees it
        foreach (var p in _panes)
        {
            float along = p.Center + p.Reach * Vector3.Dot(toward, p.Side), wide = 1 + Wider * Vector3.Dot(toward, p.Out);
            foreach (var c in p.Corners) _model.Corners[c.Vertex].Position = c.Middle + p.Side * (along + c.Side * wide);
        }
        int first = _panes.Min(p => p.Corners.Min(c => c.Vertex)), last = _panes.Max(p => p.Corners.Max(c => c.Vertex));
        _model.Moved(first, last - first + 1);
    }
}
