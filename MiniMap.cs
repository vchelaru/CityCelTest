using CarPhysics;
using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// The land in the round map of the dashboard. The land around the car is painted into a texture, north up, and only again when the car comes near its edge
/// or to another level. Every frame draws one disc of it, turned.
/// </summary>
public sealed class MiniMap : IDisposable
{
    const int Pixels = 1024, Corners = 64;
    const float Side = 512, Cell = 128;                           // meters
    static readonly float Leave = Side / 2 - 125;                  // this far from the middle the rim is still on the texture

    enum Layer { Ground, TrackEdge, Track, Road, Grove, Edge, Building }
    readonly record struct Quad(Flat A, Flat B, Flat C, Flat D, Color Color);

    /// <summary>What to paint of one layer: large pieces, and the others by the cell that their middle is in.</summary>
    sealed class Pieces
    {
        public readonly List<Quad> Large = new();
        public readonly Dictionary<(int, int), List<Quad>> Small = new();
    }
    readonly Pieces[] _layers = Enum.GetValues<Layer>().Select(_ => new Pieces()).ToArray();
    readonly List<(Slab Top, int Level, Color Color)> _slabs = new();
    readonly MiniMapPlace[] _places;
    int _levels;

    readonly GraphicsDevice _device;
    readonly RenderTarget2D _picture;
    readonly BasicEffect _paint, _show;
    readonly VertexPositionColorTexture[] _disc = new VertexPositionColorTexture[Corners * 3];
    VertexPositionColor[] _corners = new VertexPositionColor[6 * 4096];
    int _count, _level;
    Flat? _middle;                                               // of the land on the texture, in whole meters
    bool _hasSlabs;

    public MiniMap(GraphicsDevice device, Region region)
    {
        _device = device;
        _picture = new RenderTarget2D(device, Pixels, Pixels, true, SurfaceFormat.Color, DepthFormat.None, 4, RenderTargetUsage.DiscardContents);
        _paint = new BasicEffect(device) { VertexColorEnabled = true, Projection = Matrix.CreateOrthographic(Side, Side, -1, 1) };
        _show = new BasicEffect(device) { VertexColorEnabled = true, TextureEnabled = true, Texture = _picture };

        _places = MiniMapPlace.In(region);
        CityMap.Shape? run = null;                               // ground in small squares: as one piece as long as it goes on
        foreach (var s in CityMap.Shapes(region))
        {
            if (run is { } r)
            {
                if (s.On == CityMap.On.Ground && s.Top == null && r.Color == s.Color && r.X == s.X && r.Length == s.Length && Math.Abs(s.Y - s.Width / 2 - r.Y - r.Width / 2) < .01)
                {
                    run = r with { Y = r.Y + s.Width / 2, Width = r.Width + s.Width };
                    continue;
                }
                Add(Layer.Ground, r, 0, r.Color);
                run = null;
            }
            if (s.Top is { } top)
            {
                int of = 1;
                foreach (var p in _places) if (p.Land.Contains(s.X, s.Y)) of = p.Levels;
                int level = MiniMapView.Level((top.A.Z + top.B.Z + top.C.Z + top.D.Z) / 4, of);
                _slabs.Add((top, level, s.Color));
                _levels = Math.Max(_levels, level + 1);
            }
            else if (s.On == CityMap.On.Ground) run = s;
            else if (s.On == CityMap.On.Track)
            {
                Add(Layer.TrackEdge, s, 1, new Color(150, 118, 78));
                Add(Layer.Track, s, 0, s.Color);
            }
            else if (s.On == CityMap.On.Road) Add(Layer.Road, s, 1.2f, s.Color);
            else if (s.On == CityMap.On.Grove) Add(Layer.Grove, s, 0, s.Color);
            else if (s.On == CityMap.On.Building)
            {
                // houses that nearly touch become one block, with one line around it
                Add(Layer.Edge, s, 2.4f, new Color(96, 100, 116));
                Add(Layer.Building, s, 1.3f, Color.Lerp(s.Color, new Color(236, 236, 226), s.Color == CityMap.Landmark ? .1f : .45f));
            }
        }
        if (run is { } last) Add(Layer.Ground, last, 0, last.Color);
    }

    void Add(Layer layer, CityMap.Shape s, float grow, Color color)
    {
        Flat middle = new((float)s.X, (float)s.Y), along = new Flat(s.Way.X, s.Way.Y) * (s.Length / 2 + grow), across = new Flat(-s.Way.Y, s.Way.X) * (s.Width / 2 + grow);
        var quad = new Quad(middle - along - across, middle + along - across, middle + along + across, middle - along + across, color);
        var to = _layers[(int)layer];
        if (along.Length() + across.Length() > Cell / 2) to.Large.Add(quad);
        else (to.Small.TryGetValue(At(middle), out var list) ? list : to.Small[At(middle)] = new()).Add(quad);
    }

