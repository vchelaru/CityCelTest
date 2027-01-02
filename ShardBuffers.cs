using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>The small bits of a crash on the graphics card: one draw call for those that fly and one for those that lie, which are written only when there are others. Nothing at all while there are none.</summary>
sealed class ShardBuffers : IDisposable
{
    readonly GraphicsDevice _device;
    readonly Shards _shards;
    readonly BitCopy[] _copies;
    readonly DynamicVertexBuffer _places, _lying;
    readonly VertexBuffer _cube;
    readonly IndexBuffer _index;
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly EffectPass _pass, _night;
    /// <summary>Lamps light them, too.</summary>
    public bool Night;
    int _count, _shown = -1;

    public ShardBuffers(GraphicsDevice device, Effect fx, Shards shards)
    {
        (_device, _shards, _copies) = (device, shards, new BitCopy[shards.Capacity]);
        _places = new DynamicVertexBuffer(device, LeafBuffers.BitDeclaration, VulkanSpike.Some(_copies.Length), BufferUsage.WriteOnly);
        _lying = new DynamicVertexBuffer(device, LeafBuffers.BitDeclaration, VulkanSpike.Some(shards.MostLying), BufferUsage.WriteOnly);
        _cube = new VertexBuffer(device, LeafBuffers.CornerDeclaration, VulkanSpike.Some(8), BufferUsage.WriteOnly);
        _cube.SetData(Enumerable.Range(0, 8).Select(i => new Vector3(i & 1, i >> 1 & 1, i >> 2) * 2 - Vector3.One).ToArray());
        ushort[] index = [0, 1, 3, 0, 3, 2, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 3, 7, 1, 7, 5];
        _index = new IndexBuffer(device, IndexElementSize.SixteenBits, VulkanSpike.Some(index.Length), BufferUsage.WriteOnly);
        _index.SetData(index);
        (_pass, _night) = (fx.Techniques["Shards"].Passes[0], fx.Techniques["NightShards"].Passes[0]);
    }

    public void Dispose()
    {
        foreach (var r in new GraphicsResource[] { _places, _lying, _cube, _index }) r.Dispose();
    }

    /// <summary>For the next picture. late: seconds that the car in it is behind the last step.</summary>
    public void Find(Vector3 eye, float late)
    {
        _count = _shards.Write(_copies, eye.ToNumerics(), late);
        if (_count > 0) _places.SetData(_copies, 0, _count, SetDataOptions.Discard);
        if (_shown == _shards.Changed) return;
        _shown = _shards.Changed;
        if (_shards.Lying.Length > 0) _lying.SetData(_shards.LyingPlaces, 0, _shards.Lying.Length, SetDataOptions.Discard);
    }

    /// <summary>After everything solid and before the outlines. Returns the number of draw calls.</summary>
    public int Draw()
    {
        int lying = _shards.Lying.Length;
        if (_count + lying == 0) return 0;
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        (Night ? _night : _pass).Apply();
        _bind[0] = new VertexBufferBinding(_cube);
        _device.Indices = _index;
        return Some(_places, _count) + Some(_lying, lying);
    }

    int Some(VertexBuffer places, int count)
    {
        if (count == 0) return 0;
        _bind[1] = new VertexBufferBinding(places, 0, 1);
        _device.SetVertexBuffers(_bind);
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, _index.IndexCount / 3, count);
        return 1;
    }
}
