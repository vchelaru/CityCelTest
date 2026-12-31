using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// The driver of the graphics card compiles a shader when something is drawn with it for the first time. That took up to 290 ms, in the middle of a drive: the first crash
/// was the first time that something was drawn with "Shards". So each technique that a drive begins without is drawn once while the city loads.
/// The driver keeps what it compiled for the next start, until Cel.fx changes.
/// </summary>
static class FirstDraws
{
    /// <summary>Draws a triangle without any size with each of these techniques, into a small picture of the same kind as the one of the city. Gives the name after each.</summary>
    public static IEnumerable<string> Ahead(GraphicsDevice device, Effect fx, IEnumerable<string> techniques)
    {
        using var picture = new RenderTarget2D(device, 16, 16, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 4, RenderTargetUsage.DiscardContents);
        using var corners = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), 3, BufferUsage.WriteOnly);
        corners.SetData(new Vector3[3]);
        foreach (string name in techniques)
        {
            device.SetRenderTarget(picture);
            (device.BlendState, device.DepthStencilState, device.RasterizerState) = (BlendState.Opaque, DepthStencilState.Default, RasterizerState.CullNone);
            fx.Techniques[name].Passes[0].Apply();
            device.SetVertexBuffer(corners);
            device.DrawPrimitives(PrimitiveType.TriangleList, 0, 1);
            device.SetRenderTarget(null);                                // a frame may be drawn before the next one
            yield return name;
        }
    }
}
