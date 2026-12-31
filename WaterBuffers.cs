using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>The tracks and splashes of TireWater on the graphics card: one draw call, and none on a dry road.</summary>
sealed class WaterBuffers : IDisposable
{
    static readonly VertexDeclaration Corner = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0));
    readonly GraphicsDevice _device;
    readonly CarEffects _effects;
    readonly WaterVertex[] _corners;
    readonly DynamicVertexBuffer _buffer;
    readonly IndexBuffer _index;
    readonly EffectPass _pass;
    readonly EffectParameter _color;
    int _count;

    public WaterBuffers(GraphicsDevice device, Effect fx, CarEffects effects)
    {
        (_device, _effects) = (device, effects);
        _corners = new WaterVertex[effects.Water.Most];
        _buffer = new DynamicVertexBuffer(device, Corner, _corners.Length, BufferUsage.WriteOnly);
        var index = new ushort[_corners.Length / 4 * 6];
        for (int i = 0; i < index.Length; i++) index[i] = (ushort)(i / 6 * 4 + (i % 6 < 3 ? i % 6 : i % 6 - 2));
        _index = new IndexBuffer(device, IndexElementSize.SixteenBits, index.Length, BufferUsage.WriteOnly);
        _index.SetData(index);
        (_pass, _color) = (fx.Techniques["Water"].Passes[0], fx.Parameters["WaterColor"]);
    }

    public void Dispose()
    {
        _buffer.Dispose();
        _index.Dispose();
    }

    public System.Numerics.Vector3 Color { set => _color.SetValue(new Vector4(value, 1)); }
    public bool Any => _count > 0;

    /// <summary>For the next picture.</summary>
    public void Find()
    {
        _count = _effects.Water.Write(_corners, _effects.Settings, _effects.Time);
        if (_count > 0) _buffer.SetData(_corners, 0, _count, SetDataOptions.Discard);
    }

    /// <summary>After the outlines. Returns the number of draw calls.</summary>
    public int Draw()
    {
        if (_count == 0) return 0;
        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _pass.Apply();
        _device.SetVertexBuffer(_buffer);
        _device.Indices = _index;
        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _count / 2);
        return 1;
    }
}
