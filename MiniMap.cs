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
    const float Side = 512;                                       // meters
    static readonly float Leave = Side / 2 - 125;                  // this far from the middle the rim is still on the texture

    readonly GraphicsDevice _device;
    readonly RenderTarget2D _picture;
    readonly BasicEffect _paint, _show;
    readonly VertexPositionColorTexture[] _disc = new VertexPositionColorTexture[Corners * 3];
    VertexPositionColor[] _corners = new VertexPositionColor[6 * 4096];
    int _count, _level;
    Flat? _middle;                                               // of the land on the texture, in whole meters
    bool _hasSlabs;
    MiniMapLand[] _lands = [];
    MiniMapPlace[] _places = [];
    int _levels;

    public MiniMap(GraphicsDevice device)
    {
        _device = device;
#if VULKAN || DX
        // issue 105: MonoGame's Vulkan gives the multisampled image the mip levels too, which Metal refuses, and MonoGame's DirectX fails to make the picture that it resolves into
        // (E_INVALIDARG in RenderTarget2D.ResolveSubresource). Without them here.
        _picture = new RenderTarget2D(device, Pixels, Pixels, false, SurfaceFormat.Color, DepthFormat.None, 4, RenderTargetUsage.DiscardContents);
#else
        _picture = new RenderTarget2D(device, Pixels, Pixels, true, SurfaceFormat.Color, DepthFormat.None, 4, RenderTargetUsage.DiscardContents);
#endif
        _paint = new BasicEffect(device) { VertexColorEnabled = true, Projection = Matrix.CreateOrthographic(Side, Side, -1, 1) };
        _show = new BasicEffect(device) { VertexColorEnabled = true, TextureEnabled = true, Texture = _picture };
    }

    /// <summary>What there is to paint.</summary>
    public MiniMapLand[] Lands
    {
        set
        {
            if (value.SequenceEqual(_lands)) return;
            _lands = value;
            _places = value.SelectMany(l => l.Places).ToArray();
            _levels = value.Select(l => l.Levels).DefaultIfEmpty().Max();
            _middle = null;
        }
    }

    /// <summary>The way the picture looks over the land, in radians: that is up on the dial. The game says it every frame, from the eye and what it looks at.</summary>
    public float Looks { get; set; }

    MiniMapView View(in CarState car, Flat from, MiniMapPlace[] places) => new(car.Origin - from + car.Position, Looks, MiniMapView.AheadAt(places, car.InWorld));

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
        var (x0, y0) = MiniMapLand.At(middle - new Flat((Side + MiniMapLand.Cell) / 2));
        var (x1, y1) = MiniMapLand.At(middle + new Flat((Side + MiniMapLand.Cell) / 2));
        for (int n = 0; n < MiniMapLand.LayerCount; n++)
        foreach (var land in _lands)
        {
            var layer = land.Layers[n];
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
        Capture.ToScreen(_device);

        // edge: only its dark edge. strong: less than 1 lets what is below show through
        void Fill(int level, bool edge, float strong)
        {
            foreach (var land in _lands)
            foreach (var (top, at, color) in land.Slabs)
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
            foreach (var land in _lands)
            foreach (var (top, at, color) in land.Slabs)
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

    /// <summary>How far to turn the arrow of something that points this way in the world; see MiniMapView.</summary>
    public float Turn(float heading) => MiniMapView.Turn(Looks, heading);

    /// <summary>Meters from the car within which everything on the dial is.</summary>
    public float Reach(in CarState car) => _middle is { } from ? View(car, from, _places).Radius * (1 + MiniMapView.Low) : 0;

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
