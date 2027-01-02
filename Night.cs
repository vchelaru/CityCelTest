using CityGen;
using Daylight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Traffic;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>Prototype of the night. NIGHT=off: the game as it was. The parts can be left out on their own, to measure them.</summary>
static class Night
{
    public static readonly bool On = Environment.GetEnvironmentVariable("NIGHT") != "off";
    /// <summary>For OneLamp in Cel.fx: .5 while only the left headlamp of a car shines, -.5 while only the right one does. lampsOut: 1 the left one, 2 the right one.</summary>
    public static float Side(int lampsOut) => lampsOut == 1 ? -.5f : lampsOut == 2 ? .5f : 0;
    /// <summary>side: 1 the left lamp, -1 the right one.</summary>
    public static bool Out(int lampsOut, int side) => (lampsOut & (side > 0 ? 1 : 2)) != 0;

    /// <summary>stars.txt: the sky of the middle of the night.</summary>
    public static StarPlan Stars = StarPlan.Now;
    public static bool Windows = true, Pools = true, Beam = true, Far = true, Moon = true, Fires = true;

    /// <summary>The night shaders draw between these hours.</summary>
    public static bool At(double hour) => On && (hour > 17.4 || hour < 6);

    static float Step(double x, double from, double to) { float t = (float)Math.Clamp((x - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }
    static double Late(double hour) => hour < 12 ? hour + 24 : hour;                 // 17.4 to 30

    public static float Lamps(double hour) => Step(Late(hour), 17.6, 17.9) * (1 - Step(Late(hour), 29, 29.3));
    /// <summary>
    /// How far the lamps of a car are on, 0 to strength: with the street lamps. One number for every sign of them, on the driven car as on the others: the glass
    /// that glows (Windows.z in Cel.fx), the light on the road and in the rain (BeamWay.w) and the tail lamps. strength: 0 for a car that is off.
    /// </summary>
    public static float CarLights(double hour, float strength = 1) => At(hour) ? strength * Lamps(hour) : 0;
    /// <summary>For a mark: whether the lamps of the driven car were on.</summary>
    public static string AboutLights(float lights) => lights <= 0 ? ", own lights: off" : lights < 1 ? FormattableString.Invariant($", own lights: coming on, {lights * 100:0} %") : ", own lights: on";
    /// <summary>Share of the windows that are lit: most in the evening, few after midnight.</summary>
    public static float Lit(double hour) { double h = Late(hour); return .02f + .56f * Step(h, 17.4, 20) * (1 - .8f * Step(h, 21.5, 25.5)) * (1 - Step(h, 29, 30)); }
    /// <summary>The light of a town on the sky behind it: it falls with the windows after 21:30, to 60 %, because the street lamps stay on.</summary>
    public static float Glow(double hour) => Lamps(hour) * (1 - .4f * Step(Late(hour), 21.5, 25.5));
    /// <summary>1 by day and until sunset, 0 in the night.</summary>
    public static float Day(double hour) => 1 - Step(Late(hour), 18, 20) + Step(Late(hour), 28.5, 30);
    public static float MoonStrength(double hour) => Moon ? Step(Late(hour), 19, 20) * (1 - Step(Late(hour), 28, 29)) : 0;
    public static bool Moonlit(double hour) => At(hour) && (hour > SunPath.Set || hour < SunPath.Rise);
    /// <summary>The moon stands still for now. Its disc is drawn lower than its light comes from, where the driver sees it.</summary>
    public static readonly Vector3 MoonSeen = Vector3.Normalize(new(-.62f, .52f, .19f));
    public static readonly Vector3 MoonWay = Vector3.Normalize(new(-.62f, .52f, .62f));
}

struct LightVertex
{
    public Vector3 At;
    public Color Color;
    public Vector4 Info;
    public static readonly VertexDeclaration Declaration = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Color, VertexElementUsage.Color, 0), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0));
}

/// <summary>
/// A light of a town far away, 20 bytes. All of them share the four corners of one square, which FarDotVS in Cel.fx moves apart: with four corners of its own,
/// as LightVertex has them, a point took 128 bytes.
/// </summary>
struct FarPoint
{
    public Vector3 At;
    /// <summary>A: which of FarWindows.Sizes, so that the size needs no bytes of its own.</summary>
    public Color Color;
    /// <summary>The lower, the farther away it is still seen. From 1.5: with a halo, and seen from everywhere.</summary>
    public float Number;
    public readonly float Size => FarWindows.Sizes[Color.A];
    public static readonly VertexDeclaration Declaration = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 1),
        new VertexElement(12, VertexElementFormat.Color, VertexElementUsage.Color, 0), new VertexElement(16, VertexElementFormat.Single, VertexElementUsage.TextureCoordinate, 2));
}

/// <summary>
/// What the lights around the car were found in: the batches of the models, the regions with their tunnels and avenues, and the point that places count from.
/// Lamps: those of the avenues, if there are any.
/// </summary>
sealed class LitIn(Around around, Flat from, Batch? lamps)
{
    readonly Batch[] _models = around.Models;
    readonly BuiltRegion[] _regions = around.Regions.Select(r => r.Built).ToArray();
    public Batch? Lamps => lamps;

    /// <summary>The lights would be found in the same things again. The ground and the far woods have none, so they may have come or gone.</summary>
    public bool Still(Around now, Flat counted)
    {
        if (now.Models != _models || counted != from || now.Regions.Count != _regions.Length) return false;
        for (int i = 0; i < _regions.Length; i++) if (now.Regions[i].Built != _regions[i]) return false;
        return true;
    }
}

/// <summary>Everything that shines: the picture of the light on the ground, the lamps, the windows of faraway towns, their glow in the sky, and stars.</summary>
sealed class NightLights : IDisposable
{
    const int Size = 1024, Parts = 3;        // of the picture of the light on the ground: as wide as it says below, a quarter and a sixteenth of that, side by side
    const float Wide = 512;                  // meters
    const float Below = -500;                // in the picture where no light is: a height under every ground (times 128 m, from the height that the eye gives), so that the ground of a lamp far below a plane is still above it
    static readonly BlendState Most = new() { ColorBlendFunction = BlendFunction.Max, AlphaBlendFunction = BlendFunction.Max, ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One };
    static readonly Color Warm = new(255, 226, 168), Sodium = new(255, 212, 150), Cool = new(196, 240, 255), Beam = new(255, 244, 200), Fire = new(255, 150, 62), Ahead = new(238, 255, 186);

