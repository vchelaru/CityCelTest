using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>The tracks and sheets of TireWater on the graphics card: one draw call and one pass over the screen for the tracks, one draw call for the sheets, and none without rain.</summary>
sealed class WaterBuffers : IDisposable
{
    internal static readonly VertexDeclaration Corner = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 0));
    // As tire marks: tracks first go into the picture's alpha, which is 1 before. Only the strongest counts there, so where some lie on each other it looks like one. Then the picture takes their color.
    static readonly BlendState Strongest = new()
    {
        ColorWriteChannels = ColorWriteChannels.Alpha, AlphaBlendFunction = BlendFunction.Min, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.One,
        ColorBlendFunction = BlendFunction.Min, ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.One,
    };
    static readonly BlendState Over = new()
    {
        ColorSourceBlend = Blend.InverseDestinationAlpha, ColorDestinationBlend = Blend.DestinationAlpha, AlphaSourceBlend = Blend.One, AlphaDestinationBlend = Blend.Zero,
    };
    readonly GraphicsDevice _device;
    readonly CarEffects _effects;
    readonly WaterVertex[] _corners;
    readonly DynamicVertexBuffer _buffer;
    readonly IndexBuffer _index;
    readonly EffectPass _track, _over, _splash;
    readonly EffectParameter _color;
    int _count, _tracks;

    public WaterBuffers(GraphicsDevice device, Effect fx, CarEffects effects)
    {
        (_device, _effects) = (device, effects);
        _corners = new WaterVertex[effects.Water.Most];
        _buffer = new DynamicVertexBuffer(device, Corner, VulkanSpike.Some(_corners.Length), BufferUsage.WriteOnly);
        var index = new ushort[_corners.Length / 4 * 6];
        for (int i = 0; i < index.Length; i++) index[i] = (ushort)(i / 6 * 4 + (i % 6 < 3 ? i % 6 : i % 6 - 2));
        _index = new IndexBuffer(device, IndexElementSize.SixteenBits, VulkanSpike.Some(index.Length), BufferUsage.WriteOnly);
        _index.SetData(index);
        (_track, _over, _splash) = (fx.Techniques["WaterTrack"].Passes[0], fx.Techniques["WaterOver"].Passes[0], fx.Techniques["Splash"].Passes[0]);
        _color = fx.Parameters["WaterColor"];
    }

    public void Dispose()
    {
        _buffer.Dispose();
        _index.Dispose();
    }

    public System.Numerics.Vector3 Color { set => _color.SetValue(new Vector4(value, 1)); }
    /// <summary>Seconds that the picture of the car is behind the last step: the sheets stay with its wheels.</summary>
    public float Late;
    /// <summary>Is there a sheet?</summary>
    public bool Any => _count > _tracks;

    /// <summary>For the next picture.</summary>
    public void Find()
    {
        _count = _effects.Water.Write(_corners, _effects.Settings, _effects.Time, out _tracks, Late);
        if (_count > 0) _buffer.SetData(_corners, 0, _count, SetDataOptions.Discard);
    }

    /// <summary>After the tire marks. screen: a strip over all of it. Returns the number of draw calls.</summary>
    public int DrawTracks(VertexBuffer screen)
    {
        if (_tracks == 0) return 0;
        _device.BlendState = Strongest;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        Quads(_track, 0, _tracks);
        _device.BlendState = Over;
        _device.DepthStencilState = DepthStencilState.None;
        _over.Apply();
        _device.SetVertexBuffer(screen);
        _device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
        _device.BlendState = BlendState.Opaque;
        return 2;
    }

    void Quads(EffectPass pass, int from, int corners)
    {
        pass.Apply();
        _device.SetVertexBuffer(_buffer);
        _device.Indices = _index;
        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, from / 4 * 6, corners / 2);
    }

    /// <summary>The sheets, after the outlines. Returns the number of draw calls.</summary>
    public int Draw()
    {
        if (!Any) return 0;
        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        Quads(_splash, _tracks, _count - _tracks);
        return 1;
    }
}
