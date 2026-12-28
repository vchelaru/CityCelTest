using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>Tire marks and puffs on the graphics card. Marks are one draw call and one pass over the screen; smoke and exhaust are one more, and steam is two.</summary>
public sealed class EffectBuffers : IDisposable
{
    static readonly VertexDeclaration MarkDeclaration = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 0));
    static readonly VertexDeclaration PuffDeclaration = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1),
        new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2));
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
    readonly SteamOutlet[] _outlets;                 // in the world
    SteamOutlet[] _near;                             // the same, from _origin
    System.Numerics.Vector2 _origin;
    readonly Func<System.Numerics.Vector3, float, bool> _sees;
    BoundingFrustum _view = null!;
    readonly GraphicsDevice _device;
    readonly DynamicVertexBuffer _marks, _puffs;
    readonly IndexBuffer _markIndex, _corners;
    readonly VertexBuffer _quad;
    readonly PuffCopy[] _copies;
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly VertexBuffer _ball;
    readonly IndexBuffer _ballIndex;
    readonly EffectPass _mark, _darken, _puff, _ballInk, _ballFill;
    readonly EffectParameter _room, _time, _life, _laid, _kept, _opacity;
    readonly float _capacity;

    public EffectBuffers(GraphicsDevice device, Effect fx, CarEffects effects, SteamOutlet[] outlets)
    {
        _outlets = _near = outlets;
        _sees = (center, radius) => _view.Contains(new BoundingSphere(center, radius)) != ContainmentType.Disjoint;
        (_device, _effects, _capacity) = (device, effects, effects.Marks.Capacity);
        int pieces = effects.Marks.Capacity;
        _marks = new DynamicVertexBuffer(device, MarkDeclaration, pieces * 4, BufferUsage.WriteOnly);
        _marks.SetData(effects.Marks.Vertices);
        var index = new ushort[pieces * 6];
        for (int i = 0; i < pieces; i++)
            for (int k = 0; k < 6; k++) index[i * 6 + k] = (ushort)(i * 4 + (k < 3 ? k : k - 2));
        _markIndex = new IndexBuffer(device, IndexElementSize.SixteenBits, index.Length, BufferUsage.WriteOnly);
        _markIndex.SetData(index);
        _corners = new IndexBuffer(device, IndexElementSize.SixteenBits, 6, BufferUsage.WriteOnly);
        _corners.SetData(new ushort[] { 0, 1, 2, 1, 2, 3 });
        _quad = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), 4, BufferUsage.WriteOnly);
        _quad.SetData(new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0) });
        _copies = new PuffCopy[Math.Max(MostSteam, effects.Puffs.Capacity)];
        _puffs = new DynamicVertexBuffer(device, PuffDeclaration, _copies.Length, BufferUsage.WriteOnly);
        (_ball, _ballIndex) = Ball(device);
        (_ballInk, _ballFill) = (fx.Techniques["SteamInk"].Passes[0], fx.Techniques["SteamFill"].Passes[0]);
        (_mark, _darken, _puff) = (fx.Techniques["Mark"].Passes[0], fx.Techniques["Darken"].Passes[0], fx.Techniques["Puff"].Passes[0]);
        var p = fx.Parameters;
        (_room, _time, _life, _laid, _kept, _opacity) = (p["MarkRoom"], p["Time"], p["MarkLife"], p["MarksLaid"], p["MarksKept"], p["PuffOpacity"]);
    }

    public void Dispose()
    {
        foreach (var r in new GraphicsResource[] { _marks, _puffs, _markIndex, _corners, _quad, _ball, _ballIndex }) r.Dispose();
    }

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
    public int DrawMarks()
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

    /// <summary>
    /// After the sky and before the outlines. First every puff a little larger in ink, then all of them on top, so only the rim around a
    /// whole stack is left as its outline. Returns the number of draw calls.
    /// </summary>
    public int DrawSteam(Vector3 eye, BoundingFrustum view, System.Numerics.Vector2 origin)
    {
        if (origin != _origin) (_origin, _near) = (origin, Array.ConvertAll(_outlets, o => o with { At = o.At - new System.Numerics.Vector3(origin, 0) }));
        _view = view;
        int count = Steam.Write(_near, _copies.AsSpan(0, MostSteam), _effects.Time, _effects.Settings.SteamAmount, eye.ToNumerics(), _sees);
        if (count == 0) return 0;
        _puffs.SetData(_copies, 0, count, SetDataOptions.Discard);
        _bind[0] = new VertexBufferBinding(_ball);
        _bind[1] = new VertexBufferBinding(_puffs, 0, 1);
        _device.BlendState = BlendState.Opaque;
        _device.SetVertexBuffers(_bind);
        _device.Indices = _ballIndex;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _ballInk.Apply();
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, _ballIndex.IndexCount / 3, count);
        _device.DepthStencilState = DepthStencilState.Default;
        _ballFill.Apply();
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, _ballIndex.IndexCount / 3, count);
        return 2;
    }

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
        var vertices = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), points.Count, BufferUsage.WriteOnly);
        vertices.SetData(points.ToArray());
        var indices = new IndexBuffer(device, IndexElementSize.SixteenBits, index.Count, BufferUsage.WriteOnly);
        indices.SetData(index.ToArray());
        return (vertices, indices);
    }

    /// <summary>Tire smoke and exhaust. Last, over the outlines.</summary>
    public int DrawPuffs()
    {
        var s = _effects.Settings;
        int count = _effects.Puffs.Write(_copies, _effects.Time);
        if (count == 0) return 0;
        _puffs.SetData(_copies, 0, count, SetDataOptions.Discard);
        _opacity.SetValue(new Vector2(s.SmokeOpacity, s.ExhaustOpacity));
        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _puff.Apply();
        _bind[0] = new VertexBufferBinding(_quad);
        _bind[1] = new VertexBufferBinding(_puffs, 0, 1);
        _device.SetVertexBuffers(_bind);
        _device.Indices = _corners;
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, 2, count);
        return 1;
    }
}
