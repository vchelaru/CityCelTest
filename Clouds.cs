using Daylight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// Draws the clouds of clouds.txt as solid models in three flat colors with a line around them, and their shade on everything. The shade is a picture of the whole field,
/// seen along the sunbeams. A sky that closes has a layer over them, see CloudCover, which takes the place of the sky. The shaders look it up for the sun of this frame, and it is drawn again only when its shapes would change.
/// </summary>
public sealed class Clouds : IDisposable
{
    const int Texels = 2048;
    const float Longest = 2.6f;                                     // the shade of a ball under a low sun, for its width. Longer, all land would be dark in the evening
    const float Middle = 90;                                        // meters over the foot, about the middle of most clouds: there the picture of the shade is always right, see CloudShadeVS
    const float Least = .1f;                                        // balls that are smaller, for half a cloud, throw no shade: they stand on larger ones

    /// <summary>w of the size: how much of it is left, see Left.</summary>
    struct Place { public Vector4 At, Size; }
    internal static readonly VertexDeclaration CornerLook = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0), new VertexElement(12, VertexElementFormat.Vector4, VertexElementUsage.Normal, 0));
    internal static readonly VertexDeclaration PlaceLook = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2));
    static readonly BlendState Larger = new() { ColorBlendFunction = BlendFunction.Max, AlphaBlendFunction = BlendFunction.Max, ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One };
    static readonly RasterizerState Front = new() { CullMode = CullMode.CullClockwiseFace, MultiSampleAntiAlias = true }, Back = new() { CullMode = CullMode.CullCounterClockwiseFace, MultiSampleAntiAlias = true };

    readonly GraphicsDevice _device;
    readonly CloudPlan _plan;
    readonly CloudShape[] _shapes;
    internal CloudField.Cloud[] Field => _field;
    readonly CloudField.Cloud[] _field;
    readonly VertexBuffer[] _corners;                               // of a model and a level
    readonly IndexBuffer[] _indices;
    readonly VertexBuffer _square;
    readonly DynamicVertexBuffer _balls;
    readonly IndexBuffer _two;
    readonly RenderTarget2D _shade;
    readonly DynamicVertexBuffer _places;
    readonly Place[] _all, _sorted;
    readonly List<(Place Place, int Kind)> _close = new();           // clouds that the eye is about to enter, the closest last
    int _closeFrom;                                                 // where they are in _places
    bool _small;
    static readonly BlendState Nothing = new() { ColorWriteChannels = ColorWriteChannels.None };
    readonly int[] _kinds, _counts;                                 // model and level of each place, and how many there are of each
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly EffectPass _solid, _line, _map, _nearSolid, _nearLine, _layer, _layerShade;
    readonly CloudCover _cover;
    readonly Texture2D _coverMap;
    float _shadeClosed;                                             // how closed the sky was when the shade was drawn
    readonly EffectParameter _from, _way, _light, _mid, _dark, _rim, _steps, _air, _beam, _shift, _mist, _coverFrom, _coverLook, _wet, _even, _onSky;
    readonly (float Up, float Size)[] _raised;                      // of each cloud: how far it has climbed, and how much of its size it has
    readonly Place[] _ballsOf, _shading;                            // all balls that throw shade, and those of the clouds that are there
    readonly int[] _cloudOf;
    (CloudSky Sky, Flat Drifted, CloudLift? Land) _raisedFor = (default, new(1e9f), null);
    int _shades;
    bool _moved = true;                                             // since the shade was drawn
    Vector2 _drawn = new(1e9f);

    public CloudSky Sky { get; set; }
    /// <summary>How far the wind has moved them.</summary>
    public Flat Drifted { get; set; }
    /// <summary>How much of the haze on the land lies on them, see HazeNow.OnClouds.</summary>
    public float Wet { get; set; }
    /// <summary>How much of it lies on the open sky at the horizon, see HazeNow.OnSky.</summary>
    public float OnSky { get; set; }
    /// <summary>How they climb over mountains. Null: level land.</summary>
    public CloudLift? Land { get; set; }
    public CloudPlan Plan => _plan;
    /// <summary>Meters from the middle of the largest to its farthest side.</summary>
    public float Widest => _field.Max(c => c.Reach * _shapes[c.Model].Wide);
    /// <summary>Of the last picture.</summary>
    public int Draws { get; private set; }
    public int Triangles { get; private set; }

    /// <summary>How much of the last picture is mist, because its eye is close to a cloud or in it.</summary>
    public float Mist { get; private set; }
    public Vector3 MistColor { get; private set; }

    /// <summary>For no clouds.</summary>
    public static void None(Effect fx) => fx.Parameters["CloudWay"].SetValue(Vector4.Zero);

    /// <summary>All that takes long and needs no graphics, so that another thread can make it.</summary>
    internal sealed record Parts(CloudPlan Plan, CloudField.Cloud[] Field, CloudShape[] Shapes, CloudCover Cover);

    internal static IEnumerable<Parts?> Make(CloudPlan plan, Palette palette)
    {
        var field = new CloudField(plan).Clouds;
        yield return null;
        var shapes = new CloudShape[plan.Models.Count];
        for (int i = 0; i < shapes.Length; i++)
        {
            shapes[i] = plan.Models[i] is { Large: not null } m ? new CloudShape(m, 100 + i * 7) : new CloudShape(Files(plan.Models[i].Name, palette));
            yield return null;
        }
        yield return new(plan, field, shapes, new CloudCover(plan, field));
    }

    internal Clouds(GraphicsDevice device, Effect fx, Parts parts)
    {
        var plan = parts.Plan;
        (_device, _plan, Sky, _field, _shapes) = (device, plan, plan.Sky, parts.Field, parts.Shapes);
        _corners = new VertexBuffer[_shapes.Length * CloudShape.Count];
        _indices = new IndexBuffer[_corners.Length];
        for (int i = 0; i < _corners.Length; i++)
        {
            var net = _shapes[i / CloudShape.Count].Levels[i % CloudShape.Count];
            (_corners[i] = new(device, CornerLook, net.Corners.Length, BufferUsage.WriteOnly)).SetData(net.Corners);
            (_indices[i] = new(device, IndexElementSize.ThirtyTwoBits, net.Indices.Length, BufferUsage.WriteOnly)).SetData(net.Indices);
        }
        (_square = new(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), 4, BufferUsage.WriteOnly)).SetData(new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0) });
        (_two = new(device, IndexElementSize.SixteenBits, 6, BufferUsage.WriteOnly)).SetData(new short[] { 0, 1, 2, 2, 1, 3 });
        var all = _field.Select((c, i) => (Cloud: c, I: i)).Where(c => c.Cloud.Shade).SelectMany(c => _shapes[c.Cloud.Model].Balls.Where(b => b.R > Least).Select(b => (c.I, Place: new Place
        {
            At = new(CloudField.Turned(b.At * c.Cloud.Size, c.Cloud.Turn), b.R * (c.Cloud.Size.X + c.Cloud.Size.Y) / 2), Size = new(c.Cloud.At, 0),
        }))).ToArray();
        (_ballsOf, _cloudOf, _shading) = (Array.ConvertAll(all, a => a.Place), Array.ConvertAll(all, a => a.I), new Place[all.Length]);
        _balls = new(device, PlaceLook, all.Length, BufferUsage.WriteOnly);
        _raised = new (float, float)[_field.Length];
        _shade = new(device, Texels, Texels, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        _all = new Place[_field.Length * 4];
        _sorted = new Place[_all.Length];
        _kinds = new int[_all.Length];
        _counts = new int[_corners.Length];
        _places = new(device, PlaceLook, _all.Length, BufferUsage.WriteOnly);
        EffectPass Pass(string name) => fx.Techniques[name].Passes[0];
        (_solid, _line, _map, _nearSolid, _nearLine) = (Pass("Cloud"), Pass("CloudLine"), Pass("CloudShade"), Pass("CloudNear"), Pass("CloudLineNear"));
        var p = fx.Parameters;
        (_from, _way, _light, _mid, _dark, _rim, _steps, _air) = (p["CloudFrom"], p["CloudWay"], p["CloudLight"], p["CloudMid"], p["CloudDark"], p["CloudRim"], p["CloudSteps"], p["CloudAir"]);
        (_beam, _shift, _mist) = (p["CloudBeam"], p["CloudShift"], p["CloudMist"]);
        p["CloudMap"].SetValue(_shade);
        (_layer, _layerShade, _coverFrom, _coverLook) = (Pass("CloudCover"), Pass("CloudCoverShade"), p["CoverFrom"], p["CoverLook"]);
        (_wet, _even, _onSky) = (p["CloudWet"], p["CloudEven"], p["SkyWet"]);
        _cover = parts.Cover;
        (_coverMap = new(device, CloudCover.N, CloudCover.N, false, SurfaceFormat.HalfVector2)).SetData(Array.ConvertAll(_cover.Map, m => new HalfVector2(m.X, m.Y)));
        p["CoverMap"].SetValue(_coverMap);
    }

    internal static CloudShape.Net[] Files(string name, Palette palette) => new[] { name, "far_" + name }.Select(CityFiles.Model).Where((f, i) => i == 0 || File.Exists(f)).Select(f =>
    {
        var model = new CelModel(null, f, palette);
        return new CloudShape.Net(Array.ConvertAll(model.Corners, c => new CloudShape.Corner { P = c.Position.ToNumerics(), N = c.Normal.ToVector4().ToNumerics() }), Enumerable.Range(0, model.Triangles * 3).Select(i => model.Corner(i / 3, i % 3)).ToArray());
    }).ToArray();

    public void Dispose()
    {
        foreach (var r in _corners.Concat<GraphicsResource>(_indices).Concat([_square, _two, _balls, _shade, _places, _coverMap])) r.Dispose();
    }

    /// <summary>Meters to the side, against the sun, for each one that something is lower. And how long the shade of a ball gets.</summary>
    static (Vector2 Way, float Long) Way(Vector3 sun)
    {
        var way = new Vector2(sun.X, sun.Y) / Math.Max(sun.Z, .12f);
        return (way, Math.Min(MathF.Sqrt(1 + way.LengthSquared()), Longest));
    }

    /// <summary>Before anything takes light. origin: the point of the world that the shaders count from. Returns the number of draw calls.</summary>
    public int Prepare(Flat origin, Vector3 sun, Look look, Haze haze, Vector3 airColor)
    {
        var air = FarAir.Values(haze);
        _onSky.SetValue(new Vector2(OnSky, _plan.SkyVeil * Rains(Sky.Stormy)));
        _wet.SetValue(new Vector4(air.X, air.Y, air.Z * Wet, _plan.Veil));
        var (way, longer) = Way(sun);
        origin -= Drifted;
        _from.SetValue(new Vector4(CloudField.Wrap(origin.X) / CloudField.Tile, CloudField.Wrap(origin.Y) / CloudField.Tile, 1 / CloudField.Tile, Sky.Foot + Middle));
        _way.SetValue(new Vector4(way, _plan.Shadow, 0));
        Colors(look, airColor);
        float closed = _plan.Closed(Sky.Much);
        _coverFrom.SetValue(new Vector4(0, 0, 0, closed * CloudCover.Over));
        if (closed == 1)
        {
            // all is in the shade, whatever moves
            if (_shadeClosed == 1) return 0;
            (_shadeClosed, _moved) = (1, true);
            _device.SetRenderTarget(_shade);
            _device.Clear(Color.White);
            return 0;
        }
        _moved |= closed != _shadeClosed;
        _shadeClosed = closed;
        // Some hundred meters over that height the shade is off by this much at most, until it is drawn again
        Raise(way);
        if (Vector2.Distance(way, _drawn) * 300 < .6f && !_moved) return 0;
        _drawn = way;
        if (_moved)
        {
            _shades = 0;
            for (int i = 0; i < _ballsOf.Length; i++)
            {
                var (up, size) = _raised[_cloudOf[i]];
                if (size <= 0) continue;
                _shading[_shades] = _ballsOf[i];
                _shading[_shades++].Size += new Vector4(0, 0, up, size);
            }
            if (_shades > 0) _balls.SetData(_shading, 0, _shades, SetDataOptions.Discard);
            _moved = false;
        }
        _beam.SetValue(new Vector4(way.LengthSquared() > 1e-6f ? Vector2.Normalize(way) : Vector2.UnitX, longer, 0));
        _device.SetRenderTarget(_shade);
        _device.Clear(Color.Transparent);
        _device.BlendState = Larger;
        _device.DepthStencilState = DepthStencilState.None;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.Indices = _two;
        (_bind[0], _bind[1]) = (new(_square), new(_balls, 0, 1));
        _device.SetVertexBuffers(_bind);
        // what reaches over an edge comes in on the other side
        for (int i = 0; i < 4 && _shades > 0; i++)
        {
            _shift.SetValue(new Vector2(i % 2, i / 2));
            _map.Apply();
            _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, 2, _shades);
        }
        if (closed == 0) return 4;
        _device.SetVertexBuffer(_square);
        _coverLook.SetValue(new Vector4(way * (_plan.Cover.High - Middle) / CloudField.Tile + new Vector2(.5f / CloudCover.N), 0, 0));
        _layerShade.Apply();
        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, 2);
        return 5;
    }

    /// <summary>The closed layer, over sky, sun and stars, where nothing stands before them. screen: a strip of two triangles over the picture. Returns the number of draw calls.</summary>
    public int DrawCover(Flat origin, Vector3 eye, Vector3 sun, VertexBuffer screen)
    {
        float closed = _plan.Closed(Sky.Much);
        if (closed == 0) return 0;
        var at = (origin + new Flat(eye.X, eye.Y) - Drifted) / CloudField.Tile + new Flat(.5f / CloudCover.N);
        // an eye that is as high still has it above
        _coverFrom.SetValue(new Vector4(at.X - MathF.Floor(at.X), at.Y - MathF.Floor(at.Y), Math.Max(Sky.Foot + _plan.Cover.High - eye.Z, 250) / CloudField.Tile, closed * CloudCover.Over));
        var side = Vector2.Normalize(new(sun.X, sun.Y)) * 80 / CloudField.Tile;
        // its first patches are one flat shape
        float lit = Math.Max(MathHelper.SmoothStep(0, 1, MathHelper.Clamp(closed * 2.5f - .5f, 0, 1)), .01f);
        _coverLook.SetValue(new Vector4(_plan.Cover.Mid / lit, _plan.Cover.Light / lit, side.X, side.Y));
        _device.BlendState = BlendState.NonPremultiplied;
        _device.SetVertexBuffer(screen);
        _layer.Apply();
        _device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
        _device.BlendState = BlendState.Opaque;
        return 1;
    }

    /// <summary>The color of the haze far away: under a closed sky the middle one of its clouds, so that land, clouds and sky meet in it.</summary>
    public static Vector3 Air(Look look, CloudPlan plan, float much, Vector3 open) => Vector3.Lerp(open, Colors(look, plan, much).Mid, plan.Closed(much));

    /// <summary>How much of the pale horizon of a clear night is gone, 0 to 1: all of it from half a closed sky or half the haze of a downpour on. wet: see HazeNow.</summary>
    public static float Dims(CloudPlan plan, float much, float wet, double hour) => (1 - Night.Day(hour)) * Math.Min(2 * Math.Max(wet, plan.Closed(much)), 1);

    /// <summary>No band of the sky stays brighter than the middle color of the clouds, so that the haze and what is seen under the clouds are not either.</summary>
    public static void Dim(Look look, CloudPlan plan, float much, float share)
    {
        var cloud = Colors(look, plan, much).Mid;
        for (int i = 0; i < Look.Bands; i++)
            if (Bright(look.Sky[i]) > Bright(cloud)) look.Sky[i] = Vector3.Lerp(look.Sky[i], cloud, share).ToNumerics();
    }

    static float Bright(Vector3 c) => c.X * .299f + c.Y * .587f + c.Z * .114f;

    /// <summary>The first tenth of the rain turns white clouds and a blue sky gray little by little, 0 to 1. stormy: see CloudSky.</summary>
    internal static float Rains(float stormy) => MathHelper.SmoothStep(0, 1, Math.Min(stormy / .19f, 1));

    /// <summary>How much of their brightness clouds keep in the rain, so that none is brighter than the hazy sky around it, also where that is darkest. light: their brightest color. wet, onSky: see HazeNow.OnClouds and OnSky.</summary>
    internal static float Kept(Look look, CloudPlan plan, Vector3 light, Vector3 air, float closed, float wet, float onSky, float stormy)
    {
        if (wet == 0) return 1;
        float veil = wet * plan.Veil, sky = MathHelper.Lerp(look.Sky.Min(c => Bright(c)), Bright(air), onSky * plan.SkyVeil * Rains(stormy)), most = (sky - Bright(air) * veil) / (1 - veil);
        // under a closed sky there is none of it to see
        float share = Rains(stormy) * MathHelper.SmoothStep(1, 0, MathHelper.Clamp((closed - .5f) / .5f, 0, 1));
        return MathHelper.Lerp(1, Math.Min(most / Bright(light), 1), share);
    }

    void Colors(Look look, Vector3 air)
    {
        float dark = _plan.Dark(Sky);
        var c = Colors(look, _plan, dark);
        float kept = Kept(look, _plan, c.Light, air, _plan.Closed(Sky.Much), Wet, OnSky, Sky.Stormy);
        if (kept < 1)
        {
            // a darker white alone is brown before a blue gray sky
            Vector3 Less(Vector3 c, float left) => Vector3.Lerp(c, air * (Bright(c) / Bright(air)), Math.Min((1 - kept) * 2.5f, 1)) * left;
            // Their shade is only a little darker in a drizzle, and in more rain it keeps most of what it has, or both would look like a storm
            float more = MathHelper.SmoothStep(0, 1, MathHelper.Clamp((Sky.Stormy - .19f) / .32f, 0, 1)), soft = Rains(Sky.Stormy) * .65f * (1 - more) * (1 - _plan.Closed(dark));
            var lit = Less(c.Light, kept);
            Vector3 Shade(Vector3 c)
            {
                var shade = Vector3.Lerp(Less(c, MathHelper.Lerp(kept, 1, .6f * more)), lit, soft);
                return shade * Math.Min(Bright(lit) / Bright(shade), 1);
            }
            c = (lit, Shade(c.Mid), Shade(c.Dark), Shade(c.Rim), Shade(c.Mist));
        }
        _light.SetValue(c.Light);
        _mid.SetValue(c.Mid);
        _dark.SetValue(c.Dark);
        _rim.SetValue(c.Rim);
        MistColor = c.Mist;
        _steps.SetValue((Vector2)_plan.Steps);
        _even.SetValue(_plan.Even(dark));
    }

    /// <summary>The light side takes the color of the hour, and the dark one that of the shadows.</summary>
    internal static (Vector3 Light, Vector3 Mid, Vector3 Dark, Vector3 Rim, Vector3 Mist) Colors(Look look, CloudPlan plan, float much)
    {
        var cold = System.Numerics.Vector4.Lerp(look.Clouds, look.Shadow, .62f);
        Vector3 light = Look.Apply(look.Clouds, plan.Color(0, much)), mid = Look.Apply(System.Numerics.Vector4.Lerp(look.Clouds, cold, .45f), plan.Color(1, much)), dark = Look.Apply(cold, plan.Color(2, much));
        Vector3 rim = Look.Apply(cold, plan.Color(3, much));
        light = Vector3.Lerp(light, Vector3.One, .25f * MathHelper.Clamp(light.X * 2 - 1, 0, 1));
        if (plan.Even(much) is > 0 and var even)
        {
            // all in the light of the shadows, and close to the color between the middle one and the dark one
            Vector3 Of(int i) => Look.Apply(cold, plan.Color(i, much));
            var near = Vector3.Lerp(Of(1), dark, .5f);
            float left = MathHelper.Lerp(plan.Blanket.Night, plan.Blanket.Contrast, MathHelper.Clamp((near.X * .299f + near.Y * .587f + near.Z * .114f - .12f) / .15f, 0, 1));
            Vector3 Soft(Vector3 now, Vector3 then) => Vector3.Lerp(now, Vector3.Lerp(near, then, left), even);
            (light, mid, dark, rim) = (Soft(light, Of(0)), Soft(mid, Of(1)), Soft(dark, dark), Soft(rim, rim));
        }
        return (light, mid, dark, rim, Vector3.Lerp(mid, dark, .25f));
    }

    /// <summary>How much of the picture is mist for an eye this far from the closest cloud, less than 0 inside: none until so many meters before it, half at its surface, and all of it so many meters inside.</summary>
    internal static float MistAt(CloudPlan plan, float outside) => MathHelper.SmoothStep(0, 1, MathHelper.Clamp((plan.MistFrom - outside) / (plan.MistFrom + plan.MistFull), 0, 1));

    /// <summary>How much is left of a cloud that the eye is close to: it goes as a whole, and nothing of it is there from its surface on. What is behind it comes out little by little up to there, and at no point clearer than at the surface, where only the mist is over it.</summary>
    internal static float Left(CloudPlan plan, float outside)
    {
        float clear = (1 - MistAt(plan, 0)) * MathHelper.SmoothStep(1, 0, MathHelper.Clamp(outside * 2 / plan.MistFrom, 0, 1));
        return outside <= 0 ? 0 : 1 - clear / (1 - MistAt(plan, outside));
    }

    /// <summary>Meters to the surface of the closest cloud to a place in the world.</summary>
    internal float Outside(Vector3 at, CloudSky sky, Flat drifted) => _field.Min(c => Stands(c, 0, _shapes[c.Model].Wide, sky, Land, new(at.X, at.Y), drifted, at.Z, 1e6f, out var off) is > 0 and var size ? Outside(c, _shapes[c.Model], _plan, size, off) : _plan.MistFrom);

    /// <summary>Meters from an eye to the surface of a cloud, less than 0 inside, and no more than MistFrom. size, off: see Stands.</summary>
    internal static float Outside(in CloudField.Cloud c, CloudShape shape, CloudPlan plan, float size, Vector3 off)
    {
        float reach = c.Reach * shape.Wide * size + plan.MistFrom;
        if (off.X * off.X + off.Y * off.Y > reach * reach || off.Z > plan.MistFrom || -off.Z > shape.High * c.Size.Z * size + plan.MistFrom) return plan.MistFrom;
        var of = c.Size * size;
        return Math.Min(CloudShape.Out(shape.Balls, CloudField.Turned(-off.ToNumerics(), -c.Turn) / of) * Math.Min(of.X, Math.Min(of.Y, of.Z)), plan.MistFrom);
    }

    /// <summary>Whether a cloud stands before the sun, for a place in the world. sun: toward the light. As UnderClouds in Cel.fx.</summary>
    public bool Shades(Flat at, float height, Vector3 sun)
    {
        var way = Way(sun).Way;
        if (height < 2550 && _cover.At(at - Drifted + new Flat(way.X, way.Y) * (Sky.Foot + _plan.Cover.High - height), _plan.Closed(Sky.Much))) return true;
        Raise(way);
        return Shades(_field, _shapes, _raised, Sky, at - Drifted, height, sun);
    }

    /// <summary>Where each cloud is for its shade: again only after the wind has moved them so far that a climb could move their shade by half a meter, more often under a low sun.</summary>
    void Raise(Vector2 way)
    {
        if ((_raisedFor.Sky.Much, _raisedFor.Sky.Dry, _raisedFor.Sky.Foot, _raisedFor.Land) == (Sky.Much, Sky.Dry, Sky.Foot, Land) && Flat.Distance(_raisedFor.Drifted, Drifted) * (1 + way.Length()) < .5f) return;
        _moved |= _raisedFor.Sky.Foot != Sky.Foot;
        _raisedFor = (Sky, Drifted, Land);
        for (int i = 0; i < _field.Length; i++)
        {
            var c = _field[i];
            (float Up, float Size) now = (0, c.Grown(Sky));
            if (Land != null && now.Size > 0)
            {
                // the shade repeats as the field does, and the land is smaller than that
                var at = Land.Middle + new Flat(CloudField.Closest(c.At.X + Drifted.X - Land.Middle.X), CloudField.Closest(c.At.Y + Drifted.Y - Land.Middle.Y));
                now.Up = Land.At(at, Sky.Foot + c.At.Z, c.Reach * _shapes[c.Model].Wide);
            }
            if (now == _raised[i]) continue;
            _raised[i] = now;
            _moved = true;
        }
    }

    internal static bool Shades(CloudField.Cloud[] field, CloudShape[] shapes, (float Up, float Size)[] raised, CloudSky sky, Flat at, float height, Vector3 sun)
    {
        var (way, longer) = Way(sun);
        var along = way.LengthSquared() > 1e-6f ? Vector2.Normalize(way) : Vector2.UnitX;
        for (int i = 0; i < field.Length; i++)
        {
            var c = field[i];
            var (over, grown) = raised[i];
            if (!c.Shade || grown <= 0) continue;
            var shape = shapes[c.Model];
            // seen along the sunbeams at the height of the place
            float up = sky.Foot + c.At.Z + over - height, reach = c.Reach * 1.4f * longer + way.Length() * shape.High * c.Size.Z;
            var d = new Vector2(CloudField.Closest(at.X + way.X * up - c.At.X), CloudField.Closest(at.Y + way.Y * up - c.At.Y));
            if (d.LengthSquared() > reach * reach) continue;
            foreach (var b in shape.Balls)
            {
                if (b.R <= Least) continue;
                Vector3 from = CloudField.Turned(b.At * c.Size * grown, c.Turn);
                if (up + from.Z < 0) continue;
                var e = d + way * from.Z - new Vector2(from.X, from.Y);
                float r = b.R * (c.Size.X + c.Size.Y) / 2 * grown, u = Vector2.Dot(e, along) / longer, v = along.X * e.Y - along.Y * e.X;
                if (u * u + v * v < r * r) return true;
            }
        }
        return false;
    }

    /// <summary>Into the scene, after its solids. far: where the picture ends. small: the simplest models and no lines. Returns the number of draw calls.</summary>
    public int Draw(Flat origin, Vector3 eye, BoundingFrustum view, float pixelsPerMeter, float far, bool small)
    {
        (Draws, Triangles) = (0, 0);
        float gone = far * .87f;
        var here = origin + new Flat(eye.X, eye.Y);
        _air.SetValue(new Vector4(1500, 1 / 8000f, .75f, gone));
        Array.Clear(_counts);
        int n = 0;
        float outside = _plan.MistFrom;
        _close.Clear();
        foreach (var c in _field)
        {
            if (c.Needs >= Sky.Much) continue;
            // the square repeats, so there may be another one beside it
            for (int k = 0; k < 4; k++)
            {
                float size = Stands(c, k, _shapes[c.Model].Wide, Sky, Land, here, Drifted, eye.Z, gone, out var off), pixels = c.Reach * size * pixelsPerMeter / Math.Max(off.Length(), 1);
                if (pixels < 1) continue;
                float to = Outside(c, _shapes[c.Model], _plan, size, off);
                outside = Math.Min(outside, to);
                if (to <= 0) continue;
                var at = eye + off;
                float high = _shapes[c.Model].High * c.Size.Z * size / 2;
                if (view.Contains(new BoundingSphere(at + new Vector3(0, 0, high), MathF.Sqrt(high * high + c.Reach * c.Reach * size * size * 1.4f))) == ContainmentType.Disjoint) continue;
                int level = small ? 2 : pixels > 170 ? 0 : pixels > 55 ? 1 : 2;
                var place = new Place { At = new(at, c.Turn), Size = new(c.Size.X * size, c.Size.Y * size, c.Size.Z * size, Left(_plan, to)) };
                int kind = c.Model * CloudShape.Count + level;
                if (place.Size.W < 1) { _close.Add((place, kind)); continue; }
                _all[n] = place;
                _counts[_kinds[n++] = kind]++;
            }
        }
        Mist = MistAt(_plan, outside);
        _mist.SetValue(new Vector4(MistColor, Mist));
        if (n + _close.Count == 0) return 0;
        for (int i = 0, all = 0; i < _counts.Length; i++) (_counts[i], all) = (all, all + _counts[i]);         // where each kind begins
        for (int i = 0; i < n; i++) _sorted[_counts[_kinds[i]]++] = _all[i];                                   // and then where it ends
        _close.Sort((a, b) => b.Place.Size.W.CompareTo(a.Place.Size.W));
        for (int i = 0; i < _close.Count; i++) _sorted[n + i] = _close[i].Place;
        (_closeFrom, _small) = (n, small);
        _places.SetData(_sorted, 0, n + _close.Count, SetDataOptions.Discard);
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = Front;
        Kinds(_solid, false);
        if (!small)
        {
            _device.RasterizerState = Back;
            Kinds(_line, true);
        }
        return Draws;
    }

    /// <summary>The clouds that the eye is about to enter, over the finished picture. Each first only as depth, so that of its faces only the closest is mixed in. Returns the number of draw calls.</summary>
    public int DrawClose()
    {
        int before = Draws;
        for (int i = 0; i < _close.Count; i++)
            foreach (bool depth in new[] { true, false })
            {
                _device.BlendState = depth ? Nothing : BlendState.NonPremultiplied;
                _device.DepthStencilState = depth ? DepthStencilState.Default : DepthStencilState.DepthRead;
                foreach (bool line in new[] { false, true })
                {
                    if (line && (_small || _close[i].Kind % CloudShape.Count == 2)) continue;
                    _device.RasterizerState = line ? Back : Front;
                    (line ? _nearLine : _nearSolid).Apply();
                    One(_close[i].Kind, _closeFrom + i, 1);
                }
            }
        return Draws - before;
    }

    /// <summary>How large one of the four closest copies of a cloud is, and where it is from an eye at a place in the world. 0: too far away. At their end they shrink to nothing, so that none is gone at once.</summary>
    internal static float Stands(in CloudField.Cloud c, int copy, float wide, CloudSky sky, CloudLift? land, Flat here, Flat drifted, float height, float gone, out Vector3 off)
    {
        off = new(CloudField.Closest(c.At.X + drifted.X - here.X), CloudField.Closest(c.At.Y + drifted.Y - here.Y), sky.Foot + c.At.Z - height);
        if (copy % 2 == 1) off.X -= MathF.CopySign(CloudField.Tile, off.X);
        if (copy / 2 == 1) off.Y -= MathF.CopySign(CloudField.Tile, off.Y);
        float size = c.Grown(sky) * MathHelper.Clamp((1 - off.Length() / gone) * 6, 0, 1);
        if (land != null && size > 0) off.Z += land.At(here + new Flat(off.X, off.Y), sky.Foot + c.At.Z, c.Reach * wide);
        return size;
    }

    /// <summary>lines: only those that are close enough for one.</summary>
    void Kinds(EffectPass pass, bool lines)
    {
        pass.Apply();
        for (int i = 0, from = 0; i < _counts.Length; from = _counts[i++])
        {
            int count = _counts[i] - from;
            if (count > 0 && !(lines && i % CloudShape.Count == 2)) One(i, from, count);
        }
    }

    void One(int kind, int from, int count)
    {
        int triangles = _indices[kind].IndexCount / 3;
        (_bind[0], _bind[1]) = (new(_corners[kind]), new(_places, from, 1));
        _device.SetVertexBuffers(_bind);
        _device.Indices = _indices[kind];
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, triangles, count);
        Draws++;
        Triangles += triangles * count;
    }
}
