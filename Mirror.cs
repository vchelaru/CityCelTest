using CarPhysics;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>PROTOTYPE of the rear-view mirror. OnlyReversing: it shows while the car reverses. Always: a small one that grows then.</summary>
public enum MirrorKind { None, OnlyReversing, Always }

/// <summary>The rear-view mirror at the top center: a second view, backward from the car and flipped, in the frame of the dials. Sizes in units of 1/720 of the window's height.</summary>
public sealed class Mirror : IDisposable
{
    const float Wide = 556, Aspect = 3.6f, Small = .46f, Rim = 12, Top = 14, Round = 20, Grow = .25f;      // Grow: seconds
    const float HalfWidth = .75f, Down = .07f, EyeUp = 1.3f, EyeBack = 1.2f;                             // tangents of the view, and m from the middle of the car

    readonly GraphicsDevice _device;
    readonly SpriteBatch _sprites;
    readonly ContainerRuntime _root = Bare(), _frame = Bare(), _parts = Bare();
    readonly SpriteRuntime _glass;
    readonly RenderTarget2D?[] _pictures = new RenderTarget2D?[2];               // small, large
    readonly Texture2D?[] _corners = new Texture2D?[2];
    static readonly BlendState Cut = new() { ColorSourceBlend = Blend.Zero, AlphaSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.SourceAlpha, AlphaDestinationBlend = Blend.SourceAlpha };

    public MirrorKind Kind;
    /// <summary>For the costs: how far it sees, and whether it draws shadow maps of its own or uses those of the last frame.</summary>
    public float Far = 8000;
    public bool OwnShadows = true;
    /// <summary>From 0, driving forward, to 1.</summary>
    public float Share { get; private set; }
    bool Shown => Kind == MirrorKind.Always || Kind == MirrorKind.OnlyReversing && Share > 0;

    public Mirror(GraphicsDevice device, Palette colors)
    {
        (_device, _sprites) = (device, new SpriteBatch(device));
        _root.Dock(Dock.Fill);
        _root.AddToRoot();
        _root.AddChild(_frame);
        _frame.Anchor(Anchor.Top);
        var stem = Bare();                                                       // what it hangs on
        (stem.Width, stem.Height) = (44, 40);
        stem.Anchor(Anchor.Top);
        stem.Y = -24;
        _frame.AddChild(stem);
        Fill(stem, 0, 6, Ink);
        Fill(stem, 4, 3, colors["chrome"].Shade);
        _parts.Dock(Dock.Fill);
        _frame.AddChild(_parts);
        Fill(_parts, 0, Round + Rim, Ink);
        Fill(_parts, 4, Round + Rim - 4, colors["chrome"].Mid);
        Fill(_parts, 9, Round + Rim - 9, Ink);
        _glass = new SpriteRuntime { WidthUnits = DimensionUnitType.RelativeToParent, HeightUnits = DimensionUnitType.RelativeToParent, Width = -2 * Rim, Height = -2 * Rim };
        _glass.Anchor(Anchor.Center);
        _parts.AddChild(_glass);
        _root.Visible = false;
    }

    public void Dispose()
    {
        foreach (var r in _pictures.Concat<GraphicsResource?>(_corners).Append(_sprites)) r?.Dispose();
    }

    /// <summary>For the costs: small or large at once.</summary>
    internal void Hold(bool large) => Share = large ? 1 : 0;

    public void Step(bool reversing, float seconds) => Share = Math.Clamp(Share + (reversing ? 1 : -1) * seconds / Grow, 0, 1);

    /// <summary>Before the normal view. below: the lower edge of a radio call, which it stays clear of. True: it was drawn.</summary>
    public bool Draw(CelRenderer renderer, Batch[] batches, Batch own, in CarState car, EffectBuffers effects, SpotCircles circles, System.Numerics.Vector2 origin, float below)
    {
        _root.Visible = Shown;
        if (!Shown) return false;
        float ease = Share * Share * (3 - 2 * Share), start = Kind == MirrorKind.Always ? Small : .8f, scale = MathHelper.Lerp(start, 1, ease);
        int size = Kind == MirrorKind.Always && Share == 0 ? 0 : 1;
        float pixel = _device.PresentationParameters.BackBufferHeight / 720f * (size == 0 ? Small : 1);
        int w = (int)MathF.Round(Wide * pixel), h = (int)MathF.Round(Wide / Aspect * pixel);
        if (_pictures[size] is not { } picture || picture.Width != w || picture.Height != h)
        {
            _pictures[size]?.Dispose();
            _corners[size]?.Dispose();
            _pictures[size] = picture = new RenderTarget2D(_device, w, h, false, SurfaceFormat.Color, DepthFormat.None);
            _corners[size] = Corners(w, h, Round * _device.PresentationParameters.BackBufferHeight / 720f);
        }
        var (sin, cos) = MathF.SinCos(car.Heading);
        float uphill = -MathF.Tan(car.Stands.X);
        var back = new Vector3(-cos, -sin, -uphill);
        var eye = new Vector3(car.Position.X, car.Position.Y, car.Height + EyeUp) + back * EyeBack;
        var view = Matrix.CreateLookAt(eye, eye + back - new Vector3(0, 0, Down), Vector3.UnitZ);
        var projection = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(HalfWidth / Aspect), Aspect, CelRenderer.Near, Far);
        renderer.Draw(batches, view, projection, eye, effects, origin, circles: circles, mirror: picture, finish: big => Finish(_sprites, big, picture, _corners[size]!), ownShadows: OwnShadows, without: own);
        _device.SetRenderTarget(null);
        _glass.Texture = picture;
        (_frame.Width, _frame.Height, _frame.Y) = (Wide * scale + 2 * Rim, Wide / Aspect * scale + 2 * Rim, Math.Max(Top, below));
        return true;
    }

    /// <summary>Of the picture, as the renderer finishes it.</summary>
    static void Finish(SpriteBatch sprites, Texture2D big, RenderTarget2D into, Texture2D corners)
    {
        sprites.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
        sprites.Draw(big, into.Bounds, null, Color.White, 0, Vector2.Zero, SpriteEffects.FlipHorizontally, 0);
        sprites.End();
        sprites.Begin(SpriteSortMode.Deferred, Cut, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        sprites.Draw(corners, into.Bounds, Color.White);
        sprites.End();
    }

    /// <summary>White where the glass is.</summary>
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
