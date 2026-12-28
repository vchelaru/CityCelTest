using Daylight;
using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// One copy of a model. Place: xyz position, w heading. Paint: palette number + 1 per slot or 0, and w: roll of a wheel, or how far
/// a body tips forward. Lean: left side up. Angles in radians.
/// </summary>
public struct Copy(Vector4 place, Vector4 paint = default, float lean = 0)
{
    public Vector4 Place = place, Paint = paint;
    public float Lean = lean;

    /// <summary>As Turn in Cel.fx.</summary>
    public readonly Matrix Turn => Matrix.CreateRotationX(Lean) * Matrix.CreateRotationY(Paint.W) * Matrix.CreateRotationZ(Place.W);
}

public enum Tinted { City, Clouds, Mountain }

/// <summary>All copies of one model.</summary>
public sealed class Batch
{
    public readonly CelModel Model;
    internal readonly Group[] Groups;
    /// <summary>A simpler model for the far levels of detail and the farthest shadows.</summary>
    public CelModel? Far;
    internal CelModel At(int band) => band >= CelRenderer.FarBand && Far != null ? Far : Model;
    public readonly Copy[] Places;
    public readonly bool CastsShadow;
    public Tinted Tinted;                    // which colors of the day it takes
    public float GlintStrength = .6f;        // of the reflections on glass, 0 to 1. Cars and clouds: 1
    /// <summary>The point of the world that the places count from.</summary>
    public System.Numerics.Vector2 From;
    internal readonly Vector3[] Centers;     // bounding spheres, from the same point
    internal readonly float Radius;
    internal readonly int[] LodEdges = new int[CelRenderer.LineBands.Length], LodTriangles = new int[CelRenderer.LineBands.Length];
    /// <summary>Copies that stand close together, one after the other in Places.</summary>
    internal readonly record struct Group(int Start, int Count, Vector3 Center, float Radius);
    /// <summary>Of a model with sections, of which there is one copy that isn't turned: the triangles to draw. Sections in view that follow each other are one draw.</summary>
    internal readonly List<(int First, int Count)> Runs = new();
    internal readonly int[] ViewStart = new int[CelRenderer.LineBands.Length], ViewCount = new int[CelRenderer.LineBands.Length];
    internal readonly int[] ShadowStart = new int[CelRenderer.CascadeCount], ShadowCount = new int[CelRenderer.CascadeCount];

    public Batch(CelModel model, Vector4[] places, bool castsShadow) : this(model, Array.ConvertAll(places, p => new Copy(p)), castsShadow) { }

    /// <summary>moves: any of them may move, so they keep their order and form no groups.</summary>
    public Batch(CelModel model, Copy[] places, bool castsShadow, bool moves = false)
    {
        const float cell = 100;
        static (int, int) Cell(Copy p) => ((int)MathF.Floor(p.Place.X / cell), (int)MathF.Floor(p.Place.Y / cell));
        moves |= places.Length <= 8;
        if (!moves) places = places.OrderBy(Cell).ToArray();
        (Model, Places, CastsShadow) = (model, places, castsShadow);
        Radius = Vector3.Distance(model.Box.Min, model.Box.Max) / 2;
        Centers = Array.ConvertAll(places, Center);
        var groups = new List<Group>();
        for (int i = 0; !moves && i < places.Length;)
        {
            int n = i;
            var box = new BoundingBox(Centers[i], Centers[i]);
            for (; n < places.Length && Cell(places[n]) == Cell(places[i]); n++) box = BoundingBox.CreateMerged(box, new(Centers[n], Centers[n]));
            groups.Add(new(i, n - i, (box.Min + box.Max) / 2, Vector3.Distance(box.Min, box.Max) / 2 + Radius));
            i = n;
        }
        Groups = groups.ToArray();
    }

    Vector3 Center(Copy p) => Vector3.Transform((Model.Box.Min + Model.Box.Max) / 2, p.Turn) + new Vector3(p.Place.X, p.Place.Y, p.Place.Z);

