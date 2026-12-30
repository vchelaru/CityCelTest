using System.Diagnostics;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CityCelTest;

/// <summary>Fly: WASD, Q/E down/up, hold the right mouse button to look, Shift is faster. 1/2/3: close, middle, far. M: many copies.</summary>
public sealed class CelGame : Game
{
    static readonly (Vector3 Eye, Vector3 Target)[] Views =          // same as VIEWS in 3d-art/realtime.py
    {
        (new(-5.4f, -9.0f, 2.2f), new(-.4f, -4.3f, .8f)), (new(-15, -29, 6.5f), new(1, -3, 6.2f)), (new(-62, -112, 22), new(0, 0, 9)),
    };

    readonly GraphicsDeviceManager _graphics;
    readonly Capture _capture;
    readonly StringBuilder _hud = new(80);
    CelRenderer _renderer = null!;
    SpriteBatch _sprites = null!;
    SpriteFont _font = null!;
    Batch[] _one = null!, _many = null!;
    bool _showMany;
    readonly FlyCamera _fly = new();
    KeyboardState _keys;
    MouseState _mouse;
    int _frames;
    double _hudTime;

    /// <summary>The automatic run is over.</summary>
    public bool Done { get; private set; }

    public CelGame(string[] args)
    {
        _capture = new Capture(args);
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280, PreferredBackBufferHeight = 720, GraphicsProfile = GraphicsProfile.HiDef,
            SynchronizeWithVerticalRetrace = !_capture.Bench,
        };
        IsFixedTimeStep = false;
        IsMouseVisible = true;
        Content.RootDirectory = "Content";
        Window.Title = "City cel test";
    }

    protected override void LoadContent()
    {
        _sprites = new SpriteBatch(GraphicsDevice);
        _font = Content.Load<SpriteFont>("Hud");
        string dir = Path.Combine(AppContext.BaseDirectory, "Content");
        var fx = new Effect(GraphicsDevice, File.ReadAllBytes(Path.Combine(dir, "Cel.mgfx")));
        CityFiles.FindRoot();
        var palette = new Palette(CityFiles.Materials);
        CelModel Load(string name) => new(work => work(GraphicsDevice), Path.Combine(dir, "Models", name + ".mesh"), palette);
        CelModel plane = Load("plane"), strip = Load("strip"), building = Load("building"), car = Load("car"), clouds = Load("clouds");

        var origin = new[] { Vector4.Zero };
        _one = new[]
        {
            new Batch(building, new[] { Vector4.Zero }, true), new Batch(car, new[] { new Vector4(0, -4.6f, 0, 0) }, true) { GlintStrength = 1 },
            new Batch(strip, origin, true), new Batch(plane, origin, false), new Batch(clouds, origin, false) { GlintStrength = 1 },
        };

        const int rows = 16, perRow = 25;                                 // 400 buildings and 400 cars
        var strips = new Vector4[rows];
        Vector4[] buildings = new Vector4[rows * perRow], cars = new Vector4[rows * perRow];
        for (int r = 0; r < rows; r++)
        {
            strips[r] = new Vector4(0, r * 24, 0, 0);
            for (int i = 0; i < perRow; i++)
            {
                float x = (i - 8) * 8;
                buildings[r * perRow + i] = new Vector4(x, r * 24, 0, 0);
                bool back = i % 2 == 1;                                   // keep left: the lane by the shops drives toward +X
                cars[r * perRow + i] = new Vector4(x + r * 37 % 5 * (i == 8 && r == 0 ? 0 : 1), r * 24 - (back ? 8.4f : 4.6f), 0, back ? MathF.PI : 0);
            }
        }
        _many = new[]
        {
            new Batch(building, buildings, true), new Batch(car, cars, true) { GlintStrength = 1 }, new Batch(strip, strips, true),
            new Batch(plane, origin, false), new Batch(clouds, origin, false) { GlintStrength = 1 },
        };
        _renderer = new CelRenderer(GraphicsDevice, fx, rows * perRow * 2 + rows + 2);
        Jump(0);
    }

    void Jump(int view) => _fly.LookAt(Views[view].Eye, Views[view].Target);

    protected override void Update(GameTime time)
    {
        KeyboardState keys = Keyboard.GetState(), last = _keys;
        MouseState mouse = Mouse.GetState(), lastMouse = _mouse;
        (_keys, _mouse) = (keys, mouse);
        bool Pressed(Keys k) => keys.IsKeyDown(k) && last.IsKeyUp(k);

        if (_capture.Active)
        {
            if (_capture.Next(out int view, out bool many, out var move)) { _showMany = many; Jump(view); _fly.Eye += move; }
            else Done = true;
        }
        else if (IsActive)
        {
            if (keys.IsKeyDown(Keys.Escape)) Exit();
            if (Pressed(Keys.D1)) Jump(0);
            if (Pressed(Keys.D2)) Jump(1);
            if (Pressed(Keys.D3)) Jump(2);
            if (Pressed(Keys.M)) _showMany = !_showMany;
            _fly.Update(keys, mouse, lastMouse, default, 0, null, (float)time.ElapsedGameTime.TotalSeconds);
        }
        base.Update(time);
    }

    protected override void Draw(GameTime time)
    {
        long start = Stopwatch.GetTimestamp();
        var view = _fly.View;
        const float halfWidth = 18f / 35;                                 // Blender's 35 mm lens on a 36 mm sensor
        var size = GraphicsDevice.PresentationParameters;
        float aspect = (float)size.BackBufferWidth / size.BackBufferHeight;
        var projection = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(halfWidth / aspect), aspect, CelRenderer.Near, 6000);
        _renderer.Draw(_showMany ? _many : _one, view, projection, _fly.Eye);
        if (!_capture.Active || _capture.Bench) DrawHud(time);
        _capture.AfterDraw(GraphicsDevice, _renderer, start);
        base.Draw(time);
    }

    void DrawHud(GameTime time)
    {
        _frames++;
        _hudTime += time.ElapsedGameTime.TotalSeconds;
        if (_hudTime >= .5 || _hud.Length == 0)
        {
            _hud.Clear().Append((int)Math.Round(_frames / Math.Max(_hudTime, .001))).Append(" fps   ").Append(_renderer.DrawCalls).Append(" draw calls");
            (_frames, _hudTime) = (0, 0);
        }
        _sprites.Begin();
        _sprites.DrawString(_font, _hud, new Vector2(11, 9), Color.Black);
        _sprites.DrawString(_font, _hud, new Vector2(10, 8), Color.White);
        _sprites.End();
    }
}
