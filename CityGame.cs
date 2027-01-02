using System.Diagnostics;
using System.Text;
using CarPhysics;
using CityGen;
using Daylight;
using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Stories;
using Traffic;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>
/// The city from city.txt, and a car to drive through it. WASD drives, the arrow keys look around, C: free camera, M: map, G: another car, J: quests, R: back to the start,
/// H: load the cars' files, handling.txt, daylight.txt, materials.txt, effects.txt, clouds.txt, stars.txt, lightning.txt, traffic.txt, people.txt, paint.txt, shops.txt, faces.txt, city.txt, towns/, buildings/ and talks/ again.
/// </summary>
public sealed partial class CityGame : Game, ITogether
{
    internal static readonly (Flat Position, float Heading) Start = (new(4233.4f, 2432.3f), 2.68f);      // Watase, before parents_house on Shiro in the village, facing down the lane: StartPlaceTests
    (Flat Position, float Heading) _start = Start;                    // or in another plan the lane that is closest to the middle of its first town

    /// <summary>In a browser nothing is recorded, marked or written.</summary>
    static readonly bool Web = OperatingSystem.IsBrowser();

    string _root = CityFiles.FindRoot();
    readonly GraphicsDeviceManager _graphics;
    CityRuns _runs;
    bool _mapOnly;
    MapOrder? _map;
    // they begin before there is a window, and are made beside it
    static readonly Task<Playground> MakesRamps = Beside.Do(Playground.Steps(Playground.InCity));
    static readonly Task<Countryside> MakesValley = Beside.Do(Countryside.Steps(Countryside.InCity));
    static Playground Ramps => Beside.Wait(MakesRamps);
    internal static Countryside Valley => Beside.Wait(MakesValley);
    Playground? OnLand => _runs.City == null ? Ramps : null;      // not in the plans that citycli makes up or compares
    readonly StringBuilder _hud = new(80);
    readonly FlyCamera _fly = new();
    readonly WorldMap _worldMap = new();
    CelRenderer _renderer = null!;
    internal CelRenderer Renderer => _renderer;
    internal float RaysShown => _rays.Shown;
    internal CarEffects CarEffects => _effects;
    SpriteBatch _sprites = null!;
    SpriteFont _font = null!;
    Texture2D _dot = null!;
    Effect _fx = null!;
    Scene _scene = null!;
    IWorldSource _source = null!;
    Surroundings? _surroundings;
    Around _around = null!;                  // the areas that are there now
    World _world = null!, _near = null!;      // near: counted from _origin
    Flat _origin;
    Flat? _drawn;                            // what the things in the scene count from, once they are there
    Dashboard _dashboard = null!;
    MiniMap _miniMap = null!;
    StoryView _storyView = null!;
    PauseMenu _pause = null!;
    readonly Sharpness _sharpness;
    readonly HintsShown _hints;
    readonly string? _settings;                                                 // the file of KeptSettings
    FrameQueue _queue = null!;
    internal FrameQueue Queue => _queue;
    SliderPanel _hazePanel = null!, _cloudPanel = null!;                                       // one of them is open at most
    KeyHints? _flyKeys;
    internal static readonly RenderingLibrary.Graphics.Layer FlyLayer = new();
    Mirror _mirror = null!;
    Story _story = null!;
    Car _car = null!;
    Day _day = null!;
    /// <summary>The light atmosphere. Whoever wants another asks here.</summary>
    public HazeNow Haze { get; } = new();
    /// <summary>How many clouds there are now, how high, and the wind that moves them. clouds.txt says what they are when the game begins.</summary>
    public CloudSkyNow Sky { get; } = new();
    readonly Dictionary<string, string> _texts = new();                       // of the files that Load took
    CarEffects _effects = null!;
    Lightning _lightning = null!;
    EffectBuffers _effectBuffers = null!;
    SpotCircles _circles = null!;
    readonly SunRays _rays = new();
    Shade _shade = null!;
    float _unseen;                           // seconds of driving since the last frame
    string? _problem;                        // what is wrong with one of the text files, shown until it loads
    bool _free;
    bool _aiming;                            // Z is down: a ring shows what letting go would mark
    bool _letGoZ;                            // since the last frame. Also after a tap within one frame, as while a picture is saved, which the state of the keys never shows
    bool _marking;                           // Z was let go: mark what the next frame shows
    ZMark? _marked;                          // the last one, on screen for a moment
    Vector3? _markedAt;
    readonly MarkNote _note = new();
    MarkFilm? _film;                         // the frames after the last mark, while they are taken
    float _lookYaw;
    readonly CameraRise _rise = new();
    readonly RideWatch _ride = new();
    readonly CameraSwing _swing = new();
    readonly CameraTilt _tilt = new();
    readonly CameraOrbit _orbit = new();
    readonly PlaneCamera _planeCamera = new();
    KeyboardState _keys;
    MouseState _mouse;
    GamePadState _pad;
    int _frames;
    double _hudTime;

    /// <summary>One picture from above: of a hub, or with null of everything.</summary>
    public sealed record MapOrder(string? Hub, string Path, bool Lanes = false, bool Heights = false, BuiltRegion? Built = null, IReadOnlyList<SketchMap.Cell>? Sketches = null);

    public CityGame(string[] args) : this(new CityRuns(args), args.Contains("--map"), null) => (_night, _robot, HostPort, TitleFirst) = (Night.On && args.Contains("--night"), RobotFrom(args), args.Contains("--together") ? TogetherRun.PortOf(args) : HostPort, OpensOnTitle(args));

    /// <summary>When the city is loaded, the title screen asks what to play.</summary>
    internal bool TitleFirst { get; set; }

    /// <summary>--night: it begins at 21:00 on the freeway to Tenjin, and the clock stands still. T goes on to the next time.</summary>
    readonly bool _night;
    internal bool BeganAtNight => _night;

    /// <summary>What R does, and Restart in the window of Esc.</summary>
    internal void BeginAgain()
    {
        if (EventOff(Online.Held.Restart)) return;
        _story.Leave();
        Begin("R");
        _worldMap.Open = false;
    }

    void Begin(string by)
    {
        if (!_night) { Restart(_start.Position, _start.Heading, by); return; }
        var (at, heading) = ToTenjin();
        Restart(at, heading, by);
    }

    internal (Flat At, float Heading) ToTenjin()
    {
        var tour = new Tour(Beside.Wait(_source.Ask(0)).Region, true, 1);
        var leg = tour.Legs.First(l => l.Freeway.Plan.Name == "Aozora");
        tour.Begin(leg.From + (int)((leg.To - leg.From) * .9));
        return (tour.Path[tour.At], tour.Heading(tour.At));
    }

    /// <summary>The automatic run is over.</summary>
    public bool Done { get; private set; }

    static CityGame? _hidden;
    /// <summary>Made by Take, for tests and pictures: from its first frame on it reads no mouse and no gamepad of the computer, only Hand, HandPad and HandPadIs.</summary>
    bool _taken;
    /// <summary>The mouse of a hidden game.</summary>
    internal MouseState Hand { get; set; }
    /// <summary>The gamepad of a hidden game.</summary>
    internal GamePadState HandPad { get; set; }
    /// <summary>What the gamepad of a hidden game says of itself.</summary>
    internal (string? Name, string? Id) HandPadIs { get; set; }
    /// <summary>The player used the gamepad last, and not the keys: hints name its buttons.</summary>
    internal bool ButtonsLast { get; set; }
    const float Moved = .3f;                 // of a stick or a trigger, more than one that nobody touches

    /// <summary>Takes these pictures of the city in the current folder, without a window. Every call in a process uses the same game.</summary>
    public static CityGame Take(CityRuns runs) => Take(runs, null);
    public static CityGame Take(MapOrder map) => Take(new CityRuns(Array.Empty<string>()), map);

    /// <summary>A region just built from the plan, with what else the game has on the land. From then on these places are among its hubs.</summary>
    public static BuiltRegion Play(Region region) => new(Valley.AddTo(Ramps.AddTo(region)), Ramps, Valley);

    static CityGame Take(CityRuns runs, MapOrder? map)
    {
        var game = _hidden;
        if (game == null)
        {
            Hidden.Prepare();
            game = new CityGame(runs, map != null, map) { _taken = true };
        }
        else
        {
            if (!runs.Size.SequenceEqual(game._runs.Size)) throw new InvalidOperationException("all pictures of one process have the same size");
            (game._runs, game._mapOnly, game._map, game._root, game._free, game._justDriving, game._storyMode, game.Done) = (runs, map != null, map, CityFiles.FindRoot(), false, false, false, false);
            game.JumpAtLeast = 0;
            game._recordedWind = null;
            game.ButtonsLast = false;
            game.HandPadIs = default;
            if (game.Together) game.Over();                                    // the pictures before may have played with others, and those after them would not be alone
            game._sharpness.Reset();
            game._hints.Reset();
            // what the pictures before tried stays out of these: a bar stood in the middle of the next pictures, over what they looked at, and a destination behind the next map
            for (int n = 0; n < game._barTried.Length; n++) game.TryHealth(n, -1);
            (game.Destination, game._toRoad, game._click) = (null, null, null);
            game._problem = null;                                              // a mistake in the files of the folder before
            // nor what they did to the car and to the world: a shop that was open, a quest that still played, a row tried without one that left the engine off, the dents of every car
            game.LeaveShop();
            game._story?.GiveBack();
            game.RepairAll();
            (game._purse, game._paintJobs, game._mods, game._gasBought, game._repairsBought) = (null!, null!, null!, null!, null!);
            game.LoadShops();
            game.Haze.Set(CityCelTest.Haze.Default);
            Finish(game.LoadCity());
            game._storyView?.Show(0);                                          // and no hint, line or goal of the story before stands on the page until the first frame draws it
        }
        Hidden.Run(game, () => game.Done);
        return _hidden = game;
    }

    CityGame(CityRuns runs, bool mapOnly, MapOrder? map)
    {
        (_runs, _mapOnly, _map) = (runs, mapOnly, map);
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = _runs.Size[0], PreferredBackBufferHeight = _runs.Size[1], GraphicsProfile = GraphicsProfile.HiDef,
            SynchronizeWithVerticalRetrace = !_runs.Active && !mapOnly && !Hidden.Asked,          // a hidden one would wait forever while the screen is off
        };
        IsFixedTimeStep = false;
        string[] asked = Web ? [] : Environment.GetCommandLineArgs();           // tools for issue 105, see PopsRun.cs
        if (asked.Contains("--vsync-off")) _graphics.SynchronizeWithVerticalRetrace = false;
        if (asked.Contains("--full") || asked.Contains("--full-own")) (_graphics.IsFullScreen, _graphics.HardwareModeSwitch) = (true, asked.Contains("--full-own"));
        _pops = PopsRun.From(this, asked);
        if (Web) InactiveSleepTime = TimeSpan.Zero;                       // a page can't sleep: without focus it asked for the time for 20 ms in every frame
        _sleeps = InactiveSleepTime;
        IsMouseVisible = true;
        Content.RootDirectory = "Content";
        Window.Title = "City cel test";
        Window.AllowUserResizing = true;
        Window.KeyUp += (_, e) => _letGoZ |= e.Key == Keys.Z;
        _settings = _runs.Active || mapOnly || Hidden.Asked || Web || _runs.State != null ? null : Sharpness.File;
        ((ITogether)this).Typed[PauseMenu.Name] = KeptSettings.Read(_settings, "name") ?? "";
        _sharpness = _runs.Active || mapOnly || Hidden.Asked ? new() : new(_settings, Sharpness.Begins(Web));        // pictures and measurements don't depend on what was chosen here, and stay at 2x
        _hints = new(_runs.Active || mapOnly || Hidden.Asked ? null : _settings);
        if (!_runs.Active && !mapOnly && !Beside.Alone)
        {
            _begun = Task.Run(BeginCity);
            Task.Run(() => SameWorld.Code.Value);
        }
    }

    protected override void LoadContent()
    {
        _queue = new();
#if DX
        DxWindow.Flipped(GraphicsDevice);
#endif
        _sprites = new SpriteBatch(GraphicsDevice);
        _font = Content.Load<SpriteFont>("Hud");
        _dot = new Texture2D(GraphicsDevice, 1, 1);
        _dot.SetData(new[] { Color.White });
        if (_runs.Active || _mapOnly)
        {
            Finish(LoadCity());
            Loaded?.Invoke();
        }
        else
        {
            if (!Web) NoteScreen(Session = new SessionLog(SessionLog.Folder));
            if (Session is { } log) _startWatch = new(log.Note);
            BeginLoading();
        }
    }

    /// <summary>Loads the city and records from there on what happens to the car.</summary>
    internal void Record()
    {
        NoteScreen(Session = new SessionLog(SessionLog.Folder));
        Finish(LoadCity());
    }

    /// <summary>The screen, the card and how the picture gets there, once in each recording. "frames" counts late pictures against that screen.</summary>
    void NoteScreen(SessionLog log)
    {
        if (Web) return;
        var facts = Screen;
        SlowFrames.Screen = facts.Period;
        log.Note(facts.Line);
    }

    /// <summary>As it is at this moment. On the thread that draws.</summary>
