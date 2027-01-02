using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// The driver of the graphics card compiles a shader when something is drawn with it for the first time: up to 0.2 s by day, 0.5 s for the ground in hail or at night. The first crash
/// was the first time that something was drawn with "Shards", so the picture stopped. Here each technique of Cel.fx is drawn once while the city loads, as far as possible while the game waits for the
/// city anyway. The driver keeps what it compiled for the next start, until Cel.fx changes.
/// </summary>
static class FirstDraws
{
    enum Into { Picture, ShadowMap, CloudShade, LampLight, HeadlightShade }

    /// <summary>What is drawn alike. The driver compiles again for vertices of another kind, so they are the same as in the drive.</summary>
    sealed record Alike(Into Into, BlendState Blend, VertexDeclaration[] Vertices, params string[] Techniques);

    static readonly VertexDeclaration[] Solids = [SolidVertex.Declaration, CelRenderer.PlaceDeclaration], Screen = [LeafBuffers.CornerDeclaration], Bits = [LeafBuffers.CornerDeclaration, LeafBuffers.BitDeclaration],
        Puffs = [LeafBuffers.CornerDeclaration, EffectBuffers.PuffDeclaration], Lights = [LightVertex.Declaration], Clouds = [CityCelTest.Clouds.CornerLook, CityCelTest.Clouds.PlaceLook], Boxes = [FarBoxes.CornerLook, FarBoxes.BoxLook],
        Drops = [LeafBuffers.CornerDeclaration, RainBuffers.LineLook], Water = [WaterBuffers.Corner];

    /// <summary>By day, in the order in which a drive may need them. All together take 0.6 s when the driver has none of them yet.</summary>
    static readonly Alike[] ByDay =
    [
        new(Into.Picture, BlendState.Opaque, Bits, "Shards", "Bits"),
        new(Into.Picture, BlendState.AlphaBlend, Bits, "Dust"),
        new(Into.ShadowMap, BlendState.Opaque, Solids, "Caster"),
        new(Into.Picture, BlendState.Opaque, Solids, "Solid", "Ground", "Fade"),
        new(Into.Picture, BlendState.AlphaBlend, Solids, "Glass"),
        new(Into.Picture, BlendState.AlphaBlend, [LineVertex.Declaration, CelRenderer.PlaceDeclaration], "Outline"),
        new(Into.Picture, BlendState.Opaque, Boxes, "Boxes"),
        new(Into.Picture, BlendState.Opaque, Puffs, "PuffInk", "PuffFill"),
        new(Into.ShadowMap, BlendState.Opaque, Puffs, "SmokeCaster"),
        new(Into.Picture, BlendState.Opaque, [EffectBuffers.MarkDeclaration], "Mark"),
        new(Into.Picture, BlendState.Opaque, Screen, "Darken", "Sky", "Larger"),
        new(Into.Picture, BlendState.AlphaBlend, Screen, "Streak", "CloudCover", "CloudMistLayer"),
        new(Into.Picture, BlendState.AlphaBlend, [SpotCircles.Declaration], "Spot"),
        new(Into.Picture, BlendState.Opaque, Clouds, "Cloud", "CloudLine"),
        new(Into.CloudShade, BlendState.Opaque, [LeafBuffers.CornerDeclaration, CityCelTest.Clouds.PlaceLook], "CloudShade"),
        new(Into.CloudShade, BlendState.Opaque, Screen, "CloudCoverShade"),
        new(Into.Picture, BlendState.NonPremultiplied, Clouds, "CloudNear", "CloudLineNear"),
        new(Into.Picture, BlendState.NonPremultiplied, Drops, "Rain", "Hail"),
        new(Into.Picture, BlendState.AlphaBlend, Water, "WaterTrack", "Splash"),
        new(Into.Picture, BlendState.AlphaBlend, Screen, "WaterOver"),
        new(Into.Picture, BlendState.Opaque, [VertexPositionColor.VertexDeclaration], "Bolt"),
    ];

