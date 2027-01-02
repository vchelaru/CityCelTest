using System.Diagnostics;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// A tool for issue 105, not for players: --stripes SECONDS FOLDER. Flat ground with black and white stripes across the way, a box as the car at a constant speed, seen from the side
/// without perspective, in a small window with the loop of the game (vsync on, no fixed step). It asks whether the picture moves on by the same amount in every frame.
/// Every frame goes into FOLDER/frames.csv: the clock at Update, at Draw and before and after the picture is handed over, the time MonoGame gave, and the place of the car.
/// The scene is drawn into a picture of its own and copied to the screen. In the first third of the run one row of pixels of that picture goes into FOLDER/rows.bin as well, so that the rest shows whether reading them back disturbs. In the last third the car moves by 1/60 s per picture instead of by the time MonoGame gives.
/// A bar on top says which third it is. Tests/stripes.py reads both.
/// </summary>
sealed class StripeRun : Game
{
    public const int Wide = 2560, High = 360, Row = 320;
    public const float Speed = 15, Period = 11.5f, Across = 63;

#if DX
    static string Backend => StripesDx.Flips ? "DIRECTX FLIP" : "DIRECTX BLT";
#elif VK
    const string Backend = "VULKAN";
#else
    const string Backend = "OPENGL";
#endif

    readonly record struct Frame(double Update, double Draw, double Handed, double Shown, double Given, double Place, bool Active, bool Read, bool Fixed);

    readonly GraphicsDeviceManager _graphics;
    readonly double _seconds;
    readonly string _folder;
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly List<Frame> _frames = new(20000);
    readonly Color[] _row = new Color[Wide];
    readonly MemoryStream _rows = new(Wide * 20000);
    BasicEffect _effect = null!;
    RenderTarget2D _target = null!;
    SpriteBatch _sprites = null!;
    Texture2D _dot = null!;
    SpriteFont _font = null!;
    VertexPositionColor[] _ground = [], _car = [];
    double _now, _place, _waited, _update, _draw, _handed, _given;
    bool _begun, _read, _fixed, _done;
    string _screen = "";

