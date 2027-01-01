using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// The sharp picture of the part of the land that the open map shows, with some land around it, made like that of the round map. Another thread works out what is on it.
/// Until it is there the last one is drawn larger or smaller, over the picture of the whole land.
/// </summary>
sealed class MapDetail(GraphicsDevice device) : IDisposable
{
    const int Most = 4096;                                         // pixels of a side that every graphics card can do
    const float More = .25f;                                       // of the window, on each side

    sealed record Made(MapView View, Point Size, Color[]? Relief, Point Rough, VertexPositionColor[] Corners, int Count);

    BasicEffect? _paint;
    RenderTarget2D? _picture;
    MapView _view;                                                // of the picture
    Task<Made>? _coming;
    Region? _of, _comingOf;                                       // what they show

    /// <summary>What is on the screen is as sharp as it gets.</summary>
    public bool Sharp { get; private set; }

    /// <summary>Paints the picture if it is worked out, and asks for the next one if this one doesn't fit. Before anything else of a frame, as it draws into a texture.</summary>
    public void Prepare(MapView view, Point window, bool moves, MiniMapLand[] lands, MapWater water, float unit)
    {
        var region = water.Region;
        if (_coming is { IsCompleted: true } done)
        {
            _coming = null;
            var made = done.GetAwaiter().GetResult();
            if (_comingOf == region) { Paint(made); _of = region; }
        }
        bool there = _picture != null && _of == region, covers = false;
        var margin = new Point(Math.Max(Math.Min((int)(window.X * More), (Most - window.X) / 2), 0), Math.Max(Math.Min((int)(window.Y * More), (Most - window.Y) / 2), 0));
        double by = there ? view.Scale / _view.Scale : 0;
        if (there)
        {
            var (seen, has) = (view.Seen(window.X, window.Y), _view.Seen(_picture!.Width, _picture.Height));
            double spare = moves ? margin.X * .4 / view.Scale : -1 / view.Scale;
            covers = seen.X0 - spare > has.X0 && seen.X1 + spare < has.X1 && seen.Y0 - spare > has.Y0 && seen.Y1 + spare < has.Y1;
        }
        Sharp = covers && Math.Abs(by - 1) < 1e-6;
        if (_coming != null || (moves ? covers && by is > .8 and < 1.25 : Sharp)) return;
        var size = new Point(window.X + 2 * margin.X, window.Y + 2 * margin.Y);
        _comingOf = region;
        _coming = Beside.Do(Make(view.Move(new(margin.X, margin.Y)), size, lands, water, unit));
    }

    /// <summary>Waits for the sharp picture, for the ones that citycli takes.</summary>
    public void Finish(MapView view, Point window, MiniMapLand[] lands, MapWater water, float unit)
    {
        for (int i = 0; i < 3; i++)
        {
            Prepare(view, window, false, lands, water, unit);
            if (Sharp) return;
            Beside.Wait(_coming!);
        }
    }

    public void Draw(SpriteBatch sprites, MapView view, Region region)
    {
        if (_picture == null || _of != region) return;
        sprites.Draw(_picture, (Vector2)view.ToPicture(_view.X0, _view.Y1), null, Color.White, 0, Vector2.Zero, (float)(view.Scale / _view.Scale), SpriteEffects.None, 0);
    }

