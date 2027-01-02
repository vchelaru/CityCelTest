using Gum;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary.Graphics;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>What is on screen while the game loads: the red car, and a ring around it that fills up. It covers whatever else Gum has by then.</summary>
sealed class Loading : IDisposable
{
    const float Radius = 236, Middle = 296, Picture = 400;            // in units of 1/720 of the window's height, as the dashboard
    /// <summary>How full the page has made it in a browser while it downloads, in CityWeb/wwwroot/index.html.</summary>
    public const float Page = .5f;
    const float Fastest = 2;                                          // rings per second, so that it never only flashes

    readonly ContainerRuntime _root = Bare();
    readonly ArcRuntime _arc;
    readonly TextRuntime _text;
    readonly RenderTarget2D _picture;
    readonly CelModel _body, _wheel;
    readonly float _from;
    float _made, _shown;

    /// <summary>The ring was full on screen.</summary>
    public bool Over { get; private set; }
    public bool Drawn { get; private set; }
    /// <summary>What the ring shows, 0 to 1.</summary>
    public float Shown => _shown;

    /// <summary>After Panels.Start. from: how full the ring is at the beginning.</summary>
    public Loading(GraphicsDevice device, CelRenderer renderer, Palette colors, float from = 0)
    {
        _made = _shown = _from = from;
        var back = Blue(colors);
        ToGraphics now = work => work(device);
        (_body, _wheel) = (new(now, CityFiles.Model("carbody"), colors), new(now, CityFiles.Model("wheel"), colors));
        int size = Math.Max((int)(Picture * device.PresentationParameters.BackBufferHeight / 720f), 1);
        _picture = new(device, size, size, false, SurfaceFormat.Color, DepthFormat.None);
        Photograph(device, renderer, back);

        GumService.Default.ModalRoot.Children.Add(_root);
        _root.Dock(Dock.Fill);
        Fill(_root, 0, 0, back);
        var car = new SpriteRuntime { Texture = _picture, WidthUnits = DimensionUnitType.Absolute, HeightUnits = DimensionUnitType.Absolute, Width = Picture, Height = Picture };
        Put(car, Middle);
        Ring(Radius + 8, 36, Ink);
        Ring(Radius + 4, 4, Color.White);
        Ring(Radius - 20, 4, Color.White);
        _arc = new ArcRuntime { Width = 2 * Radius - 4, Height = 2 * Radius - 4, Thickness = 16, Color = Orange(colors) };
        Put(_arc, Middle);
        var plate = Bare();
        (plate.Width, plate.Height) = (240, 76);
        Panel(plate, Corner.Loading, colors);
        Put(plate, 628);
        _text = Text(Size.Loading, Color.White);
        plate.AddChild(_text);
        _text.Anchor(Anchor.Center);
        var built = Text(Size.Small, Chrome(colors), Built.Line);
        _root.AddChild(built);
        built.Anchor(Anchor.BottomRight);
        (built.X, built.Y) = (-16, -12);
        Turn();

        void Ring(float radius, float width, Color color) => Put(new CircleRuntime { Width = 2 * radius, Height = 2 * radius, IsFilled = false, StrokeColor = color, StrokeWidth = width }, Middle);
        void Put(GraphicalUiElement what, float y)
        {
            _root.AddChild(what);
            (what.XUnits, what.XOrigin, what.YOrigin, what.Y) = (Gum.Converters.GeneralUnitType.PixelsFromMiddle, HorizontalAlignment.Center, VerticalAlignment.Center, y);
        }
    }

    void Photograph(GraphicsDevice device, CelRenderer renderer, Color back)
    {
        const float heading = -.62f;
        Batch body = new(_body, new[] { new Copy(new Vector4(0, 0, 0, heading)) }, true) { GlintStrength = 1 };
        var wheels = new Batch(_wheel, Enumerable.Range(0, 4).Select(i =>
        {
            var at = Vector3.Transform(new Vector3((i < 2 ? .965f : -.965f) + .015f, i % 2 == 0 ? .62f : -.62f, .29f), Matrix.CreateRotationZ(heading));
            return new Copy(new Vector4(at, heading), new Vector4(0, 0, 0, 1));
        }).ToArray(), true);
        var look = Daylight.Look.Painted();
        Array.Fill(look.Sky, back.ToVector3().ToNumerics());
        renderer.SetTime(14, look);
        renderer.MakeRoom(5);
        var eye = new Vector3(0, -13, 4.2f);
        using var sprites = new SpriteBatch(device);
        renderer.Draw([body, wheels], Matrix.CreateLookAt(eye, new Vector3(0, 0, .75f), Vector3.UnitZ), Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(Picture / 2 / 1500), 1, CelRenderer.Near, 8000), eye,
            small: new(_picture, large =>
            {
                sprites.Begin(SpriteSortMode.Deferred, Microsoft.Xna.Framework.Graphics.BlendState.Opaque, SamplerState.LinearClamp);
                sprites.Draw(large, _picture.Bounds, Color.White);
                sprites.End();
            }, null, 200, [CelRenderer.Near, 20, 90]));
        Capture.ToScreen(device);
    }

    /// <summary>So much is loaded, of 1. Less than before changes nothing.</summary>
    public void Made(float share) => _made = Math.Clamp(_from + share * (1 - _from), _made, 1);

    /// <summary>The ring follows what is loaded, without jumps.</summary>
    public void Step(float seconds)
    {
        if (!Drawn) return;
        Over = _shown == 1;
        seconds = Math.Min(seconds, 1 / 30f);                         // after a long step it goes on from where it was
        float ahead = _made - _shown, most = Fastest * seconds;
        _shown = Math.Min(_shown + (_made == 1 ? most : Math.Min(ahead * (1 - MathF.Exp(-8 * seconds)), most)), _made);
        Turn();
    }

    void Turn()
    {
        (_arc.StartAngle, _arc.SweepAngle) = (90 - 360 * _shown, 360 * _shown);
        _text.Text = $"Loading {(int)(100 * _shown)} %";
    }

    public void Draw(GraphicsDevice device, GameTime time)
    {
        device.Clear(Ink);
        GumService.Default.Update(time);
        GumService.Default.Draw();
        Drawn = true;
    }

    public void Dispose()
    {
        _root.Parent = null;
        foreach (var r in new IDisposable[] { _picture, _body, _wheel }) r.Dispose();
    }
}
