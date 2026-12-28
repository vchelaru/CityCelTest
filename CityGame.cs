using System.Diagnostics;
using System.Text;
using CarPhysics;
using CityGen;
using Daylight;
using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// The city from city.txt, and a car to drive through it. Arrow keys or WASD drive, C: free camera, R: back to the start,
/// H: load the car's file, handling.txt, daylight.txt and effects.txt again.
/// </summary>
public sealed class CityGame : Game
{
    static readonly (Flat Position, float Heading) Start = (new(-636.8f, 153.5f), MathF.PI / 2);      // Yunohana, Yumoto street, facing the spring

    string _root = CityFiles.FindRoot();
    readonly GraphicsDeviceManager _graphics;
    CityRuns _runs;
    bool _mapOnly;
    MapOrder? _map;
    readonly StringBuilder _hud = new(80);
    readonly FlyCamera _fly = new();
    CelRenderer _renderer = null!;
    SpriteBatch _sprites = null!;
    SpriteFont _font = null!;
    Texture2D _dot = null!;
    Batch[] _batches = null!;
    Batch _body = null!, _wheels = null!, _mountain = null!, _clouds = null!;
    Copy[] _backdrop = null!;                // from the camera
    CityMesh _city = null!;
    World _world = null!;
    Dashboard _dashboard = null!;
    Car _car = null!;
    Day _day = null!;
    string _carFile = "";
    CarEffects _effects = null!;
    EffectBuffers _effectBuffers = null!;
    string? _problem;                        // what is wrong with one of the text files, shown until it loads
    bool _free;
    bool _marking;                           // Z was pressed: mark what the next frame shows
    ZMark? _marked;                          // the last one, on screen for a moment
    Vector3 _markedAt;
    double _markedFor;
    float _lookYaw, _lookZ;
    KeyboardState _keys;
    MouseState _mouse;
    GamePadState _pad;
    int _frames;
    double _hudTime;

    /// <summary>One picture from above: of a hub, or with null of everything.</summary>
    public sealed record MapOrder(string? Hub, string Path);

    public CityGame(string[] args) : this(new CityRuns(args), args.Contains("--map"), null) { }

    /// <summary>The automatic run is over.</summary>
    public bool Done { get; private set; }

    static CityGame? _hidden;

    /// <summary>Takes these pictures of the city in the current folder, without a window. Every call in a process uses the same game.</summary>
    public static void Take(CityRuns runs) => Take(runs, null);
    public static void Take(MapOrder map) => Take(new CityRuns(Array.Empty<string>()), map);

    static void Take(CityRuns runs, MapOrder? map)
    {
        var game = _hidden;
        if (game == null)
        {
            Hidden.Prepare();
            game = new CityGame(runs, map != null, map);
        }
        else
        {
            if (!runs.Size.SequenceEqual(game._runs.Size)) throw new InvalidOperationException("all pictures of one process have the same size");
            (game._runs, game._mapOnly, game._map, game._root, game._free, game.Done) = (runs, map != null, map, CityFiles.FindRoot(), false, false);
            game.LoadCity();
        }
        Hidden.Run(game, () => game.Done);
        _hidden = game;
    }