    const float FireReach = 7.5f;            // m

    readonly GraphicsDevice _device;
    readonly EffectParameter _view, _nearView, _shift, _windows, _ambient, _beamAt, _beamWay, _glow, _starLight, _own, _lampLight, _reach, _starDeep, _starBand, _glowLight;
    bool _shines;
    /// <summary>For a mark: HeadlightShade.About for the headlights of the driven car as Cars last drew them. place: from the origin of that call.</summary>
    public string Headlights(Flat place) => _shines ? _shade.About(place) : "";
    Vector2 _middle;
    /// <summary>For a mark: how far outside of the picture of the lamp light a place is, where no lamp lights the ground. Nothing inside of it. place: from the origin of the last Prepare.</summary>
    public string Lamps(Flat place) => Outside(new Vector2((float)place.X, (float)place.Y) - _middle);
    /// <summary>The same, for a place as seen from the middle of that picture.</summary>
    public static string Outside(Vector2 place) => MathF.Max(MathF.Abs(place.X), MathF.Abs(place.Y)) - Wide / 2 is > 0 and var far ? FormattableString.Invariant($", lamp light: its picture ends {far:F0} m before this") : "";
    readonly HeadlightShade _shade = new(), _beamShade = new(96, .36f);              // the beams of traffic are nowhere wider than that
    readonly RenderTarget2D _free;
    readonly DynamicVertexBuffer _columns;
    readonly LightVertex[] _columnsNow = new LightVertex[HeadlightShade.Columns * 4];
    readonly EffectPass _column;
    bool _shaded;
    readonly EffectParameter _freeWay;
    readonly EffectPass _pool, _dots, _farDots, _sky, _stars;
    readonly Effect _fx;
    readonly RenderTarget2D _map;
    readonly DynamicVertexBuffer _moving;
    VertexBuffer _starQuads;
    readonly VertexBuffer _square;               // _square: the corners of every far point
    readonly IndexBuffer _squareIndex;
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    IndexBuffer _quads;
    int _most;
    VertexBuffer? _pools, _points;
    Flat _from;                              // what _pools and _points count from
    readonly List<LightVertex> _poolList = new(), _pointList = new(), _beamList = new(), _lampList = new();       // the last two: of cars, filled again for every picture
    LightVertex[] _movingNow = new LightVertex[16384];
    /// <summary>Those that burn now: the ground below each, and how bright it is, about 1. Filled again for every picture.</summary>
    public readonly List<Vector4> Fires = new();
    int _beams, _tails;                      // vertices: first the beams, then the lamps of cars
    readonly Vector4[] _glows = new Vector4[4];
    readonly List<(Layout Hub, Flat Middle, float Size, VertexBuffer Windows, int Count, float Reach, float[] Numbers, float Out)> _towns = new();
    readonly HashSet<Layout> _known = new();