    public StripeRun(double seconds, string folder)
    {
        (_seconds, _folder) = (seconds, folder);
        _graphics = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = Wide, PreferredBackBufferHeight = High, GraphicsProfile = GraphicsProfile.HiDef, SynchronizeWithVerticalRetrace = true };
        IsFixedTimeStep = false;                    // both as CityGame sets them
    }

    protected override void LoadContent()
    {
#if DX
        if (StripesDx.Flips) StripesDx.Flip(GraphicsDevice);
#endif
        _effect = new BasicEffect(GraphicsDevice) { VertexColorEnabled = true };
        _target = new RenderTarget2D(GraphicsDevice, Wide, High);        // reading the back buffer itself waits for the screen and made frames uneven
        _sprites = new SpriteBatch(GraphicsDevice);
        _dot = new Texture2D(GraphicsDevice, 1, 1);
        _dot.SetData([Color.White]);
        Content.RootDirectory = "Content";
        _font = Content.Load<SpriteFont>("Hud");
        var ground = new List<VertexPositionColor>();
        for (int i = -12; i < 12; i++) Quad(ground, i * Period, -40, i * Period + Period / 2, 40, 0, Color.Black);       // the white between them is the cleared screen
        _ground = [.. ground];
        var car = new List<VertexPositionColor>();
        Quad(car, -2.2f, 0.9f, 2.2f, 0.9f, 0.6f, Color.Red, 1.5f);                                                       // the side that faces the eye
        _car = [.. car];
    }

    /// <summary>Flat on the ground from x0,z0 to x1,z1, or with a height standing at z0.</summary>
    static void Quad(List<VertexPositionColor> into, float x0, float z0, float x1, float z1, float y, Color color, float top = float.NaN)
    {
        bool stands = !float.IsNaN(top);
        Vector3 a = new(x0, y, z0), b = new(x1, y, z0), c = stands ? new(x1, top, z0) : new(x1, y, z1), d = stands ? new(x0, top, z0) : new(x0, y, z1);
        foreach (var p in (Vector3[])[a, b, c, a, c, d]) into.Add(new(p, color));
    }

    protected override void Update(GameTime time)
    {
        _update = _clock.Elapsed.TotalMilliseconds;
        _given = time.ElapsedGameTime.TotalMilliseconds;
        if (!_begun)
        {
#if DX
            StripesDx.Raise(Window.Handle);
#elif VK
            StripesVk.Raise();
#else
            CityGame.PopsRun.Hint();
            CityGame.PopsRun.Sdl(Window.Handle, "SDL_RaiseWindow");
#endif
            if (!IsActive && (_waited += _given) < 10000) return;              // the run begins when the window has the keyboard
            _begun = true;
#if DX
            _screen = StripesDx.Facts(Window.Handle, GraphicsDevice, _graphics.SynchronizeWithVerticalRetrace)
#elif VK
            _screen = StripesVk.Facts(GraphicsDevice, _graphics.SynchronizeWithVerticalRetrace)
#else
            _screen = "backend=opengl " + ScreenFacts.Read(Window.Handle, GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight, _graphics.SynchronizeWithVerticalRetrace).Line
#endif
                + string.Create(CultureInfo.InvariantCulture, $" fixed={IsFixedTimeStep} interval={GraphicsDevice.PresentationParameters.PresentationInterval} inactiveSleep={InactiveSleepTime.TotalMilliseconds} speed={Speed} period={Period} across={Across} row={Row}");
            Console.WriteLine("stripes: " + _screen);
        }
        _now += time.ElapsedGameTime.TotalSeconds;
        _read = _now < _seconds / 3;
        _fixed = _now > _seconds * 2 / 3;
        _place += Speed * (_fixed ? 1 / 60.0 : time.ElapsedGameTime.TotalSeconds);          // a constant speed: by the time MonoGame gives, as the game moves everything, or by 1/60 s per picture
        if (_now > _seconds && !_done) { _done = true; Write(); Exit(); }
    }

    protected override void Draw(GameTime time)
    {
        _draw = _clock.Elapsed.TotalMilliseconds;
        GraphicsDevice.SetRenderTarget(_target);
        GraphicsDevice.Clear(Color.White);
        GraphicsDevice.RasterizerState = RasterizerState.CullNone;
        GraphicsDevice.DepthStencilState = DepthStencilState.None;
        _effect.View = Matrix.CreateLookAt(new(0, 10, 17), new(0, 0, 0), Vector3.Up);                    // from the side, a little from above
        _effect.Projection = Matrix.CreateOrthographic(Across, Across * High / Wide, 0.1f, 100);
        _effect.World = Matrix.CreateTranslation(-(float)(_place % Period), 0, 0);                       // counted from the car, so that a long way costs no precision
        _effect.CurrentTechnique.Passes[0].Apply();
        GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, _ground, 0, _ground.Length / 3);
        _effect.World = Matrix.Identity;
        _effect.CurrentTechnique.Passes[0].Apply();
        GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, _car, 0, _car.Length / 3);
        GraphicsDevice.SetRenderTarget(null);
        _sprites.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.PointClamp);
        _sprites.Draw(_target, Vector2.Zero, Color.White);
        if (_begun)
        {
            _sprites.Draw(_dot, new Rectangle(0, 0, Wide, 30), _read ? Color.Red : _fixed ? Color.DodgerBlue : Color.LimeGreen);
            _sprites.End();
            _sprites.Begin();
            _sprites.DrawString(_font, Backend + (_read ? "  MEASURED TIME, REC" : _fixed ? "  FIXED 1/60" : "  MEASURED TIME"), new Vector2(8, 4), Color.Black);
        }
        _sprites.End();
        base.Draw(time);
        if (!_begun || _done || !_read) return;
        _target.GetData(0, new Rectangle(0, Row, Wide, 1), _row, 0, Wide);
        for (int i = 0; i < Wide; i++) _rows.WriteByte(_row[i].R);
    }

    protected override void EndDraw()
    {
        _handed = _clock.Elapsed.TotalMilliseconds;
        base.EndDraw();
        if (_begun && !_done) _frames.Add(new(_update, _draw, _handed, _clock.Elapsed.TotalMilliseconds, _given, _place, IsActive, _read, _fixed));
    }

    void Write()
    {
        Directory.CreateDirectory(_folder);
        var text = new System.Text.StringBuilder("# " + _screen + "\nframe,update,draw,handed,shown,given,place,active,read,fixed\n");
        for (int i = 0; i < _frames.Count; i++)
        {
            var f = _frames[i];
            text.Append(string.Create(CultureInfo.InvariantCulture, $"{i},{f.Update:F4},{f.Draw:F4},{f.Handed:F4},{f.Shown:F4},{f.Given:F4},{f.Place:F6},{(f.Active ? 1 : 0)},{(f.Read ? 1 : 0)},{(f.Fixed ? 1 : 0)}\n"));
        }
        File.WriteAllText(Path.Combine(_folder, "frames.csv"), text.ToString());
        File.WriteAllBytes(Path.Combine(_folder, "rows.bin"), _rows.ToArray());
        using (var file = File.Create(Path.Combine(_folder, "last.png"))) _target.SaveAsPng(file, Wide, High);
        Console.WriteLine($"stripes: {_frames.Count} frames, {_frames.Count(f => !f.Active)} without the keyboard, into {_folder}");
    }
}