#if DX
    internal ScreenFacts Screen => DxWindow.Screen(Window.Handle, GraphicsDevice, GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight, _graphics.SynchronizeWithVerticalRetrace) with { Sleeps = InactiveSleepTime.TotalMilliseconds };
#else
    internal ScreenFacts Screen => ScreenFacts.Read(Window.Handle, GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight, _graphics.SynchronizeWithVerticalRetrace) with { Sleeps = InactiveSleepTime.TotalMilliseconds };
#endif

    protected override void Dispose(bool disposing)
    {
        Session?.Dispose();
        _party?.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>How often the city was loaded, for a test of what goes without.</summary>
    internal int CitiesLoaded { get; private set; }

    /// <summary>The city of the folder, in steps, see LoadingCity.cs.</summary>
    IEnumerable<float?> LoadCity()
    {
        CitiesLoaded++;
        Compiled.Ahead(typeof(Car), typeof(Traffic.Cars));
        // ---- the car
        var handling = Load("handling.txt", Handling.Parse) ?? throw new FormatException(_problem);
        var values = LoadCars(_runs.Car ?? handling.Car);

        // ---- layers 1 and 2, with the land that they stand on
        _startWatch?.Phase("files");
        while (_begun is { IsCompleted: false }) yield return null;
        var (texts, source, built) = _begun?.GetAwaiter().GetResult() ?? BeginCity();
        _begun = null;
        yield return 140;
        var (region, things, palette, around) = ((Region)null!, (Movables?)null, (Palette)null!, (Surroundings)null!);
        if (_map == null && !_mapOnly)
        {
            // other threads make the city, and beside it this one makes what needs no city
            things = NewThings(source);
            around = Surround(source, palette = ReadPalette(), things);
            if (CityFiles.OtherPlan != null && source.Regions[0].Plan.Hubs[0] is var first) _start = (new((float)first.X, (float)first.Y), 0);
            around.Follow(new(_start.Position, 0), new(_start.Position, 0));
            yield return 20;
            _startWatch?.Phase("interface");
            foreach (var step in Dress(palette, values)) yield return step;
        }
        _startWatch?.Phase("land");
        // nobody knows how many steps it has: each gives a little of what is left
        const float all = 300;
        float given = 0;
        while (!built.IsCompleted)
        {
            if (!Beside.Step()) yield return null;
            float some = (all - given) * .0008f;
            given += some;
            yield return some;
        }
        yield return all - given;
        region = built.GetAwaiter().GetResult().Region;
        if (CityFiles.OtherPlan != null) _start = LaneSpots.Nearest(region, null, values, _start.Position);
        yield return 20;
        if (_map != null)
        {
            if (_map.Sketches is { } sketches) SketchMap.Save(GraphicsDevice, _sprites, _font, sketches, _map.Path);
            else Draw(region, _map.Hub, _map.Path, _map.Lanes, _map.Heights);
            yield break;
        }
        if (_runs.City == null && !Web) WritePieces(region);
        if (_mapOnly)
        {
            string output = Path.Combine(_root, "out");
            File.WriteAllText(Path.Combine(output, "layout.txt"), region.ToText());
            Draw(region, null, Path.Combine(output, "map.png"));
            foreach (var hub in region.Plan.Hubs) Draw(region, hub.Name, Path.Combine(output, $"map_{hub.Name}.png"));
            yield break;
        }

        // ---- layer 3
        _startWatch?.Phase("scene");
        var day = LoadDay() ?? throw new FormatException(_problem);
        _effects = new CarEffects(Load("effects.txt", EffectSettings.Parse) ?? throw new FormatException(_problem)) { Ground = p => _leafWorld?.UnderTire(p + _effects.Origin - _leafWorld.Origin) ?? default };
        _lightning = new(Load("lightning.txt", LightningSettings.Parse) ?? throw new FormatException(_problem));
        _renderer.Bolts?.Dispose();
        _renderer.Bolts = new(GraphicsDevice, _fx, _lightning);
        LoadStars();
        if (!LoadClouds() || !LoadShops()) throw new FormatException(_problem);
        Sky.Begin(_cloudPlan!.Sky);
        _changing = null;
        _car = new Car(values, null!, handling) { Stepped = Stepped, Struck = Struck };
        Session?.Uses("car", CarTexts);
        MadeFrom(texts, region);
        TakeTank();
        Blow();
        LoadPeople();
        foreach (var step in Show(source, things, _start.Position, palette, around)) yield return step;
        _startWatch?.Phase("roads");
        NewTraffic();
        while (_traffic?.HasRoads(_start.Position.X, _start.Position.Y) == false) yield return Beside.Step() ? 0 : null;       // or the first step of the drive waits for them
        NewPeople();
        yield return 20;
        _day = day;
        if (_runs.Hour is { } hour) _day.Set(hour);
        NewStory();
        yield return 40;
        if (_night) _day.Set(21);
        Begin("start");
        TellFiles();
        BeginRain();                                                         // it asks what is over the car
        yield return 10;
    }

    static Palette ReadPalette() => new(CityFiles.Materials);

    void StartRenderer(Palette palette)
    {
        _fx ??= new Effect(GraphicsDevice, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "Cel.mgfx")));
        _renderer ??= new CelRenderer(GraphicsDevice, _fx, 0, 9);
        _renderer.SetPaints(palette.Paints);
        Panels.Start(this);
        // the mouse of whoever works on this computer is no part of a hidden picture
        if (_runs.Active) Gum.GumService.Default.Cursor.TransformMatrix = Matrix.CreateTranslation(-100000, 0, 0);
    }

    /// <summary>What lies over the picture, and needs no city.</summary>
    IEnumerable<float?> Dress(Palette palette, CarValues values)
    {
        StartRenderer(palette);
        yield return 5;
        (_dashboard ??= new Dashboard(this) { Notes = t => Session?.Note(t) }).Palette = palette;
        yield return 5;
        foreach (var _ in _dashboard.Steps(values)) yield return 30;
        yield return 30;
        _storyView ??= new StoryView(palette);
        yield return 130;
        _storyView.Prepare(StoryPlaces.Texts().Concat(StoryPlaces.Quests()).SelectMany(t => t.Text));
        yield return 40;
        _mirror ??= new Mirror(GraphicsDevice, palette);
        _carMenu ??= new CarMenu();
        _carPictures ??= new CarPictures(GraphicsDevice, (car, bar) => bar ? WithBar(car) : Whole(car));
        _paintMenu ??= new PaintMenu(_dashboard.Count);
        _modMenu ??= new PaintMenu(_dashboard.Count);
        _billMenu ??= new BillMenu(_dashboard.Count);
        _sleepMenu ??= new SleepMenu(_dashboard.Count);
        _pause ??= new PauseMenu(palette, BeginAgain, Web ? null : Exit, this, _sharpness, StoriesNow, _hints, EventRows, (StoryMode, FreeMode, ToTitle, () => StoryBegun, RestartStory)) { Restarts = () => !_storyMode, Notes = t => Session?.Note(t) };
        _hazePanel ??= SliderPanel.Of(palette, Haze);
        _cloudPanel ??= SliderPanel.Of(palette, Sky, () => _cloudPlan!, FreeWeather, Heading, () => Strikes(_lightning.Ask(_rays.Flashed)));
        if (_flyKeys == null)
        {
            _flyKeys = _dashboard.Keys(KeyHints.Flying, KeyHints.FlyingButtons);
            _flyKeys.All.Visible = false;
            Hud.Add(_flyKeys.All, FlyLayer);
            _darkCover = new();
        }
        MakeEventKeys(palette);
        _miniMap ??= new MiniMap(GraphicsDevice);
        yield return 10;
    }

    /// <summary>What is around the car in this world, from now on made by other threads.</summary>
    Surroundings Surround(IWorldSource source, Palette palette, Movables? things)
    {
        Surroundings? next = null;
        return next = new Surroundings(source, palette, Scene.Traffic(things) > 0, GraphicsDevice, things, a => { if (_surroundings == next) Show(a); })
            { KeepsAll = _runs.Active, KeptIn = Web || CityFiles.OtherPlan != null || CityFiles.OtherLand != null ? null : Path.Combine(_root, "out", "ground") };
    }

    /// <summary>With the night, unless it is off.</summary>
    Day? LoadDay()
    {
        var day = Load("daylight.txt", Day.Parse);
        if (day == null || !Night.On || Load("night.txt", Day.Parse) is not { } night) return day;
        day.Whole = true;
        if (_night) day.Hold();
        return day.With(night);
    }

    internal void At(double hour) => _day.Set(hour);
    NightLights? _nightLights;
    internal string NightCount => _nightLights == null ? "" : FormattableString.Invariant($"{_nightLights.Count}, light picture {_nightLights.Memory / 1048576} MB, far points {_nightLights.FarBytes / 1048576.0:0.0} MB made in {_nightLights.FarSeconds:0.00} s");
    Batch? _avenueLamps;
    LitIn? _lit;

    /// <summary>
    /// What shines around the car. The avenues have no lamps in the plan yet: here they get some, only while night is on.
    /// again: the game asks, because something in the batches has changed. Otherwise the lights stay while they would be found in the same things: on a drive
    /// mostly the ground of a square comes or goes, which has no light, and finding all of them again made 1.5 MB each 50 m.
    /// </summary>
    Batch[] Shine(Around around, bool again)
    {
        if (!Night.On) return around.Batches;
        _nightLights ??= _renderer.Night = new NightLights(GraphicsDevice, _fx);
        foreach (var r in around.Regions) _nightLights.Add(r.Built, _scene.Palette);
        if (!again && _lit is { } lit && lit.Still(around, _origin)) return lit.Lamps == null ? around.Batches : [.. around.Batches, lit.Lamps];
        var lamps = new List<Copy>();
        foreach (var hub in around.Regions.SelectMany(r => r.Built.Region.Plan.Hubs.Zip(r.Built.Region.Hubs)))
            foreach (var road in hub.First.Roads.Where(r => r.Class == "avenue"))
                for (double u = road.A + 14; u < road.B - 8; u += 34)
                    foreach (int side in new[] { -1, 1 })
                    {
                        var (x, y) = road.At(u + (side > 0 ? 17 : 0), side * (road.Half + .5));
                        x += hub.First.X; y += hub.First.Y;
                        lamps.Add(new(new Vector4((float)(x - _origin.X), (float)(y - _origin.Y), (float)(hub.Second.Rise + (hub.Second.Relief?.At(x, y) ?? 0)), road.Vertical ? MathF.PI / 2 : road.Way(u) is var (wx, wy) ? MathF.Atan2((float)wy, (float)wx) : 0)));
                    }
        var from = _origin;
        IEnumerable<Batch> all = around.Batches;
        if (lamps.Count > 0)
        {
            var model = _avenueLamps?.Model ?? new CelModel(work => work(GraphicsDevice), CityFiles.Model("lamp"), _scene.Palette);
            all = all.Append(_avenueLamps = new Batch(model, lamps.ToArray(), true, part: true) { From = from, AtNight = true });
        }
        var shown = all.ToArray();
        _nightLights.Show(shown, from, lamps.Count > 0 ? _avenueLamps : null, around.Regions.SelectMany(r => r.Built.Region.Freeways));
        _lit = new(around, from, lamps.Count > 0 ? _avenueLamps : null);
        return shown;
    }

    /// <summary>What Blender makes the missing models from.</summary>
    void WritePieces(Region region)
    {
        string output = Path.Combine(_root, "out");
        Directory.CreateDirectory(output);
        File.WriteAllLines(Path.Combine(output, "pieces.txt"), CityFiles.Pieces(region, AllCars));
    }

    IWorldSource Source((string Name, string Text)[] texts) => _runs.City is { } city ? new CitySource(city) : new CitySource(texts, Ramps, Valley, _runs.World);

    /// <summary>Drives on in this world, in place of the one before. When something is wrong with it, that one stays.</summary>
    IEnumerable<float?> Show(IWorldSource source, Movables? things, Flat at, Palette palette, Surroundings next)
    {
        bool there = false;
        try
        {
            CityFiles.CheckModels(Beside.Wait(source.Ask(0)).Region, AllCars);
            float made = 0;
            foreach (float now in next.Load(new(at, 0), Turn))
            {
                yield return (now - made) * 250;
                yield return null;
                made = now;
            }
            yield return (1 - made) * 250;
            there = true;
        }
        finally { if (!there) next.Dispose(); }
        var scene = new Scene(work => work(GraphicsDevice), palette, Beside.Wait(source.Ask(0)).Region.Hubs[0].Bounds, AllCars, things, HowMany);
        _onLand = source.Regions[0].Plan.Land != null;
        _surroundings?.Dispose();
        _nightLights?.Forget();
        Repaint(palette);
        _scene?.Dispose();
        (_source, _surroundings, _scene, _drawn, _car.Things) = (source, next, scene, null, things);
        (_traffic, _lights, _people) = (null, null, null);                    // of the world before
        _effects.Shards.Clear();
        PutOut();
        _lost = things == null ? null : new(work => work(GraphicsDevice), things, scene) { Left = Dropped };
        _hitCars = things == null ? null : new(work => work(GraphicsDevice), things, scene, _lost!) { Dropped = Dropped, Notes = t => Session?.Note(t), Smashed = SmashOther, Shattered = ShatterOther, Bends = KeepDent, Sheds = () => _effects.Settings.PartsAmount, Wrecks = Wrecks, Wrecked = Wrecked };
        PrepareDamage();
        if (_party != null) MakeOthers(false);
        _trains?.Dispose();
        _vending = things == null ? null : new(things, scene) { Thrown = Dropped, Shattered = ShatterPane, Dark = (x, y) => _nightLights?.Off(x, y), Cans = () => _effects.Settings.CansAmount };
        _trainBodies = things == null ? null : new(things);
        _trains = new(work => work(GraphicsDevice), palette);
        yield return 110;                                                    // 70 of it for the people
        _renderer.SetPaints(palette.Paints);
        _dashboard.Palette = palette;
        _circles?.Dispose();
        _circles = new SpotCircles(GraphicsDevice, _fx, palette["orange"].Mid, s => _story.IsOpen(s), s => SpotFit.Radius(RegionAt(s.Place), s));
        _effectBuffers?.Dispose();
        _effectBuffers = new EffectBuffers(GraphicsDevice, _fx, _effects);
        foreach (var step in MakeCarMenu(palette)) yield return step;             // before the hills are there
        Show(next.Now!);
    }

    /// <summary>What is around the car has changed.</summary>
    void Show(Around around)
    {
        bool again = around == _around;
        _around = around;
        if (_car.Things is { } things) _scene.Pushed!.Hide(things, around.Batches);
        _scene.Areas = [.. Shine(around, again), .. _trains!.Show(around)];
        _trainBodies?.Use(around.Regions.Select(r => r.Built.Region));
        _miniMap.Lands = around.Maps;
        _renderer.Hills.Hills = around.Hills;
        _renderer.Towns.Show(around.FarTowns, around.Towns);
        LiftClouds();
        _renderer.MakeRoom(_scene.Batches.Sum(b => b.Full > 0 ? 0 : b.Places.Length));
        _shade = new Shade(_scene.Batches, _scene.Cars.SelectMany(c => new[] { c.Body, c.Wheels, c.Bare }).ToArray());
        _car.World = around.World;
        _world = (World)_car.World;                                          // without the parked cars that were pushed away
        _near = (World)_world.From(_origin);
        _effectBuffers.Outlets = around.Steam;
        _leafWorld = new(around, _scene.Palette) { Origin = _origin, Near = _near };
        _burnt.Show(around.Batches);
        _effects.Leaves.LookAgain();
        if (_people != null) _people.World = _world;
        if (_traffic == null) return;
        _traffic.World = _world;
        // they are found in the batches of the models alone, and looking all of them up again made 1.3 MB
        if (_lights == null || _lightsIn != around.Models) (_lights, _lightsIn) = (new TrafficLights(_scene.Batches, _traffic), around.Models);
    }

    /// <summary>The region that is closest to a place, of those that are there.</summary>
    Region RegionAt(Flat place) => _around.Regions.MinBy(r => Surroundings.Distance(_source.Regions[r.Index].Land, place)).Built.Region;
    internal Region Region => RegionAt(_car.State.InWorld);
    LandFar.Rough? RoughAt(Flat place) => _around.Regions.MinBy(r => Surroundings.Distance(_source.Regions[r.Index].Land, place)).Built.Tiles?.Rough;
    internal IEnumerable<string> Drawn => _scene.Batches.Select(b => b.Model.Name);
    internal Batch[] Batches => _scene.Batches;

    /// <summary>Waits for what the physics needs around a place. In the automatic runs for everything, so that their pictures are the same every time.</summary>
    void Need(Flat place) => _surroundings!.Need(new(place, 0), Eye(place), _runs.Active);

    /// <summary>For a picture of where the car is now.</summary>
    internal void Settle() => Need(_car.State.InWorld);

    /// <summary>The free camera, or the place of the car.</summary>
    System.Numerics.Vector3 Eye(Flat car) => _free ? _fly.Eye.ToNumerics() + new System.Numerics.Vector3(_origin, 0) : new(_look?.Eye ?? car, 0);

    /// <summary>What H does.</summary>
    internal void LoadFiles()
    {
        _problem = null;
        LeaveShop();
        Session?.Note(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"H at={_car.Latest.Position.X},{_car.Latest.Position.Y} heading={_car.Latest.Heading}"));
        _car.Handling = Load("handling.txt", Handling.Parse) ?? _car.Handling;
        LoadCarsAgain();
        Session?.Uses("car", CarTexts);
        _effects.Settings = Load("effects.txt", EffectSettings.Parse) ?? _effects.Settings;
        _lightning.Settings = Load("lightning.txt", LightningSettings.Parse) ?? _lightning.Settings;
        LoadClouds();
        LoadStars();
        LoadShops();
        if (LoadDay() is { } day)
        {
            day.Set(_day.Hour);                                               // new colors, same time
            day.Stands = _day.Stands;
            _day = day;
        }
        ThingsBack();
        Reload();
        LoadTalks();
        TellFiles();
    }

    CloudPlan? _cloudPlan;
    string? _cloudText;

    /// <summary>clouds.txt, when it has changed. With a mistake the clouds from before stay, and the reason is on screen.</summary>
    bool LoadClouds()
    {
        if (Load("clouds.txt", CloudPlan.Parse) is not { } plan) return false;
        if (_cloudText == _texts["clouds.txt"]) return true;
        try
        {
            var clouds = new Clouds(GraphicsDevice, _fx, plan, ReadPalette());
            _renderer.Clouds?.Dispose();
            _renderer.Clouds = clouds;
            LiftClouds();
        }
        catch (IOException e) { Problem(e.Message); return false; }          // a model that isn't there
        (_cloudText, _cloudPlan) = (_texts["clouds.txt"], plan);
        Sky.Set(_weather != null && plan.Weathers.ContainsKey(_weather) ? plan.Under(_weather) : plan.Sky);
        _changing = null;
        return true;
    }

    /// <summary>stars.txt. With a mistake the stars from before stay, and the reason is on screen.</summary>
    void LoadStars() { if (Load("stars.txt", StarPlan.Parse) is { } plan) Night.Stars = plan; }

    HillShade? _cloudLand;

    /// <summary>For the land that is around now, and the clouds that are there now.</summary>
    void LiftClouds()
    {
        if (_cloudLand == _around?.Hills && _renderer.Clouds!.Land != null) return;
        _cloudLand = _around?.Hills;
        _renderer.Clouds!.Land = _cloudLand == null ? null : new(_cloudLand, _renderer.Clouds.Plan, _renderer.Clouds.Widest);
    }

    /// <summary>What P does, for who writes a quest: the line of a place for where the car stands, on the screen and in out/places.txt. See PlaceLine.</summary>
    void NotePlace()
    {
        var car = _car.State;
        if (PlaceLine.Of(RegionAt(car.InWorld).Plan, car.InWorld, car.Heading) is not { } place) { Notify("A place for a quest is on a street of a town, and here is none"); return; }
        PlaceLine.Add(place);
        Notify($"{place.Line}   for {place.File}, and kept in out/places.txt", seconds: 12);
    }

    /// <summary>No talk has been heard and no quest begun, and talks/ and quests/ are read.</summary>
    void NewStory()
    {
        _storyView.Story = _story = new Story(StoryBook.Empty) { Game = this, Keep = KeepWorld, Hurry = HurryQuest, Carry = CarryTo, Player = () => Typed(PauseMenu.Name) is var name && Online.Party.IsName(name) ? Online.Party.Clean(name, 0) : "", Reaches = s => _circles.Holds(s, _car.State.InWorld, _car.State.Height),
            Names = () =>
            {
                if (_pause.Open) return false;
                if (_story.Player() != "") return true;
                AskName(() => { });                                             // a quest that was begun without the one that asks: from the list of stories, or where no name is kept
                return false;
            },
            Hour = () => _day.Hour % 24, After = seconds => _day.After(seconds), Pays = Earn, Way = Meters, Minute = () => _prices?.Delivery ?? default, Tip = () => _prices?.Tip ?? default, Tips = EarnTip, Ends = WrapUp, Begins = Offer, Chance = of => _certain ? 0 : Random.Shared.Next(of) };
        _story.Remember((_kept = KeptSettings.Read(_settings, "finished") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        _story.Remember(CarsKept.Pairs(_settings, "played"), CarsKept.Pairs(_settings, "said"));
        (_keptPlayed, _keptSaid) = (string.Join(';', _story.Played), string.Join(';', _story.SaidOnce));
        _storyView.Entered = Enter;
        _storyView.ButtonsLast = () => ButtonsLast;
        LoadTalks();
    }

    /// <summary>
    /// For the hidden game that stays open between the runs of citycli talk (OpenGame): talks/ and quests/ as they are now, and the story, the clock, the traffic
    /// and the player's name as in a game that has just started in the same city. The car is whole, and stands where it is: ToStart puts it where such a game has it.
    /// True: the files could be read.
    /// </summary>
    internal bool AsNew()
    {
        Clean();
        _problem = null;
        ((ITogether)this).Typed[PauseMenu.Name] = "";
        if (LoadDay() is { } day) _day = day;
        NewStory();
        ThingsBack();
        Repair();
        FillTank();
        NewTraffic();
        return _problem == null;
    }

    /// <summary>The car stands where it does when the game starts.</summary>
    internal void ToStart() => Restart(_start.Position, _start.Heading, "run");

    /// <summary>The files of talks/. With a mistake the talks from before stay, and the reason is on screen.</summary>
    void LoadTalks()
    {
        var texts = StoryPlaces.Texts().ToArray();
        try
        {
            var book = StoryBook.Parse(texts, p => _source.Regions.Select(r => StoryPlaces.Find(r.Plan, p)).FirstOrDefault(at => at != null), StoryPlaces.Played());
            SceneActions.Read(book, _source.Regions.SelectMany(r => r.Plan.Hubs));
            _story.Book = _justDriving ? book.Places() : book;
        }
        catch (Exception e) when (e is FormatException or IOException) { Problem(e.Message); }
        _storyView.Prepare(texts.Concat(StoryPlaces.Quests()).SelectMany(t => t.Text));
    }

    internal Scene Scene => _scene;
    internal Story Story => _story;
    internal StoryView StoryView => _storyView;
    internal PauseMenu Pause => _pause;
    internal SliderPanel HazePanel => _hazePanel;
    internal SliderPanel CloudPanel => _cloudPanel;

    /// <summary>city.txt, towns/ and buildings/ again. The car stays, unless something stands there now. With a mistake everything stays, and the reason is on screen.</summary>
    internal void Reload()
    {
        _surroundings!.Rest();                                               // both read the types of buildings
        _source.Rest();
        var own = Catalog.Own.ToArray();
        try
        {
            var texts = CityFiles.CityTexts();
            var source = Source(texts);
            var built = source.Ask(0);
            var region = Beside.Wait(built).Region;
            WritePieces(region);
            var old = CityFiles.ToExport(CityFiles.Pieces(region, AllCars));
            LoadPeople();
            var (things, palette) = (NewThings(source), ReadPalette());
            Finish(Show(source, things, _car.State.InWorld, palette, Surround(source, palette, things)));
            MadeFrom(texts, region);
            NewTraffic();
            NewPeople();
            if (old.Length > 0) Problem($"changed, but shown with the model from before: {string.Join(", ", old)}. Take a picture with citycli, which builds it, and press H again");
        }
        catch (Exception e) when (e is PlanException or FormatException or InvalidDataException or IOException)
        {
            Catalog.Use(own);
            Problem(e.Message);
            return;
        }
        if (_car.Blocked()) Restart(_start.Position, _start.Heading, "H");
    }

    void Problem(string text) => _problem = _problem == null ? text : $"{_problem}\n{text}";
    internal string? Trouble => _problem;

    void Draw(Region region, string? hub, string path, bool lanes = false, bool heights = false)
    {
        int i = region.Plan.Hubs.FindIndex(h => h.Name == hub);
        if (hub == null) CityMap.Save(GraphicsDevice, _sprites, _font, region, path);
        else CityMap.Save(GraphicsDevice, _sprites, _font, region.Plan.Hubs[i], region.Hubs[i], region.Land, path, lanes ? new Traffic.RoadMap(region).Hub(i) : null, heights ? TownGround.Of(region, i) : null);
    }

    /// <summary>Null, and the reason on screen, when the file has a mistake.</summary>
    T? Load<T>(string file, Func<string, T> parse) where T : class
    {
        try
        {
            var text = File.ReadAllText(Path.Combine(_root, file));
            var read = parse(text);
            _texts[file] = text;
            return read;
        }
        catch (Exception e) when (e is FormatException or IOException)
        {
            Problem(e.Message);
            return null;
        }
    }

    /// <summary>What was pushed around stands where it began again.</summary>
    void ThingsBack()
    {
        if (_car.Things == null) return;
        Session?.Note("back");
        _car.Things.Reset();
        _scene.Pushed!.Back();
        _hitCars!.Clear();
        _lost!.Clear();
        if (_vending!.Clear() && Night.On) Show(_around);
        _traffic?.Reset();
        PutOut();
        _stepped = 0;
    }

    /// <summary>by: what puts the car there, for the recording.</summary>
    void Restart(Flat position, float heading, string by, float? on = null)
    {
        LeavePlane();
        if (by is "R" or "run") ThingsBack();
        if (by == "run") Repair();
        Need(position);
        float height = on ?? _world.StreetAt(position);
        Session?.Placed(by, position, heading, height);
        _put++;
        _car.Place(position, heading, height);
        FromOthers();
        _signal.Placed(_car.State.Heading);
        _mirror.Away();
        Recenter();
        _lookYaw = heading;
        _rise.Place(_car.State.Height, Uphill());
        _ride.Placed();
        Orbit(float.PositiveInfinity);
        _rays.Jump();
    }

    protected override void Update(GameTime time)
    {
        if (_mapOnly) { Done = true; return; }
        if (_loading != null)
        {
            if (Web) SlowFrames.Begin(null, 0, 0, 0, 0, 0);                    // a page knows which frame never came back, and hears of one that took a second
            GoOnLoading(time);
            SlowFrames.Did(FramePart.Loading);
            return;
        }
        SlowFrames.Focus = IsActive;                                       // the sleep of a window without focus was right before this, in the frame that ends here
        SlowFrames.Begin(Session, _sharpness.Now, GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight, _renderer?.Drawn.X ?? 0, _renderer?.Drawn.Y ?? 0, _ride);
        KeyboardState keys = Keyboard.GetState(), last = _keys;
        if (_robot?.Key is { } pressed) keys = new KeyboardState([.. keys.GetPressedKeys(), pressed]);
        if (_pops != null) keys = new KeyboardState(_pops.Step(time.ElapsedGameTime.TotalSeconds));
        bool letGoZ = _letGoZ;
        _letGoZ = false;
        bool hidden = _taken || _runs.Active || Hidden.Asked;                                    // then the mouse and the gamepad of this computer are somebody else's: only what a test hands in counts
        MouseState mouse = hidden ? Hand : Mouse.GetState(), lastMouse = _mouse;
        (_keys, _mouse) = (keys, mouse);
        GamePadState pad = hidden ? HandPad : Pad(out _padNow), lastPad = _pad;
        _pad = pad;
        if (!hidden) MeetPad(_padNow);
        else if (HandPadIs != _handPadWas) Meet((_handPadWas = HandPadIs).Name, HandPadIs.Id, "made up");
        if (keys.GetPressedKeyCount() > 0) ButtonsLast = false;
        else if (pad.Buttons != default || pad.DPad != default || Math.Max(pad.Triggers.Left, pad.Triggers.Right) > Moved || Math.Max(pad.ThumbSticks.Left.Length(), pad.ThumbSticks.Right.Length()) > Moved) ButtonsLast = true;
        ReadButtons(pad, lastPad);
        bool Pushed(Buttons b) => pad.IsButtonDown(b) && lastPad.IsButtonUp(b);
        bool Pressed(Keys k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        float seconds = (float)time.ElapsedGameTime.TotalSeconds;

        if (_runs.Active)
        {
            if (!_runs.Next(this)) Done = true;
            return;
        }
        _search?.Step(System.Diagnostics.Stopwatch.GetElapsedTime(Began).TotalSeconds);
        bool asked = EventKeys(keys, last) | RaceKeys(keys, last);                                                               // Esc may be the answer to its question
        bool menu = IsActive && (_shop == null || _pause.Open) && !asked && !GoesBack && _pause.Keys(keys, last, _push, pad, seconds) || _pause.Open;      // in a shop it is open for the note on a mark only
        TellRow();                                                       // also while nothing else goes on for the window
        MarkKeys(keys.IsKeyDown(Keys.Z), letGoZ, Pressed(Keys.N) || Pushed(Buttons.LeftStick), mouse, lastMouse);
        if (menu && !Together)
        {
            base.Update(time);
            return;
        }
        StepParty();
        StepEvent(seconds);
        StepRaceSetup();
        StepDestination();
        StepPlane(seconds);
        StepQuest(seconds);
        StepSleep();
        SlowFrames.Did(FramePart.Input);
        bool jumps = GoOnJumping(seconds);
        SlowFrames.Did(FramePart.Jump);
        bool taken = jumps || menu || Sleeps;
        if (taken && !Together) { base.Update(time); return; }
        var input = new DriverInput();
        var (signalLeft, signalRight) = (false, false);
        float lookRight = 0, lookAhead = 0, lookUp = 0;
        taken = taken || IsActive && Screens(keys, last, pad, lastPad) || _story.Stages;
        if (IsActive && !menu && !Together && _story.Playing != null && (Pressed(Keys.PageDown) || Pressed(Keys.PageUp))) _story.Skip(Pressed(Keys.PageDown) ? 1 : -1);   // for trying a quest
        if (IsActive && Pressed(Keys.H) && !Web && !menu && !EventOff(Online.Held.Reload)) LoadFiles();                                   // also while somebody talks: the talk begins again
        if (IsActive && !taken)
        {
            if (Pressed(Keys.R) && !_storyMode) BeginAgain();                   // in the story nothing but driving brings the car somewhere
            if (asked) { }                                                                                  // Esc or B was an answer
            else if (_raceSetup != null) PickForRace(keys, mouse, lastMouse, pad, lastPad, seconds);
            else if (Pressed(Keys.M) || Pushed(Buttons.Back) || _worldMap.Open && (Pushed(Buttons.B) || Pressed(Keys.Escape))) _worldMap.Toggle(Pushed(Buttons.Back) || Pushed(Buttons.B));
            else if (_worldMap.Open) MoveMap(keys, mouse, lastMouse, pad, lastPad, seconds);
        }
        if (Waits && !Together) { base.Update(time); return; }                             // everything, the car too, unless others play here as well
        taken |= Waits;
        _flight?.Keys.LetGo();                                                               // while a screen is open and others play, or the camera is free, it flies on
        if (IsActive && !taken)
        {
            if (!Web && Pressed(Keys.P)) NotePlace();
            if (!Flies && (Pressed(Keys.F) || Pushed(Buttons.DPadDown) && _story.Talk == null) && !EventOff(Online.Held.Repair)) { if (!_storyMode) Repair(); FillTank(); }
            if (!OwnSky && (Pressed(Keys.V) || Pressed(Keys.K) || Pressed(Keys.T) || Pressed(Keys.OemPeriod) || Pressed(Keys.OemComma) || Pushed(Buttons.DPadLeft) || Pushed(Buttons.DPadRight))) Notify("The host has the time and the weather");
            if (OwnSky && Pressed(Keys.V)) (_hazePanel.Open, _cloudPanel.Open) = (!_hazePanel.Open, false);
            if (OwnSky && Pressed(Keys.K)) (_cloudPanel.Open, _hazePanel.Open) = (!_cloudPanel.Open, false);
            if (OwnSky && Pressed(Keys.T)) NextTime();
            if (OwnSky && (Pressed(Keys.OemPeriod) || Pushed(Buttons.DPadRight))) _day.Shift(Day.Step);
            if (OwnSky && (Pressed(Keys.OemComma) || Pushed(Buttons.DPadLeft))) _day.Shift(-Day.Step);
            if (Pressed(Keys.I) || Pushed(Buttons.RightStick)) _hints.Turn();
            if (Pressed(Keys.C) || Pushed(Buttons.Y))
            {
                _free = !_free;
                if (_free) { var (eye, target, lens) = Follow(); _fly.LookAt(eye, target); }
            }
            if (_free) _fly.Update(keys, mouse, lastMouse, pad, _car.Handling.DeadZone, _near.GroundAt(new Flat(_fly.Eye.X, _fly.Eye.Y), _fly.Eye.Z + 1).Height, seconds);
            else
            {
                float Axis(Keys plus, Keys minus) => (keys.IsKeyDown(plus) ? 1 : 0) - (keys.IsKeyDown(minus) ? 1 : 0);
                (lookRight, lookAhead) = CameraSwing.Toward(Axis(Keys.Right, Keys.Left), Axis(Keys.Up, Keys.Down), pad.ThumbSticks.Right.X, pad.ThumbSticks.Right.Y);
                lookUp = CameraTilt.Toward(Axis(Keys.Home, Keys.End), Axis(Keys.Right, Keys.Left) != 0 || Axis(Keys.Up, Keys.Down) != 0, pad.ThumbSticks.Right.X, pad.ThumbSticks.Right.Y, pad.ThumbSticks.Left.Y);
                input = new DriverInput(Axis(Keys.W, Keys.S), Axis(Keys.A, Keys.D), Hand: keys.IsKeyDown(Keys.Space) || pad.IsButtonDown(Buttons.B))
                    .Or(DriverInput.FromPad(pad.Triggers.Right, pad.Triggers.Left, pad.ThumbSticks.Left.X, _car.Handling));
                if (Flies)
                {
                    // up and down are the engine here, and the left stick flies
                    (lookRight, lookAhead) = CameraSwing.Toward(Axis(Keys.Right, Keys.Left), 0, pad.ThumbSticks.Right.X, pad.ThumbSticks.Right.Y);
                    (input, lookUp) = (default, 0);
                    Hold(ref _flight!.Keys, _flight.Pilot.Lever, keys, last, pad, _car.Handling.DeadZone);
                }
                else (signalLeft, signalRight) = (Pressed(Keys.Q) || Pushed(Buttons.LeftShoulder), Pressed(Keys.E) || Pushed(Buttons.RightShoulder));
            }
        }
        if (_robot?.Step(seconds) is { } does) input = does;
        if (_storyView.Talks || _story.Stages || Together && taken || EventHolds) input = new DriverInput(0, 0, Stop: true);                         // a talk may begin while the car still rolls
        _day.Advance(seconds);
        Haze.Step(seconds);
        LookAround(lookRight, lookAhead, seconds, lookUp);
        StepSignal(signalLeft, signalRight, input.Steer, seconds);
        Drive(input, seconds);
        TellPose(input);
        ShowState();
        if (!_free && !Flies && !Sleeps && (_story.Playing != null || _dark == 0 && Cover == 0 && _jump == null)) _story.Drive(_car.State.InWorld, _car.State.Speed);
        base.Update(time);
    }

    /// <summary>
    /// Z and the note on a mark, before any window, panel or shop takes the keys, so that they work with whatever is on the screen: the interface can be marked too.
    /// Not while the game only loads or shows nothing of its own, and not while a box of text has the keys: there z and n are letters.
    /// </summary>
    void MarkKeys(bool z, bool letGoZ, bool note, MouseState mouse, MouseState lastMouse)
    {
        _aiming = false;
        if (Web || !IsActive || _scene == null || _mapOnly || _steps != null || Types) return;
        (_aiming, _marking) = ZMark.Key(z, letGoZ, GraphicsDevice.Viewport.Bounds.Contains(mouse.Position));
        if (_note.Offers && (note || mouse.LeftButton == ButtonState.Pressed && lastMouse.LeftButton == ButtonState.Released && MarkRooms().Button.Contains(mouse.Position))) _note.Ask();
        if (_note.Opens(_film != null)) _pause.AskNote(_marked!.Number, note => { if (note.Trim() != "") _marked = _marked.AddNote(note); });
    }

    /// <summary>The player types into a box, as an address for playing together or the note on a mark. Only the window of Esc has boxes.</summary>
    bool Types => _pause.Types;

    /// <summary>The windows and panels that are open, the one on top last, or null: what a mark says it may be about.</summary>
    string? OpenPanels => string.Join('+', new[] { _worldMap.Open ? "map" : null, _shop, _carMenu.Open ? "cars" : null, _storyView.Lists ? "quests" : null, _story.Talk != null ? "talk" : null, _raceSetup != null ? "race_setup" : null,
        _hazePanel.Open ? "haze" : null, _cloudPanel.Open ? "clouds" : null, _pause.Open ? "pause_" + _pause.PageOpen : null }.Where(p => p != null)) is { Length: > 0 } open ? open : null;

    /// <summary>The element of Gum under the mouse, as Gum's cursor has it: one that takes clicks, by its name or else its kind, inside those with a name around it.</summary>
    static string? OverGum()
    {
        if (Gum.Forms.FormsUtilities.Cursor?.VisualOver is not { } over) return null;
        static string? Says(Gum.Wireframe.GraphicalUiElement e) => e is Gum.GueDeriving.TextRuntime { Text: { Length: > 0 } t } ? t : e.Children.OfType<Gum.Wireframe.GraphicalUiElement>().Select(Says).FirstOrDefault(t => t != null);
        var names = new List<string> { over.Name is { Length: > 0 } own ? own : over.GetType().Name + (Says(over) is { } says ? $"'{(says.Length > 24 ? says[..24] : says)}'" : "") };
        for (var p = over.Parent as Gum.Wireframe.GraphicalUiElement; p != null; p = p.Parent as Gum.Wireframe.GraphicalUiElement) if (p.Name is { Length: > 0 } name) names.Insert(0, name);
        return string.Join('/', names);
    }

    /// <summary>The map, the list of quests or the screen with the cars is open and the window of Esc is not: Esc goes back from it, as from a shop, and only without one does it open that window.</summary>
    bool GoesBack => !_pause.Open && (_worldMap.Open || _storyView.Lists || _carMenu.Open);

    /// <summary>The map, the list of quests, the screen with the cars or a shop is open. A talk is none: the car rolls to a stop.</summary>
    bool Waits => _loading != null || _worldMap.Open || _storyView.Lists || _carMenu.Open || _shop != null;

    /// <summary>Gives the keys and the pad to a shop, a talk, the list of quests or the screen with the cars: to one of them at most, and only that one can be open. Whether they were for it.</summary>
    internal bool Screens(KeyboardState keys, KeyboardState last, GamePadState pad, GamePadState lastPad) =>
        InShop(keys, last) || _story.Stages && !_storyView.Talks || !_worldMap.Open && (!_free && !_carMenu.Open && (_storyView.Push(_push) || _storyView.Keys(keys, last, pad, lastPad)) || ChooseCar(keys, last));

    /// <summary>The first gamepad that is plugged in at this moment, with raw values.</summary>
    static GamePadState Pad(out int at)
    {
        for (at = 0; at < GamePad.MaximumGamePadCount; at++)
            if (GamePad.GetState(at, GamePadDeadZone.None) is { IsConnected: true } pad) return pad;
        at = -1;
        return default;
    }

    // ------------------------------------------------------------ used by the automatic runs too

    /// <summary>seen: what is drawn is put where it is now. Without it nothing is, until the next frame of the game does: for a long drive that takes a picture only now and then, it is half the time of each step.</summary>
    internal void Drive(DriverInput input, float seconds, bool seen = true)
    {
        SlowFrames.Did(FramePart.Input);
        _unseen += seconds;
        var at = _car.State.InWorld;
        // a plane that crashed looks for its place elsewhere: the land is made there, and nothing moves here meanwhile
        if (_flight?.Over is { } over) _surroundings!.Follow(new(over, 0), new(over, 0));
        else
        {
            _surroundings!.Follow(new(at, 0), Eye(at));
            _surroundings.Need(new(at, 0), Eye(at), false);
        }
        if (Session != null) Session.Input = input;
        SlowFrames.Did(FramePart.Around);
        if (seconds > 0) _braking = Braking(input, _car.State.Speed);      // a picture run draws with a step of no time
        _car.Advance(input, seconds);
        SlowFrames.Did(FramePart.Physics);
        _mirror.Step(_car.State, input.Throttle < 0, seconds);
        Recenter();
        if (seen) Follow(seconds);
    }

    /// <summary>Time passes, but the car is moved instead of driven.</summary>
    internal void Glide(Flat to, float seconds)
    {
        _car.Place(to, 0);
        Recenter();
        Drive(default, seconds);
    }

    /// <summary>What the arrow keys do: right and ahead from -1 to 1, seen from the car. up: what Home and End add while one is held, from -1 to 1.</summary>
    internal void LookAround(float right, float ahead, float seconds, float up = 0)
    {
        _swing.Turn(right, ahead, seconds);
        _tilt.Turn(up, seconds);
    }
    /// <summary>For tests: degrees to the left that the driving camera is turned.</summary>
    internal float LooksAside => _swing.Angle * 180 / MathF.PI;
    /// <summary>For tests: where a place of the land is on the round map, as MiniMap.ToDial.</summary>
    internal Flat OnMiniMap(Flat land) => _miniMap.ToDial(_car.State, land);
    /// <summary>For tests: the way from the car to the eye of the driving camera.</summary>
    internal Vector3 EyeFromCar => Follow().Eye - new Vector3(_car.State.Position.X, _car.State.Position.Y, _car.State.Height);
    /// <summary>For tests: degrees that the driving camera looks down, with a tilt.</summary>
    internal float LooksDown { get { var (eye, target, _) = Follow(); return MathF.Atan2(eye.Z - target.Z, Flat.Distance(new(eye.X, eye.Y), new(target.X, target.Y))) * 180 / MathF.PI; } }
    /// <summary>For tests: degrees that the driving camera looks up.</summary>
    internal float LooksUp => _tilt.Angle * 180 / MathF.PI;

    /// <summary>Everything that is drawn counts from the car's origin. When that moves, the free camera and the ring of a mark stay where they are in the world.</summary>
    void Recenter()
    {
        var origin = _car.Latest.Origin;
        if (origin == _origin) return;
        var by = new Vector3(origin.X - _origin.X, origin.Y - _origin.Y, 0);
        _origin = origin;
        _fly.Eye -= by;
        _markedAt -= by;
        _effects.Follow(origin);
        _near = (World)_world.From(origin);
        (_leafWorld!.Origin, _leafWorld.Near) = (origin, _near);
    }

    void Stepped(Car car)
    {
        if (_shared != null) _shared.Move(_traffic); else _traffic?.Move(Traffic.Player.Of(car));
        _stepped++;
        _trainBodies?.Move(Clock, car.Latest.InWorld.X, car.Latest.InWorld.Y);
        MovePeople(Traffic.Player.Of(car));
        Smoke(car);
        _otherCars?.Move();
        LogWeather();
        Session?.Step(car);
        _ride.Step(car.Contacts);
        StepWeather();
        Sky.Step((float)CarPhysics.Car.Step, _car.Wind);                                              // with the car, so that a recorded drive has the same clouds
        Blow();
        StepRain();
        Strikes(Flashes is >= 0 and var share ? _lightning.Step(share) : _lightning.Step(Sky.Now.Under(Falls).Much, Falls), Flashes >= 0);
        StepLeaves();
        StepWildfires();
    }

    internal Lightning Lightning => _lightning;

    /// <summary>Where the picture looks to, with the car's own camera where the car does.</summary>
    float Heading() => _free ? MathF.Atan2(_fly.Forward.Y, _fly.Forward.X) : _car.State.Heading;

    /// <summary>Puts a new strike around the eye. A sound of thunder would be started here, for strike.ThunderAt.</summary>
    void Strikes(Strike? strike, bool far = false)
    {
        if (strike == null) return;
        var (car, clouds) = (_car.Latest.InWorld, _renderer.Clouds!);
        var eye = Eye(car);
        Bolts.Put(strike, _lightning.Settings, clouds.Field, Sky.Now, Sky.Drifted, clouds.Land, _cloudLand, new(eye.X, eye.Y), Heading(), car, far ? WeatherPlan.FlashesFrom : null);
        TellStrike(strike);
        Session?.Note("strike " + MarkWeather.Text(strike));
    }

    LeafWorld? _leafWorld;

    void StepLeaves()
    {
        if (_stepped % (int)MathF.Round(Leaves.Step / (float)CarPhysics.Car.Step) != 0) return;
        var s = _car.Latest;
        _effects.Leaves.Body = (new(s.Position, s.Height), new(_car.Values.Length / 2 + .15f, _car.Values.Width / 2 + .15f, _car.Values.RoofHeight + .15f), s.Heading);
        BrushBushes();
        var eye = _free ? _fly.Eye.ToNumerics() : new(s.Position, s.Height + 1.5f);
        _effects.Leaves.Move(_leafWorld!, _effects.Settings, _car.WindAt(new(eye.X, eye.Y)), eye, _effects.Time);
    }

    Flat? _recordedWind;

    /// <summary>From now on the car has the wind of a recording, whatever the clouds do.</summary>
    internal void Blow(Flat recorded)
    {
        _recordedWind = recorded;
        Blow();
    }

    /// <summary>The wind of the clouds reaches the car, from its next step on.</summary>
    void Blow()
    {
        var wind = _recordedWind ?? _cloudPlan!.AtGround(Sky.Now.Wind);
        if (wind == _car.Wind) return;
        _car.Wind = wind;
        Session?.Blows(wind);
    }

    /// <summary>The files that the car drives with, as they were when they last loaded.</summary>
    IEnumerable<(string, string)> CarTexts => new[] { "handling.txt", _cars[_driven].File }.Select(f => (f, _texts[f]));

    internal void Put(Flat position, float heading, string by = "run", float? height = null)
    {
        _effects.Clear();
        Restart(position, heading, by, height);
    }

    /// <summary>What the game does by itself from now on; nothing means that it can be played.</summary>
    internal CityRuns Runs { set => (_runs, Done) = (value, false); }

    /// <summary>wide: so many meters from left to right, or 0: as M opens it.</summary>
    internal void ShowMap(bool open, double wide = 0)
    {
        _worldMap.Open = false;
        (_worldMap.Wide, _worldMap.Open) = (wide, open);
    }
    internal bool ShowsMap => _worldMap.Open;
    /// <summary>For tests: the line of keys below the map, and how often the car was put somewhere.</summary>
    internal string MapKeys => _worldMap.Keys;
    internal int PutTimes => _put;
    internal MapHand MapHand => _worldMap.Hand;
    internal IReadOnlyList<MapTarget> MapTargets => _worldMap.Targets;
    internal bool AllThere => _surroundings!.AllThere;
    internal Surroundings Surroundings => _surroundings!;
    Point WindowSize => new(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);

    /// <summary>The pixel of the open map that shows this place.</summary>
    internal Point OnMap(Flat place)
    {
        _worldMap.Look(_source, _around, WindowSize, _car.State.InWorld);
        return ((Vector2)_worldMap.Now.ToPicture(place.X, place.Y)).ToPoint();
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
        _rays.Jump();
        var from = new Vector3(_origin.X, _origin.Y, 0);
        if (eye is { } e) _fly.LookAt(e - from, target - from);
        Need(_car.State.InWorld);
    }

    /// <summary>The recording, only while someone plays.</summary>
    internal SessionLog? Session { get; set; }
    internal Day Day => _day;
    internal CarState Car => _car.State;
    internal Car CarNow => _car;
    internal bool ShowsKeys => _dashboard.ShowsKeys;
    internal Dashboard Dashboard => _dashboard;
    internal string Hints => _dashboard.Hints;
    internal HintsShown HintsShown => _hints;
    string? _hintsTold;                                                         // what the screen said about the hints that are off

    /// <summary>The hints are off and would be on screen now: the first time after each start and each switching off, the screen says for some seconds how they come back.</summary>
    void TellHints(bool wanted)
    {
        if (_hints.On)
        {
            if (_hintsTold == null) return;
            if (_notice?.Text == _hintsTold) _notice = null;
            _hintsTold = null;
            Session?.Note("hints on");
        }
        else if (wanted && _hintsTold == null) Notify(_hintsTold = HintsShown.Off(ButtonsLast ? PadNames.Of(HintsShown.Button, PadKind) : null), "hints off");
    }
    internal string DryKey => _dashboard.DryKey;
    internal bool ShowsFlyKeys => _flyKeys!.All.Visible;
    internal FlyCamera Fly => _fly;
    internal string Status => $"{_car.State.Speed * 3.6f:F1} km/h, {_car.State.Rpm:F0} rpm, gear {_car.State.Gear}, needles {_dashboard.Shown}, at {_car.State.InWorld.X:F1}, {_car.State.InWorld.Y:F1}";

    bool _onLand;                            // not on level ground: hills of its own instead of the drawn mountain

    /// <summary>Moves the drawn car to where the physics has it, and swings the camera behind it.</summary>
    void Follow(float seconds)
    {
        var s = _car.State;
        var own = OwnPaint(_driven, LookOf(_driven));
        SlowFrames.Did(FramePart.Move);
        Dress();
        SlowFrames.Did(FramePart.Dress);
        var body = Put(s, _car.Values, Damaged, _scene.Cars[_driven], NumberOf(own.Body), NumberOf(own.Roof));
        WatchWheels(_wheelWatch, "own", Me, _car.Values, body, Damaged, _scene.Cars[_driven]);
        _blinkClock += seconds;
        if (_scene.Signal is { } lamp) ShowSignal(lamp, _driven, Damaged, _signal.Lit && !HidesCar ? _signal.Side : 0, body);
        if (_scene.Brake is { } brake)
        {
            var lit = BrakesLit ? Damaged != null ? Damaged.Brakes : Brakes(_driven) : null;
            if (lit != null) brake.Become(lit);
            brake.Move(0, lit != null ? body : SceneRegion.Below(body), _origin);
        }
        if (HidesCar) _scene.PutAway(_driven);
        FollowPlane();
        FollowOthers();
        if (_car.Things is { } things)
        {
            SlowFrames.Did(FramePart.Move);
            _hitCars!.Follow(_runs.Active);
            _vending!.Follow(seconds);
            SlowFrames.Did(FramePart.Others);
            for (int k = 0; k < _scene.Parked.Of.Length; k++)
                if (things.Moved(_scene.Parked.Of[k], false) || _drawn != _origin) PushedCars.PutWheels(_scene.Parked.Wheels, k, things, _hitCars, _scene.Parked.Of[k], _origin, _car.Share);
            foreach (var (batch, of) in _scene.Things)
                for (int k = 0; k < of.Length; k++)
                    if (things.Moved(of[k]) || _drawn != _origin) batch.Move(k, ToCopy(things, of[k], _car.Share), _origin);
            var pushed = _scene.Pushed!;
            if (things.PushedCount > 0)
            {
                if (pushed.Take(things, _scene.Areas)) Show(_around);
                pushed.Follow(things, _hitCars, _drawn != _origin, _origin, _car.Share, _toCopy ??= i => ToCopy(_car.Things!, i, _car.Share));
            }
            _lost!.Follow(_drawn != _origin, _origin, _car.Share);
            _drawn = _origin;
        }
        DrawTraffic();
        _trains!.Follow(TrainsAt ?? Math.Max(Clock - CarPhysics.Car.Step * (1 - _car.Share), 0), _origin);
        DrawPeople();
        _rise.Follow(s.Height, s.Speed, Uphill(), seconds);
        _ride.Looks(_rise.Z - s.Height, _car.Contacts);
        _lookYaw += MathF.IEEERemainder(s.Heading - _lookYaw, 2 * MathF.PI) * (1 - MathF.Exp(-4.5f * seconds));
        Orbit(seconds);
    }

    /// <summary>Draws a car there. paint: 0 for the color of its model. roof: null when it is as the body. Returns the copy of its body.</summary>
    Copy Put(in CarState s, CarValues values, BentLook? damaged, (Batch Body, Batch Wheels, Batch Bare) to, float paint, float? roof = null)
    {
        var sag = damaged?.Sag ?? default;
        var pose = s with { Pitch = s.Pitch + sag.Y, Roll = s.Roll + sag.X };
        var body = pose.Drawn(values);
        var copy = new Copy(new Vector4(s.Position.X, s.Position.Y, body.Height - (damaged?.Down ?? 0) * Damage.CarDamage.Lowers(MathF.Cos(body.Pitch) * MathF.Cos(body.Roll)), s.Heading), new Vector4(paint, roof ?? paint, 0, body.Pitch), body.Roll);
        to.Body.Move(0, copy, _origin);
        for (int i = 0; i < 4; i++)
        {
            var w = pose.Wheel(i, values, damaged?.Arches[i].Y ?? 0);
            bool bare = damaged?.Bare[i] == true;
            float leans = (damaged?.Leans[i] ?? 0) * (i % 2 == 0 ? 1 : -1);
            var (on, off) = bare ? (to.Bare, to.Wheels) : (to.Wheels, to.Bare);
            if (damaged?.Off[i] == true) on.Move(i, new Copy(new Vector4(0, 0, -5000, 0)), _origin);       // it lies somewhere
            else on.Move(i, new Copy(new Vector4(w.Center.X, w.Center.Y, w.Center.Z, w.Heading), new Vector4(0, 0, 0, w.Pitch), w.Roll + leans), _origin);
            off.Move(i, new Copy(new Vector4(0, 0, -5000, 0)), _origin);
        }
        return copy;
    }

    HitCars? _hitCars;
    VendingMachines? _vending;
    Func<int, Copy>? _toCopy;                // made once

    Copy ToCopy(Movables things, int i, float share)
    {
        var (at, turn) = things.Leaning(i, _origin, share, _hitCars!.Sag(i));
        var color = things.Begins(i).Color;
        var copy = Copy.Turned(at, turn, color == "-" ? 0 : _scene.Palette.Number(color) + 1);
        return _vending!.Put(i, _hitCars!.Put(i, at, turn, copy, _origin), _origin);
    }

    /// <summary>How steep the ground rises ahead of the car, or null in the air.</summary>
    float? Uphill()
    {
        if (Flies) return PlaneClimbs;
        foreach (var c in _car.Contacts) if (c.Touches) return -MathF.Tan(_car.State.Stands.X);
        return null;
    }

    /// <summary>The way from the car to where the eye wants to be.</summary>
    Flat Back => new(-MathF.Cos(_lookYaw + _swing.Angle), -MathF.Sin(_lookYaw + _swing.Angle));

    void Orbit(float seconds)
    {
        if (_flight is not { } f) { _orbit.Turn(_near, _car.State.Position, _car.Motion.Velocity, Back, _car.Values, seconds, _swing.Aside); return; }
        _planeCamera.Turn(_near, _car.State.Position, _rise.Z, f.Gone ? default : PlaneNow.Velocity, Back, PlaneDistance, PlaneHigh, SlopeSeen, seconds);
    }

    /// <summary>Of the frame that is drawn, and of no other call of Follow: how far the eye went against the car since the frame before.</summary>
    void WatchEye(Vector3 eye)
    {
        var s = _car.State;
        System.Numerics.Vector3 seen = new(eye.X - s.Position.X, eye.Y - s.Position.Y, eye.Z - s.Height);
        var was = _ride.Eye(seen);
        if (_flight is { } f) PlaneEye(f, was, seen, s.Heading);
    }

    /// <summary>To the side of a hill it is level, and behind it falls.</summary>
    float SlopeSeen => _rise.Slope * MathF.Cos(_swing.Angle);

    (Vector3 Eye, Vector3 Target, float Lens) Follow()
    {
        float distance = Flies ? PlaneDistance : _car.Values.CameraDistance, up = Flies ? PlaneHigh : _car.Values.CameraHeight;
        var (length, width, roof) = Flies ? (8.3f, 11, 2.6f) : (_car.Values.Length, _car.Values.Width, _car.Values.RoofHeight);
        var s = _car.State;
        float slope = SlopeSeen;
        var back = Back;
        var ahead = s.Position - back * (distance / 2);
        float aside = Flies ? 0 : _swing.Aside;                   // the plane has a camera of its own
        var (eye, moved) = Flies ? _planeCamera.Eye(s.Position, _rise.Z, back, distance, up, slope) : _near.Eye(s.Position, _rise.Z, s.Heading, back, distance, up, slope, _orbit.Angle, _orbit.Below, _orbit.Late, aside);
        var size = GraphicsDevice.PresentationParameters;
        var (target, lens) = CameraAim.At(eye, new(ahead, _rise.Z + up * .46f + slope * distance / 2), moved, new(s.Position, s.Height), s.Heading, length, width, roof, (float)size.BackBufferWidth / size.BackBufferHeight, aside, new(s.Position + back * distance, _rise.Z + up - slope * distance));
        _ride.Held(moved, Flies ? 0 : _orbit.Angle, eye, target);
        if (_tilt.Angle != 0)                                       // around the eye, which stays outside the car and over the ground
        {
            float dx = target.X - eye.X, dy = target.Y - eye.Y, flat = MathF.Max(MathF.Sqrt(dx * dx + dy * dy), 1e-3f);
            var (along, high) = CameraTilt.Raised(flat, target.Z - eye.Z, _tilt.Angle);
            target = new(eye.X + dx * along / flat, eye.Y + dy * along / flat, eye.Z + high);
        }
        return (eye, target, lens);
    }

    protected override void Draw(GameTime time)
    {
#if DX
        DxWindow.Bound(GraphicsDevice);
#endif
#if VULKAN
        if (Hidden.Running) Capture.ToScreen(GraphicsDevice);          // spike of issue 105: from the first draw on
#endif
        if (_steps != null) { _loading!.Draw(GraphicsDevice, time); return; }          // after the last step the city is drawn below the ring
        if (_mapOnly || _scene == null) return;
        long start = Stopwatch.GetTimestamp();
        _renderer.Super = _runs.Super ?? _sharpness.Now;
        _dashboard.Keep(_renderer.Picture);
        bool paused = _pause.Open;
        // the menus, the map and the shops go into the same picture as the scene, so that one sharpness is that of everything on the window
        var picture = _renderer.Picture;
        var fromWindow = Matrix.CreateScale((float)picture.X / WindowSize.X, (float)picture.Y / WindowSize.Y, 1);
        Hud.Into = picture;
        Line?.Follow(Leads, _car.State.InWorld, _car.State.Height, _car.State.Heading, _runs.Active, PaidWay);
        if (_worldMap.Open)
        {
            var car = _car.State;
            _worldMap.Draw(GraphicsDevice, _sprites, _font, _dot, _source, _around, car.InWorld, car.Heading, Goal is { } g ? (g, _story.Current!.Title) : null, _raceSetup?.Way ?? Line, OnMaps(), Openings(), EventLeads ?? Destination, _runs.Active, _renderer.Blank, fromWindow);
            if (_runs.Label == null) { DrawHud(time, fromWindow); DrawProblem(fromWindow); }
            DrawNotice(picture);
            DrawJump(fromWindow);
            if (paused) _pause.Draw(time);
            if (_marking) MarkPanel();
            DrawMarks(null, paused ? 0 : time.ElapsedGameTime.TotalSeconds, fromWindow);
            _renderer.ToWindow();
            if (_runs.Label is { } shown) Label(shown, 1.5f);
            KeepMark();
            _runs.AfterDraw(GraphicsDevice, _renderer, start, this);
            base.Draw(time);
            return;
        }
        if (_shop != null && _shop != StoryBook.Bed)                            // the bed has no room of its own: its panel is over the street
        {
            DrawShop(time);
            DrawNotice(picture);
            if (paused) _pause.Draw(time);                                      // the note on a mark
            if (_marking) MarkPanel();
            DrawMarks(null, paused ? 0 : time.ElapsedGameTime.TotalSeconds, fromWindow);
            _renderer.ToWindow();
            if (_runs.Label is { } inside) Label(inside, 1.5f);
            KeepMark();
            _runs.AfterDraw(GraphicsDevice, _renderer, start, this);
            base.Draw(time);
            return;
        }
        SlowFrames.Did(FramePart.Move);
        if (!_free) _miniMap.Prepare(_car.State);
        var (eye, target, lens) = Follow();
        WatchEye(eye);
        if (Watches) ((eye, target), lens) = (View(), _looked < _lookFor && _look == null ? float.Lerp(CameraAim.Lens, lens, _looked / _lookFor) : CameraAim.Lens);
        var view = _free ? _fly.View : Matrix.CreateLookAt(eye, target, Vector3.UnitZ);
        _miniMap.Looks = MathF.Atan2(target.Y - eye.Y, target.X - eye.X);       // up on the round map is what is ahead in the picture, whatever turned the view
        float halfWidth = Stage.Now?.Lens ?? (_free ? CameraAim.Lens : lens);
        var size = GraphicsDevice.PresentationParameters;
        float aspect = (float)size.BackBufferWidth / size.BackBufferHeight;
        float far = _onLand ? 20000 : 8000;
        var projection = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(halfWidth / aspect), aspect, CelRenderer.Near, far);
        var from = new Vector4(_free ? _fly.Eye.X : eye.X, _free ? _fly.Eye.Y : eye.Y, 0, 0);
        // on the way to a city on a hill the mountain moves to the right, so that it stands beside the avenue
        float near = _around.Regions.SelectMany(r => r.Built.Region.Hubs).Where(h => h.Relief != null).Select(h => h.Bounds).Select(b => Flat.Distance(new Flat(from.X, from.Y) + _origin, new((float)(b.X0 + b.X1) / 2, (float)(b.Y0 + b.Y1) / 2))).Select(d => Math.Clamp((1100 - d) / 600, 0, 1)).DefaultIfEmpty(0).Max();
        var peak = _scene.Peak;
        var (sin, cos) = MathF.SinCos(-.62f * near);
        var aside = new Vector4(peak.X * cos - peak.Y * sin, peak.X * sin + peak.Y * cos, peak.Z, peak.W);
        _scene.Mountain.Move(0, new Copy(aside + from + (_onLand ? new Vector4(0, 0, -50000, 0) : default)), _origin);
        for (int i = 0; i < _scene.Cars.Length; i++) _scene.Cars[i].Body.Own = i == _driven;
        if (_nightLights != null) _nightLights.LampLight = _day.LampLight;
        KeepOffCars();
        if (Night.At(_day.Hour) && _nightLights != null) Shine(_nightLights);
        if (Night.At(_day.Hour)) _nightLights?.Cars(_traffic, _near, _origin, new(_car.State.Position.X, _car.State.Position.Y, _car.State.Height), _car.State.Heading, _car.State.Pitch, _car.Values.Length / 2, OwnLights, _day.Reach, OthersDriving(), Damaged?.HeadOut ?? 0, _hitCars == null ? null : _hitCars.HeadOut);
        Haze.Near = _cloudPlan?.Distance.Near ?? 1;
        _renderer.Haze = Haze.Shown;
        _renderer.FarHaze = _cloudPlan is { } distant ? FarAir.Values(distant.Distance.Far) : default;
        _renderer.TownColor = new(_scene.Palette["far_tower"].Light.ToVector3(), _day.FarTowns);
        _renderer.Sway = Sway.Of(_cloudPlan!, _car.Wind, Sky.Swung, Sky.Gusts);
        (_renderer.Clouds!.Sky, _renderer.Clouds.Drifted, _renderer.Clouds.Wet, _renderer.Clouds.OnSky) = (Sky.Now.Under(Falls), Sky.Drifted, Haze.OnClouds, Haze.OnSky);
        var sees = _free ? _fly.Eye : eye;
        _renderer.Clouds.Above = sees.Z - _near.GroundAt(new Flat(sees.X, sees.Y), sees.Z + 1).Height;
        _renderer.SetTime(_day.Hour, _renderer.Bolts!.Shine(InRain(_day.Look), _day.Hour, _origin));
        float rays = _effects.Settings.RaysStrength * SunPath.Strength(_day.Hour) * (1 - Haze.Wet);
        if (Stage.Now != null) rays = 0;
        if (rays > 0) StepRays(view, projection);
        _circles.Follow(CirclesShown(), _world, _runs.Active);
        ShowRain(_free ? _fly.Eye : eye, new(-view.M13, -view.M23, -view.M33));
        ShowWater();
        SlowFrames.Did(FramePart.Setup);
        if (!_free) _mirror.Draw(_renderer, _scene.Batches, _scene.Cars[_driven].Body, _car.State, _car.Values, _effectBuffers, _circles, _origin, far, Waits || _story.Talk != null || _story.Stages);
        SlowFrames.Did(FramePart.Mirror);
        _renderer.Draw(_scene.Batches, view, projection, _free ? _fly.Eye : eye, _effectBuffers, _origin, _rays, rays, _circles, more: true);
        SlowFrames.Did(FramePart.Finish);
        _hazePanel.Follow(!Waits && !_storyView.Talks);
        _cloudPanel.Follow(!Waits && !_storyView.Talks);
        bool flyKeys = _free && !_runs.Active && Stage.Now == null && !Waits && !_storyView.Talks && !paused;
        _flyKeys!.All.Visible = _hints.On && flyKeys;
        TellHints(flyKeys);
        // into the same picture as the scene
        bool dials = !_free && Stage.Now?.Plain != true && !_runs.Plain;
        if (dials)
        {
            _storyView.Show(Waits || paused ? 0 : (float)time.ElapsedGameTime.TotalSeconds);
            bool stage = _storyView.Talks || _story.Stages;
            _dashboard.Quest = (_story.Playing != null, _story.Stages);
            _dashboard.Event = InEvent;
            _dashboard.Plane = Flies;
            if (Flies) _dashboard.Height = PlaneOverSea;
            _dashboard.ShowHints = _hints.On;
            _dashboard.Money = _purse.Money;
            _dashboard.Story = _storyMode;
            bool keys = !stage && !Waits && !paused && _drove < Learned;
            TellHints(keys);
            _dashboard.Draw(time, _car.State, _day.Hour, _runs.Active ? 1 : Dashboard.Step, _miniMap, _day.Look, Leads, Line, stage, keys, OnMaps(), Flies ? _flight!.Pilot.Lever : GasShare, _signal.Lit && !Flies ? _signal.Side : 0);
            _mirror.DrawGlass();
        }
        else if (_flyKeys.All.Visible) Hud.Draw(FlyLayer, picture);
        bool numbers = Stage.Now == null && _runs.Label == null && _loading == null;
        if (numbers) DrawHud(time, fromWindow);
        if (_marking) Mark(_free ? _fly.Eye : eye, view, projection, MathHelper.ToDegrees(2 * MathF.Atan(halfWidth)));
        DrawNames(view * projection, fromWindow);
        DrawHealth(view * projection, picture);
        DrawEvent(picture);
        if (dials) DrawEventKeys(picture);
        if (!Waits) DrawNotice(picture);
        // the dark is one rectangle over all that is drawn before it, so nothing else of the game asks whether it is dark. Over it lie only the mark that the player sets and what is there to be read:
        // the talk of a scene, a menu, what is wrong with a file
        _darkCover.Draw(Math.Max(_dark, _planeDark), picture);
        // the windows with text to read
        if (dials)
        {
            if (!paused) Hud.Update(time);
            Hud.Windows();
        }
        else if (_free) (_cloudPanel.Open ? _cloudPanel : _hazePanel).DrawAlone(time, paused);
        if (numbers) DrawProblem(fromWindow);
        if (Waits) DrawNotice(picture);
        DrawJump(fromWindow);
        if (paused) _pause.Draw(time);
        DrawMarks(view * projection, paused ? 0 : time.ElapsedGameTime.TotalSeconds, fromWindow);
        SlowFrames.Did(FramePart.Hud);
        _renderer.ToWindow();
        SlowFrames.Did(FramePart.Finish);
        if (Stage.Now == null && _runs.Label is { } label) Label($"{label}, {Dashboard.Clock(_day.Hour)}", _runs.SheetNow != null ? 3 : 1.5f);
        if (Caption is { } caption) Label(caption, 3, true);
        KeepMark();
        _runs.AfterDraw(GraphicsDevice, _renderer, start, this);
        _robot?.Drawn();
        base.Draw(time);
    }

    protected override void EndDraw()
    {
        SlowFrames.Did(FramePart.Hud);                                            // or the map or a shop
        _startWatch?.Drew(GraphicsDevice, _loading != null ? "loading" : _pause.OnTitle ? "title" : "game");
        if (_startWatch is { Ends: true }) Done = true;
        else if (_startWatch is { Over: true }) _startWatch = null;
#if VULKAN
        if (Hidden.Running) GraphicsDevice.SetRenderTarget(null);                 // spike of issue 105: MonoGame hands over the window's own picture, which nobody sees
#endif
        base.EndDraw();
        SlowFrames.Did(FramePart.Present);
        _queue.Wait();                                                            // before the next frame reads the keys, so that steering shows soon
        SlowFrames.Did(FramePart.Card);
    }

    /// <summary>Where the quest leads that shows now.</summary>
    Flat? Goal => _story.Current is { } quest ? _story.Active(quest)?.Place : null;

    /// <summary>The streaks of light know from the drawn models whether the car is in the shade, or the free camera.</summary>
    void StepRays(in Matrix view, in Matrix projection)
    {
        Vector3 light = SunPath.Light(_day.Hour);
        var sun = SunPath.Disc(_day.Hour);
        float lit = _free ? _shade.Lit(_fly.Eye, _origin, light) : _shade.Lit(_car.State, _car.Values, light);
        var (at, height) = _free ? (new Flat(_fly.Eye.X, _fly.Eye.Y) + _origin, _fly.Eye.Z) : (_car.State.InWorld, _car.State.Height + _car.Values.RoofHeight);
        if (_renderer.Hills.Shades(at, height) || lit > 0 && _renderer.Clouds!.Shades(at, height, light)) lit = 0;       // a mountain or a cloud stands before the sun
        _rays.Step(lit, sun, SunPath.Radius(sun.Z) * SunPath.Outer, view.ToNumerics(), new(1 / projection.M11, 1 / projection.M22), _effects.Settings.RaysFlicker, _unseen, _lightning.Near);
        _unseen = 0;
    }

    /// <summary>For a sheet of pictures: written large at the top of the next frames, in the middle, where a quest shows nothing.</summary>
    internal string? Caption;
    /// <summary>How many pixels from the top it takes.</summary>
    internal int CaptionHigh => (int)(_font.MeasureString(Caption ?? "").Y * 3) + 12;

    void Label(string text, float scale, bool middle = false)
    {
        _sprites.Begin();
        var size = _font.MeasureString(text) * scale;
        int left = middle ? Math.Max(0, (GraphicsDevice.PresentationParameters.BackBufferWidth - (int)size.X - 24) / 2) : 0;
        _sprites.Draw(_dot, new Rectangle(left, 0, (int)size.X + 24, (int)size.Y + 12), Color.Black);
        _sprites.DrawString(_font, text, new Vector2(left + 12, 6), Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
        _sprites.End();
    }

    void Mark(Vector3 eye, Matrix view, Matrix projection, float wide)
    {
        var size = new Point(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight);
        var way = Vector3.Normalize(Vector3.TransformNormal(
            new Vector3((2f * _mouse.X / size.X - 1) / projection.M11, (1 - 2f * _mouse.Y / size.Y) / projection.M22, -1), Matrix.Transpose(view)));
        var inWorld = eye + new Vector3(_origin.X, _origin.Y, 0);
        var hit = ZMark.Find(_scene.Batches, inWorld, way);
        var s = _car.State;
        _marked = new ZMark(0, "open", inWorld, new Vector3(-view.M13, -view.M23, -view.M33), wide, size, new(_mouse.X, _mouse.Y), _day.Hour,
            new(s.InWorld.X, s.InWorld.Y, MathHelper.ToDegrees(s.Heading)), ZMark.Describe(hit, hit == null ? Region : RegionAt(new(hit.At.X, hit.At.Y)), hit == null ? null : RoughAt(new(hit.At.X, hit.At.Y))) + ZMark.Back(_scene.Batches, inWorld, way, hit, _scene.Palette) + ZMark.Faces(_scene.Batches, inWorld, way, hit, _scene.Palette) + ZMark.Light(_scene.Batches, inWorld, way, hit, SunPath.Light(_day.Hour)) + Night.AboutLights(OwnLights) + (hit != null && Night.At(_day.Hour) ? (OwnLights > 0 ? _nightLights?.Headlights(new Flat(hit.At.X, hit.At.Y) - _origin) : "") + _nightLights?.Lamps(new Flat(hit.At.X, hit.At.Y) - _origin) : "") + AboutTraffic(hit) + AboutCircle(hit) + ZMark.Drawn(hit == null ? null : _renderer.Draws(_scene.Batches, new(hit.Copy.Place.X, hit.Copy.Place.Y, hit.Copy.Place.Z))), Weather, _renderer.ShadesAround, Panel: OpenPanels, Over: OverGum(), Box: _pause.Focused, Sharp: _renderer.Super).Add();
        Directory.CreateDirectory(Path.GetDirectoryName(ZMark.Picture(_marked.Number))!);
        _markedAt = eye + way * (hit?.Distance ?? 1000);
        _note.Start();
        _film = new(_marked.Number, _marked.Mouse, hit?.Name);
    }

    /// <summary>A mark while the map or a shop fills the window, where nothing of the street is drawn: it says the panel, and its view is that of the car.</summary>
    void MarkPanel()
    {
        var s = _car.State;
        _marked = new ZMark(0, "open", new(s.InWorld.X, s.InWorld.Y, s.Height), new(MathF.Cos(s.Heading), MathF.Sin(s.Heading), 0), 60, new(GraphicsDevice.PresentationParameters.BackBufferWidth, GraphicsDevice.PresentationParameters.BackBufferHeight),
            new(_mouse.X, _mouse.Y), _day.Hour, new(s.InWorld.X, s.InWorld.Y, MathHelper.ToDegrees(s.Heading)), "the panel " + OpenPanels, Panel: OpenPanels, Over: OverGum(), Box: _pause.Focused).Add();
        Directory.CreateDirectory(Path.GetDirectoryName(ZMark.Picture(_marked.Number))!);
        _markedAt = null;
        _note.Start();
        _film = new(_marked.Number, _marked.Mouse, null);
    }

    /// <summary>The ring while Z is down, and what tells of the last mark, over all windows. viewProjection: of the street, or null where none is drawn, and the ring of the mark is where the mouse was.</summary>
    void DrawMarks(Matrix? viewProjection, double seconds, Matrix fromWindow)
    {
        if (_note.Words && !_marking) DrawMark(viewProjection, seconds, fromWindow);             // the picture of a mark is the window as it was, without the words about it
        if (!_aiming) return;
        _sprites.Begin(transformMatrix: fromWindow);
        Ring(_mouse.Position.ToVector2(), 1);
        _sprites.End();
    }

    /// <summary>After the window has its picture, however Draw ends: the picture of the mark of this frame, or the next frame of those that are kept after one.</summary>
    void KeepMark()
    {
        if (_marking) Capture.Save(GraphicsDevice, ZMark.Picture(_marked!.Number));
        else if (_film?.Grab(GraphicsDevice, _scene.Batches) == true) _film = null;
        _marking = false;
    }

    /// <summary>Where the number of the mark and the button for a note on it are in the window, and what they say. The button names its key, or its button of the gamepad.</summary>
    (Rectangle Words, Rectangle Button, string Says, string Offers) MarkRooms()
    {
        var (key, does) = (ButtonsLast ? KeyHints.MarkedButtons : KeyHints.Marked)[0];
        var (says, offers) = ($"Marked {_marked!.Number}", $"{PadNames.Of(key, PadKind)}: {does}");
        Vector2 words = _font.MeasureString(says) * 1.3f, button = _font.MeasureString(offers) * 1.3f;
        var (at, under) = MarkNote.Places(WindowSize, _marked.Mouse, new((int)words.X + 12, (int)words.Y + 4), new((int)button.X + 24, (int)button.Y + 12));
        return (at, under, says, offers);
    }
    /// <summary>For tests: the button that offers a note on the last mark, while it is there.</summary>
    internal Rectangle? NoteButton => _note.Offers ? MarkRooms().Button : null;
    /// <summary>For tests: the last mark.</summary>
    internal ZMark? Marked => _marked;

    /// <summary>The number of the mark and the button for a note, at once and where the frames after it don't take them, and after them a ring around the marked spot.</summary>
    void DrawMark(Matrix? viewProjection, double seconds, Matrix fromWindow)
    {
        float ring = _note.Ring(_film != null);
        _note.Step(seconds);
        _sprites.Begin(transformMatrix: fromWindow);
        var p = _markedAt is { } at && viewProjection is { } turns ? Vector4.Transform(new Vector4(at, 1), turns) : new Vector4(2f * _marked!.Mouse.X / WindowSize.X - 1, 1 - 2f * _marked.Mouse.Y / WindowSize.Y, 0, 1);
        if (ring > 0 && p.W > 0) Ring(new Vector2((p.X / p.W + 1) * WindowSize.X / 2, (1 - p.Y / p.W) * WindowSize.Y / 2), ring);
        var (room, button, text, offers) = MarkRooms();
        _sprites.Draw(_dot, room, Color.Black);
        _sprites.DrawString(_font, text, new Vector2(room.X + 6, room.Y + 2), Color.Yellow, 0, Vector2.Zero, 1.3f, SpriteEffects.None, 0);
        if (_note.Offers)
        {
            bool under = button.Contains(_mouse.Position);
            var inside = button;
            inside.Inflate(-2, -2);
            _sprites.Draw(_dot, button, Color.White);
            _sprites.Draw(_dot, inside, under ? _scene.Palette["orange"].Mid : _scene.Palette["indigo"].Mid);
            _sprites.DrawString(_font, offers, new Vector2(button.X + 12, button.Y + 6), under ? Panels.Ink : Color.White, 0, Vector2.Zero, 1.3f, SpriteEffects.None, 0);
        }
        _sprites.End();
    }

    /// <summary>turn: how often a gap has gone round it.</summary>
    void Ring(Vector2 middle, float strength, float radius = 18, float wide = 2, Color? color = null, float turn = 0)
    {
        const int sides = 40;
        for (int i = 0; i < sides; i++)
        {
            float a = i * MathF.Tau / sides;
            float left = turn == 0 ? strength : strength * MathF.Min(4 * ((float)i / sides - turn + MathF.Ceiling(turn)) % 4, 1);
            _sprites.Draw(_dot, middle + radius * new Vector2(MathF.Cos(a), MathF.Sin(a)), null, (color ?? Color.Yellow) * left, a, new Vector2(.5f), new Vector2(wide, radius / 6), SpriteEffects.None, 0);
        }
    }

    /// <summary>fromWindow: from the pixels of the window to those of what is drawn into. Null: that is the window.</summary>
    void DrawHud(GameTime time, Matrix? fromWindow = null)
    {
        _frames++;
        _hudTime += time.ElapsedGameTime.TotalSeconds;
        if (_hudTime >= .5 || _hud.Length == 0)
        {
            _hud.Clear().Append((int)Math.Round(_frames / Math.Max(_hudTime, .001))).Append(" fps   ").Append(_renderer.DrawCalls).Append(" draw calls");
            (_frames, _hudTime) = (0, 0);
        }
        if (_story?.Playing != null) return;                                   // it isn't for players
        _sprites.Begin(samplerState: fromWindow == null ? null : SamplerState.LinearClamp, transformMatrix: fromWindow);
        _sprites.DrawString(_font, _hud, new Vector2(11, 9), Color.Black);
        _sprites.DrawString(_font, _hud, new Vector2(10, 8), Color.White);
        _sprites.End();
    }

    /// <summary>What is wrong with the files of the city.</summary>
    void DrawProblem(Matrix? fromWindow = null)
    {
        if (_problem == null) return;
        var text = Wrapped(_problem, GraphicsDevice.PresentationParameters.BackBufferWidth - 40);
        var size = _font.MeasureString(text);
        _sprites.Begin(samplerState: fromWindow == null ? null : SamplerState.LinearClamp, transformMatrix: fromWindow);
        _sprites.Draw(_dot, new Rectangle(4, 28, (int)size.X + 12, (int)size.Y + 6), Color.Black);
        _sprites.DrawString(_font, text, new Vector2(10, 30), Color.Yellow);
        _sprites.End();
    }

    /// <summary>In lines that fit. The font has only plain letters, and names in the plan can have others.</summary>
    string Wrapped(string text, float width)
    {
        var all = new StringBuilder();
        foreach (var line in text.Split('\n'))
        {
            var now = "";
            foreach (var word in new string(line.Select(c => c is >= ' ' and <= '~' ? c : '?').ToArray()).Split(' '))
                if (now != "" && _font.MeasureString(now + " " + word).X > width)
                {
                    all.AppendLine(now);
                    now = "    " + word;
                }
                else now += (now == "" ? "" : " ") + word;
            all.AppendLine(now);
        }
        return all.ToString().TrimEnd().Replace("\r", "");
    }
}
