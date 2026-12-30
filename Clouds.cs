using Daylight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// Draws the clouds of clouds.txt as solid models in three flat colors with a line around them, and their shade on everything. The shade is a picture of the whole field,
/// seen along the sunbeams. The shaders look it up for the sun of this frame, and it is drawn again only when its shapes would change.
/// </summary>
public sealed class Clouds : IDisposable
{
    const int Texels = 2048;
    const float Longest = 2.6f;                                     // the shade of a ball under a low sun, for its width. Longer, all land would be dark in the evening
    const float Middle = 90;                                        // meters over the foot, about the middle of most clouds: there the picture of the shade is always right, see CloudShadeVS
    const float Least = .1f;                                        // balls that are smaller, for half a cloud, throw no shade: they stand on larger ones

    struct Place { public Vector4 At, Size; }
    static readonly VertexDeclaration CornerLook = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0), new VertexElement(12, VertexElementFormat.Vector4, VertexElementUsage.Normal, 0));
    static readonly VertexDeclaration PlaceLook = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2));
    static readonly BlendState Larger = new() { ColorBlendFunction = BlendFunction.Max, AlphaBlendFunction = BlendFunction.Max, ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One };
    static readonly RasterizerState Front = new() { CullMode = CullMode.CullClockwiseFace, MultiSampleAntiAlias = true }, Back = new() { CullMode = CullMode.CullCounterClockwiseFace, MultiSampleAntiAlias = true };

    readonly GraphicsDevice _device;
    readonly CloudPlan _plan;
    readonly CloudShape[] _shapes;
    readonly CloudField.Cloud[] _field;
    readonly bool[] _lined;                                         // of each model
    readonly VertexBuffer[] _corners;                               // of a model and a level
    readonly IndexBuffer[] _indices;
    readonly VertexBuffer _square, _balls;
    readonly IndexBuffer _two;
    readonly RenderTarget2D _shade;
    readonly DynamicVertexBuffer _places;
    readonly Place[] _all, _sorted;
    readonly int[] _kinds, _counts;                                 // model and level of each place, and how many there are of each
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly EffectPass _solid, _line, _map;
    readonly EffectParameter _from, _way, _light, _mid, _dark, _rim, _steps, _air, _beam, _shift, _much;
    (Vector2 Way, float Much, float Foot) _drawn = (new(1e9f), 0, 0);

    public CloudSky Sky { get; set; }
    /// <summary>How far the wind has moved them.</summary>
    public Flat Drifted { get; set; }
    /// <summary>Of the last picture.</summary>
    public int Draws { get; private set; }
    public int Triangles { get; private set; }

    /// <summary>For no clouds.</summary>
    public static void None(Effect fx) => fx.Parameters["CloudWay"].SetValue(Vector4.Zero);

    public Clouds(GraphicsDevice device, Effect fx, CloudPlan plan, Palette palette)
    {
        (_device, _plan, Sky, _field) = (device, plan, plan.Sky, new CloudField(plan).Clouds);
        _shapes = plan.Models.Select((m, i) => m.Balls is { } balls ? new CloudShape(balls, 100 + i * 7) : new CloudShape(Files(m.Name, palette))).ToArray();
        _lined = Enumerable.Range(0, _shapes.Length).Select(i => plan.Sizes.Exists(s => !s.Thin && s.Models.Contains(i))).ToArray();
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
        var balls1 = _field.Where(c => !c.Thin).SelectMany(c => _shapes[c.Model].Balls.Where(b => b.R > Least).Select(b => new Place
        {
            At = new(CloudField.Turned(b.At * c.Size, c.Turn), b.R * (c.Size.X + c.Size.Y) / 2), Size = new(c.At, c.Needs),
        })).ToArray();
        (_balls = new(device, PlaceLook, balls1.Length, BufferUsage.WriteOnly)).SetData(balls1);
        _shade = new(device, Texels, Texels, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        _all = new Place[_field.Length * 4];
        _sorted = new Place[_all.Length];
        _kinds = new int[_all.Length];
        _counts = new int[_corners.Length];
        _places = new(device, PlaceLook, _all.Length, BufferUsage.WriteOnly);
        EffectPass Pass(string name) => fx.Techniques[name].Passes[0];
        (_solid, _line, _map) = (Pass("Cloud"), Pass("CloudLine"), Pass("CloudShade"));
        var p = fx.Parameters;
        (_from, _way, _light, _mid, _dark, _rim, _steps, _air) = (p["CloudFrom"], p["CloudWay"], p["CloudLight"], p["CloudMid"], p["CloudDark"], p["CloudRim"], p["CloudSteps"], p["CloudAir"]);
        (_beam, _shift, _much) = (p["CloudBeam"], p["CloudShift"], p["CloudMuch"]);
        p["CloudMap"].SetValue(_shade);
    }

    static CloudShape.Net[] Files(string name, Palette palette) => new[] { name, "far_" + name }.Select(CityFiles.Model).Where((f, i) => i == 0 || File.Exists(f)).Select(f =>
    {
        var model = new CelModel(null, f, palette);
        return new CloudShape.Net(Array.ConvertAll(model.Corners, c => new CloudShape.Corner { P = c.Position.ToNumerics(), N = c.Normal.ToVector4().ToNumerics() }), Enumerable.Range(0, model.Triangles * 3).Select(i => model.Corner(i / 3, i % 3)).ToArray());
    }).ToArray();

    public void Dispose()
    {
        foreach (var r in _corners.Concat<GraphicsResource>(_indices).Concat([_square, _two, _balls, _shade, _places])) r.Dispose();
    }

    /// <summary>Meters to the side, against the sun, for each one that something is lower. And how long the shade of a ball gets.</summary>
    static (Vector2 Way, float Long) Way(Vector3 sun)
    {
        var way = new Vector2(sun.X, sun.Y) / Math.Max(sun.Z, .12f);
        return (way, Math.Min(MathF.Sqrt(1 + way.LengthSquared()), Longest));
    }

    /// <summary>Before anything takes light. origin: the point of the world that the shaders count from. Returns the number of draw calls.</summary>
    public int Prepare(Flat origin, Vector3 sun, Look look)
    {
        var (way, longer) = Way(sun);
        origin -= Drifted;
        _from.SetValue(new Vector4(CloudField.Wrap(origin.X) / CloudField.Tile, CloudField.Wrap(origin.Y) / CloudField.Tile, 1 / CloudField.Tile, Sky.Foot + Middle));
        _way.SetValue(new Vector4(way, _plan.Shadow, 0));
        Colors(look);
        // Some hundred meters over that height the shade is off by this much at most, until it is drawn again
        if (Vector2.Distance(way, _drawn.Way) * 300 < .6f && (Sky.Much, Sky.Foot) == (_drawn.Much, _drawn.Foot)) return 0;
        _drawn = (way, Sky.Much, Sky.Foot);
        _beam.SetValue(new Vector4(way.LengthSquared() > 1e-6f ? Vector2.Normalize(way) : Vector2.UnitX, longer, 0));
        _much.SetValue(Sky.Much);
        _device.SetRenderTarget(_shade);
        _device.Clear(Color.Transparent);
        _device.BlendState = Larger;
        _device.DepthStencilState = DepthStencilState.None;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.Indices = _two;
        (_bind[0], _bind[1]) = (new(_square), new(_balls, 0, 1));
        _device.SetVertexBuffers(_bind);
        // what reaches over an edge comes in on the other side
        for (int i = 0; i < 4; i++)
        {
            _shift.SetValue(new Vector2(i % 2, i / 2));
            _map.Apply();
            _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, 2, _balls.VertexCount);
        }
        return 4;
    }

    /// <summary>The light side takes the color of the hour, and the dark one that of the shadows.</summary>
    void Colors(Look look)
    {
        var cold = System.Numerics.Vector4.Lerp(look.Clouds, look.Shadow, .62f);
        Vector3 light = Look.Apply(look.Clouds, _plan.Colors[0]), mid = Look.Apply(System.Numerics.Vector4.Lerp(look.Clouds, cold, .45f), _plan.Colors[1]);
        _light.SetValue(Vector3.Lerp(light, Vector3.One, .25f * MathHelper.Clamp(light.X * 2 - 1, 0, 1)));
        _mid.SetValue(mid);
        _dark.SetValue((Vector3)Look.Apply(cold, _plan.Colors[2]));
        _rim.SetValue((Vector3)Look.Apply(cold, _plan.Colors[3]));
        _steps.SetValue((Vector2)_plan.Steps);
    }

    /// <summary>Whether a cloud stands before the sun, for a place in the world. sun: toward the light. As UnderClouds in Cel.fx.</summary>
    public bool Shades(Flat at, float height, Vector3 sun) => Shades(_field, _shapes, Sky, at - Drifted, height, sun);

    internal static bool Shades(CloudField.Cloud[] field, CloudShape[] shapes, CloudSky sky, Flat at, float height, Vector3 sun)
    {
        var (way, longer) = Way(sun);
        var along = way.LengthSquared() > 1e-6f ? Vector2.Normalize(way) : Vector2.UnitX;
        foreach (var c in field)
        {
            if (c.Thin || c.Needs >= sky.Much) continue;
            var shape = shapes[c.Model];
            // seen along the sunbeams at the height of the place
            float up = sky.Foot + c.At.Z - height, reach = c.Reach * 1.4f * longer + way.Length() * shape.High * c.Size.Z;
            var d = new Vector2(CloudField.Closest(at.X + way.X * up - c.At.X), CloudField.Closest(at.Y + way.Y * up - c.At.Y));
            if (d.LengthSquared() > reach * reach) continue;
            float grown = c.Grown(sky.Much);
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
        origin -= Drifted;
        float gone = far * .87f, x0 = CloudField.Wrap(origin.X) + eye.X, y0 = CloudField.Wrap(origin.Y) + eye.Y;
        _air.SetValue(new Vector4(1500, 1 / 8000f, .75f, gone));
        Array.Clear(_counts);
        int n = 0;
        foreach (var c in _field)
        {
            if (c.Needs >= Sky.Much) continue;
            // the square repeats, so there may be another one beside it
            for (int k = 0; k < 4; k++)
            {
                float size = Stands(c, k, Sky, x0, y0, eye.Z, gone, out var off), pixels = c.Reach * size * pixelsPerMeter / Math.Max(off.Length(), 1);
                if (pixels < 1) continue;
                var at = eye + off;
                float high = _shapes[c.Model].High * c.Size.Z * size / 2;
                if (view.Contains(new BoundingSphere(at + new Vector3(0, 0, high), MathF.Sqrt(high * high + c.Reach * c.Reach * size * size * 1.4f))) == ContainmentType.Disjoint) continue;
                int level = small ? 2 : pixels > 170 ? 0 : pixels > 55 ? 1 : 2;
                _all[n] = new() { At = new(at, c.Turn), Size = new(c.Size.X * size, c.Size.Y * size, c.Size.Z * size, 1) };
                _counts[_kinds[n++] = c.Model * CloudShape.Count + level]++;
            }
        }
        if (n == 0) return 0;
        for (int i = 0, all = 0; i < _counts.Length; i++) (_counts[i], all) = (all, all + _counts[i]);         // where each kind begins
        for (int i = 0; i < n; i++) _sorted[_counts[_kinds[i]]++] = _all[i];                                   // and then where it ends
        _places.SetData(_sorted, 0, n, SetDataOptions.Discard);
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

    /// <summary>How large one of the four closest copies of a cloud is, and where it is from an eye at x, y in the field. 0: too far away. At their end they shrink to nothing, so that none is gone at once.</summary>
    internal static float Stands(in CloudField.Cloud c, int copy, CloudSky sky, float x, float y, float height, float gone, out Vector3 off)
    {
        off = new(CloudField.Closest(c.At.X - x), CloudField.Closest(c.At.Y - y), sky.Foot + c.At.Z - height);
        if (copy % 2 == 1) off.X -= MathF.CopySign(CloudField.Tile, off.X);
        if (copy / 2 == 1) off.Y -= MathF.CopySign(CloudField.Tile, off.Y);
        return c.Grown(sky.Much) * MathHelper.Clamp((1 - off.Length() / gone) * 6, 0, 1);
    }

    /// <summary>lines: only those that are close enough for one.</summary>
    void Kinds(EffectPass pass, bool lines)
    {
        pass.Apply();
        for (int i = 0, from = 0; i < _counts.Length; from = _counts[i++])
        {
            int count = _counts[i] - from, triangles = _indices[i].IndexCount / 3;
            if (count == 0 || lines && (i % CloudShape.Count == 2 || !_lined[i / CloudShape.Count])) continue;
            (_bind[0], _bind[1]) = (new(_corners[i]), new(_places, from, 1));
            _device.SetVertexBuffers(_bind);
            _device.Indices = _indices[i];
            _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, triangles, count);
            Draws++;
            Triangles += triangles * count;
        }
    }
}