    public NightLights(GraphicsDevice device, Effect fx)
    {
        (_device, _fx) = (device, fx);
        var p = fx.Parameters;
        _free = new RenderTarget2D(device, HeadlightShade.Columns, 1, false, SurfaceFormat.Single, DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
        _columns = new DynamicVertexBuffer(device, LightVertex.Declaration, VulkanSpike.Some(_columnsNow.Length), BufferUsage.WriteOnly);
        _column = fx.Techniques["Column"].Passes[0];
        _freeWay = _fx.Parameters["FreeWay"];
        _freeWay.SetValue(_free);
        _nearView = p["LightNear"];
        (_view, _shift, _windows, _ambient, _beamAt, _beamWay, _glow, _starLight, _own, _lampLight, _reach) = (p["LightView2"], p["LightShift"], p["Windows"], p["Ambient"], p["BeamAt"], p["BeamWay"], p["CityGlow"], p["StarLight"], p["OwnCar"], p["LampLight"], p["BeamReach"]);
        (_pool, _dots, _farDots, _sky, _stars) = (fx.Techniques["Pool"].Passes[0], fx.Techniques["Dots"].Passes[0], fx.Techniques["FarDots"].Passes[0], fx.Techniques["NightSky"].Passes[0], fx.Techniques["Stars"].Passes[0]);
        _map = new RenderTarget2D(device, Size * Parts, Size, false, SurfaceFormat.HalfVector4, DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
        p["LightMap"].SetValue(_map);
        _moving = new DynamicVertexBuffer(device, LightVertex.Declaration, VulkanSpike.Some(_movingNow.Length), BufferUsage.WriteOnly);
        _quads = null!;
        Room(4096);
        (_starDeep, _starBand, _glowLight) = (p["StarDeep"], p["StarBand"], p["GlowLight"]);
        _starBand.SetValue((Vector3)StarPlan.Pole);
        MakeStars(Night.Stars.Use);
        (_square = new(device, LeafBuffers.CornerDeclaration, 4, BufferUsage.WriteOnly)).SetData(Corners.Select(c => new Vector3(c.X, c.Y, 0)).ToArray());
        (_squareIndex = new(device, IndexElementSize.SixteenBits, 6, BufferUsage.WriteOnly)).SetData(new short[] { 0, 1, 2, 2, 1, 3 });
    }

    public int Memory => Size * Parts * Size * 8;
    public bool Ready;                       // it is night
    public EffectPass Solid => _fx.Techniques[(Night.Windows, Night.Pools, Night.Beam) switch
    {
        (true, true, true) => "Night", (false, true, true) => "NightNoWindows", (true, false, true) => "NightNoPools", (true, true, false) => "NightNoBeam", _ => "NightMoon",
    }].Passes[0];
    public EffectPass Sky => _sky;
    public void Own(bool own) => _own.SetValue(own ? CarOff ? 2f : 1 : 0);
    /// <summary>The lamps of the driven car are off.</summary>
    public bool CarOff;
    public float LampLight { set => _lampLight.SetValue(value); }

    void Room(int quads)
    {
        if (quads <= _most) return;
        _most = quads * 3 / 2;
        _quads?.Dispose();
        _quads = new IndexBuffer(_device, IndexElementSize.ThirtyTwoBits, VulkanSpike.Some(_most * 6), BufferUsage.WriteOnly);
        _quads.SetData(Enumerable.Range(0, _most).SelectMany(i => new[] { i * 4, i * 4 + 1, i * 4 + 2, i * 4 + 2, i * 4 + 1, i * 4 + 3 }).ToArray());
    }

    /// <summary>The stars of every night, and after them those of the deep night that stars.txt asks for. Info.w: 0 of every night, 1 of the deep night, 2 one with a glint.</summary>
    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(_starQuads))]
    void MakeStars(StarPlan.Look look)
    {
        var luck = new Random(5);
        var phase = new Random(6);
        var stars = new List<LightVertex>();
        for (int i = 0; i < 420; i++)
        {
            double z = .04 + luck.NextDouble() * .9, a = luck.NextDouble() * Math.Tau, r = Math.Sqrt(1 - z * z);
            float bright = (float)Math.Pow(luck.NextDouble(), 5);
            Quad(stars, new((float)(r * Math.Cos(a)), (float)(r * Math.Sin(a)), (float)z), Color.Lerp(new(120, 130, 210), new(255, 250, 230), bright) with { A = (byte)phase.Next(256) }, .9f + bright * 1.6f, 0);
        }
        Vector3 pole = StarPlan.Pole;
        Vector3 along = Vector3.Normalize(Vector3.Cross(pole, Vector3.UnitZ)), up = Vector3.Cross(along, pole);
        Vector3[] tints = [new(1, .80f, .62f), new(.66f, .78f, 1), new(1, .95f, .84f), new(.80f, .86f, 1)];
        luck = new Random(7);
        for (int i = 0; i < look.More + look.Few; i++)
        {
            bool few = i >= look.More;
            Vector3 way;
            if (!few && luck.NextDouble() < look.InBand)
            {
                // in the band: denser in some stretches of it, and thinning out to both sides
                double a;
                do a = luck.NextDouble() * Math.Tau; while (luck.NextDouble() > .3 + .7 * (.5 + .5 * Math.Sin(a * 3 + 1)) * (.6 + .4 * Math.Sin(a * 11)));
                double off = (luck.NextDouble() + luck.NextDouble() + luck.NextDouble() - 1.5) * .17;
                way = Vector3.Normalize(along * (float)Math.Cos(a) + up * (float)Math.Sin(a) + pole * (float)off);
                if (way.Z < .04f) { i--; continue; }
            }
            else
            {
                double z = (few ? .12 : .04) + luck.NextDouble() * (few ? .7 : .94), a = luck.NextDouble() * Math.Tau, r = Math.Sqrt(1 - z * z);
                way = new((float)(r * Math.Cos(a)), (float)(r * Math.Sin(a)), (float)z);
            }
            float rare = few ? 1 : (float)Math.Pow(luck.NextDouble(), 5), size = few ? look.FewSize * 3 : MathHelper.Lerp(look.Small, look.Large, rare);
            float light = Math.Max(rare, .3f + .7f * (float)Math.Pow(luck.NextDouble(), 2)) * Math.Clamp((way.Z - .02f) / .14f, .3f, 1);      // faint ones give the sky its depth, and low ones are dimmer
            var tint = luck.NextDouble() < (few ? .7 : .16) ? tints[luck.Next(tints.Length)] : Vector3.Lerp(new(.55f, .60f, .92f), new(1, .98f, .90f), Math.Max(rare, (float)luck.NextDouble() * .6f));
            Quad(stars, way, new Color(tint * light) with { A = (byte)luck.Next(256) }, size, few ? 2 : 1);
        }
        _starQuads?.Dispose();
        _starQuads = new VertexBuffer(_device, LightVertex.Declaration, VulkanSpike.Some(stars.Count), BufferUsage.WriteOnly);
        _starQuads.SetData(stars.ToArray());
        (_starsOf, _starCount) = (look, stars.Count);
        Room(stars.Count / 4);
    }

    StarPlan.Look? _starsOf;
    int _starCount;

    static readonly (float X, float Y)[] Corners = [(-1, -1), (-1, 1), (1, -1), (1, 1)];
    static void Quad(List<LightVertex> to, Vector3 at, Color color, float size, float info)
    {
        foreach (var (x, y) in Corners) to.Add(new() { At = at, Color = color, Info = new(x, y, size, info) });
    }

    /// <summary>A patch of light. ahead: half its length and way; aside: half its width.</summary>
    static void Pool(List<LightVertex> to, Vector3 middle, Vector2 ahead, Vector2 aside, Color color, float shape, float strength)
    {
        foreach (var (x, y) in Corners) to.Add(new() { At = middle + new Vector3(ahead * x + aside * y, 0), Color = color, Info = new(x, y, shape, strength) });
    }

    static Vector3 Out(in Copy c, Vector3 p, Vector3 shift) => Vector3.Transform(p, c.Turn) + new Vector3(c.Place.X, c.Place.Y, c.Place.Z) + shift;

