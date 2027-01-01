using System.Diagnostics;
using CarPhysics;
using Damage;
using Daylight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>Pictures of damaged cars at 14:00, without a window: --damage DIR [car] [sheet...]. car: a file of cars/, or the model of a car of the traffic, such as taxibody</summary>
public sealed class DamageRuns : Game
{
    sealed record Cell(string Label, CarDamage Car, Vector3 Eye, Vector3 Target, float Wide);

    readonly GraphicsDeviceManager _graphics;
    readonly string _dir, _car;
    readonly string[] _sheets;
    public bool Done { get; private set; }

    public DamageRuns(string dir, string[] rest)
    {
        Directory.CreateDirectory(_dir = dir);
        (_car, _sheets) = (rest.Length > 0 ? rest[0] : "kei", rest.Length > 1 ? rest[1..] : ["1", "2", "3", "4"]);
        _graphics = new(this) { PreferredBackBufferWidth = 1280, PreferredBackBufferHeight = 720, GraphicsProfile = GraphicsProfile.HiDef, SynchronizeWithVerticalRetrace = false };
        Content.RootDirectory = "Content";
    }

    CarValues _values = null!;
    BentCar _kind = null!;
    (Color, Color, Color)? _paint;
    CelModel _wheel = null!, _bare = null!, _plain = null!;
    Batch[] _ground = null!;
    CelRenderer _renderer = null!;
    SpriteBatch _sprites = null!;
    SpriteFont _font = null!;

    // ---- the hits, all in the car's own directions
    Hit Pole(float x, float y, float dx, float dy, float speed) => new(new Flat3(x, y, .5f), Flat3.Normalize(new(dx, dy, 0)), speed / 3.6f, .2f);
    Hit Wall(float x, float y, float dx, float dy, float speed) => new(new Flat3(x, y, .5f), Flat3.Normalize(new(dx, dy, 0)), speed / 3.6f);
    Hit Car(float x, float y, float dx, float dy, float speed) => new(new Flat3(x, y, .5f), Flat3.Normalize(new(dx, dy, 0)), speed / 3.6f, 1.3f, .72f);
    Hit Fall(float x, float y, float z, float dx, float dy, float dz, float speed) => new(new Flat3(x, y, z), Flat3.Normalize(new(dx, dy, dz)), speed / 3.6f, Slides: new(8, -2, 0));
    float Front => _values.Length / 2;
    float Side => _values.Width / 2;
    Hit Corner => Pole(Front, Side * .72f, -1, -.12f, 40);

    CarDamage With(params Hit[] hits) => new(_kind.Body, hits.Select(h => new CarDamage.Event(h, 0)));