    /// <summary>Finds the runs in view. shift: from the batch's point to that of the eye. A section that would be smaller than so many pixels is left out.</summary>
    internal void FindRuns(BoundingFrustum view, Vector3 eye, Vector3 shift, float pixelsPerMeter, float smallest)
    {
        Runs.Clear();
        shift += new Vector3(Places[0].Place.X, Places[0].Place.Y, Places[0].Place.Z);
        foreach (ref readonly var p in Model.Sections.AsSpan())
        {
            var center = p.Center + shift;
            if (Vector3.Distance(center, eye) - p.Radius > p.Radius * pixelsPerMeter / smallest || view.Contains(new BoundingSphere(center, p.Radius)) == ContainmentType.Disjoint) continue;
            if (Runs.Count > 0 && Runs[^1] is var (first, count) && first + count == p.First) Runs[^1] = (first, count + p.Count);
            else Runs.Add((p.First, p.Count));
        }
    }

    /// <summary>from: what its place counts from, which is one point for all copies.</summary>
    public void Move(int i, Copy copy, System.Numerics.Vector2 from) => (Places[i], Centers[i], From) = (copy, Center(copy), from);
}

/// <summary>Draws instanced batches: four shadow cascades, solids, sky, then outlines.</summary>
public sealed class CelRenderer : IDisposable
{
    public const int CascadeCount = 4;
    const int ShadowSize = 2048;
    public const float Near = .3f;
    static int Super => Prof.Has("super1") ? 1 : 2;                     // render at twice the size, on top of 4x MSAA: keeps thin road lines whole far away
    const float DepthRange = 1200;
    readonly float[] _splits;                // where each cascade begins and the last one ends, in meters from the eye
    internal static readonly float[] LineBands = { 25, 80, 250, 500, 1000, 1e9f };     // farthest distance of each level of detail
    internal const int FarBand = 3;          // the first with the far models. Beyond it only the outlines get fewer

    readonly GraphicsDevice _device;
    readonly Effect _fx;
    readonly RenderTarget2D _shadow;
    readonly SpriteBatch _sprites;
    RenderTarget2D? _big; readonly Dictionary<(int, bool), RenderTarget2D> _bigs = new();
    readonly DynamicVertexBuffer _instances;
    readonly VertexBuffer _screen;
    readonly Copy[] _places;
    readonly int[] _found;                   // of one batch while culling: copies in view, and their level of detail
    readonly byte[] _band;
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly Vector4[] _cascades = new Vector4[CascadeCount];
    readonly BoundingFrustum _frustum = new(Matrix.Identity);
    Matrix _lightView, _paintedView, _paintedWorld;
    Vector3 _sunNow, _around;                // the shadow maps reach DepthRange / 2 from here
    System.Numerics.Vector2 _origin;         // of the world that the shaders see, and of the view
    readonly Vector4[] _tints = new Vector4[9];                       // light, mid and shade for each kind of Tinted
    readonly Vector3[] _bands = new Vector3[Look.Bands];
    readonly RayStreaks _streaks;
    float _gold;                             // of the light, for the streaks
    readonly EffectPass _solid, _caster, _outline, _sky;
    readonly EffectParameter _viewProjection, _depths, _cascadeClip, _cascadeParam, _eye, _ppm, _half, _scale, _right, _up, _forward;
    readonly EffectParameter _lightParam, _sun, _strength, _shadeAt, _fade, _tintLight, _tintMid, _tintShade, _glint, _glintStrength, _glintFrom, _room, _ink, _leafInk, _skyParam, _disc, _discColor, _discSize;

