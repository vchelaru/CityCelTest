using CityGen;
using Daylight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>
/// Pictures of the land in land.txt with the game's renderer, before any of it is in the game: the ground, its woods, fields and roads as a mesh made for one eye,
/// and the towns of city.txt with their real buildings, each moved to its place on the land.
/// </summary>
sealed class LandViews : Game
{
    /// <summary>Eye and target: x, y, and meters over the ground there. Road: the eye is on that road instead, at a share of its length, looking along it.</summary>
    sealed record View(string Name, string Label, double X, double Y, double Up, double Tx, double Ty, double Tup, float Wide = .7f, double Hour = 14, string? Road = null, double Share = 0, bool Back = false, double Aside = 0, double Turn = 0);

    static readonly View[] Views =
    [
        new("c1_pass", "FROM THE PASS: TENJIN IN ITS BASIN", -4040, 640, 26, -4000, 3300, 0, .62f),
        new("c2_switchbacks", "THE SWITCHBACKS BELOW THE PASS", -3850, 1560, 170, -4170, 840, 20, .6f),
        new("c3_gorge", "DRIVING: THE GORGE", 0, 0, 3.2, 0, 0, 0, .7f, 14, "Nishi", .63),
        new("c4_bridge", "DRIVING: ONTO THE BIG BRIDGE", 0, 0, 3.4, 0, 0, 0, .66f, 14, "Wangan", .35),
        new("c5_coast", "DRIVING: AROUND THE CAPE", 0, 0, 3.4, 0, 0, 0, .7f, 14, "Asahi", .15),
        new("c6_terrace", "BEHIND THE TEMPLE TOWN, OVER THE PLAIN", -1530, -1120, 62, -100, 150, 0, .68f),
        new("c7_tunnel", "DRIVING: OUT OF THE TUNNEL, TENJIN AHEAD", 0, 0, 3.4, 0, 0, 0, .6f, 14, "Aozora", .72),
        new("c8_land", "THE WHOLE LAND FROM THE SOUTHEAST", 9600, -5600, 3600, -900, 1300, 0, .62f),
        new("c9_hairpin", "DRIVING: DOWN THE SWITCHBACKS", 0, 0, 3.4, 0, 0, 0, .7f, 14, "Tatsumi", .505),
        new("d1_castle", "THE CASTLE HILL IN THE RICE PLAIN", 800, -2350, 40, 1720, -1450, 40, .62f),
        new("d2_highbridge", "THE HIGH BRIDGE OVER THE GORGE", -1640, -2870, 14, -2000, -2960, 60, .75f),
        new("d3_harbor", "MINATO BETWEEN ITS CAPES", 6420, 4560, 90, 5000, 3560, 0, .62f),
        new("e1_highbridge", "DRIVING: OVER THE HIGH BRIDGE", 0, 0, 3.4, 0, 0, 0, .7f, 14, "Yamate", .458),
        new("e2_foot", "DRIVING: ALONG THE FOOT OF THE MOUNTAINS", 0, 0, 3.4, 0, 0, 0, .7f, 14, "Kita", .5),
        new("e3_climb", "DRIVING: UP THE SWITCHBACKS", 0, 0, 3.4, 0, 0, 0, .7f, 14, "Tatsumi", .385),
        new("e4_shrine", "DRIVING: TO THE SHRINE ISLAND", 0, 0, 3.4, 0, 0, 0, .66f, 14, "Kojima", .5),
        new("e5_cape", "THE COAST ROAD FROM THE SEA", 6700, 4150, 16, 6330, 4430, 12, .7f),
    ];

    readonly GraphicsDeviceManager _graphics;
    readonly string _folder;
    readonly View[] _views;
    readonly double? _hour;
    int _at;
    public bool Done { get; private set; }

    CelRenderer _renderer = null!;
    SpriteBatch _sprites = null!;
    SpriteFont _font = null!;
    Texture2D _dot = null!;
    Palette _palette = null!;
    PieceModels _models = null!;
    Day _day = null!;
    Land _land = null!;
    LandRoad[] _roads = null!;
    LandShape _shape = null!;
    readonly List<(Batch Batch, float Z)> _towns = new();
    CelModel _clouds = null!;