    /// <summary>What is around the car has changed: finds everything that shines in it. roads: their tunnels are lit.</summary>
    public void Show(Batch[] batches, Flat from, Batch? avenue, IEnumerable<Freeway> roads)
    {
        _from = from;
        _poolList.Clear();
        _pointList.Clear();
        _machines.Clear();
        foreach (var b in batches)
        {
            string kind = b.Model.Name.Split('_')[0];
            var shift = new Vector3(b.From.X - from.X, b.From.Y - from.Y, 0);
            foreach (ref readonly var c in b.Places.AsSpan())
            {
                if (c.Place.Z < -1000) continue;
                void Round(Vector3 lamp, float radius, Color color, float size, in Copy c)
                {
                    var at = Out(c, lamp, shift);
                    Quad(_pointList, at, color, size, 2);
                    if (radius > 0) Pool(_poolList, at with { Z = c.Place.Z }, new(radius, 0), new(0, radius), color, 0, 1.15f);
                }
                switch (kind)
                {
                    case "pole": Round(new(0, -1.35f, 6.45f), 6.6f, Warm, .28f, c); break;
                    case "lamp":
                        Round(new(0, 3, 10), 8, b == avenue ? Warm : Sodium, .4f, c);
                        Round(new(0, -3, 10), 8, b == avenue ? Warm : Sodium, .4f, c);
                        break;
                    case "rooflamp":                    // along the platform farther than across it, so that the light ends at its edge
                        var (turned, straight) = MathF.SinCos(c.Place.W);
                        Pool(_poolList, Out(c, new(0, -.2f, 0), shift) with { Z = c.Place.Z }, new Vector2(-turned, straight) * 1.25f, new Vector2(straight, turned) * 2.6f, Cool, 0, 1.15f);
                        break;
                    case "lantern": Round(new(0, 0, 1.52f), 2.6f, Warm, .18f, c); break;            // behind its little window
                    case "vending":
                        _machines.Add(((double)b.From.X + c.Place.X, (double)b.From.Y + c.Place.Y, _poolList.Count));
                        Front(c, .55f, 2.4f, Cool, 1.1f);
                        break;
                    case "konbini": Front(c, 0, 5, Cool, 1.1f); break;
                    case "supermarket": Front(c, 15.5f, 7, Cool, 1.1f); break;
                    case "grandinn":                     // the lamps beside its entrance
                        Round(new(-6.3f, -2, 1.45f), 5, Warm, .3f, c);
                        Round(new(6.3f, -2, 1.45f), 5, Warm, .3f, c);
                        break;
                    case "factory":                      // the lamps on its gate, the open hall, and two at the top of its chimney
                        Round(new(-5, -14.4f, 3.1f), 5, Warm, .3f, c);
                        Round(new(5, -14.4f, 3.1f), 5, Warm, .3f, c);
                        Round(new(-1, -2, 3.6f), 4.5f, Warm, 0, c);
                        foreach (int side in new[] { -1, 1 }) Round(new(-13.2f + side * 1.05f, 9.4f, 25.6f), 0, new(255, 70, 60), .5f, c);
                        break;
                    case "kimono":                       // its lanterns, along the curtain
                        foreach (float x in new[] { -2.9f, 2.9f, -13, 13 }) Round(new(x, -1.85f, 2.45f), 4, Warm, .3f, c);
                        Round(new(0, -1, 2.3f), 3, Warm, 0, c);             // and on what is shown in its middle
                        break;
                    case "shop" or "ramen" or "zakkyo" or "depato" or "bathhouse" or "ryokan" or "sangai" or "tsumairi" or "hiraya" or "kurashop" or "station" or "mainstation" or "okeya" or "kajiya" or "tateguya": Front(c, 0, 2.9f, Warm, 1); break;
                    case "office" or "pencil" or "gridhotel" or "slittower" or "adhouse": Front(c, 0, 2.4f, new(214, 236, 220), .7f); break;
                }
                void Front(in Copy c, float half, float reach, Color color, float strength)
                {
                    // as in Cel.fx: three of ten shops are closed
                    if (reach > 2.4f && Number(c, b.From) % 10 < 3) return;
                    float x = (b.Model.Box.Min.X + b.Model.Box.Max.X) / 2;
                    if (half == 0) half = (b.Model.Box.Max.X - b.Model.Box.Min.X) / 2 * .82f;
                    float y = b.Model.Name.StartsWith("vending") ? 0 : 0;
                    var (sin, cos) = MathF.SinCos(c.Place.W);
                    var ahead = new Vector2(sin, -cos);                             // models face -y
                    Pool(_poolList, Out(c, new(x, y - reach / 2, 0), shift) with { Z = c.Place.Z }, ahead * reach / 2, new Vector2(cos, sin) * (half + .4f), color, 2, strength);
                }
            }
        }
        // patches that lie so close that they are one, up to the walls; the first one ends at the mouth
        const double apart = 8, half = 12;
        const float up = 1;                                                 // so that all of the wall is bright
        foreach (var f in roads)
            for (double s = half; s < f.Line.Length - half; s += apart)
            {
                if (f.Over is not { } over || over.Kind(s - half) != "tunnel" || over.Kind(s) != "tunnel" || over.Kind(s + half) != "tunnel") continue;
                var ((x, y), (u, v)) = (f.Line.At(s), f.Line.At(s + 1));
                var way = new Vector2((float)(u - x), (float)(v - y));
                way.Normalize();
                Pool(_poolList, new((float)(x - from.X), (float)(y - from.Y), (float)f.Z(s) + up), way * (float)half, new Vector2(-way.Y, way.X) * (float)f.RailAt(s) * 1.5f, Sodium, 0, 6);
            }
        Room(Math.Max(_poolList.Count, _pointList.Count) / 4);
        Fill(ref _pools, _poolList);
        Fill(ref _points, _pointList);
    }

    readonly List<(double X, double Y, int Pool)> _machines = new();
    readonly LightVertex[] _none = new LightVertex[Corners.Length];

    /// <summary>The vending machine that stood here is somewhere else, until the next Show.</summary>
    public void Off(double x, double y)
    {
        foreach (var m in _machines)
            if (Math.Abs(m.X - x) + Math.Abs(m.Y - y) < .02) _pools?.SetData(m.Pool * LightVertex.Declaration.VertexStride, _none, 0, _none.Length, LightVertex.Declaration.VertexStride);
    }

    /// <summary>The number of a building, as in NightVS.</summary>
    static int Number(in Copy c, Flat from)
    {
        static double Part(double x) => ((x + 6400) % 64 + 64) % 64;
        return (int)(Math.Floor(Part((double)c.Place.X + from.X) * 2 + .5) + Math.Floor(Part((double)c.Place.Y + from.Y) * 2 + .5) * 131 + Math.Floor(c.Place.Z * 2 + .5) * 17);
    }