    /// <summary>The ground in hail, and the night: 0.3 to 0.5 s for each of the large ones, 2 to 3 s together. No start waits for these.</summary>
    static readonly Alike[] ByNight =
    [
        new(Into.Picture, BlendState.Opaque, Solids, "HailGround", "Night", "NightGround", "NightFade"),
        new(Into.Picture, BlendState.Opaque, Bits, "NightShards"),
        new(Into.Picture, BlendState.Opaque, Boxes, "NightBoxes"),
        new(Into.Picture, BlendState.Opaque, Screen, "NightSky"),
        new(Into.Picture, BlendState.AlphaBlend, Lights, "Stars", "Dots"),
        new(Into.Picture, BlendState.AlphaBlend, [LeafBuffers.CornerDeclaration, FarPoint.Declaration], "FarDots"),
        new(Into.LampLight, BlendState.AlphaBlend, Lights, "Pool"),
        new(Into.HeadlightShade, BlendState.Opaque, Lights, "Column"),
        new(Into.Picture, BlendState.Opaque, Solids, "NightHailGround"),
    ];

    /// <summary>What a drive in a browser needs in its first minute, but not in its first pictures: 0.6 s, and the picture stopped for each. The others wait there for when they are needed.</summary>
    static readonly string[] Soon = ["Bits", "PuffInk", "PuffFill", "Mark", "Darken"];

    /// <summary>The nights without one of their parts are only there for --night-bench.</summary>
    internal static readonly string[] Not = ["NightNoWindows", "NightNoPools", "NightNoBeam", "NightMoon"];
    internal static IEnumerable<string> Techniques => ByDay.Concat(ByNight).SelectMany(a => a.Techniques);

    /// <summary>Draws a triangle without any size with each technique, into a small picture of the same kind as in the drive. Gives the name after each. soon: only those of Soon.</summary>
    public static IEnumerable<string> Ahead(GraphicsDevice device, Effect fx, bool night, bool soon = false)
    {
        var pictures = new Dictionary<Into, RenderTarget2D>();
        var corners = new Dictionary<VertexDeclaration, VertexBuffer>();
        using var index = new IndexBuffer(device, IndexElementSize.SixteenBits, VulkanSpike.Some(3), BufferUsage.WriteOnly);
        index.SetData(new ushort[3]);
        try
        {
            foreach (var a in night ? ByNight : ByDay)
                foreach (string name in a.Techniques.Where(t => !soon || Soon.Contains(t)))
                {
                    if (!pictures.TryGetValue(a.Into, out var picture)) pictures[a.Into] = picture = Picture(device, a.Into);
                    device.SetRenderTarget(picture);
                    (device.BlendState, device.DepthStencilState, device.RasterizerState) = (a.Blend, picture.DepthStencilFormat == DepthFormat.None ? DepthStencilState.None : DepthStencilState.Default, RasterizerState.CullNone);
                    fx.Techniques[name].Passes[0].Apply();
                    device.SetVertexBuffers(a.Vertices.Select((v, i) => new VertexBufferBinding(Corners(v), 0, i)).ToArray());
                    device.Indices = index;
                    if (a.Vertices.Length > 1) device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, 1, 1);
                    else device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, 1);
                    device.SetVertexBuffer(null);
                    device.Indices = null;
                    device.SetRenderTarget(null);                            // a frame may be drawn before the next one
                    yield return name;
                }
        }
        finally { foreach (var r in pictures.Values.Concat<GraphicsResource>(corners.Values)) r.Dispose(); }

        VertexBuffer Corners(VertexDeclaration look)
        {
            if (corners.TryGetValue(look, out var made)) return made;
            made = corners[look] = new(device, look, 3, BufferUsage.WriteOnly);
            made.SetData(new byte[3 * look.VertexStride]);
            return made;
        }
    }

    static RenderTarget2D Picture(GraphicsDevice device, Into into)
    {
        var (format, depth, samples) = into switch
        {
            Into.Picture => (SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 4),
            Into.ShadowMap => (SurfaceFormat.Single, DepthFormat.Depth24, 0),
            Into.CloudShade => (SurfaceFormat.Color, DepthFormat.None, 0),
            Into.LampLight => (SurfaceFormat.HalfVector4, DepthFormat.None, 0),
            _ => (SurfaceFormat.Single, DepthFormat.None, 0),
        };
        return new(device, 16, 16, false, format, depth, samples, RenderTargetUsage.DiscardContents);
    }
}
