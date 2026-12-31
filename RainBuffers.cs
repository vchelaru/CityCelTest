using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>The drops and splashes of Rain on the graphics card: one draw call.</summary>
public sealed class RainBuffers : IDisposable
{
    static readonly VertexDeclaration LineLook = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2));
    static readonly RasterizerState Faces = new() { CullMode = CullMode.None, MultiSampleAntiAlias = true, DepthClipEnable = OperatingSystem.IsBrowser() };      // drops may be closer than the first surface
    readonly GraphicsDevice _device;
    readonly VertexBuffer _quad;
    readonly IndexBuffer _index;
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly EffectPass _pass;
    readonly EffectParameter _color;
    DynamicVertexBuffer? _places;
    RainLine[] _lines = [];
    int _count;

    public RainBuffers(GraphicsDevice device, Effect fx)
    {
        _device = device;
        (_pass, _color) = (fx.Techniques["Rain"].Passes[0], fx.Parameters["RainColor"]);
        _quad = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), 4, BufferUsage.WriteOnly);
        _quad.SetData(new[] { new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0) });
        _index = new IndexBuffer(device, IndexElementSize.SixteenBits, 6, BufferUsage.WriteOnly);
        _index.SetData(new ushort[] { 0, 1, 2, 2, 1, 3 });
    }

    public void Dispose()
    {
        _quad.Dispose();
        _index.Dispose();
        _places?.Dispose();
    }

    /// <summary>For the next picture. As Rain.Write, and Rain.OnCar with skin and body. color: of the drops in the light of now.</summary>
    public void Take(Rain rain, RainPlan plan, Vector3 eye, Vector3 ahead, System.Numerics.Vector2 origin, RainRoofs roofs, DryBox car, float late, System.Numerics.Vector3 color, System.Numerics.Vector3 rides, RainSkin? skin, System.Numerics.Matrix4x4 body)
    {
        if (_lines.Length != Rain.Most(plan))
        {
            _places?.Dispose();
            _lines = new RainLine[Rain.Most(plan)];
            _places = _lines.Length == 0 ? null : new DynamicVertexBuffer(_device, LineLook, _lines.Length, BufferUsage.WriteOnly);
        }
        _count = rain.Write(_lines, plan, eye.ToNumerics(), ahead.ToNumerics(), origin, roofs, car, late, rides);
        if (skin != null) _count += rain.OnCar(_lines.AsSpan(_count), plan, eye.ToNumerics(), skin, body, roofs, late);
        if (_count == 0) return;
        _places!.SetData(_lines, 0, _count, SetDataOptions.Discard);
        _color.SetValue(new Vector4(color, 1));
    }

    /// <summary>After everything that is solid, and its lines. Returns the number of draw calls.</summary>
    public int Draw()
    {
        if (_count == 0) return 0;
        _device.BlendState = BlendState.NonPremultiplied;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _device.RasterizerState = Faces;
        _pass.Apply();
        _bind[0] = new VertexBufferBinding(_quad);
        _bind[1] = new VertexBufferBinding(_places, 0, 1);
        _device.SetVertexBuffers(_bind);
        _device.Indices = _index;
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, 2, _count);
        return 1;
    }
}
