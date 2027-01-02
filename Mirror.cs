using CarPhysics;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>
/// The rear-view mirror at the top center while the car backs up (MirrorSlide says when): a second view, backward and flipped, in the frame of the dials. It is drawn with as many pixels as it covers in the picture of the renderer. In units of 1/720 of the window's
/// height, as the dashboard. While it isn't there it draws nothing.
/// </summary>
public sealed class Mirror : IDisposable
{
    const float Wide = 556, High = 154, Rim = 12, Top = 14, Round = 20;
    const float HalfWidth = .75f, Down = .07f;                                   // tangents of the view
    const float Reach = 200;                                                     // m that it shows the city
    /// <summary>Where each shadow map begins and the last one ends, in meters from the eye.</summary>
    static readonly float[] Shadows = { CelRenderer.Near, 20, 90 };

    /// <summary>Without its alpha, which isn't 1 everywhere: tire marks and clouds leave their own numbers there, see MarkRoom in Cel.fx.</summary>
    internal static readonly BlendState Colors = new() { ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.Zero, AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One };
    /// <summary>Keeps of the picture what is inside the rounded corners.</summary>
    static readonly BlendState Cut = new() { ColorSourceBlend = Blend.Zero, AlphaSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.SourceAlpha, AlphaDestinationBlend = Blend.SourceAlpha };

    readonly GraphicsDevice _device;
    readonly SpriteBatch _sprites;
    readonly ContainerRuntime _root = Bare(), _frame = Bare();
    readonly MirrorSlide _slide = new();
    readonly Action<Texture2D> _finish;
    RenderTarget2D? _picture;
    Texture2D? _corners;

    /// <summary>After the dashboard, which starts Gum.</summary>
    public Mirror(GraphicsDevice device, Palette colors)
    {
        (_device, _sprites, _finish) = (device, new SpriteBatch(device), Finish);
        _root.Dock(Dock.Fill);
        Hud.Add(_root, Dashboard.Layer);
        _root.Visible = false;
        _root.AddChild(_frame);
        _frame.Anchor(Anchor.Top);
        (_frame.Width, _frame.Height) = (Wide + 2 * Rim, High + 2 * Rim);
        var stem = Bare();                                                       // what it hangs on
        stem.Anchor(Anchor.Top);
        (stem.Width, stem.Height, stem.Y) = (44, 40, -24);
        _frame.AddChild(stem);
        Fill(stem, 0, Corner.MirrorStem, Ink);
        Fill(stem, 4, Corner.MirrorStem - 3, colors["chrome"].Shade);
        Fill(_frame, 0, Round + Rim, Ink);
        Fill(_frame, 4, Round + Rim - 5, colors["chrome"].Mid);
        Fill(_frame, 9, Round + Rim - 11, Ink);
    }

    public void Dispose()
    {
        foreach (var r in new GraphicsResource?[] { _picture, _corners, _sprites }) r?.Dispose();
    }

    /// <summary>held: the driver holds reverse.</summary>
    public void Step(in CarState car, bool held, float seconds) => _slide.Step(car.Gear, car.Speed, held, seconds);
    public void Away() => _slide.Away();
    /// <summary>Where the frame ends, in 1/720 of the window's height from its top: what stands below the mirror begins there. 0 or less without the mirror.</summary>
    public float Bottom => _slide.Share > 0 ? _frame.Y + _frame.Height : 0;

    /// <summary>Before the normal view. far: where that one ends, and so this one, or clouds would fade into the sky at another distance. covered: something else is open that takes its place.</summary>
    public void Draw(CelRenderer renderer, Batch[] batches, Batch own, in CarState car, CarValues values, EffectBuffers effects, SpotCircles circles, System.Numerics.Vector2 origin, float far, bool covered)
    {
        bool shown = _slide.Share > 0 && !covered;
        if (_root.Visible != shown) _root.Visible = shown;
        if (!shown) return;
        float unit = renderer.Picture.Y / 720f;
        int w = Math.Max((int)MathF.Round(Wide * unit), 1), h = Math.Max((int)MathF.Round(High * unit), 1);
        if (_picture == null || _picture.Width != w || _picture.Height != h)
        {
            _picture?.Dispose();
            _corners?.Dispose();
            _picture = new RenderTarget2D(_device, w, h, false, SurfaceFormat.Color, DepthFormat.None);
            _corners = Corners(w, h, Round * unit);
        }
        // from below the roof, right before the rear window
        var (sin, cos) = MathF.SinCos(car.Heading);
        var back = new Vector3(-cos, -sin, MathF.Tan(car.Stands.X));
        var eye = new Vector3(car.Position.X, car.Position.Y, car.Height + Math.Max(values.RoofHeight - .2f, 1.1f)) + back * (values.Length / 2 - .3f);
        var view = Matrix.CreateLookAt(eye, eye + back - new Vector3(0, 0, Down), Vector3.UnitZ);
        const float aspect = Wide / High;
        var projection = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(HalfWidth / aspect), aspect, CelRenderer.Near, far);
        renderer.Draw(batches, view, projection, eye, effects, origin, circles: circles, small: new(_picture, _finish, own, Reach, Shadows, Inside: true));
        _frame.Y = MathHelper.Lerp(-_frame.Height - 4, Top, _slide.Share);
    }

    /// <summary>The glass, over its frame and pixel for pixel, into the picture of the renderer.</summary>
    public void DrawGlass()
    {
        if (!_root.Visible) return;
        var picture = _device.Viewport;
        float unit = picture.Height / 720f;
        _sprites.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        _sprites.Draw(_picture!, new Vector2((picture.Width - _picture!.Width) / 2, MathF.Round((_frame.Y + Rim) * unit)), Color.White);
        _sprites.End();
    }

    /// <summary>From what the renderer drew at the same size: flipped, and with round corners.</summary>
    void Finish(Texture2D drawn)
    {
        _device.Clear(Color.Black);
        _sprites.Begin(SpriteSortMode.Deferred, Colors, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
        _sprites.Draw(drawn, _picture!.Bounds, null, Color.White, 0, Vector2.Zero, SpriteEffects.FlipHorizontally, 0);
        _sprites.End();
        _sprites.Begin(SpriteSortMode.Deferred, Cut, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        _sprites.Draw(_corners!, _picture.Bounds, Color.White);
        _sprites.End();
    }

    /// <summary>White inside the rounded corners.</summary>
    Texture2D Corners(int w, int h, float round)
    {
        var data = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = Math.Max(Math.Abs(x + .5f - w / 2f) - w / 2f + round, 0), dy = Math.Max(Math.Abs(y + .5f - h / 2f) - h / 2f + round, 0);
                data[y * w + x] = Color.White * Math.Clamp(round - MathF.Sqrt(dx * dx + dy * dy) + .5f, 0, 1);
            }
        var t = new Texture2D(_device, w, h);
        t.SetData(data);
        return t;
    }
}