    CityGame(CityRuns runs, bool mapOnly, MapOrder? map)
    {
        (_runs, _mapOnly, _map) = (runs, mapOnly, map);
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = _runs.Size[0], PreferredBackBufferHeight = _runs.Size[1], GraphicsProfile = GraphicsProfile.HiDef,
            SynchronizeWithVerticalRetrace = !_runs.Bench,
        };
        IsFixedTimeStep = false;
        IsMouseVisible = true;
        Content.RootDirectory = "Content";
        Window.Title = "City cel test";
        Window.AllowUserResizing = true;
    }

    protected override void LoadContent()
    {
        _sprites = new SpriteBatch(GraphicsDevice);
        _font = Content.Load<SpriteFont>("Hud");
        _dot = new Texture2D(GraphicsDevice, 1, 1);
        _dot.SetData(new[] { Color.White });
        LoadCity();
    }

    /// <summary>The city of the folder.</summary>
    void LoadCity()
    {
        // ---- the car
        var handling = Load("handling.txt", Handling.Parse) ?? throw new FormatException(_problem);
        _carFile = Path.Combine("cars", handling.Car + ".txt");
        var values = Load(_carFile, CarValues.Parse) ?? throw new FormatException(_problem);

        // ---- layers 1 and 2
        Catalog.Use(BuildingType.Load(Path.Combine(_root, "buildings")));
        var region = Region = RegionBuilder.Build(RegionPlan.Parse(File.ReadAllText(Path.Combine(_root, "city.txt"))));
        if (_map != null)
        {
            Draw(_map.Hub, _map.Path);
            return;
        }
        string output = Path.Combine(_root, "out"), models = CityFiles.Models;
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "layout.txt"), region.ToText());
        var names = CityFiles.Pieces(region, values);
        File.WriteAllLines(Path.Combine(output, "pieces.txt"), names);
        if (!_runs.Ordered)
        {
            Draw(null, Path.Combine(output, "map.png"));
            foreach (var hub in region.Plan.Hubs) Draw(hub.Name, Path.Combine(output, $"map_{hub.Name}.png"));
        }
        if (_mapOnly) return;
        var home = region.Hubs[0];

        // ---- layer 3
        var missing = names.Where(n => !File.Exists(Path.Combine(models, n + ".mesh"))).ToArray();
        if (missing.Length > 0)
            throw new FileNotFoundException($"{missing.Length} pieces have no model yet ({string.Join(", ", missing.Take(6))}...). Build them with the Blender command in README.md, or take a picture with citycli, which does it by itself.");
        var palette = new Palette(Path.Combine(models, "palette.txt"));
        _city = new CityMesh(region, palette);
        var batches = new List<Batch>();
        var origin = new[] { Vector4.Zero };
        // ---- the backdrop: always the same way off, so it is loaded larger and stands far behind everything else
        const float far = 7;
        var middle = new Vector2((float)(home.Bounds.X0 + home.Bounds.X1) / 2, (float)(home.Bounds.Y0 + home.Bounds.Y1) / 2);
        _backdrop = new Copy[]
        {
            new(new Vector4(10 * far, (float)(home.Bounds.Y1 + 430 - middle.Y) * far, 2.5f - 2.5f * far, 0)),
        }.Concat(Enumerable.Range(0, 4).Select(i => new Copy(new Vector4(-260 * MathF.Sin(i * MathHelper.PiOver2) * far, 260 * MathF.Cos(i * MathHelper.PiOver2) * far, 2.5f - 2.5f * far, i * MathHelper.PiOver2)))).ToArray();
        _mountain = new Batch(new CelModel(GraphicsDevice, Path.Combine(models, "mountain.mesh"), far), new[] { _backdrop[0] }, false) { Tinted = Tinted.Mountain };
        _clouds = new Batch(new CelModel(GraphicsDevice, Path.Combine(_root, "Content", "Models", "clouds.mesh"), far), _backdrop[1..], false) { Tinted = Tinted.Clouds };

        // Eaves of neighbors overlap, often in the same plane, where they would flicker: every other building stands a little higher and farther out.
        var stepped = region.All.SelectMany(l => l.Pieces).Where(p => Catalog.IsBuilding(p.Name)).Where((_, i) => i % 2 == 1).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var group in region.All.SelectMany(l => l.Pieces).GroupBy(p => p.Name))
            batches.Add(new Batch(new CelModel(GraphicsDevice, Path.Combine(models, group.Key + ".mesh")), group.Select(p => ToCopy(p, palette, stepped.Contains(p) ? .008f : 0)).ToArray(),
                Catalog.Kind(group.Key) is not ("hill" or "tower")) 
            {
                Tinted = Catalog.Kind(group.Key) is "hill" ? Tinted.Mountain : Tinted.City,
                Far = CityFiles.HasFar(group.Key) ? new CelModel(GraphicsDevice, Path.Combine(models, "far_" + group.Key + ".mesh")) : null,
            });
        foreach (var hub in region.Hubs)
        {
            batches.Add(new Batch(_city.Ground(GraphicsDevice, hub), origin, false));
            if (hub.Wires.Any()) batches.Add(new Batch(CityMesh.Wires(GraphicsDevice, hub), origin, false));
        }
        batches.AddRange(_city.Land(GraphicsDevice).Concat(_city.Freeways(GraphicsDevice)).Select(m => new Batch(m, origin, false)));
        batches.AddRange(_city.Rails(GraphicsDevice).Select(m => new Batch(m, origin, true)));
        batches.Add(_mountain);
        batches.Add(_clouds);
        _body = new Batch(new CelModel(GraphicsDevice, Path.Combine(models, values.Body + ".mesh")), origin, true);
        _wheels = new Batch(new CelModel(GraphicsDevice, Path.Combine(models, values.Wheel + ".mesh")), new Copy[4], true);
        batches.Add(_body);
        batches.Add(_wheels);
        _batches = batches.ToArray();
        var fx = new Effect(GraphicsDevice, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "Cel.mgfx")));
        _renderer = new CelRenderer(GraphicsDevice, fx, _batches.Sum(b => b.Places.Length), 9);
        _renderer.SetPaints(palette.Paints);

        _world = new World(region);
        (_dashboard ??= new Dashboard(this)).Palette = palette;
        _car = new Car(values, _world, handling);
        _day = Load("daylight.txt", Day.Parse) ?? throw new FormatException(_problem);
        _effects = new CarEffects(Load("effects.txt", EffectSettings.Parse) ?? throw new FormatException(_problem));
        _effectBuffers = new EffectBuffers(GraphicsDevice, fx, _effects, SteamOutlets.Of(region, (x, y) => _city.HeightAt(x, y)));
        _car.Stepped = _effects.Step;
        if (_runs.Hour is { } hour) _day.Set(hour);
        _dashboard.Build(values);
        Restart(Start.Position, Start.Heading);
    }

    void Draw(string? hub, string path)
    {
        int i = Region.Plan.Hubs.FindIndex(h => h.Name == hub);
        if (hub == null) CityMap.Save(GraphicsDevice, _sprites, _font, Region, path);
        else CityMap.Save(GraphicsDevice, _sprites, _font, Region.Plan.Hubs[i], Region.Hubs[i], Region.Land, path);
    }

    Copy ToCopy(Piece p, Palette palette, float step)
    {
        float Paint(int i) => p.Paint.Length > i && p.Paint[i] != "" ? palette.Number(p.Paint[i]) + 1 : 0;
        var (dx, dy) = Piece.Rotate(0, -step, p.Turn);
        return new Copy(new Vector4((float)(p.X + dx), (float)(p.Y + dy), _city.HeightAt(p.X, p.Y) + (float)p.Z + step, MathHelper.ToRadians(p.Turn)), new Vector4(Paint(0), Paint(1), Paint(2), 0));
    }

    /// <summary>Null, and the reason on screen, when the file has a mistake.</summary>
    T? Load<T>(string file, Func<string, T> parse) where T : class
    {
        try
        {
            return parse(File.ReadAllText(Path.Combine(_root, file)));
        }
        catch (Exception e) when (e is FormatException or IOException)
        {
            _problem = e.Message;
            return null;
        }
    }

    void Restart(Flat position, float heading)
    {
        _car.Place(position, heading);
        _lookYaw = heading;
        _lookZ = _car.State.Height;
    }

    protected override void Update(GameTime time)
    {
        if (_mapOnly) { Done = true; return; }
        KeyboardState keys = Keyboard.GetState(), last = _keys;
        MouseState mouse = Mouse.GetState(), lastMouse = _mouse;
        (_keys, _mouse) = (keys, mouse);
        GamePadState pad = Pad(), lastPad = _pad;
        _pad = pad;
        bool Pushed(Buttons b) => pad.IsButtonDown(b) && lastPad.IsButtonUp(b);
        bool Pressed(Keys k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        float seconds = (float)time.ElapsedGameTime.TotalSeconds;

        if (_runs.Active)
        {
            if (!_runs.Next(this)) Done = true;
            return;
        }
        var input = new DriverInput();
        if (IsActive)
        {
            if (keys.IsKeyDown(Keys.Escape)) Exit();
            if (Pressed(Keys.R) || Pushed(Buttons.Back)) Restart(Start.Position, Start.Heading);
            if (Pressed(Keys.H))
            {
                _problem = null;
                _car.Handling = Load("handling.txt", Handling.Parse) ?? _car.Handling;
                _dashboard.Build(_car.Values = Load(_carFile, CarValues.Parse) ?? _car.Values);
                _effects.Settings = Load("effects.txt", EffectSettings.Parse) ?? _effects.Settings;
                if (Load("daylight.txt", Day.Parse) is { } day)
                {
                    day.Set(_day.Hour);                                               // new colors, same time
                    _day = day;
                }
            }
            if (Pressed(Keys.Z) && GraphicsDevice.Viewport.Bounds.Contains(mouse.Position)) _marking = true;
            if (Pressed(Keys.T)) _day.Next();
            if (Pressed(Keys.OemPeriod) || Pushed(Buttons.DPadRight)) _day.Shift(1);
            if (Pressed(Keys.OemComma) || Pushed(Buttons.DPadLeft)) _day.Shift(-1);
            if (Pressed(Keys.C) || Pushed(Buttons.Y))
            {
                _free = !_free;
                if (_free) { var (eye, target) = Follow(); _fly.LookAt(eye, target); }
            }
            if (_free) _fly.Update(keys, mouse, lastMouse, pad, _car.Handling.DeadZone, seconds);
            else
            {
                float Axis(Keys a, Keys b, Keys c, Keys d) => (keys.IsKeyDown(a) || keys.IsKeyDown(b) ? 1 : 0) - (keys.IsKeyDown(c) || keys.IsKeyDown(d) ? 1 : 0);
                input = new DriverInput(Axis(Keys.Up, Keys.W, Keys.Down, Keys.S), Axis(Keys.Left, Keys.A, Keys.Right, Keys.D))
                    .Or(DriverInput.FromPad(pad.Triggers.Right, pad.Triggers.Left, pad.ThumbSticks.Left.X, _car.Handling));
            }
        }
        _day.Advance(seconds);
        Drive(input, seconds);
        base.Update(time);
    }

    /// <summary>The first gamepad that is plugged in at this moment, with raw values.</summary>
    static GamePadState Pad()
    {
        for (int i = 0; i < GamePad.MaximumGamePadCount; i++)
            if (GamePad.GetState(i, GamePadDeadZone.None) is { IsConnected: true } pad) return pad;
        return default;
    }

    // ------------------------------------------------------------ used by the automatic runs too
    internal void Drive(DriverInput input, float seconds)
    {
        _car.Advance(input, seconds);
        Follow(seconds);
    }

    internal void Put(Flat position, float heading)
    {
        _effects.Clear();
        Restart(position, heading);
    }

    /// <summary>Lets time pass around the car.</summary>
    internal void Wait(float seconds)
    {
        _effects.Clear();
        for (float t = 0; t < seconds; t += 1 / 60f) Drive(default, 1 / 60f);
    }

    internal void Look(Vector3? eye, Vector3 target)
    {
        _free = eye != null;
        if (eye is { } e) _fly.LookAt(e, target);
    }

    internal Region Region { get; private set; } = null!;
    internal Day Day => _day;
    internal CarState Car => _car.State;
    internal string Status => $"{_car.State.Speed * 3.6f:F1} km/h, {_car.State.Rpm:F0} rpm, gear {_car.State.Gear}, needles {_dashboard.Shown}, at {_car.State.Position.X:F1}, {_car.State.Position.Y:F1}";

    /// <summary>Moves the drawn car to where the physics has it, and swings the camera behind it.</summary>
    void Follow(float seconds)
    {
        var s = _car.State;
        var v = _car.Values;
        var (sin, cos) = MathF.SinCos(s.Heading);
        _body.Move(0, new Copy(new Vector4(s.Position.X, s.Position.Y, s.Height, s.Heading), new Vector4(0, 0, 0, s.Pitch), s.Roll));
        for (int i = 0; i < 4; i++)
        {
            var w = new Vector3((i < 2 ? v.Wheelbase : -v.Wheelbase) / 2 + v.AxlesAhead, (i & 1) == 0 ? v.Track / 2 : -v.Track / 2, v.WheelRadius);
            float ground = i == 0 ? s.Wheels.X : i == 1 ? s.Wheels.Y : i == 2 ? s.Wheels.Z : s.Wheels.W;
            _wheels.Move(i, new Copy(new Vector4(s.Position.X + w.X * cos - w.Y * sin, s.Position.Y + w.X * sin + w.Y * cos, ground + w.Z,
                s.Heading + (i < 2 ? s.SteerAngle : 0)), new Vector4(0, 0, 0, s.WheelSpin)));
        }
        _lookZ += (s.Height - _lookZ) * (1 - MathF.Exp(-4 * seconds));                // slow, so that a curb kicks the car and not the picture
        _lookYaw += MathF.IEEERemainder(s.Heading - _lookYaw, 2 * MathF.PI) * (1 - MathF.Exp(-4.5f * seconds));
    }

    (Vector3 Eye, Vector3 Target) Follow()
    {
        float distance = _car.Values.CameraDistance, up = _car.Values.CameraHeight;
        var s = _car.State;
        var back = new Flat(-MathF.Cos(_lookYaw), -MathF.Sin(_lookYaw));
        float share = Math.Max(_world.Sight(s.Position, s.Position + back * distance, .45f), .3f);
        var eye = s.Position + back * distance * share;
        var ahead = s.Position - back * (distance / 2);
        return (new Vector3(eye.X, eye.Y, _lookZ + up + (1 - share) * 1.2f), new Vector3(ahead.X, ahead.Y, _lookZ + up * .46f));
    }

    protected override void Draw(GameTime time)
    {
        if (_mapOnly || _batches == null) return;
        long start = Stopwatch.GetTimestamp();
        var (eye, target) = Follow();
        var view = _free ? _fly.View : Matrix.CreateLookAt(eye, target, Vector3.UnitZ);
        const float halfWidth = .70f;                                                 // 70 degrees from left to right
        var size = GraphicsDevice.PresentationParameters;
        float aspect = (float)size.BackBufferWidth / size.BackBufferHeight;
        var projection = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(halfWidth / aspect), aspect, CelRenderer.Near, 8000);
        var from = new Vector4(_free ? _fly.Eye.X : eye.X, _free ? _fly.Eye.Y : eye.Y, 0, 0);
        for (int i = 0; i < _backdrop.Length; i++) (i == 0 ? _mountain : _clouds).Move(Math.Max(i - 1, 0), new Copy(_backdrop[i].Place + from));
        _renderer.SetTime(_day.Hour, _day.Look);
        _renderer.Draw(_batches, view, projection, _free ? _fly.Eye : eye, _effectBuffers);
        if (!_free) _dashboard.Draw(time, _car.State, _day.Hour, _runs.Active ? 1 : 10);
        if (_runs.Label is { } label) Label($"{label}, {Dashboard.Clock(_day.Hour)}");
        else DrawHud(time);
        if (_marking) Mark(_free ? _fly.Eye : eye, view, projection, MathHelper.ToDegrees(2 * MathF.Atan(halfWidth)));
        if (_markedFor > 0) DrawMark(view * projection, time);
        if (_marking) Capture.Save(GraphicsDevice, ZMark.Picture(_marked!.Number));
        _marking = false;
        _runs.AfterDraw(GraphicsDevice, _renderer, start, this);
        base.Draw(time);
    }

    void Label(string text)
    {
        _sprites.Begin();
        var size = _font.MeasureString(text) * 1.5f;
        _sprites.Draw(_dot, new Rectangle(0, 0, (int)size.X + 24, (int)size.Y + 12), Color.Black);
        _sprites.DrawString(_font, text, new Vector2(12, 6), Color.White, 0, Vector2.Zero, 1.5f, SpriteEffects.None, 0);
        _sprites.End();
    }

    void Mark(Vector3 eye, Matrix view, Matrix projection, float wide)
    {
        var size = new Point(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
        var way = Vector3.Normalize(Vector3.TransformNormal(
            new Vector3((2f * _mouse.X / size.X - 1) / projection.M11, (1 - 2f * _mouse.Y / size.Y) / projection.M22, -1), Matrix.Transpose(view)));
        var hit = ZMark.Find(_batches, eye, way);
        var s = _car.State;
        _marked = new ZMark(0, "open", eye, new Vector3(-view.M13, -view.M23, -view.M33), wide, size, new(_mouse.X, _mouse.Y), _day.Hour,
            new(s.Position.X, s.Position.Y, MathHelper.ToDegrees(s.Heading)), ZMark.Describe(hit, Region)).Add();
        Directory.CreateDirectory(Path.GetDirectoryName(ZMark.Picture(_marked.Number))!);
        (_markedAt, _markedFor) = (eye + way * (hit?.Distance ?? 1000), 2);
    }

    /// <summary>A ring around the marked spot, and its number, that fade.</summary>
    void DrawMark(Matrix viewProjection, GameTime time)
    {
        float left = (float)Math.Min(_markedFor, 1);
        _markedFor -= time.ElapsedGameTime.TotalSeconds;
        var p = Vector4.Transform(new Vector4(_markedAt, 1), viewProjection);
        if (p.W <= 0) return;
        var vp = GraphicsDevice.Viewport;
        var middle = new Vector2((p.X / p.W + 1) * vp.Width / 2, (1 - p.Y / p.W) * vp.Height / 2);
        _sprites.Begin();
        const int sides = 40;
        for (int i = 0; i < sides; i++)
        {
            float a = i * MathF.Tau / sides;
            _sprites.Draw(_dot, middle + 18 * new Vector2(MathF.Cos(a), MathF.Sin(a)), null, Color.Yellow * left, a, new Vector2(.5f), new Vector2(2, 3), SpriteEffects.None, 0);
        }
        string text = $"Marked {_marked!.Number}";
        var room = _font.MeasureString(text) * 1.3f;
        _sprites.Draw(_dot, new Rectangle((int)middle.X + 24, (int)(middle.Y - room.Y / 2) - 2, (int)room.X + 12, (int)room.Y + 4), Color.Black * left);
        _sprites.DrawString(_font, text, middle + new Vector2(30, -room.Y / 2), Color.Yellow * left, 0, Vector2.Zero, 1.3f, SpriteEffects.None, 0);
        _sprites.End();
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
        if (_problem != null) _sprites.DrawString(_font, _problem, new Vector2(10, 30), Color.Yellow);
        _sprites.End();
    }
}