    static readonly VertexDeclaration PlaceDeclaration = new(
        new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2),
        new VertexElement(32, VertexElementFormat.Single, VertexElementUsage.TextureCoordinate, 3));
    static readonly RasterizerState FrontFaces = new() { CullMode = CullMode.CullClockwiseFace, MultiSampleAntiAlias = true };
    static readonly RasterizerState BothSides = new() { CullMode = CullMode.None, MultiSampleAntiAlias = true };

    /// <summary>Lets the glass show through the reflections on it. Alpha becomes the blend factor, whatever the opacity.</summary>
    static readonly BlendState Solids = new()
    {
        ColorSourceBlend = Blend.SourceAlpha, ColorDestinationBlend = Blend.InverseSourceAlpha,
        AlphaSourceBlend = Blend.BlendFactor, AlphaDestinationBlend = Blend.InverseSourceAlpha,
    };

    public int DrawCalls { get; private set; }
    public int Triangles { get; private set; }

    public CelRenderer(GraphicsDevice device, Effect fx, int maxCopies, float sharp = 13)
    {
        _splits = new[] { Near, sharp, 42, 130, 420 };
        (_device, _fx) = (device, fx);
        _shadow = new RenderTarget2D(device, ShadowSize * CascadeCount, ShadowSize, false, SurfaceFormat.Single, DepthFormat.Depth24);
        _sprites = new SpriteBatch(device);
        _places = new Copy[maxCopies * (1 + CascadeCount)];
        (_found, _band) = (new int[maxCopies], new byte[maxCopies]);
        _instances = new DynamicVertexBuffer(device, PlaceDeclaration, _places.Length, BufferUsage.WriteOnly);
        _screen = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), 4, BufferUsage.WriteOnly);
        _screen.SetData(new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0) });
        _streaks = new RayStreaks(device, fx);
        (_solid, _caster, _outline, _sky) = (Pass("Solid"), Pass("Caster"), Pass("Outline"), Pass("Sky"));
        var p = fx.Parameters;
        (_viewProjection, _cascadeClip, _cascadeParam, _eye, _ppm) = (p["ViewProjection"], p["CascadeClip"], p["Cascades"], p["Eye"], p["PixelsPerMeter"]);
        (_half, _scale, _right, _up, _forward) = (p["HalfViewport"], p["LineScale"], p["RayRight"], p["RayUp"], p["RayForward"]);

        (_lightParam, _sun, _strength, _shadeAt, _fade, _tintLight, _tintMid, _tintShade) = (p["LightView"], p["Sun"], p["SunStrength"], p["ShadeAt"], p["Fade"], p["TintLight"], p["TintMid"], p["TintShade"]);
        (_glint, _ink, _leafInk, _skyParam, _disc, _discColor, _discSize) = (p["Glint"], p["Ink"], p["LeafInk"], p["Sky"], p["SunDisc"], p["SunColor"], p["SunSize"]);
        (_glintStrength, _glintFrom, _room) = (p["GlintStrength"], p["GlintFrom"], p["MarkRoom"]);
        SetTime(14, Look.Painted());
        _room.SetValue(1f);
        _depths = p["Depths"];
        p["Near"].SetValue(Near);
        p["Super"].SetValue((float)Super);
        p["ShadowSize"].SetValue((float)ShadowSize);
        p["ShadowMap"].SetValue(_shadow);

        EffectPass Pass(string name) => fx.Techniques[name].Passes[0];
    }

    public void Dispose()
    {
        _streaks.Dispose();
        foreach (var r in new GraphicsResource?[] { _shadow, _big, _sprites, _instances, _screen }) r?.Dispose();
    }

    public void SetPaints(Vector4[] colors) => _fx.Parameters["Paints"].SetValue(colors);

    /// <summary>xy in meters, z 0..1 over DepthRange along the sunbeams.</summary>
    static Matrix LightSpace(Vector3 sun) => Matrix.CreateLookAt(sun * DepthRange / 2, Vector3.Zero, Vector3.UnitZ) * Matrix.CreateScale(1, 1, -1 / DepthRange);

    void AimLight()
    {
        var there = Matrix.CreateTranslation(-_around);
        _paintedView = there * LightSpace(SunPath.Painted);
        _paintedWorld = Matrix.Invert(_paintedView);
        _lightView = there * LightSpace(_sunNow);
        _lightParam.SetValue(_lightView);
    }

    /// <summary>Puts the sun where it is at an hour, and gives everything the colors of the day.</summary>
    public void SetTime(double hour, Look look)
    {
        Vector3 sun = SunPath.Light(hour), disc = SunPath.Disc(hour);
        _sunNow = sun;
        AimLight();
        _sun.SetValue(sun);
        _strength.SetValue(SunPath.Strength(hour));
        // At 14:00 everything is as it was painted. At other hours flat faces fade, and walls that the sun only grazes are in shade:
        // on those, shadows of every small ledge would creep as the sun moves.
        float away = (float)Math.Min(Math.Abs(hour - 14) * 2, 1);
        _fade.SetValue(.0005f + .04f * away);
        _shadeAt.SetValue(new Vector2(.25f + .13f * away, Math.Min(.25f, sun.Z * .7f)));
        _disc.SetValue(disc);
        _discSize.SetValue(MathF.Cos(MathHelper.ToRadians(MathHelper.Lerp(4.2f, 2.2f, MathHelper.Clamp(disc.Z * 2, 0, 1)))));      // bigger when low
        _discColor.SetValue(look.Sun);
        for (int i = 0; i < _bands.Length; i++) _bands[i] = look.Sky[i];
        _skyParam.SetValue(_bands);
        _glint.SetValue(Look.Apply(look.Shadow, new(164 / 255f, 228 / 255f, 236 / 255f)));
        _ink.SetValue(look.Ink);
        _leafInk.SetValue(Look.Apply(look.Shadow, new(14 / 255f, 72 / 255f, 56 / 255f)));
        (_tints[0], _tints[1], _tints[2]) = (look.Light, look.Mid, look.Shadow);
        _gold = Math.Min(look.Light.W / .55f, 1);
        _tints[3] = _tints[4] = _tints[5] = look.Clouds;
        _tints[6] = _tints[7] = _tints[8] = look.Mountain;
    }

    /// <summary>origin: the point of the world, close by, that view, eye and effects count from.</summary>
    public void Draw(Batch[] batches, in Matrix view, in Matrix projection, Vector3 eye, EffectBuffers? effects = null, System.Numerics.Vector2 origin = default, SunRays? rays = null, float rayStrength = 0)
    {
        DrawCalls = Triangles = 0;
        Prof.Begin();
        if (origin != _origin)
        {
            _around -= new Vector3(origin.X - _origin.X, origin.Y - _origin.Y, 0);
            _origin = origin;
            AimLight();
        }
        _glintFrom.SetValue((float)(((double)origin.X + origin.Y) * .055 % 1));
        var viewProjection = view * projection;
        const float jump = 512;                                       // seldom, because the texels of the shadow maps shift with it
        if (Math.Abs(eye.X - _around.X) > jump * .75f || Math.Abs(eye.Y - _around.Y) > jump * .75f)
        {
            _around = new(MathF.Round(eye.X / jump) * jump, MathF.Round(eye.Y / jump) * jump, 0);
            AimLight();
        }
        FitCascades(view, projection);
        if (Prof.NeedSeen) { Prof.NeedSeen = false; Query(batches, viewProjection, view, projection, eye); FitCascades(view, projection); }
        Cull(batches, viewProjection, eye, projection.M22 * _device.PresentationParameters.BackBufferHeight / 2);

        // ---- shadows: every cascade side by side in one texture
        _device.SetRenderTarget(_shadow);
        _device.Clear(Color.White);
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = BothSides;
        for (int c = 0; c < CascadeCount; c++)
        {
            _device.Viewport = new Viewport(c * ShadowSize, 0, ShadowSize, ShadowSize);
            _cascadeClip.SetValue(new Vector4(_cascades[c].X, _cascades[c].Y, _cascades[c].Z * 2, 0));
            _caster.Apply();
            Prof.Next(1 + c);
            foreach (var b in batches)
                if (b.CastsShadow && b.ShadowCount[c] > 0)
                {
                    var model = c == CascadeCount - 1 && b.Far != null ? b.Far : b.Model;
                    _now = model.Name; Instanced(model.Solid, model.SolidIndex, model.TrianglesFrom(_cascades[c].W), b.ShadowStart[c], b.ShadowCount[c]);        // nothing smaller than a texel
                }
        }

        // ---- the scene
        Prof.Next(5);
        int w = _device.PresentationParameters.BackBufferWidth, h = _device.PresentationParameters.BackBufferHeight;
        var key = (Super, Prof.Has("msaa0"));
        if (!_bigs.TryGetValue(key, out _big)) _bigs[key] = _big = new RenderTarget2D(_device, w * Super, h * Super, false, SurfaceFormat.Color, DepthFormat.Depth24, key.Item2 ? 0 : 4, RenderTargetUsage.DiscardContents);
        _device.SetRenderTarget(_big);
        var vp = _device.Viewport;
        _device.Clear(Color.Black);
        var turn = view;
        turn.Translation = Vector3.Zero;
        _viewProjection.SetValue(turn * projection);
        _depths.SetValue(new Vector2(-projection.M33, projection.M43));
        _cascadeParam.SetValue(_cascades);
        _eye.SetValue(eye);
        _ppm.SetValue(projection.M22 * vp.Height / 2);
        _half.SetValue(new Vector2(vp.Width, vp.Height) / 2);
        _scale.SetValue(vp.Height / 720f);
        _right.SetValue(new Vector3(view.M11, view.M21, view.M31) / projection.M11);
        _up.SetValue(new Vector3(view.M12, view.M22, view.M32) / projection.M22);
        _forward.SetValue(new Vector3(-view.M13, -view.M23, -view.M33));

        _device.RasterizerState = FrontFaces;
        effects?.Prepare();
        _device.BlendState = Prof.Has("noblend") ? BlendState.Opaque : Solids;
        _device.BlendFactor = new Color(Vector4.One * _room.GetValueSingle());
        int tinted = -1;
        float strength = -1;
        foreach (var b in batches)
        {
            int t = (int)b.Tinted * 3;
            if (t != tinted || b.GlintStrength != strength)
            {
                (tinted, strength) = (t, b.GlintStrength);
                _tintLight.SetValue(_tints[t]);
                _tintMid.SetValue(_tints[t + 1]);
                _tintShade.SetValue(_tints[t + 2]);
                _glintStrength.SetValue(strength);
                _solid.Apply();
            }
            for (int k = 0; k < LineBands.Length;)
            {
                int n = 0, first = k;
                for (; k < LineBands.Length && b.At(k) == b.At(first) && b.LodTriangles[k] == b.LodTriangles[first]; k++) n += b.ViewCount[k];
                _now = b.At(first).Name;
                if (b.Model.Sections.Length == 0 || n == 0) Instanced(b.At(first).Solid, b.At(first).SolidIndex, b.LodTriangles[first], b.ViewStart[first], n);
                else foreach (var (from, count) in b.Runs) Instanced(b.Model.Solid, b.Model.SolidIndex, count, b.ViewStart[first], 1, from);
            }
        }

        _device.RasterizerState = BothSides;
        _device.BlendState = BlendState.Opaque;
        Prof.Next(6);
        DrawCalls += effects?.DrawMarks() ?? 0;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _sky.Apply();
        _device.SetVertexBuffer(_screen);
        _device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
        DrawCalls++;

        // puffs are solid and hide the lines behind them, so they come before them
        _tintLight.SetValue(_tints[0]);
        _tintShade.SetValue(_tints[2]);
        DrawCalls += effects?.DrawPuffs(eye, _frustum, origin) ?? 0;

        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _outline.Apply();
        Prof.Next(7);
        foreach (var b in batches)
            for (int k = 0; k < LineBands.Length;)
            {
                int n = 0, first = k;
                for (; k < LineBands.Length && b.At(k) == b.At(first) && b.LodEdges[k] == b.LodEdges[first]; k++) n += b.ViewCount[k];
                if (b.At(first) is { Lines: not null } model) { _now = model.Name; Instanced(model.Lines, model.LineIndex!, b.LodEdges[first] * 2, b.ViewStart[first], n); }
            }

        if (rays != null && rayStrength > 0) DrawCalls += _streaks.Draw(rays, rayStrength, _gold);

        // ---- shrink to the window
        Prof.Next(8);
        _device.SetRenderTarget(null);
        _sprites.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
        _sprites.Draw(_big, new Rectangle(0, 0, w, h), Color.White);
        _sprites.End();
        DrawCalls++;
    }

    /// TEMPORARY: which copies have a pixel in view
    void Query(Batch[] batches, Matrix viewProjection, Matrix view, Matrix projection, Vector3 eye)
    {
        Prof.Seen = null;
        Cull(batches, viewProjection, eye, projection.M22 * _device.PresentationParameters.BackBufferHeight / 2);
        var rt = _q ??= new RenderTarget2D(_device, 2560, 1440, false, SurfaceFormat.Color, DepthFormat.Depth24);
        _device.SetRenderTarget(rt);
        _device.Clear(Color.Black);
        var turn = view; turn.Translation = Vector3.Zero;
        _viewProjection.SetValue(turn * projection); _depths.SetValue(new Vector2(-projection.M33, projection.M43)); _eye.SetValue(eye);
        _device.DepthStencilState = DepthStencilState.Default; _device.RasterizerState = FrontFaces; _device.BlendState = BlendState.Opaque;
        _solid.Apply();
        foreach (var b in batches) for (int k = 0; k < LineBands.Length; k++) if (b.At(k).Solid != null) Instanced(b.At(k).Solid, b.At(k).SolidIndex, b.LodTriangles[k], b.ViewStart[k], b.ViewCount[k]);
        var seen = new HashSet<(Batch, int)>();
        var asked = new List<(OcclusionQuery Q, Batch B, int I)>();
        var shiftless = new Dictionary<Vector4, int>();
        foreach (var b in batches)
        {
            if (b.Places.Length < 1) continue;
            shiftless.Clear();
            var shift = new Vector4(b.From.X - _origin.X, b.From.Y - _origin.Y, 0, 0);
            for (int i = 0; i < b.Places.Length; i++) shiftless[b.Places[i].Place + shift] = i;
            for (int k = 0; k < LineBands.Length; k++)
                for (int n = 0; n < b.ViewCount[k]; n++)
                {
                    int i = shiftless[_places[b.ViewStart[k] + n].Place];
                    if (b.At(k).Solid == null) { seen.Add((b, i)); continue; }
                    var q = _pool.Count > asked.Count ? _pool[asked.Count] : null;
                    if (q == null) _pool.Add(q = new OcclusionQuery(_device));
                    q.Begin(); Instanced(b.At(k).Solid, b.At(k).SolidIndex, b.LodTriangles[k], b.ViewStart[k] + n, 1); q.End();
                    asked.Add((q, b, i));
                }
        }
        foreach (var (q, b, i) in asked) { while (!q.IsComplete) { } if (q.PixelCount > 0) seen.Add((b, i)); }
        Prof.Seen = seen; Prof.Asked = asked.Count;
    }
    RenderTarget2D? _q; readonly List<OcclusionQuery> _pool = new();

    static string _now = "";
    void Instanced(VertexBuffer vertices, IndexBuffer indices, int triangles, int start, int count, int from = 0)
    {
        if (count == 0 || triangles == 0) return;
        if (Prof.Skip(_now)) return;
        Prof.Draw(_now, triangles * count);
        _bind[0] = new VertexBufferBinding(vertices);
        _bind[1] = new VertexBufferBinding(_instances, start, 1);
        _device.SetVertexBuffers(_bind);
        _device.Indices = indices;
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, from * 3, triangles, count);
        DrawCalls++;
        Triangles += triangles * count;
    }

    /// <summary>Each cascade is a square around a sphere, so its size never changes, and moves in whole texels, so edges don't crawl.</summary>
    void FitCascades(in Matrix view, in Matrix projection)
    {
        var world = Matrix.Invert(view);
        float tx = 1 / projection.M11, ty = 1 / projection.M22, k = tx * tx + ty * ty;
        for (int c = 0; c < CascadeCount; c++)
        {
            float n = _splits[c], f = _splits[c + 1];
            float mid = Math.Min((n + f) * (1 + k) / 2, f);          // center of the smallest sphere around the slice
            float radius = MathF.Sqrt(Math.Max((f - mid) * (f - mid) + f * f * k, (mid - n) * (mid - n) + n * n * k));
            float width = MathF.Ceiling(radius * 2 * 1.04f * 16) / 16, texel = width / ShadowSize;
            var middle = Vector3.Transform(new Vector3(0, 0, -mid), world);
            // The texels turn with the sun around a fixed point close by, so between two steps of the sun they hardly shift.
            // That point sits where a corner between texels is at 14:00.
            float far = texel * 512;
            var pin = Vector3.Transform(middle, _paintedView);
            pin = new Vector3(MathF.Floor(pin.X / far) * far, MathF.Floor(pin.Y / far) * far, MathF.Floor(pin.Z * 64) / 64);
            var center = Vector3.Transform(middle, _lightView);
            var from = _lightView == _paintedView ? pin : Vector3.Transform(Vector3.Transform(pin, _paintedWorld), _lightView);
            _cascades[c] = new Vector4(from.X + MathF.Floor((center.X - from.X) / texel) * texel, from.Y + MathF.Floor((center.Y - from.Y) / texel) * texel, 1 / width, texel);
        }
    }

    /// <summary>
    /// Picks the copies to draw. What would be smaller than a few pixels is left out, and of far copies the features smaller than one.
    /// </summary>
    void Cull(Batch[] batches, in Matrix viewProjection, Vector3 eye, float pixelsPerMeter)
    {
        const float smallest = 2.5f;                                    // pixels from the middle of a copy to its edge
        _frustum.Matrix = viewProjection;
        int at = 0;
        Span<int> count = stackalloc int[LineBands.Length];
        foreach (var b in batches)
        {
            float last = b.Radius * pixelsPerMeter / smallest;
            var shift = new Vector3(b.From.X - _origin.X, b.From.Y - _origin.Y, 0);     // from the batch's point to the renderer's
            // ---- the view: which copies, and in which band
            int groups = Math.Max(b.Groups.Length, 1), found = 0;
            count.Clear();
            for (int g = 0; g < groups; g++)
            {
                int from = 0, to = b.Places.Length;
                if (b.Groups.Length > 0)
                {
                    ref readonly var group = ref b.Groups[g];
                    var center = group.Center + shift;
                    if (Vector3.Distance(center, eye) - group.Radius > last || _frustum.Contains(new BoundingSphere(center, group.Radius)) == ContainmentType.Disjoint) continue;
                    (from, to) = (group.Start, group.Start + group.Count);
                }
                for (int i = from; i < to; i++)
                {
                    var center = b.Centers[i] + shift;
                    float d = Math.Max(Vector3.Distance(center, eye) - b.Radius, 0);
                    if (d > Prof.FarView || Prof.Has("occ") && Prof.Seen != null && !Prof.Seen.Contains((b, i))) continue;
                    if (d > last || _frustum.Contains(new BoundingSphere(center, b.Radius)) == ContainmentType.Disjoint) continue;
                    int k = 0;
                    while (d >= LineBands[k]) k++;
                    (_found[found], _band[found++]) = (i, (byte)k);
                    count[k]++;
                }
            }
            Copy Shifted(Copy c) => new(c.Place + new Vector4(shift, 0), c.Paint, c.Lean);
            float near = 0;
            for (int k = 0; k < LineBands.Length; k++)
            {
                b.ViewStart[k] = at;
                b.ViewCount[k] = count[k];
                at += count[k];
                b.LodEdges[k] = b.At(k).EdgesFrom(5 * near / pixelsPerMeter);      // the shader has fully faded features under 5 pixels
                b.LodTriangles[k] = k > FarBand ? b.LodTriangles[FarBand] : b.At(k).TrianglesFrom(near / pixelsPerMeter);
                near = LineBands[k];
                count[k] = b.ViewStart[k];
            }
            for (int n = 0; n < found; n++) _places[count[_band[n]]++] = Shifted(b.Places[_found[n]]);

            if (b.Model.Sections.Length > 0 && found > 0) b.FindRuns(_frustum, eye, shift, pixelsPerMeter, smallest);
            if (!b.CastsShadow) continue;
            for (int c = 0; c < CascadeCount; c++)
            {
                b.ShadowStart[c] = at;
                float half = .5f / _cascades[c].Z, reach = half + b.Radius;
                for (int g = 0; g < groups; g++)
                {
                    int from = 0, to = b.Places.Length;
                    if (b.Groups.Length > 0)
                    {
                        ref readonly var group = ref b.Groups[g];
                        if (!Reaches(group.Center + shift, half + group.Radius)) continue;
                        (from, to) = (group.Start, group.Start + group.Count);
                    }
                    for (int i = from; i < to; i++)
                        if (Reaches(b.Centers[i] + shift, reach)) _places[at++] = Shifted(b.Places[i]);
                }
                b.ShadowCount[c] = at - b.ShadowStart[c];

                bool Reaches(Vector3 center, float far)
                {
                    var p = Vector3.Transform(center, _lightView);
                    return Math.Abs(p.X - _cascades[c].X) < far && Math.Abs(p.Y - _cascades[c].Y) < far;
                }
            }
        }
        Prof.Culled();
        _instances.SetData(_places, 0, at, SetDataOptions.Discard);
        Prof.Uploaded(at);
    }
}