    public LandViews(string[] args)
    {
        int i = Array.IndexOf(args, "--land");
        _folder = args[i + 1];
        _hour = Array.IndexOf(args, "--hour") is >= 0 and var h ? Day.Clock(args[h + 1]) : null;
        var only = args.Skip(i + 2).TakeWhile(a => !a.StartsWith("--")).ToArray();
        _views = Views.Where(v => only.Length == 0 || only.Any(o => v.Name.StartsWith(o))).ToArray();
        _graphics = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = 1600, PreferredBackBufferHeight = 900, GraphicsProfile = GraphicsProfile.HiDef, SynchronizeWithVerticalRetrace = false };
        IsFixedTimeStep = false;
        Content.RootDirectory = "Content";
    }

    void Now(Action<GraphicsDevice> work) => work(GraphicsDevice);

    protected override void LoadContent()
    {
        _sprites = new SpriteBatch(GraphicsDevice);
        _font = Content.Load<SpriteFont>("Hud");
        _dot = new Texture2D(GraphicsDevice, 1, 1);
        _dot.SetData(new[] { Color.White });
        string root = CityFiles.FindRoot();
        _land = new Land(File.ReadAllText(Path.Combine(root, "land.txt")));
        _roads = _land.Roads.Select(r => LandRoads.Find(_land, r)).ToArray();
        _palette = new Palette(Path.Combine(CityFiles.Models, "palette.txt"));
        _models = new PieceModels(Now);
        _day = Day.Parse(File.ReadAllText(Path.Combine(root, "daylight.txt")));
        var fx = new Effect(GraphicsDevice, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "Cel.mgfx")));
        _renderer = new CelRenderer(GraphicsDevice, fx, 0, 9);
        _renderer.SetPaints(_palette.Paints);
        _clouds = new CelModel(Now, CityFiles.Model("cumulus"), 62);

        // ---- the towns as they are, each moved to its place
        var texts = CityFiles.CityTexts();
        var ramps = new Playground(Playground.InCity);
        var valley = new Countryside(Countryside.InCity);
        var region = CityFiles.Read(texts, ramps, valley);
        var built = new BuiltRegion(region, ramps, valley);
        var scene = new SceneRegion(built, _palette, _models, Now);
        var under = new List<Rect>();
        for (int i = 0; i < region.Hubs.Count; i++)
        {
            var plan = region.Plan.Hubs[i];
            if (_land.Towns.Find(t => t.Name == plan.Name) is not { } town) continue;
            double dx = town.At.X - plan.X, dy = town.At.Y - plan.Y;
            var b = region.Hubs[i].Bounds;
            under.Add(new(b.X0 + dx, b.Y0 + dy, b.X1 + dx, b.Y1 + dy));
            foreach (var part in scene.Copies(i)) if (part is var (_, batch)) Place(batch);
            foreach (var batch in scene.Own(i)) if (batch != null) Place(batch);

            void Place(Batch old)
            {
                if (old.Tinted == Tinted.Mountain) return;                                // the round hills around a town on flat land
                var shift = new Vector3((float)(old.From.X + dx), (float)(old.From.Y + dy), (float)town.Z + .1f);
                _towns.Add((new Batch(old.Model, Array.ConvertAll(old.Places, p => p.By(shift)), old.CastsShadow) { Far = old.Far, Tinted = old.Tinted, GlintStrength = old.GlintStrength }, 0));
            }
        }
        _shape = new LandShape(_land, _roads, under, _palette);
        // where each road has high ground on both sides, or on one, for choosing where to stand
        foreach (var w in _shape.Roads)
            Console.WriteLine($"{w.Road.Plan.Name,-8} " + string.Join("  ", Enumerable.Range(1, 24).Select(i =>
            {
                int k = w.Points.Length * i / 25;
                var way = (w.Points[k + 1].At - w.Points[k].At).Unit;
                double Side(double o) => _land.Height(w.Points[k].At.X - way.Y * o, w.Points[k].At.Y + way.X * o) - w.Points[k].Z;
                return $".{i * 4:00}@{w.Points[k].At.X:0},{w.Points[k].At.Y:0} {w.Points[k].Kind.FirstOrDefault(' ')}{Side(90):0}/{Side(-90):0}";
            })));
    }

    protected override void Draw(GameTime time)
    {
        var v = _views[_at];
        double hour = _hour ?? v.Hour;
        _day.Set(hour);
        double x = v.X, y = v.Y, tx = v.Tx, ty = v.Ty, z, tz;
        var cars = new List<(string Name, Vector4 Place)>();
        if (v.Road != null)
        {
            var road = _shape.Roads.Single(r => r.Road.Plan.Name == v.Road);
            int k = (int)(road.Points.Length * v.Share), way = v.Back ? -1 : 1;
            var (p, h) = (road.Points[k].At, road.Points[k].Z);
            var ahead = road.Points[k + way * 9];
            var a = (ahead.At - p).Unit;
            double turn = v.Turn * Math.PI / 180, lane = road.Half > 6 ? 4.4 : 1.7;
            a = new Spot(a.X * Math.Cos(turn) - a.Y * Math.Sin(turn), a.X * Math.Sin(turn) + a.Y * Math.Cos(turn));
            var left = new Spot(-a.Y, a.X);
            (x, y, z) = (p.X + left.X * (lane * .8 + v.Aside), p.Y + left.Y * (lane * .8 + v.Aside), h + v.Up);
            (tx, ty, tz) = (p.X + a.X * 30, p.Y + a.Y * 30, h + (ahead.Z - h) * 1.1 + v.Up * .62);
            Car("car", k + way * 3);
            Car("truck", k + way * 24);
            void Car(string name, int at)
            {
                at = Math.Clamp(at, 1, road.Points.Length - 2);
                var (q, w) = (road.Points[at], (road.Points[at + way].At - road.Points[at - way].At).Unit);
                double off = road.Half > 6 ? 4.4 : 1.7;                                   // they drive on the left
                cars.Add((name, new Vector4((float)(q.At.X - w.Y * off), (float)(q.At.Y + w.X * off), (float)q.Z, (float)Math.Atan2(w.Y, w.X))));
            }
        }
        else (z, tz) = (Math.Max(_shape.Height(x, y), 0) + v.Up, Math.Max(_shape.Height(tx, ty), 0) + v.Tup);

        // The renderer throws shadows only around height 0, so everything stands lower by the height of the ground at the eye.
        float down = (float)Math.Round(z);
        var from = new System.Numerics.Vector2(MathF.Round((float)x / 64) * 64, MathF.Round((float)y / 64) * 64);
        var eye = new Vector3((float)x - from.X, (float)y - from.Y, (float)z - down);
        var target = new Vector3((float)tx - from.X, (float)ty - from.Y, (float)tz - down);
        const float far = 30000;
        float aspect = 1600f / 900;
        var view = Matrix.CreateLookAt(eye, target, Vector3.UnitZ);
        var projection = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(v.Wide / aspect), aspect, CelRenderer.Near, far);

        var batches = new List<Batch>();
        foreach (var (b, _) in _towns)
            batches.Add(new Batch(b.Model, Array.ConvertAll(b.Places, p => p.By(new(-from.X, -from.Y, -down))), b.CastsShadow) { From = from, Far = b.Far, Tinted = b.Tinted, GlintStrength = b.GlintStrength });
        double heading = Math.Atan2(ty - y, tx - x);
        var sky = _day.Look.Sky;
        var air = Vector3.Lerp(sky[0], sky[2], .35f);
        foreach (var model in _shape.Mesh(new(x, y, z), heading, Math.Atan(v.Wide) * 1.25 + (tz < z - 60 ? .15 : 0), air, down, Now)) batches.Add(new Batch(model.Model, [Vector4.Zero], model.Shadow) { From = model.Model.From });
        foreach (var g in _shape.Trees(new(x, y), heading).Concat(_shape.Houses(new(x, y))).Concat(cars).Concat(_shape.Special()).GroupBy(t => t.Item1))
        {
            foreach (var _ in _models.Load(g.Key)) { }
            var (model, farther, _) = _models[g.Key];
            batches.Add(new Batch(model, g.Select(t => new Copy(t.Item2 - new Vector4(from.X, from.Y, down, 0), CityFiles.IsTree(g.Key) ? Copy.Leaning(0, 0) : default)).ToArray(), true) { From = from, Far = farther });
        }
        if (z < 1500) batches.Add(new Batch(_clouds, [new Vector4(eye.X, eye.Y, -down - 1900, 0)], false) { From = from, Tinted = Tinted.Clouds });
        _renderer.SetTime(hour, _day.Look);
        _renderer.MakeRoom(batches.Sum(b => b.Full > 0 ? 0 : b.Places.Length));
        _renderer.Draw(batches.ToArray(), view, projection, eye, null, from);

        _sprites.Begin();
        string text = v.Label + (hour == 14 ? "" : $", {Dashboard.Clock(hour)}");
        var size = _font.MeasureString(text) * 1.6f;
        _sprites.Draw(_dot, new Rectangle(0, 0, (int)size.X + 24, (int)size.Y + 12), Color.Black);
        _sprites.DrawString(_font, text, new Vector2(12, 6), Color.White, 0, Vector2.Zero, 1.6f, SpriteEffects.None, 0);
        _sprites.End();
        Directory.CreateDirectory(_folder);
        string file = Path.Combine(_folder, v.Name + (_hour is { } o ? $"_{o:0.0}" : "") + ".png");
        Capture.Save(GraphicsDevice, file);
        Console.WriteLine($"{file}: {_renderer.DrawCalls} draws, {_renderer.Triangles / 1e6:F1} M triangles, eye {x:0},{y:0},{z:0}");
        foreach (var b in batches.Where(b => _shape.Made.Contains(b.Model))) b.Model.Dispose();
        _shape.Made.Clear();
        Done = ++_at >= _views.Length;
        if (Done) _at--;
    }
}