    void Fill(ref VertexBuffer? buffer, List<LightVertex> list)
    {
        buffer?.Dispose();
        buffer = null;
        if (list.Count == 0) return;
        buffer = new VertexBuffer(_device, LightVertex.Declaration, VulkanSpike.Some(list.Count), BufferUsage.WriteOnly);
        buffer.SetData(list.ToArray());
    }

    /// <summary>The windows of a town as points, for where it is too far away for its models.</summary>
    public void Add(BuiltRegion built, Palette palette)
    {
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        foreach (var (plan, hub) in built.Region.Plan.Hubs.Zip(built.Region.Hubs))
        {
            if (!_known.Add(hub) || !hub.Pieces.Any(p => Catalog.IsBuilding(p.Name))) continue;
            var middle = new Flat((float)(hub.Bounds.X0 + hub.Bounds.X1) / 2, (float)(hub.Bounds.Y0 + hub.Bounds.Y1) / 2);
            var points = new List<FarPoint>();
            FarWindows.Find(plan, hub, middle, points, palette);
            if (points.Count == 0) continue;                                 // a place with a shed and no road, such as Yatsuda seen from far away: a buffer can't be empty
            float[] numbers = FarWindows.Sort(points);
            var buffer = new VertexBuffer(_device, FarPoint.Declaration, VulkanSpike.Some(points.Count), BufferUsage.WriteOnly);
            buffer.SetData(points.ToArray());
            FarBytes += (long)points.Count * FarPoint.Declaration.VertexStride;
            float size = (float)Math.Max(hub.Bounds.X1 - hub.Bounds.X0, hub.Bounds.Y1 - hub.Bounds.Y0);
            _towns.Add((hub, middle, points.Count, buffer, points.Count, size / 2, numbers, points.Max(p => new Vector2(p.At.X, p.At.Y).Length())));
        }
        FarSeconds += System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalSeconds;
    }

    /// <summary>The points of all towns in the memory of the graphics card, and how long it took to make them.</summary>
    public long FarBytes { get; private set; }
    public double FarSeconds { get; private set; }

    /// <summary>The towns of a plan that was loaded before.</summary>
    public void Forget()
    {
        foreach (var t in _towns) t.Windows.Dispose();
        _towns.Clear();
        _known.Clear();
        FarBytes = 0;
    }

    public (int Towns, int Points, int Lamps, int Pools) Count => (_towns.Count, _towns.Sum(t => t.Count), _pointList.Count / 4, _poolList.Count / 4);