    static (int, int) At(Flat p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));

    static MiniMapView View(in CarState car, Flat from, MiniMapPlace[] places) => new(car.Origin - from + car.Position, car.Heading, MiniMapView.AheadAt(places, car.InWorld));

    /// <summary>Paints the land around the car if it has to. Before anything else of a frame, as it draws into a texture.</summary>
    public void Prepare(in CarState car)
    {
        int level = MiniMapView.Level(_places, car.InWorld, car.Height, _level);
        bool other = level != _level;
        _level = level;
        if (_middle is { } m)
        {
            var off = car.Origin - m + car.Position;
            if (Math.Max(MathF.Abs(off.X), MathF.Abs(off.Y)) < Leave && !(other && _hasSlabs)) return;
        }
        Paint(new(MathF.Round(car.InWorld.X), MathF.Round(car.InWorld.Y)));
    }

    void Paint(Flat middle)
    {
        _middle = middle;
        _count = 0;
        var (x0, y0) = At(middle - new Flat(Side / 2 + Cell / 2));
        var (x1, y1) = At(middle + new Flat(Side / 2 + Cell / 2));
        foreach (var layer in _layers)
        {
            foreach (var q in layer.Large) Put(q.A - middle, q.B - middle, q.C - middle, q.D - middle, q.Color);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    if (layer.Small.TryGetValue((x, y), out var list))
                        foreach (var q in list) Put(q.A - middle, q.B - middle, q.C - middle, q.D - middle, q.Color);
        }
        // levels: the other ones pale, then the car's own in full color, and over it only the edges of what is above
        int before = _count;
        for (int level = 0; level < _levels; level++)
            if (level != _level) { Fill(level, false, .55f); Lines(level); }
        Fill(_level, true, 1);
        Fill(_level, false, 1);
        for (int level = _level + 1; level < _levels; level++) Lines(level);
        _hasSlabs = _count > before;

        _device.SetRenderTarget(_picture);
        _device.Clear(CityMap.Grass);
        (_device.BlendState, _device.DepthStencilState, _device.RasterizerState) = (BlendState.AlphaBlend, DepthStencilState.None, RasterizerState.CullNone);
        _paint.CurrentTechnique.Passes[0].Apply();
        if (_count > 0) _device.DrawUserPrimitives(PrimitiveType.TriangleList, _corners, 0, _count / 3);
        _device.SetRenderTarget(null);

        // edge: only its dark edge. strong: less than 1 lets what is below show through
        void Fill(int level, bool edge, float strong)
        {
            foreach (var (top, at, color) in _slabs)
            {
                if (at != level) continue;
                Flat a = new(top.A.X - middle.X, top.A.Y - middle.Y), b = new(top.B.X - middle.X, top.B.Y - middle.Y), c = new(top.C.X - middle.X, top.C.Y - middle.Y), d = new(top.D.X - middle.X, top.D.Y - middle.Y);
                if (!edge) { Put(a, b, c, d, color * strong); continue; }
                Line(a, b, 2, Ink);
                Line(c, d, 2, Ink);
                Line(b, c, 2, Ink);
                Line(d, a, 2, Ink);
            }
        }
        void Lines(int level)
        {
            foreach (var (top, at, color) in _slabs)
            {
                if (at != level) continue;
                Flat a = new(top.A.X - middle.X, top.A.Y - middle.Y), b = new(top.B.X - middle.X, top.B.Y - middle.Y), c = new(top.C.X - middle.X, top.C.Y - middle.Y), d = new(top.D.X - middle.X, top.D.Y - middle.Y);
                Line(a, b, .8f, color);
                Line(c, d, .8f, color);
                if (!top.Closed) continue;
                Line(b, c, .8f, color);
                Line(d, a, .8f, color);
            }
        }
    }

    static readonly Color Ink = new(26, 28, 44);

    void Line(Flat a, Flat b, float width, Color color)
    {
        if (Flat.DistanceSquared(a, b) < 1e-4f) return;
        var along = Flat.Normalize(b - a) * (width / 2);
        var side = new Flat(-along.Y, along.X);
        Put(a - along - side, b + along - side, b + along + side, a - along + side, color);
    }

    void Put(Flat a, Flat b, Flat c, Flat d, Color color)
    {
        const float half = Side / 2;
        if (MathF.Min(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X)) > half || MathF.Max(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X)) < -half
            || MathF.Min(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, d.Y)) > half || MathF.Max(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, d.Y)) < -half) return;
        if (_count + 6 > _corners.Length) Array.Resize(ref _corners, _corners.Length * 2);
        Corner(a); Corner(b); Corner(c); Corner(a); Corner(c); Corner(d);
        void Corner(Flat p) => _corners[_count++] = new(new(p.X, p.Y, 0), color);
    }

    /// <summary>Where a place of the land is on the dial; see MiniMapView.</summary>
    public Flat ToDial(in CarState car, Flat land) => _middle is { } from ? View(car, from, _places).ToDial(land - from) : default;

    /// <summary>The disc, in pixels of the window. light: what white looks like now.</summary>
    public void Draw(in CarState car, Vector2 middle, float radius, Color light)
    {
        if (_middle is not { } from) return;
        var view = View(car, from, _places);
        for (int i = 0; i < Corners; i++)
        {
            Set(i * 3, Flat.Zero);
            Set(i * 3 + 1, Rim(i));
            Set(i * 3 + 2, Rim(i + 1));
        }
        var window = _device.Viewport;
        _show.Projection = Matrix.CreateOrthographicOffCenter(0, window.Width, window.Height, 0, -1, 1);
        (_device.BlendState, _device.DepthStencilState, _device.RasterizerState, _device.SamplerStates[0]) = (BlendState.Opaque, DepthStencilState.None, RasterizerState.CullNone, Smooth);
        _show.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _disc, 0, Corners);

        static Flat Rim(int i) { var (s, c) = MathF.SinCos(i * MathF.Tau / Corners); return new(c, s); }
        void Set(int i, Flat dial)
        {
            var land = view.ToLand(dial);
            _disc[i] = new(new(middle.X + dial.X * radius, middle.Y + dial.Y * radius, 0), light, new(.5f + land.X / Side, .5f - land.Y / Side));
        }
    }

    // the texture is finer than the small windows need: a little sharper than usual
    static readonly SamplerState Smooth = new() { Filter = TextureFilter.Linear, AddressU = TextureAddressMode.Clamp, AddressV = TextureAddressMode.Clamp, MipMapLevelOfDetailBias = -.5f };

    public void Dispose()
    {
        _picture.Dispose();
        _paint.Dispose();
        _show.Dispose();
    }
}