    protected override void LoadContent()
    {
        CityFiles.FindRoot();
        var other = Array.Find(Traffic.CarKind.All, k => k.Model == _car);
        _values = CarValues.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "cars", (other == null ? _car : "kei") + ".txt")));
        var palette = new Palette(CityFiles.Materials);
        if (other != null) (_values.Body, _values.Length, _values.Width, _values.Wheelbase, _values.Track, _values.AxlesAhead) = (other.Model, other.Length, 2 * other.Half, other.Wheelbase, 2 * other.Track, (other.Front + other.Rear) / 2);
        if (other is { Wide: true }) (_values.Wheel, _values.WheelRadius, _values.RoofHeight) = (other.Wheel, other.Radius, other.Body.Solid.Center.Z + other.Body.Solid.Corners.Max(c => c.Z));
        if (_car == "carbody") _paint = palette["yellow"];
        _kind = other != null ? new(CityFiles.Model(_values.Body), other, palette) : new(CityFiles.Model(_values.Body), _values, palette);
        ToGraphics graphics = work => work(GraphicsDevice);
        (_wheel, _plain) = (new(graphics, CityFiles.Model(_values.Wheel), palette), new(graphics, CityFiles.Model(_values.Body), palette));
        _bare = BentCar.BareWheel(graphics, CityFiles.Model(_values.Wheel), palette);
        string dir = Path.Combine(AppContext.BaseDirectory, "Content");
        CelModel Load(string name) => new(graphics, Path.Combine(dir, "Models", name + ".mesh"), palette);
        var origin = new[] { Vector4.Zero };
        _ground = [new(Load("plane"), origin, false), new(Load("strip"), origin, true), new(Load("building"), new[] { Vector4.Zero, new(8, 0, 0, 0), new(16, 0, 0, 0), new(-8, 0, 0, 0), new(24, 0, 0, 0) }, true), new(Load("clouds"), origin, false) { GlintStrength = 1 }];
        _renderer = new(GraphicsDevice, new Effect(GraphicsDevice, File.ReadAllBytes(Path.Combine(dir, "Cel.mgfx"))), 64);
        _renderer.SetPaints(palette.Paints);
        (_sprites, _font) = (new(GraphicsDevice), Content.Load<SpriteFont>("Hud"));
        Console.WriteLine($"{_values.Body}: {_plain.Triangles} triangles, cut to {_kind.Body.Triangles}, {_kind.Body.Rest.Length} corners, {_kind.Body.Edges.Length} edges");
    }

    static readonly bool Shaded = Environment.GetEnvironmentVariable("SHADED") != null;
    static readonly Vector3 Low = new(0, 0, .72f);

    protected override void Draw(GameTime time)
    {
        float far = _values.Length + 2.6f;
        Vector3 From(float x, float y, float z) => Vector3.Normalize(new(x, y, z)) * far + Low;
        Vector3 frontLeft = From(1, .85f, .42f), frontRight = From(1, -.85f, .42f), rearLeft = From(-1, .85f, .42f), rearRight = From(-1, -.85f, .42f);
        Cell At(string label, CarDamage car, Vector3 eye) => new($"{label} - {car.Condition:F0} %", car, eye, Low, .42f);
        foreach (var sheet in _sheets)
        {
            Cell[] cells = [];
            int columns = 2;
            if (sheet == "time") { Times(); continue; }
            if (sheet == "bar")
            {
                // with its ram bar, whole and after a wall
                string[] bar = CityFiles.On(_values, new(null, true));
                _plain = new(work => work(GraphicsDevice), CityFiles.Model(_values.Body), new Palette(CityFiles.Materials), bar);
                _kind = new(CityFiles.Model(_values.Body), _values, new Palette(CityFiles.Materials), bar);
                string name = _values.Name.Replace('_', ' ').ToUpperInvariant();
                cells = [new($"{name} - FRONT", With(), new Vector3(far * 1.05f, .01f, 1.0f), Low, .36f), new($"{name} - SLANT", With(), From(1, .75f, .30f), Low, .42f), new($"{name} - SIDE", With(), new Vector3(.01f, far * 1.1f, .9f), Low, .42f),
                    new($"{name} - AFTER A WALL", With(Wall(Front, 0, -1, 0, 50)), From(1, .75f, .30f), Low, .42f)];
            }
            if (sheet == "1")
            {
                var one = new[] { ("1 POLE, front left, 40 km/h", With(Corner)), ("2 WALL, flat front, 50 km/h", With(Wall(Front, 0, -1, 0, 50))),
                    ("3 CAR into the left side, 40 km/h", With(Car(.1f, Side, 0, -1, 40))), ("4 REAR hit by a car, 30 km/h", With(Car(-Front, .2f, 1, 0, 30))) };
                cells = one.SelectMany(o => new[] { ("front left", frontLeft), ("front right", frontRight), ("rear left", rearLeft), ("rear right", rearRight) }.Select(v => At($"{o.Item1} - {v.Item1}", o.Item2, v.Item2))).ToArray();
                columns = 4;
            }
            if (sheet == "5")
            {
                float roof = _values.RoofHeight;
                var one = new[] { ("ON THE EDGE OF THE ROOF, 15 km/h", With(Fall(.4f, -Side, roof, -.1f, .35f, -.93f, 15))), ("FLAT ON THE ROOF, 25 km/h", With(Fall(0, 0, roof, 0, 0, -1, 25))),
                    ("ON THE SIDE, 5 km/h", With(Fall(0, -Side, .9f, 0, .97f, -.1f, 5))), ("ON THE SIDE, THEN THE ROOF, THEN THE NOSE", With(Fall(.4f, -Side, .9f, -.1f, .97f, -.1f, 16), Fall(-.3f, .5f, roof, 0, -.2f, -.97f, 20), Fall(Front, Side, .85f, -.8f, -.3f, -.5f, 14))) };
                cells = one.SelectMany(o => new[] { ("front left", frontLeft), ("front right", frontRight), ("rear right", rearRight), ("above", From(-.5f, -.5f, 1.3f)) }.Select(v => At($"{o.Item1} - {v.Item1}", o.Item2, v.Item2))).ToArray();
                columns = 4;
            }
            if (sheet == "2") cells = new[] { 1, 2, 4, 8 }.SelectMany(n => new[] { At($"SAME CORNER HIT {n}x, 40 km/h", With(Enumerable.Repeat(Corner, n).ToArray()), frontLeft), At($"{n}x, from the side", With(Enumerable.Repeat(Corner, n).ToArray()), From(.35f, 1, .25f)) }).ToArray();
            if (sheet == "3")
            {
                columns = 4;
                foreach (var (name, repair) in new[] { ("15 HITS", 0f), ("REPAIR 50 %", .5f), ("REPAIR 100 %", 1f) })
                {
                    var car = With(LongDay());
                    if (repair > 0) car.Repair(repair);
                    cells = [.. cells, At($"{name} - front left", car, frontLeft), At($"{name} - front right", car, frontRight), At($"{name} - rear left", car, rearLeft), At($"{name} - rear right", car, rearRight)];
                }
            }
            if (sheet == "4")
                cells = new[] { ("NEW", With()), ("POLE, front left, 40", With(Corner)), ("WALL, front, 50", With(Wall(Front, 0, -1, 0, 50))), ("CAR into the left side, 40", With(Car(.1f, Side, 0, -1, 40))), ("REAR hit, 30", With(Car(-Front, .2f, 1, 0, 30))), ("15 HITS", With(LongDay())) }
                    .Select(c => new Cell($"DRIVING CAMERA - {c.Item1} - {c.Item2.Condition:F0} %", c.Item2, new(-_values.CameraDistance, 0, _values.CameraHeight), new(_values.CameraDistance / 2, 0, _values.CameraHeight * .46f), .70f)).ToArray();
            var to = new Sheet(Path.Combine(_dir, $"{_car}_{sheet}.png"), columns, cells.Length);
            for (int i = 0; i < cells.Length; i++) to.Add(GraphicsDevice, i, Picture(cells[i], sheet, i));
        }
        Done = true;
    }

    /// <summary>What a hit costs, and what a damaged car does.</summary>
    void Times()
    {
        ToGraphics graphics = work => work(GraphicsDevice);
        for (int round = 0; round < 6; round++)
        {
            var car = With();
            double hit = 0, draw = 0, load = 0;
            foreach (var h in LongDay())
            {
                long a = Stopwatch.GetTimestamp();
                car.Take(h);
                long b = Stopwatch.GetTimestamp();
                List<Action<GraphicsDevice>> upload = [];
                using var model = _kind.Model(upload.Add, car, _paint);
                long c = Stopwatch.GetTimestamp();
                foreach (var u in upload) u(GraphicsDevice);
                (hit, draw, load) = (hit + Stopwatch.GetElapsedTime(a, b).TotalMilliseconds / 15, draw + Stopwatch.GetElapsedTime(b, c).TotalMilliseconds / 15, load + Stopwatch.GetElapsedTime(c).TotalMilliseconds / 15);
            }
            using var last = _kind.Model(graphics, car, _paint);
            if (round == 5) Console.WriteLine($"a hit {hit:F2} ms, its model {draw:F2} ms, to the graphics card {load:F2} ms; after 15 hits {last.Triangles} triangles, {last.Outlines} lines, {(last.Solid.VertexCount * 32 + last.SolidIndex.IndexCount * 4 + last.Outlines * (4 * 56 + 24)) / 1e6:F1} MB there, {car.Marks.Count} marks");
            if (round < 5) continue;
            foreach (var (name, model) in new[] { ("whole", _plain), ("damaged", last), ("whole", _plain), ("damaged", last) })
            {
                var body = new Batch(model, new[] { new Copy(new Vector4(0, -4.6f, 0, 0)) }, true);
                var projection = Matrix.CreatePerspectiveFieldOfView(.76f, 1280f / 720, CelRenderer.Near, 6000);
                long a = Stopwatch.GetTimestamp();
                for (int i = 0; i < 400; i++) _renderer.Draw([body, .. _ground], Matrix.CreateLookAt(new(-6, -4.6f, 2.5f), new(3, -4.6f, 1), Vector3.UnitZ), projection, new(-6, -4.6f, 2.5f));
                Capture.Pixels(GraphicsDevice);
                Console.WriteLine($"a frame with a {name} car: {Stopwatch.GetElapsedTime(a).TotalMilliseconds / 400:F3} ms");
            }
        }
    }

    Hit[] LongDay()
    {
        float f = Front, s = Side;
        return
        [
            Pole(f, s * .72f, -1, -.12f, 38), Car(-f, -.3f, 1, .1f, 28), Car(.3f, -s, -.2f, 1, 34), Wall(f, -s, -1, .5f, 30), Pole(-f, s * .6f, 1, -.1f, 26), Car(-.6f, s, .1f, -1, 30), Pole(.2f, s, 0, -1, 24), Wall(f, 0, -1, 0, 32),
            Car(-f, .4f, 1, 0, 32), Pole(-.9f, -s, .2f, 1, 26), Car(f, .3f, -1, -.1f, 36), Wall(-f, -s, 1, .6f, 28), Pole(f, -s * .4f, -1, 0, 28), Car(.7f, s, -.3f, -1, 32), Wall(f, s, -1, -.6f, 34),
        ];
    }

    Color[] Picture(Cell c, string sheet, int number)
    {
        ToGraphics graphics = work => work(GraphicsDevice);
        using var model = c.Car.Events.Count == 0 ? null : _kind.Model(graphics, c.Car, _paint);
        float turn = sheet == "4" || Shaded ? 0 : MathF.PI;                 // front and left side in the sun
        var place = new Vector4(0, -4.6f, 0, turn);
        var body = new Batch(model ?? _plain, new[] { new Copy(place, new(0, 0, 0, c.Car.Sag.Y), c.Car.Sag.X) }, true) { GlintStrength = 1 };
        var spots = Enumerable.Range(0, 4).Select(i => (Bare: c.Car.Wheels[i] >= 1, At: new Copy(new Vector4(Round(new Vector3(_values.AxlesAhead + (i < 2 ? .5f : -.5f) * _values.Wheelbase, (i % 2 == 0 ? .5f : -.5f) * _values.Track + c.Car.Arch(i).Y, _values.WheelRadius)) + new Vector3(place.X, place.Y, 0), turn), default, c.Car.Leans(i) * (i % 2 == 0 ? 1 : -1)))).ToArray();
        Batch[] wheels = [.. new[] { (_wheel, false), (_bare, true) }.Where(w => spots.Any(s => s.Bare == w.Item2)).Select(w => new Batch(w.Item1, spots.Where(s => s.Bare == w.Item2).Select(s => s.At).ToArray(), true))];
        Vector3 Round(Vector3 v) => Vector3.Transform(v, Matrix.CreateRotationZ(turn));
        var by = new Vector3(place.X, place.Y, 0);
        float aspect = 1280f / 720;
        var projection = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(c.Wide / aspect), aspect, CelRenderer.Near, 6000);
        _renderer.Draw([body, .. wheels, .. sheet == "4" ? _ground : _ground[..2]], Matrix.CreateLookAt(Round(c.Eye) + by, Round(c.Target) + by, Vector3.UnitZ), projection, Round(c.Eye) + by);
        float scale = sheet is "1" or "3" ? 2.6f : 2.2f;
        _sprites.Begin();
        var size = _font.MeasureString(c.Label) * scale;
        _sprites.DrawString(_font, c.Label, new Vector2(13, 9), Color.Black, 0, default, scale, SpriteEffects.None, 0);
        _sprites.DrawString(_font, c.Label, new Vector2(10, 6), Color.White, 0, default, scale, SpriteEffects.None, 0);
        _sprites.End();
        Capture.Save(GraphicsDevice, Path.Combine(_dir, $"{_car}_{sheet}_{number}.png"));
        return Capture.Pixels(GraphicsDevice);
    }
}