    /// <summary>The cars that drive, and the driven one. Places count from origin.</summary>
    public void Cars(Cars? traffic, World world, Flat origin, Vector3 at, float heading, float pitch, float nose, float strength, float reach, IReadOnlyList<(Vector3 At, float Heading, CarPhysics.CarValues Car, int Out)>? others = null, int lampsOut = 0, Func<int, int>? trafficOut = null)
    {
        var (beams, lamps) = (_beamList, _lampList);
        beams.Clear();
        lamps.Clear();
        // the light before a car of the traffic. It ends at the first car or wall in its way
        void Shine(List<LightVertex> to, Traffic.TrafficCar? c, int player, Vector3 p, float turned, float before, Vector2 ahead, Vector2 aside, int dark)
        {
            if (dark == 3) return;
            float kind = 1 + Night.Side(dark) / 2;                                      // PoolPS reads the lamp that is left out of it
            const float length = 15, half = 4, close = 90;                              // as in PoolPS
            Vector3 from = p + new Vector3(ahead * before, 0);
            bool cut = false;
            if (Vector2.DistanceSquared(new(p.X, p.Y), new(at.X, at.Y)) < close * close)
            {
                Flat lamp = new(from.X, from.Y), way = new(ahead.X, ahead.Y);
                _beamShade.Begin(lamp, turned);
                world.Shade(_beamShade, lamp, from.Z + .66f, way, length);
                foreach (var o in traffic?.All ?? [])
                {
                    if (o == c || o.Doing == Doing.Away) continue;
                    Flat there = new((float)(o.X - origin.X), (float)(o.Y - origin.Y)), its = new(MathF.Cos(o.Heading), MathF.Sin(o.Heading));
                    if (Flat.DistanceSquared(there, lamp) < (length + 4) * (length + 4) && Math.Abs(o.Height - p.Z) < 2.5f)
                        _beamShade.Car(there, its, o.Kind);
                }
                _beamShade.Box(new(at.X, at.Y), new(MathF.Cos(heading), MathF.Sin(heading)), nose, .72f);
                Others(_beamShade, player);
                foreach (float free in _beamShade.Free) cut |= free < length + HeadlightShade.Behind;
            }
            if (!cut) { Pool(to, from + new Vector3(ahead * length / 2, 0), ahead * length / 2, aside * half, Ahead, kind, 1.2f); return; }
            for (int i = 0; i < _beamShade.Free.Length - 1; i++)                        // from the middle of a column to the next: no steps where the light ends, no gaps between
            {
                float t0 = _beamShade.Way(i + .5f), t1 = _beamShade.Way(i + 1.5f);
                float far0 = Math.Min(_beamShade.Free[i] + .3f, length + HeadlightShade.Behind), far1 = Math.Min(_beamShade.Free[i + 1] + .3f, length + HeadlightShade.Behind);
                foreach (var (x, t) in stackalloc[] { (HeadlightShade.Behind, t0), (HeadlightShade.Behind, t1), (far0, t0), (far1, t1) })
                    to.Add(new() { At = from + new Vector3(ahead * (x - HeadlightShade.Behind) + aside * (x * t), 0), Color = Ahead, Info = new((x - HeadlightShade.Behind) / length * 2 - 1, x * t / half, kind, 1.2f) });
            }
        }
        if (traffic != null)
            foreach (var c in traffic.All)
            {
                if (c.Doing is Doing.Parked or Doing.Away || c.Wrecked) continue;
                var (sin, cos) = MathF.SinCos(c.Heading);
                var ahead = new Vector2(cos, sin);
                var aside = new Vector2(-sin, cos);
                var p = new Vector3((float)(c.X - origin.X), (float)(c.Y - origin.Y), c.Height);
                float front = c.Kind.Nose;
                int dark = trafficOut?.Invoke(c.Body) ?? 0;
                Shine(beams, c, -1, p, c.Heading, front, ahead, aside, dark);
                foreach (int side in stackalloc[] { -1, 1 })
                    if (!Night.Out(dark, side)) Quad(lamps, p + new Vector3(ahead * (front + .04f) + aside * side * c.Kind.Lamps.Side, c.Kind.Lamps.Height), Toward(Beam, c.Heading), .16f, 2);
            }
        for (int i = 0; i < (others?.Count ?? 0); i++)
        {
            var (p, turned, car, dark) = others![i];
            Vector2 ahead = new(MathF.Cos(turned), MathF.Sin(turned)), aside = new(-ahead.Y, ahead.X);
            Shine(beams, null, i, p, turned, car.Length / 2, ahead, aside, dark);
            foreach (int side in stackalloc[] { -1, 1 })
                if (!Night.Out(dark, side)) Quad(lamps, p + new Vector3(ahead * (car.Length / 2 + .04f) + aside * side * (car.Width / 2 - .25f), .62f), Toward(Beam, turned), .16f, 2);
        }
        static Color Toward(Color c, float way) => new(c.R, c.G, c.B, (byte)(((way / MathF.Tau % 1) + 1) % 1 * 250));       // seen only from before it
        void Others(HeadlightShade shade, int but)
        {
            for (int i = 0; i < (others?.Count ?? 0); i++)
                if (i != but) shade.Box(new(others![i].At.X, others[i].At.Y), new(MathF.Cos(others[i].Heading), MathF.Sin(others[i].Heading)), others[i].Car.Length / 2, others[i].Car.Width / 2);
        }
        _reach.SetValue(reach);
        if (lampsOut == 3) strength = 0;
        _shines = strength > 0 && Night.Beam;
        if (_shines)
        {
            var (sin, cos) = MathF.SinCos(heading);
            Flat ahead = new(cos, sin), lamp = new Flat(at.X, at.Y) + ahead * nose;
            _shade.Begin(lamp, heading);
            world.Shade(_shade, lamp, at.Z + .66f, ahead, reach);
            if (traffic != null)
                foreach (var c in traffic.All)
                {
                    if (c.Doing == Doing.Away) continue;
                    Flat to = new((float)(c.X - origin.X), (float)(c.Y - origin.Y)), way = new(MathF.Cos(c.Heading), MathF.Sin(c.Heading));
                    if (Flat.DistanceSquared(to, lamp) > (reach + 4) * (reach + 4) || Math.Abs(c.Height - at.Z) > 2.5f) continue;
                    _shade.Car(to, way, c.Kind);
                }
            Others(_shade, -1);
            // drawn, not written into a texture: that would wait 2 ms for the card
            for (int i = 0; i < HeadlightShade.Columns; i++)
                for (int j = 0; j < 4; j++)
                    _columnsNow[i * 4 + j] = new() { At = new((i + j / 2) * 2f / HeadlightShade.Columns - 1, j % 2 * 2 - 1, 0), Color = Color.White, Info = new(0, 0, _shade.Free[i], 0) };
            _columns.SetData(_columnsNow, 0, _columnsNow.Length, SetDataOptions.Discard);
            _shaded = true;
        }
        if (Night.Fires)
            foreach (var f in Fires)
            {
                float far = FireReach * Math.Max(f.W / 1.12f, 1);                 // a tree burns harder than a wreck ever does, and higher
                Pool(beams, new(f.X, f.Y, f.Z), new(far, 0), new(0, far), Fire, 0, 1.5f * f.W);
            }
        (_beams, _tails) = (beams.Count, lamps.Count);
        int n = Math.Min(beams.Count + lamps.Count, _movingNow.Length), first = Math.Min(beams.Count, n);
        beams.CopyTo(0, _movingNow, 0, first);
        lamps.CopyTo(0, _movingNow, first, n - first);
        if (n > 0) _moving.SetData(_movingNow, 0, n, SetDataOptions.Discard);
        var (s, k) = MathF.SinCos(heading);
        _beamAt.SetValue(new Vector4(at + new Vector3(k * nose, s * nose, .66f), Night.Side(lampsOut)));
        _beamWay.SetValue(new Vector4(k, s, -MathF.Tan(pitch), strength));
    }

    /// <summary>A quest keeps the windows dark so far around a place of the land, 0 for nowhere, and the ground floors of these houses lit.</summary>
    public (Flat At, float Far, IReadOnlyList<Flat> Lit) Quest = (default, 0, []);

