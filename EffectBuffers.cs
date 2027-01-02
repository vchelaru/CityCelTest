using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>Tire marks and puffs on the graphics card. Marks are one draw call and one pass over the screen; smoke, exhaust and steam are two more, and one for each shadow map that tire smoke shows in.</summary>
public sealed class EffectBuffers : IDisposable
{
    internal static readonly VertexDeclaration MarkDeclaration = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 0));
    internal static readonly VertexDeclaration PuffDeclaration = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1),
        new VertexElement(16, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 2),
        new VertexElement(24, VertexElementFormat.Color, VertexElementUsage.Color, 0), new VertexElement(28, VertexElementFormat.Color, VertexElementUsage.Color, 1));
    // Marks first take their strength off the picture's alpha, which stops at 0: that is the cap. Then the picture is darkened by what is left.
    static readonly BlendState Collect = new()
    {
        ColorWriteChannels = ColorWriteChannels.Alpha, AlphaBlendFunction = BlendFunction.ReverseSubtract, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One,
        ColorBlendFunction = BlendFunction.ReverseSubtract, ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One,
    };
    static readonly BlendState Darken = new()
    {
        ColorSourceBlend = Blend.DestinationColor, ColorDestinationBlend = Blend.DestinationAlpha, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.Zero,
    };

    const int MostSteam = 2048;
    readonly CarEffects _effects;
    readonly LeafBuffers _leaves;
    readonly WaterBuffers _water;
    readonly ShardBuffers _shards;
    readonly SteamAir _air = new();
    SteamOutlet[] _outlets = [], _near = [];         // near: counted from _origin
    System.Numerics.Vector2 _origin;
    readonly Func<System.Numerics.Vector3, float, bool> _sees;
    BoundingFrustum _view = null!;
    readonly GraphicsDevice _device;
    readonly DynamicVertexBuffer _marks, _puffs;
    readonly IndexBuffer _markIndex;
    readonly VertexBuffer _quad;
    readonly PuffCopy[] _copies;
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly VertexBuffer _ball;
    readonly IndexBuffer _ballIndex;
    readonly VertexBuffer _disc;
    readonly IndexBuffer _discIndex;
    int _count, _smoke;                              // puffs in _puffs, tire smoke first
    const int MostTrees = 60;                        // that burn or smoke in one picture
    BoundingSphere _cloud;                           // around the tire smoke
    readonly EffectPass _mark, _darken, _ballInk, _ballFill, _smokeCaster;
    readonly EffectParameter _room, _time, _life, _laid, _kept;
    readonly float _capacity;

    public EffectBuffers(GraphicsDevice device, Effect fx, CarEffects effects)
    {
        _sees = (center, radius) => _view.Contains(new BoundingSphere(center, radius)) != ContainmentType.Disjoint;
        (_device, _effects, _capacity) = (device, effects, effects.Marks.Capacity);
        _leaves = new LeafBuffers(device, fx, effects.Leaves);
        _water = new WaterBuffers(device, fx, effects);
        _shards = new ShardBuffers(device, fx, effects.Shards);
        int pieces = effects.Marks.Capacity;
        _marks = new DynamicVertexBuffer(device, MarkDeclaration, VulkanSpike.Some(pieces * 4), BufferUsage.WriteOnly);
        _marks.SetData(effects.Marks.Vertices);
        var index = new ushort[pieces * 6];
        for (int i = 0; i < pieces; i++)
            for (int k = 0; k < 6; k++) index[i * 6 + k] = (ushort)(i * 4 + (k < 3 ? k : k - 2));
        _markIndex = new IndexBuffer(device, IndexElementSize.SixteenBits, VulkanSpike.Some(index.Length), BufferUsage.WriteOnly);
        _markIndex.SetData(index);
        _quad = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), VulkanSpike.Some(4), BufferUsage.WriteOnly);
        _quad.SetData(new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0) });
        _copies = new PuffCopy[MostSteam + effects.Puffs.Capacity + MostTrees * Wildfire.Balls];
        _puffs = new DynamicVertexBuffer(device, PuffDeclaration, VulkanSpike.Some(_copies.Length), BufferUsage.WriteOnly);
        (_ball, _ballIndex) = Ball(device);
        (_disc, _discIndex) = Disc(device);
        _smokeCaster = fx.Techniques["SmokeCaster"].Passes[0];
        (_ballInk, _ballFill) = (fx.Techniques["PuffInk"].Passes[0], fx.Techniques["PuffFill"].Passes[0]);
        (_mark, _darken) = (fx.Techniques["Mark"].Passes[0], fx.Techniques["Darken"].Passes[0]);
        var p = fx.Parameters;
        (_room, _time, _life, _laid, _kept) = (p["MarkRoom"], p["Time"], p["MarkLife"], p["MarksLaid"], p["MarksKept"]);
    }

    public void Dispose()
    {
        _leaves.Dispose();
        _water.Dispose();
        _shards.Dispose();
        foreach (var r in new GraphicsResource[] { _marks, _puffs, _markIndex, _quad, _ball, _ballIndex, _disc, _discIndex }) r.Dispose();
    }

    /// <summary>Seconds of driving.</summary>
    public float Time => _effects.Time;

    /// <summary>In the world.</summary>
    public SteamOutlet[] Outlets { set { _outlets = value; Near(); } }

    void Near() => _near = Array.ConvertAll(_outlets, o => o with { At = o.At - new System.Numerics.Vector3(_origin, 0) });

    bool HasMarks => _effects.Marks.Laid > 0 && _effects.Settings.MarkDarkness > 0 && _effects.Settings.MarkLifetime > 0;

    /// <summary>Before the solids: they leave room in the picture's alpha for the marks.</summary>
    public void Prepare()
    {
        // whole steps of 1/255, so that ground without marks keeps its exact color
        _room.SetValue(HasMarks ? MathF.Ceiling(Math.Min(_effects.Settings.MarkDarkness, 1) * 255) / 255 : 1);
        _time.SetValue(_effects.Time);
        if (_effects.Marks.Changed() is not var (first, last)) return;
        int a = first % _effects.Marks.Capacity, b = last % _effects.Marks.Capacity;
        if (a <= b) Upload(a, b);
        else
        {
            Upload(a, _effects.Marks.Capacity - 1);
            Upload(0, b);
        }
        void Upload(int from, int to) => _marks.SetData(from * 4 * 24, _effects.Marks.Vertices, from * 4, (to - from + 1) * 4, 24, SetDataOptions.NoOverwrite);
    }

    /// <summary>After the solids and before the sky. Returns the number of draw calls.</summary>
    public int DrawMarks() => DrawRubber() + _water.DrawTracks(_quad);

    int DrawRubber()
    {
        if (!HasMarks) return 0;
        _life.SetValue(_effects.Settings.MarkLifetime);
        _laid.SetValue((float)_effects.Marks.Laid);
        _kept.SetValue(_capacity);
        _device.BlendState = Collect;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _mark.Apply();
        _device.SetVertexBuffer(_marks);
        _device.Indices = _markIndex;
        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, Math.Min(_effects.Marks.Laid, _effects.Marks.Capacity) * 2);
        _device.BlendState = Darken;
        _device.DepthStencilState = DepthStencilState.None;
        _darken.Apply();
        _device.SetVertexBuffer(_quad);
        _device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
        _device.BlendState = BlendState.Opaque;
        return 2;
    }

    /// <summary>Finds the puffs to draw, before the shadows.</summary>
    public void FindPuffs(Vector3 eye, BoundingFrustum view, System.Numerics.Vector2 origin)
    {
        if (origin != _origin) { _origin = origin; Near(); }
        _view = view;
        _leaves.Find(eye, _effects.Time);
        _water.Find();
        _shards.Find(eye, _water.Late);
        _smoke = _count = _effects.Puffs.Write(_copies, _effects.Time, eye.ToNumerics(), true);
        _air.Blow(_effects.Puffs.Wind, _effects.Time);
        _count += Steam.Write(_near, _copies.AsSpan(_count, MostSteam), _air.Clock, _effects.Settings.SteamAmount, _air.Wind, eye.ToNumerics(), _sees);
        _count += _effects.Puffs.Write(_copies.AsSpan(_count), _effects.Time, eye.ToNumerics(), false);
        for (int i = 0; i < _effects.Wildfires.Count; i++)
            _count += _effects.Wildfires[i].Write(_copies.AsSpan(_count), _origin, _effects.Puffs.Car?.Wind ?? _effects.Puffs.Wind, eye.ToNumerics(), _effects.Settings, _effects.Fireproof, _sees);     // the open wind: its column stands over the woods
        if (_count > 0) _puffs.SetData(_copies, 0, _count, SetDataOptions.Discard);
        if (_smoke == 0) return;
        var (low, high) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        foreach (ref readonly var p in _copies.AsSpan(0, _smoke))
        {
            var at = new Vector3(p.Place.X, p.Place.Y, p.Place.Z);
            (low, high) = (Vector3.Min(low, at - new Vector3(p.Place.W)), Vector3.Max(high, at + new Vector3(p.Place.W)));
        }
        _cloud = new((low + high) / 2, Vector3.Distance(low, high) / 2);
    }

    /// <summary>A ball around all tire smoke, if there is any.</summary>
    public BoundingSphere? Smoke => _smoke > 0 ? _cloud : null;

    /// <summary>Tire smoke, into the shadow map that is being drawn. Returns the number of draw calls.</summary>
    public int DrawSmokeShadow()
    {
        _smokeCaster.Apply();
        DrawCopies(_disc, _discIndex, _smoke);
        return 1;
    }

    void DrawCopies(VertexBuffer model, IndexBuffer index, int count)
    {
        _bind[0] = new VertexBufferBinding(model);
        _bind[1] = new VertexBufferBinding(_puffs, 0, 1);
        _device.SetVertexBuffers(_bind);
        _device.Indices = index;
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, index.IndexCount / 3, count);
    }

    /// <summary>
    /// Steam, tire smoke and exhaust. After the sky and before the outlines. First every puff a little larger in ink, then all of them on top, so only the rim around a
    /// whole stack is left as its outline. The small bits of a crash and leaves in the wind come last, without the dust, see DrawDust. Returns the number of draw calls.
    /// </summary>
    public int DrawPuffs()
    {
        if (_count == 0) return Small();
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _ballInk.Apply();
        DrawCopies(_ball, _ballIndex, _count);
        _device.DepthStencilState = DepthStencilState.Default;
        _ballFill.Apply();
        DrawCopies(_ball, _ballIndex, _count);
        return 2 + Small();

        int Small()
        {
            SlowFrames.Did(FramePart.Puffs);
            int calls = _leaves.Draw();
            SlowFrames.Did(FramePart.Leaves);
            calls += _shards.Draw();
            SlowFrames.Did(FramePart.Shards);
            return calls;
        }
    }

    /// <summary>Of the water that the tires leave and throw up, in the light of now.</summary>
    public System.Numerics.Vector3 WaterColor { set => _water.Color = value; }

    /// <summary>Is it night? Then the small bits of a crash have another shader.</summary>
    public bool Night { set => _shards.Night = value; }

    /// <summary>As WaterBuffers.Late.</summary>
    public float WaterLate { set => _water.Late = value; }

    /// <summary>Is there anything for DrawDust?</summary>
    public bool HasDust => _leaves.HasDust || _water.Any;

    /// <summary>What is see-through, after the outlines: water that the tires throw up, and dust in the wind. Returns the number of draw calls.</summary>
    public int DrawDust() => _water.Draw() + _leaves.DrawDust();

    /// <summary>A ball of radius 1.</summary>
    static (VertexBuffer, IndexBuffer) Ball(GraphicsDevice device)
    {
        const int around = 40, up = 20;
        var points = new List<Vector3>();
        var index = new List<ushort>();
        for (int j = 0; j <= up; j++)
            for (int i = 0; i <= around; i++)
            {
                var (sin, cos) = MathF.SinCos(j * MathF.PI / up);
                var (y, x) = MathF.SinCos(i * MathF.Tau / around);
                points.Add(new(x * sin, y * sin, cos));
                if (j == up || i == around) continue;
                int a = j * (around + 1) + i, b = a + around + 1;
                foreach (int k in new[] { a, b, a + 1, a + 1, b, b + 1 }) index.Add((ushort)k);
            }
        return Buffers(device, points, index);
    }

    /// <summary>A disc of radius 1, level.</summary>
    static (VertexBuffer, IndexBuffer) Disc(GraphicsDevice device)
    {
        const int around = 20;
        var points = new List<Vector3>();
        var index = new List<ushort>();
        for (int i = 0; i < around; i++)
        {
            var (y, x) = MathF.SinCos(i * MathF.Tau / around);
            points.Add(new(x, y, 0));
            if (i > 1) index.AddRange([0, (ushort)(i - 1), (ushort)i]);
        }
        return Buffers(device, points, index);
    }

    static (VertexBuffer, IndexBuffer) Buffers(GraphicsDevice device, List<Vector3> points, List<ushort> index)
    {
        var vertices = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), VulkanSpike.Some(points.Count), BufferUsage.WriteOnly);
        vertices.SetData(points.ToArray());
        var indices = new IndexBuffer(device, IndexElementSize.SixteenBits, VulkanSpike.Some(index.Count), BufferUsage.WriteOnly);
        indices.SetData(index.ToArray());
        return (vertices, indices);
    }
}
