using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>Draws the streaks of SunRays: on the sky, and stronger on what stands in front of it, where they are harder to see. Two draw calls.</summary>
public sealed class RayStreaks : IDisposable
{
    const float OnSky = .80f, OnThings = 1;
    static readonly DepthStencilState Sky = new() { DepthBufferWriteEnable = false, DepthBufferFunction = CompareFunction.LessEqual };
    static readonly DepthStencilState Things = new() { DepthBufferWriteEnable = false, DepthBufferFunction = CompareFunction.Greater };

    readonly GraphicsDevice _device;
    readonly VertexBuffer _quads;
    readonly EffectPass _pass;
    readonly EffectParameter _from, _shape, _color;
    readonly Vector4[] _froms = new Vector4[SunRays.Most], _shapes = new Vector4[SunRays.Most];

    public RayStreaks(GraphicsDevice device, Effect fx)
    {
        _device = device;
        _pass = fx.Techniques["Streak"].Passes[0];
        (_from, _shape, _color) = (fx.Parameters["StreakFrom"], fx.Parameters["StreakShape"], fx.Parameters["StreakColor"]);
        var corners = new List<Vector3>();
        for (int i = 0; i < SunRays.Most; i++)
            foreach (var (x, y) in new[] { (0, -1), (0, 1), (1, -1), (1, -1), (0, 1), (1, 1) }) corners.Add(new(x, y, i));
        _quads = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), corners.Count, BufferUsage.WriteOnly);
        _quads.SetData(corners.ToArray());
    }

    public void Dispose() => _quads.Dispose();

    /// <summary>Last of all in the scene. strength: 0 draws nothing. gold: 0 by day, 1 at a low sun. Returns the number of draw calls.</summary>
    public int Draw(SunRays rays, float strength, float gold)
    {
        float most = 0;
        for (int i = 0; i < SunRays.Most; i++)
        {
            ref readonly var r = ref rays.Rays[i];
            _froms[i] = new(r.Begins.X, r.Begins.Y, r.Along.X, r.Along.Y);
            _shapes[i] = new(r.Inside ? -r.Length : r.Length, r.Wide, r.Widens, r.Bright * r.Wing);          // the sign: side of the soft edge
            most = Math.Max(most, r.Bright);
        }
        if (most * strength < .004f) return 0;
        _from.SetValue(_froms);
        _shape.SetValue(_shapes);
        var color = Vector3.Lerp(new(.55f, .95f, 1), new(1, .95f, .66f), gold);
        _device.BlendState = BlendState.AlphaBlend;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.SetVertexBuffer(_quads);
        Pass(Sky, OnSky);
        Pass(Things, OnThings);
        return 2;

        void Pass(DepthStencilState on, float share)
        {
            _device.DepthStencilState = on;
            _color.SetValue(new Vector4(color, strength * share));
            _pass.Apply();
            _device.DrawPrimitives(PrimitiveType.TriangleList, 0, SunRays.Most * 2);
        }
    }
}