    static IEnumerable<Made?> Make(MapView view, Point size, MiniMapLand[] lands, MapWater water, float unit)
    {
        var region = water.Region;
        // the ground is smooth: half as many pixels each way are enough
        var rough = new Point(size.X / 2, size.Y / 2);
        Color[]? relief = null;
        if (water.Hills is { } hills) foreach (var step in MapRelief.Making(hills, view with { Scale = view.Scale / 2 }, rough, water)) { relief = step; if (step == null) yield return null; }
        var corners = new VertexPositionColor[6 * 8192];
        int count = 0, n = 0;
        var land = view.Seen(size.X, size.Y);
        Vector2 On(float x, float y) => view.ToPicture(x, y);
        var (x0, y0) = MiniMapLand.At(new((float)land.X0 - MiniMapLand.Cell / 2, (float)land.Y0 - MiniMapLand.Cell / 2));
        var (x1, y1) = MiniMapLand.At(new((float)land.X1 + MiniMapLand.Cell / 2, (float)land.Y1 + MiniMapLand.Cell / 2));
        for (int layer = 0; layer < MiniMapLand.LayerCount; layer++)
        {
            foreach (var of in lands)
            {
                foreach (var q in of.Layers[layer].Large) Lie(q);
                foreach (var ((x, y), list) in of.Layers[layer].Small)
                {
                    if (x < x0 || x > x1 || y < y0 || y > y1) continue;
                    foreach (var q in list)
                    {
                        if (++n % 2000 == 0) yield return null;
                        Lie(q);
                    }
                }
            }
            if (layer == 0 && region.Plan.Land?.Land is { } on) MapRelief.Rivers(Stroke, on, view, unit, water);
        }
        foreach (var (top, _, color) in lands.SelectMany(l => l.Slabs).OrderBy(s => s.Level))
        {
            Vector2 a = On(top.A.X, top.A.Y), b = On(top.B.X, top.B.Y), c = On(top.C.X, top.C.Y), d = On(top.D.X, top.D.Y);
            Put(a, b, c, d, color);
            float edge = Math.Min((float)view.Scale, 1.5f * unit);
            Stroke(a, b, edge, WorldMap.Ink);
            Stroke(c, d, edge, WorldMap.Ink);
            if (!top.Closed) continue;
            Stroke(b, c, edge, WorldMap.Ink);
            Stroke(d, a, edge, WorldMap.Ink);
        }
        yield return null;
        WorldMap.Roads(Stroke, region.Freeways, view, unit, size);
        yield return new(view, size, relief, rough, corners, count);

        void Lie(MiniMapLand.Quad q)
        {
            Vector2 a = On(q.A.X, q.A.Y), c = On(q.C.X, q.C.Y);
            if (Vector2.DistanceSquared(a, c) < .25f) return;            // too small to see
            Put(a, On(q.B.X, q.B.Y), c, On(q.D.X, q.D.Y), q.Color);
        }
        void Stroke(Vector2 a, Vector2 b, float wide, Color color)
        {
            if (a == b) return;
            var along = Vector2.Normalize(b - a) * wide / 2;
            var side = new Vector2(-along.Y, along.X);
            Put(a - side, b - side, b + side, a + side, color);
        }
        void Put(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            if (MathF.Max(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X)) < 0 || MathF.Max(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, d.Y)) < 0
                || MathF.Min(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X)) > size.X || MathF.Min(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, d.Y)) > size.Y) return;
            if (count + 6 > corners.Length) Array.Resize(ref corners, corners.Length * 2);
            foreach (var p in (ReadOnlySpan<Vector2>)[a, b, c, a, c, d]) corners[count++] = new(new(p, 0), color);
        }
    }

    void Paint(Made made)
    {
        if (_picture == null || _picture.Width != made.Size.X || _picture.Height != made.Size.Y)
        {
            _picture?.Dispose();
            _picture = new RenderTarget2D(device, made.Size.X, made.Size.Y, false, SurfaceFormat.Color, DepthFormat.None, 4, RenderTargetUsage.DiscardContents);
        }
        _view = made.View;
        _paint ??= new BasicEffect(device);
        _paint.Projection = Matrix.CreateOrthographicOffCenter(0, made.Size.X, made.Size.Y, 0, -1, 1);
        device.SetRenderTarget(_picture);
        device.Clear(CityMap.Grass);
        (device.BlendState, device.DepthStencilState, device.RasterizerState, device.SamplerStates[0]) = (BlendState.AlphaBlend, DepthStencilState.None, RasterizerState.CullNone, SamplerState.LinearClamp);
        if (made.Relief != null)
        {
            using var land = new Texture2D(device, made.Rough.X, made.Rough.Y);
            land.SetData(made.Relief);
            (_paint.TextureEnabled, _paint.Texture, _paint.VertexColorEnabled) = (true, land, false);
            _paint.CurrentTechnique.Passes[0].Apply();
            VertexPositionTexture At(int x, int y) => new(new(x * made.Size.X, y * made.Size.Y, 0), new(x, y));
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, new[] { At(0, 0), At(1, 0), At(0, 1), At(1, 1) }, 0, 2);
        }
        (_paint.TextureEnabled, _paint.Texture, _paint.VertexColorEnabled) = (false, null, true);
        _paint.CurrentTechnique.Passes[0].Apply();
        if (made.Count > 0) device.DrawUserPrimitives(PrimitiveType.TriangleList, made.Corners, 0, made.Count / 3);
        device.SetRenderTarget(null);
    }

    public void Dispose()
    {
        _paint?.Dispose();
        _picture?.Dispose();
    }
}