    /// <summary>Before the picture: the light on the ground around the eye.</summary>
    public int Prepare(double hour, Vector3 eye, Vector3 ahead, Flat origin, Haze haze)
    {
        _windows.SetValue(new Vector4(origin.X % 64, origin.Y % 64, Night.Lamps(hour), Night.Lit(hour)));
        Vector2 Lit(int i) => i < Quest.Lit.Count ? new(Quest.Lit[i].X - origin.X, Quest.Lit[i].Y - origin.Y) : new(1e6f);
        _fx.Parameters["QuestDark"].SetValue(new Vector4(Quest.At.X - origin.X, Quest.At.Y - origin.Y, Quest.Far, 0));
        _fx.Parameters["QuestLit"].SetValue(new Vector4(Lit(0), Lit(1).X, Lit(1).Y));
        // ---- how dark it is here, and the glow of the towns
        var here = new Flat(eye.X, eye.Y) + origin;
        float close = float.MaxValue;
        Array.Clear(_glows);
        var all = _towns.Select(t => (t, Far: Flat.Distance(t.Middle, here))).ToArray();
        foreach (var (t, d) in all) close = Math.Min(close, Math.Max(d - t.Reach, 0));
        float dark = Night.Moonlit(hour) ? Night.MoonStrength(hour) : 0, glow = Night.Glow(hour) * (hour is > 12 and < 19 ? (float)Math.Clamp((hour - 18.3) / .7, 0, 1) : 1);
        _ambient.SetValue(Vector3.Lerp(Vector3.One, new Vector3(1.12f), dark) * MathHelper.Lerp(1, .42f, dark * Math.Clamp(close / 260, 0, 1)));
        int i = 0;
        if (Night.Far)
            foreach (var (t, d) in all.OrderByDescending(a => a.t.Size / (a.Far + 400)).Take(4))
            {
                var way = Vector2.Normalize(new Vector2(t.Middle.X - here.X, t.Middle.Y - here.Y));
                float big = Math.Clamp(MathF.Sqrt(t.Size / 5000f), .25f, 1.1f), away = Math.Clamp((d - t.Reach * .6f) / 500, 0, 1);
                _glows[i++] = new Vector4(way, .25f + MathF.Atan(t.Reach * 2.6f / (d + 200)) * big, glow * away * (.35f + .65f * big) * Math.Clamp(6500 / (d + 1), 0, 1) * FarAir.Through(haze, d, eye.Z));
            }
        for (int k = 0; k < _glows.Length; k++) _glows[k].W *= 1 + (Night.Stars.Use.GlowHigh - 1) * StarPlan.Deep(hour);          // in the deep night the horizon is dark, and a town lights only a little of it
        _glow.SetValue(_glows);
        var stars = Night.Stars.Use;
        float deep = StarPlan.Deep(hour);
        _starLight.SetValue(Night.MoonStrength(hour) * MathHelper.Lerp(MathHelper.Lerp(.45f, stars.Town, deep), 1, Math.Clamp(close / 500, 0, 1)));
        _glowLight.SetValue(1 + (stars.GlowLight - 1) * deep);
        _starDeep.SetValue(new Vector4(deep, stars.Twinkle * deep, stars.Band * deep, 1 + (stars.Light - 1) * deep));
        // ---- the picture: each part moves in whole texels of its own
        var flat = new Vector2(ahead.X, ahead.Y);
        if (flat.LengthSquared() > .001f) flat.Normalize();
        float ground = MathF.Floor(eye.Z / 8) * 8 - 64;
        Vector4 View(int part)
        {
            float wide = Wide / (1 << 2 * part), texel = wide / Size;
            var mid = new Vector2(eye.X, eye.Y) + flat * wide * .36f;
            return new(MathF.Floor(mid.X / texel) * texel, MathF.Floor(mid.Y / texel) * texel, 1 / wide, ground);
        }
        Vector4 closer = View(1), closest = View(2);
        _nearView.SetValue(new Vector4(closer.X, closer.Y, closest.X, closest.Y));
        _view.SetValue(View(0));
        _middle = new(View(0).X, View(0).Y);
        int draws = 0;
        if (_shaded)
        {
            _shaded = false;
            _device.SetRenderTarget(_free);
            (_device.BlendState, _device.DepthStencilState, _device.RasterizerState) = (BlendState.Opaque, DepthStencilState.None, RasterizerState.CullNone);
            draws += Draw(_column, _columns, _columnsNow.Length);
        }
        if (!Night.Pools) return draws;
        _device.SetRenderTarget(_map);
        _device.Clear(ClearOptions.Target, new Vector4(0, 0, 0, Below), 1, 0);
        _device.BlendState = Most;
        _device.DepthStencilState = DepthStencilState.None;
        _device.RasterizerState = RasterizerState.CullNone;
        for (int part = Parts - 1; part >= 0; part--)                          // the widest last: the shader needs its view
        {
            _device.Viewport = new(part * Size, 0, Size, Size);
            _view.SetValue(View(part));
            _shift.SetValue(new Vector3(_from.X - origin.X, _from.Y - origin.Y, 0));
            draws += Draw(_pool, _pools, _poolList.Count);
            _shift.SetValue(Vector3.Zero);
            draws += Draw(_pool, _moving, _beams);
        }
        return draws;
    }

    int Draw(EffectPass pass, VertexBuffer? buffer, int vertices, int first = 0)
    {
        if (buffer == null || vertices == 0) return 0;
        pass.Apply();
        _device.SetVertexBuffer(buffer);
        _device.Indices = _quads;
        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, first, 0, vertices / 2);
        return 1;
    }

    /// <summary>The points of faraway towns in the last picture, for --costs --list.</summary>
    public int FarQuads { get; private set; }

    /// <summary>After everything else.</summary>
    public int DrawPoints(Vector3 eye, Flat origin)
    {
        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = CelRenderer.OffCarLines;
        _device.RasterizerState = RasterizerState.CullNone;
        int draws = 0;
        if (Night.Pools)
        {
            _shift.SetValue(new Vector3(_from.X - origin.X, _from.Y - origin.Y, 0));
            draws += Draw(_dots, _points, _pointList.Count);
            _shift.SetValue(Vector3.Zero);
            draws += Draw(_dots, _moving, _tails, _beams);
        }
        FarQuads = 0;
        if (!Night.Far) return draws;
        var here = new Flat(eye.X, eye.Y) + origin;
        foreach (var t in _towns)
        {
            float d = Flat.Distance(t.Middle, here);
            if (d + t.Reach < 350 || d > 7900) continue;
            _shift.SetValue(new Vector3(t.Middle.X - origin.X, t.Middle.Y - origin.Y, 0));
            // only those that DotVS shows from here: from 5 km a twelfth of a town's points, and the rest were triangles without a pixel
            int seen = FarWindows.Seen(t.Numbers, d - t.Out);
            if (seen == 0) continue;
            FarQuads += seen;
            _farDots.Apply();
            (_bind[0], _bind[1]) = (new(_square), new(t.Windows, 0, 1));
            _device.SetVertexBuffers(_bind);
            _device.Indices = _squareIndex;
            _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, 2, seen);          // a draw for each town, as FarBoxes: each counts from its own middle
            draws++;
        }
        return draws;
    }

    public int DrawStars()
    {
        if (_starsOf != Night.Stars.Use) MakeStars(Night.Stars.Use);
        return Draw(_stars, _starQuads, _starCount);
    }

    public void Dispose()
    {
        foreach (var r in new GraphicsResource?[] { _map, _free, _columns, _moving, _starQuads, _square, _squareIndex, _quads, _pools, _points }) r?.Dispose();
        foreach (var t in _towns) t.Windows.Dispose();
    }
}

