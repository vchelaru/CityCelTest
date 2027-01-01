using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Traffic;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>Draws the way to where a quest leads on a map: a band with an edge along the roads, and dots from the last road to the place itself.</summary>
sealed class RouteLine : IDisposable
{
    const int Pixels = 64;
    const float Wider = 1.3f;                              // than the maps ask for, to stand out from the roads
    readonly GraphicsDevice _device;
    readonly BasicEffect _paint;
    readonly Texture2D _band, _dot;
    VertexPositionColorTexture[] _corners = new VertexPositionColorTexture[6 * 1024];
    int _count;
    readonly List<Flat> _line = new(2048);                 // in pixels of the window

    public RouteLine(GraphicsDevice device)
    {
        _device = device;
        _paint = new BasicEffect(device) { TextureEnabled = true, VertexColorEnabled = true };
        // magenta, which nothing else on the maps has, with a white edge: across the band, and from the middle of a dot
        _band = Make((x, _) => MathF.Abs(x));
        _dot = Make((x, y) => MathF.Sqrt(x * x + y * y));
    }

    Texture2D Make(Func<float, float, float> away)
    {
        var texture = new Texture2D(_device, Pixels, Pixels, true, SurfaceFormat.Color);
        for (int level = 0, size = Pixels; size > 0; level++, size /= 2)
        {
            const int parts = 4;
            int fine = Pixels / size * parts;
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                var sum = Vector4.Zero;
                for (int k = 0; k < fine * fine; k++)
                {
                    float off = away(((i % size) + (k % fine + .5f) / fine) / size * 2 - 1, ((i / size) + (k / fine + .5f) / fine) / size * 2 - 1);
                    if (off < .94f) sum += (off < .64f ? new Color(236, 0, 140) : Color.White).ToVector4();
                }
                pixels[i] = new Color(sum / (fine * fine));
            }
            texture.SetData(level, null, pixels, 0, pixels.Length);
        }
        return texture;
    }

    /// <summary>On the round map. middle, radius: of its disc, in pixels of the window. wide: of the band.</summary>
    public void Draw(Route route, MiniMap map, in CarPhysics.CarState car, Vector2 middle, float radius, float wide)
    {
        if (!route.Leads) return;
        wide *= Wider;
        Begin();
        if (map.ToDial(car, route.Start) is var start && start.Length() < 1) Dot(On(start), wide / 2);
        Show(_dot);
        // most of a long way is far outside
        float around = map.Reach(car);
        var at = car.InWorld;
        var a = route.Start;
        for (int i = route.First; i < route.Points.Count; i++)
        {
            var b = route.Points[i];
            if (Flat.Distance(at, b) < around + Flat.Distance(a, b))
            {
                Flat p = map.ToDial(car, a), q = map.ToDial(car, b);
                if (Clip(ref p, ref q))
                {
                    if (_line.Count > 0 && Flat.DistanceSquared(_line[^1], On(p)) > .01f) Band(wide);
                    if (_line.Count == 0) _line.Add(On(p));
                    _line.Add(On(q));
                }
            }
            a = b;
        }
        Band(wide);
        Show(_band);
        Flat last = map.ToDial(car, a), goal = map.ToDial(car, route.Goal);
        if (last.Length() < 1) Dot(On(last), wide / 2);
        if (Clip(ref last, ref goal)) Dots(On(last), On(goal), wide);
        Show(_dot);

        Flat On(Flat dial) => new(middle.X + dial.X * radius, middle.Y + dial.Y * radius);
    }

    /// <summary>On the map of the whole land.</summary>
    /// <summary>window: its size, which the view counts in. What is drawn into can have another.</summary>
    public void Draw(Route route, MapView view, float wide, Point window)
    {
        if (!route.Leads) return;
        wide *= Wider;
        Begin(window);
        _line.Add(view.ToPicture(route.Start.X, route.Start.Y));
        int end = route.Points.Count - 1;
        for (int i = route.First; i <= end; i++)
            if (view.ToPicture(route.Points[i].X, route.Points[i].Y) is var p && (i == end || Flat.Distance(p, _line[^1]) > 1.5f)) _line.Add(p);
        var last = _line[^1];
        Dot(_line[0], wide / 2);
        Dot(last, wide / 2);
        Show(_dot);
        Band(wide);
        Show(_band);
        Dots(last, view.ToPicture(route.Goal.X, route.Goal.Y), wide);
        Show(_dot);
    }

    void Begin(Point? size = null)
    {
        var window = size ?? new Point(_device.Viewport.Width, _device.Viewport.Height);
        _paint.Projection = Matrix.CreateOrthographicOffCenter(0, window.X, window.Y, 0, -1, 1);
        (_device.BlendState, _device.DepthStencilState, _device.RasterizerState, _device.SamplerStates[0]) = (BlendState.AlphaBlend, DepthStencilState.None, RasterizerState.CullNone, SamplerState.LinearClamp);
        _line.Clear();
        _count = 0;
    }

    /// <summary>What of a stretch is on the disc.</summary>
    static bool Clip(ref Flat p, ref Flat q)
    {
        var d = q - p;
        float a = d.LengthSquared(), b = Flat.Dot(p, d), c = p.LengthSquared() - 1;
        if (a < 1e-10f) return false;
        float root = b * b - a * c;
        if (root <= 0) return false;
        root = MathF.Sqrt(root);
        float from = MathF.Max((-b - root) / a, 0), to = MathF.Min((-b + root) / a, 1);
        if (from >= to) return false;
        (p, q) = (p + d * from, p + d * to);
        return true;
    }

    /// <summary>The line so far as a band, and then a new one.</summary>
    void Band(float wide)
    {
        for (int i = _line.Count - 1; i > 0; i--) if (Flat.DistanceSquared(_line[i], _line[i - 1]) < .01f) _line.RemoveAt(i);
        float half = wide / 2;
        Flat before = default;
        for (int i = 0; i < _line.Count && _line.Count > 1; i++)
        {
            Flat a = Side(Math.Max(i, 1)), b = Side(Math.Min(i + 1, _line.Count - 1)), side = a + b;
            // in a bend a little longer, so that the band keeps its width
            side = side.LengthSquared() < .5f ? b : side / MathF.Max(Flat.Dot(side, a), 1);
            side *= half;
            if (i > 0) Quad(_line[i - 1] - before, _line[i - 1] + before, _line[i] + side, _line[i] - side, .5f, .5f);
            before = side;
        }
        _line.Clear();

        Flat Side(int i) { var d = Flat.Normalize(_line[i] - _line[i - 1]); return new(-d.Y, d.X); }
    }

    void Dots(Flat from, Flat to, float wide)
    {
        float far = Flat.Distance(from, to);
        for (float at = wide * 1.15f; at < far; at += wide * 1.15f) Dot(from + (to - from) * (at / far), wide * .42f);
    }

    void Dot(Flat at, float r) => Quad(at + new Flat(-r, -r), at + new Flat(r, -r), at + new Flat(r, r), at + new Flat(-r, r), 0, 1);

    /// <summary>from, to: of the height of the texture. A band has the same everywhere along it, or short pieces of it would be blurred.</summary>
    void Quad(Flat a, Flat b, Flat c, Flat d, float from, float to)
    {
        if (_count + 6 > _corners.Length) Array.Resize(ref _corners, _corners.Length * 2);
        Corner(a, 0, from); Corner(b, 1, from); Corner(c, 1, to); Corner(a, 0, from); Corner(c, 1, to); Corner(d, 0, to);
        void Corner(Flat p, float across, float along) => _corners[_count++] = new(new(p.X, p.Y, 0), Color.White, new(across, along));
    }

    void Show(Texture2D texture)
    {
        if (_count > 0)
        {
            _paint.Texture = texture;
            _paint.CurrentTechnique.Passes[0].Apply();
            _device.DrawUserPrimitives(PrimitiveType.TriangleList, _corners, 0, _count / 3);
        }
        _count = 0;
    }

    public void Dispose()
    {
        _paint.Dispose();
        _band.Dispose();
        _dot.Dispose();
    }
}
