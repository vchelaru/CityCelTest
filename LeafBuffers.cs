using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>What the wind takes along on the graphics card: one draw call for all that is solid, and one for the dust.</summary>
sealed class LeafBuffers : IDisposable
{
    internal static readonly VertexDeclaration BitDeclaration = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2),
        new VertexElement(32, VertexElementFormat.Color, VertexElementUsage.Color, 0), new VertexElement(36, VertexElementFormat.Color, VertexElementUsage.Color, 1));
    internal static readonly VertexDeclaration CornerDeclaration = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0));

    readonly GraphicsDevice _device;
    readonly Leaves _leaves;
    readonly BitCopy[] _copies;
    readonly DynamicVertexBuffer _bits;
    readonly VertexBuffer _leaf;
    readonly IndexBuffer _index;
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly EffectPass _solid, _dust;
    const int Along = 6;                                            // pieces of a leaf from its foot to its tip
    int _solids, _dusts;

    public LeafBuffers(GraphicsDevice device, Effect fx, Leaves leaves)
    {
        (_device, _leaves) = (device, leaves);
        _copies = new BitCopy[leaves.Capacity];
        _bits = new DynamicVertexBuffer(device, BitDeclaration, VulkanSpike.Some(_copies.Length), BufferUsage.WriteOnly);
        // a strip from -1 to 1, with a line along its middle. The shader gives it its outline; dust takes only the outer corners
        var corners = new List<Vector3>();
        var index = new List<ushort>();
        for (int i = 0; i <= Along; i++)
            for (int k = -1; k <= 1; k++)
            {
                corners.Add(new(2f * i / Along - 1, k, 0));
                if (i == Along || k == 1) continue;
                int a = i * 3 + k + 1;
                index.AddRange([(ushort)a, (ushort)(a + 3), (ushort)(a + 1), (ushort)(a + 1), (ushort)(a + 3), (ushort)(a + 4)]);
            }
        _leaf = new VertexBuffer(device, CornerDeclaration, VulkanSpike.Some(corners.Count), BufferUsage.WriteOnly);
        _leaf.SetData(corners.ToArray());
        _index = new IndexBuffer(device, IndexElementSize.SixteenBits, VulkanSpike.Some(index.Count), BufferUsage.WriteOnly);
        _index.SetData(index.ToArray());
        (_solid, _dust) = (fx.Techniques["Bits"].Passes[0], fx.Techniques["Dust"].Passes[0]);
    }

    public void Dispose()
    {
        foreach (var r in new GraphicsResource[] { _bits, _leaf, _index }) r.Dispose();
    }

    /// <summary>Finds what to draw. time: seconds of driving.</summary>
    public void Find(Vector3 eye, float time)
    {
        var (car, half, heading) = _leaves.Body;
        (_solids, _dusts) = _leaves.Write(_copies, time, eye.ToNumerics(), car, half, heading);
        if (_solids + _dusts > 0) _bits.SetData(_copies, 0, _solids + _dusts, SetDataOptions.Discard);
    }

    /// <summary>All but the dust, after everything solid and before the outlines. Returns the number of draw calls.</summary>
    public int Draw()
    {
        if (_solids == 0) return 0;
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        return Copies(_solid, 0, _solids);
    }

    public bool HasDust => _dusts > 0;

    /// <summary>After the outlines: it is see-through and writes no depth, so lines behind it would be drawn on top. Returns the number of draw calls.</summary>
    public int DrawDust()
    {
        if (_dusts == 0) return 0;
        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        return Copies(_dust, _solids, _dusts);
    }

    int Copies(EffectPass pass, int from, int count)
    {
        pass.Apply();
        _bind[0] = new VertexBufferBinding(_leaf);
#if VULKAN
        _bind[1] = new VertexBufferBinding(_bits, 0, 1);          // spike of issue 105, as in OwnDraws.Instanced
#else
        _bind[1] = new VertexBufferBinding(_bits, from, 1);
#endif
        _device.SetVertexBuffers(_bind);
        _device.Indices = _index;
#if VULKAN
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, _index.IndexCount / 3, from, count);
#else
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, _index.IndexCount / 3, count);
#endif
        return 1;
    }
}