/// <summary>Points for the windows and street lamps of a town, which FarTowns draws as boxes.</summary>
static class FarWindows
{
    static readonly Dictionary<string, (float X0, float Y0, float X1, float Y1, float Top)> _shapes = new();

    static (float X0, float Y0, float X1, float Y1, float Top) Shape(string name)
    {
        if (_shapes.TryGetValue(name, out var s)) return s;
        // those that the game makes itself are never the highest of a town
        if (Catalog.InCode(name)) { var walls = Catalog.Walls(name); return _shapes[name] = ((float)walls.X0, (float)walls.Y0, (float)walls.X1, (float)walls.Y1, 10); }
        using var r = new BinaryReader(File.OpenRead(CityFiles.Model(name)));             // only the box at its beginning
        r.ReadInt32(); r.ReadInt32(); r.ReadInt32();
        float x0 = r.ReadSingle(), y0 = r.ReadSingle(); r.ReadSingle();
        return _shapes[name] = (x0, y0, r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }

    /// <summary>The share of the windows that is still seen from so far, as DotVS in Cel.fx works it out: FarWindowsTests holds the two together.</summary>
    public static float Keep(float far) => Math.Clamp(.55f * MathF.Pow(1800 / Math.Max(far, 1), 2.1f), 0, 1) + .004f;

    /// <summary>
    /// Puts the points in the order in which distance takes them away: first those with a halo, which are always seen, then the windows and lamps by their number.
    /// Returns the number of each point, -1 with a halo. So a town far away draws the beginning of its points and no more.
    /// </summary>
    public static float[] Sort(List<FarPoint> points)
    {
        static float Number(FarPoint v) => v.Number >= 1.5f ? -1 : v.Number;
        var sorted = points.OrderBy(Number).ToArray();
        points.Clear();
        points.AddRange(sorted);
        return sorted.Select(Number).ToArray();
    }

    /// <summary>How large a point can be, in meters: FarPoint names one of them, and FarDotVS in Cel.fx has the same list. FarWindowsTests holds the two together.</summary>
    public static readonly float[] Sizes = [.5f, .62f, 1.1f, 1.5f, 3];

    /// <summary>How many of the sorted points can be seen when the nearest of them is so far from the eye.</summary>
    public static int Seen(float[] numbers, float nearest)
    {
        float keep = Keep(nearest);
        int low = 0, high = numbers.Length;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (numbers[mid] < keep) low = mid + 1; else high = mid;
        }
        return low;
    }

    public static void Find(CityGen.Plan plan, Layout hub, Flat middle, List<FarPoint> points, Palette palette)
    {
        var luck = new Random(11);
        void Point(Vector3 at, Color color, float size, float info)
        {
            int which = Array.IndexOf(Sizes, size);
            if (which < 0) throw new ArgumentException($"a far point of {size} m: not one of FarWindows.Sizes");
            points.Add(new() { At = at - new Vector3(middle.X, middle.Y, -(float)hub.Rise), Color = new(color.R, color.G, color.B, (byte)which), Number = info });
        }
        var tallest = hub.Pieces.Where(p => Catalog.IsBuilding(p.Name) && Shape(p.Name).Top > 40).OrderByDescending(p => Shape(p.Name).Top).Take(4).ToHashSet();
        Color[] neon = [new(255, 90, 150), new(90, 220, 255), new(255, 200, 60), new(120, 255, 160), new(255, 110, 70)];
        foreach (var p in hub.Pieces.Where(p => p.Name.StartsWith("blade_") || p.Name.StartsWith("board_")))
            if (luck.NextDouble() < .55)
                Point(new((float)p.X, (float)p.Y, (float)((p.Base ?? hub.Relief?.At(p.X, p.Y) ?? 0) + p.Z)), neon[luck.Next(neon.Length)], p.Name[1] == 'o' ? 3 : 1.5f, (float)luck.NextDouble() * .6f);
        foreach (var r in plan.Roads.Where(r => r.Class is "avenue" or "main" or "street" or "old"))
            for (double u = r.A + 8; u < r.B; u += r.Class == "avenue" ? 14 : 22)
                foreach (int side in new[] { -1, 1 })
                {
                    var (x, y) = r.At(u, side * (r.Half + 1));
                    x += plan.X; y += plan.Y;
                    Point(new((float)x, (float)y, (float)(hub.Relief?.At(x, y) ?? 0) + 5), new(255, 190, 104), 1.1f, (float)luck.NextDouble() * .98f);
                }
        foreach (var p in hub.Pieces)
        {
            float ground = (float)((p.Base ?? hub.Relief?.At(p.X, p.Y) ?? 0) + p.Z);
            Vector3 At(float x, float y, float z) { var (dx, dy) = Piece.Rotate(x, y, p.Turn); return new((float)(p.X + dx), (float)(p.Y + dy), ground + z); }
            if (p.Name.StartsWith("pole_")) Point(At(0, -1.35f, 6.45f), new(255, 200, 120), .5f, (float)luck.NextDouble() * .98f);
            if (!Catalog.IsBuilding(p.Name)) continue;
            var (x0, y0, x1, y1, top) = Shape(p.Name);
            foreach (var room in NightPaint.RoomsOf(p.Name, palette))
            {
                if (luck.NextDouble() > .45) continue;
                double hue = luck.NextDouble();
                var color = hue < .46 ? new Color(255, 214, 128) : hue < .64 ? new Color(255, 172, 92) : hue < .88 ? new Color(214, 238, 255) : neon[luck.Next(neon.Length)];
                Point(At(room.X, room.Y, room.Z), color, .62f, (float)luck.NextDouble() * .98f);
            }
            if (tallest.Contains(p)) Point(At((x0 + x1) / 2, (y0 + y1) / 2, top + 1.5f), new(255, 56, 60), .5f, 2);       // the red lamp on a high roof
        }
    }
}
