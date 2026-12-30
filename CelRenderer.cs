using System.Diagnostics.CodeAnalysis;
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

    /// <summary>The Paint of a tree on a slope: how much higher the ground is a meter to the east, and to the north. sizes: see LandTrees.Sizes. far: it counts as so many times farther away. See Stand in Cel.fx.</summary>
    public static Vector4 Leaning(float east, float north, int sizes = 0, float far = 1) => new(-far, east, north, sizes);
    /// <summary>In place of east: it floats, and moves with the water, see Afloat in Cel.fx.</summary>
    public const float Floats = 16;
    readonly bool Leans => Paint.X < -.5f && Paint.Y != Floats && (Paint.Y != 0 || Paint.Z != 0);

    /// <summary>The same copy, counted from another point.</summary>
    public readonly Copy By(Vector3 shift) => new(Place + new Vector4(shift, 0), Paint, Lean);

    /// <summary>One that is turned in any way.</summary>
    public static Copy Turned(System.Numerics.Vector3 at, System.Numerics.Quaternion turn, float paint)
    {
        System.Numerics.Vector3 x = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, turn), y = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, turn), z = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, turn);
        // straight up or down, its heading and its lean are the same thing
        var (heading, lean) = MathF.Abs(x.Z) < .9999f ? (MathF.Atan2(x.Y, x.X), MathF.Atan2(y.Z, z.Z)) : (MathF.Atan2(-y.X, y.Y), 0);
        return new(new Vector4(at.X, at.Y, at.Z, heading), new Vector4(paint, 0, 0, MathF.Asin(Math.Clamp(-x.Z, -1, 1))), lean);
    }

    /// <summary>As Stand in Cel.fx.</summary>
    public readonly Matrix Turn
    {
        get
        {
            var turn = Matrix.CreateRotationX(Paint.X < -.5f ? 0 : Lean) * Matrix.CreateRotationY(Paint.X < -.5f ? 0 : Paint.W) * Matrix.CreateRotationZ(Place.W);
            return Leans ? turn * new Matrix(1, 0, Paint.Y, 0, 0, 1, Paint.Z, 0, 0, 0, 1, 0, 0, 0, 0, 1) : turn;
        }
    }
    internal readonly Matrix Back => Leans ? Matrix.Invert(Turn) : Matrix.Transpose(Turn);
}

/// <summary>Lamp: none of them, it shines by itself.</summary>
public enum Tinted { City, Clouds, Mountain, Lamp }

/// <summary>All copies of one model.</summary>
public sealed class Batch
{
    public CelModel Model { get; private set; }
    internal readonly Group[] Groups;
    internal readonly Block[] Blocks;
    /// <summary>A simpler model for the far levels of detail and the farthest shadows.</summary>
    public CelModel? Far;
    /// <summary>A still simpler one, after the first of the levels with Far, and for the last shadow map.</summary>
    public CelModel? Farthest;
    /// <summary>Its copies are trees: each changes its model at a distance of its own, so that no border runs over a hill, and has Copy.Leaning.</summary>
    public readonly bool Trees;
    /// <summary>Small things among the trees: after Far they are gone, as softly as a tree changes.</summary>
    public bool Small;
    /// <summary>For the woods far away, see LandWoods: the share of all trees that its copies are. They are one group, and those that are drawn first come first. 0: another batch.</summary>
    public float Full;
    /// <summary>The square has its own trees now: these go one by one, in about 1.5 seconds, so that nobody sees all of them change at once.</summary>
    public bool Going;
    internal float Left = 1;
    /// <summary>Its copies on the graphics card, counted from FixedFrom: they are too many to be picked and sent in every picture. Shown: how many of them, from the first one, are in this one.</summary>
    internal VertexBuffer? Fixed;
    internal System.Numerics.Vector2 FixedFrom;
    internal int Shown;
    /// <summary>So many of these with Model, the others with Far.</summary>
    internal int Round;
    internal LandWoods.Sight? Sight;
    /// <summary>The distance of a tree counts as so much more or less.</summary>
    const float Spread = .13f;
    /// <summary>As it is hardly seen when a tree changes, it can do so earlier than other things.</summary>
    internal const float Sooner = 1.18f;
    /// <summary>And while it counts as up to so much less and more than where a level begins, it changes.</summary>
    internal const float Soft = .06f;
    internal static float Counts(in Copy tree) => tree.Place.W / MathF.Tau is var share ? Math.Max(-tree.Paint.X, 1) * Sooner * (1 + Spread * (2 * (share - MathF.Floor(share)) - 1)) : 1;
    /// <summary>How many meters down the beam the far models of trees lie in the shadow maps: more than they stand out of the full one.</summary>
    const float Set = 1, SetFarthest = 2.5f;
    /// <summary>For tests: the full models throw all shadows, as it would be best.</summary>
    internal static bool FullShadows;
    /// <summary>For tests: no tree counts as farther away than this.</summary>
    internal static float Farthermost = float.MaxValue;
    /// <summary>What throws the shadows in map c, and how far down the beam.</summary>
    internal (CelModel Model, float Down) Caster(int c) => c < FarShadows || FullShadows || Far == null ? (Model, 0) : c == CelRenderer.CascadeCount - 1 && Farthest != null ? (Farthest, SetFarthest) : (Far, Trees ? Set : 0);
    /// <summary>The same for the land. Its normals are smoother than its triangles, and those of rock are made up, so the bias doesn't fit them: it would be speckled with its own shade.</summary>
    internal const float SetLand = 1;
    /// <summary>The first level of detail with it.</summary>
    public int FarFrom = CelRenderer.FarBand;
    internal CelModel At(int band) => band > FarFrom && Farthest != null ? Farthest : band >= FarFrom && Far != null ? Far : Model;
    /// <summary>An upright box around a tree, which holds it at any size and turn. Its middle counts from the place.</summary>
    internal (Vector3 Middle, Vector3 Half) Around(in Copy tree)
    {
        if (_wide == 0) _wide = Model.Wide > 0 ? Math.Max(Model.Wide, Math.Max(Far?.Wide ?? 0, Farthest?.Wide ?? 0)) : new Vector2(Math.Max(Box.Max.X, -Box.Min.X), Math.Max(Box.Max.Y, -Box.Min.Y)).Length();
        float slope = Model.Wide > 0 ? 5 * (MathF.Abs(tree.Paint.Y) + MathF.Abs(tree.Paint.Z)) : 0;           // its trunks stand up to 5 m from the middle
        float high = Box.Max.Z * (Model.Wide > 0 ? (float)LandTrees.Highest : 1) + slope, low = Box.Min.Z - slope;
        return (new(0, 0, (high + low) / 2), new(_wide, _wide, (high - low) / 2));
    }
    float _wide;
    internal BoundingBox Box => Far == null ? Model.Box : BoundingBox.CreateMerged(Model.Box, Far.Box);
    public readonly Copy[] Places;
    /// <summary>So many of them are in use, for one without groups.</summary>
    public int Count;
    public readonly bool CastsShadow;
    /// <summary>In how many of the shadow maps, from the closest one on.</summary>
    public int ShadowMaps = CelRenderer.CascadeCount;
    /// <summary>The first of the shadow maps that its far model is in. Under a low sun thousands of trees throw shadows into the view.</summary>
    public int FarShadows = CelRenderer.CascadeCount - 1;
    public Tinted Tinted;                    // which colors of the day it takes
    public bool Own;                         // the body of the driven car
    public bool AtNight;                     // it is there only while the night shaders draw
    public float GlintStrength = .6f;        // of the reflections on glass, 0 to 1. Cars and clouds: 1
    /// <summary>The point of the world that the places count from.</summary>
    public System.Numerics.Vector2 From;
    internal readonly Vector3[] Centers;     // bounding spheres, from the same point
    internal float Radius { get; private set; }
    internal readonly int[] LodEdges = new int[CelRenderer.LineBands.Length], LodTriangles = new int[CelRenderer.LineBands.Length], LodReflections = new int[CelRenderer.LineBands.Length];
    /// <summary>Copies that stand close together, one after the other in Places. Half: of the box around all of them.</summary>
    internal readonly record struct Group(int Start, int Count, Vector3 Center, float Radius, Vector3 Half);
    /// <summary>Groups of a larger square, one after the other, so that most of a large world is passed over quickly.</summary>
    internal readonly record struct Block(int Start, int Count, Vector3 Center, float Radius);
    /// <summary>Of a model with sections, of which there is one copy that isn't turned: the triangles to draw. Sections in view that follow each other are one draw.</summary>
    internal readonly List<(int First, int Count)> Runs = new();
    /// <summary>The same for each of the shadow maps.</summary>
    internal readonly List<(int First, int Count)>[] ShadowRuns = Array.ConvertAll(new int[CelRenderer.CascadeCount], _ => new List<(int, int)>());
    /// <summary>The sections that are not drawn, because something finer stands there.</summary>
    internal bool[]? Hidden;
    /// <summary>For each group: whether hills shade all of it, and for which HillMap.Shown that was found out.</summary>
    (int Shown, bool Shaded)[] _shaded = [];
    internal bool Shaded(int group, HillMap hills)
    {
        if (hills.Shown is not { } shown) return false;
        if (_shaded.Length != Groups.Length) Array.Fill(_shaded = new (int, bool)[Groups.Length], (int.MinValue, false));
        ref var known = ref _shaded[group];
        if (known.Shown == shown) return known.Shaded;
        ref readonly var g = ref Groups[group];
        known = (shown, hills.Covers(new System.Numerics.Vector2(g.Center.X, g.Center.Y) + From, new(g.Half.X, g.Half.Y), g.Center.Z + g.Half.Z));
        return known.Shaded;
    }
    /// <summary>While culling: which entries of the list of copies in view are its own.</summary>
    internal (int Start, int End) Found;
    internal readonly int[] ViewStart = new int[CelRenderer.LineBands.Length + 2], ViewCount = new int[CelRenderer.LineBands.Length + 2];       // the last two: trees that change from Model to Far, and from Far to Farthest
    internal readonly int[] ShadowStart = new int[CelRenderer.CascadeCount], ShadowCount = new int[CelRenderer.CascadeCount];

    public Batch(CelModel model, Vector4[] places, bool castsShadow) : this(model, Array.ConvertAll(places, p => new Copy(p)), castsShadow) { }

    /// <summary>All copies of these batches of one model, with as little work as possible. from: the point that they count from.</summary>
    public Batch(Batch[] parts, System.Numerics.Vector2 from)
    {
        (Model, Far, CastsShadow, Tinted, GlintStrength, Radius, From) = (parts[0].Model, parts[0].Far, parts[0].CastsShadow, parts[0].Tinted, parts[0].GlintStrength, parts[0].Radius, from);
        (FarShadows, Farthest, Trees, Small, ShadowMaps) = (parts.Min(p => p.FarShadows), Array.Find(parts, p => p.Farthest != null)?.Farthest, parts[0].Trees, parts[0].Small, parts.Max(p => p.ShadowMaps));
        int count = parts.Sum(p => p.Places.Length), all = 0;
        (Places, Centers) = (new Copy[count], new Vector3[count]);
        List<Group> groups = new();
        List<Block> blocks = new();
        foreach (var p in parts)
        {
            var shift = new Vector3(p.From.X - from.X, p.From.Y - from.Y, 0);
            foreach (var b in p.Blocks) blocks.Add(b with { Start = b.Start + groups.Count, Center = b.Center + shift });
            foreach (var g in p.Groups) groups.Add(g with { Start = g.Start + all, Center = g.Center + shift });
            for (int i = 0; i < p.Places.Length; i++) (Places[all], Centers[all++]) = (p.Places[i].By(shift), p.Centers[i] + shift);
        }
        Count = count;
        (Groups, Blocks) = count > Few ? (groups.ToArray(), blocks.ToArray()) : ([], []);
    }

    const int Few = 8;                       // copies that need no groups

    /// <summary>moves: any of them may move, so they keep their order and form no groups. part: it becomes a part of a batch, so it has groups in any case. cell: the size of a group, in meters, or infinite for a single one. trees: see Trees.</summary>
    public Batch(CelModel model, Copy[] places, bool castsShadow, bool moves = false, bool part = false, float cell = 100, bool trees = false)
    {
        float block = Math.Max(800, cell);
        static (int, int) Square(Copy p, float size) => ((int)MathF.Floor(p.Place.X / size), (int)MathF.Floor(p.Place.Y / size));
        (int, int) Cell(Copy p) => Square(p, cell);
        moves |= places.Length <= Few && !part;
        if (!moves) places = places.OrderBy(p => Square(p, block)).ThenBy(Cell).ToArray();
        (Model, Places, CastsShadow, Count) = (model, places, castsShadow, places.Length);
        Radius = Vector3.Distance(model.Box.Min, model.Box.Max) / 2 * (trees ? 1.6f : 1);           // room for a slope and for tall ones, the same for all, because the levels of detail count from it
        Trees = trees;
        Centers = Array.ConvertAll(places, Center);
        var groups = new List<Group>();
        for (int i = 0; !moves && i < places.Length;)
        {
            int n = i;
            var box = new BoundingBox(Centers[i], Centers[i]);
            for (; n < places.Length && Cell(places[n]) == Cell(places[i]); n++) box = BoundingBox.CreateMerged(box, new(Centers[n], Centers[n]));
            groups.Add(new(i, n - i, (box.Min + box.Max) / 2, Vector3.Distance(box.Min, box.Max) / 2 + Radius, (box.Max - box.Min) / 2 + new Vector3(Radius)));
            i = n;
        }
        Groups = groups.ToArray();
        var blocks = new List<Block>();
        for (int i = 0; i < Groups.Length;)
        {
            int n = i;
            var box = new BoundingBox(Groups[i].Center, Groups[i].Center);
            float most = 0;
            for (; n < Groups.Length && Square(places[Groups[n].Start], block) == Square(places[Groups[i].Start], block); n++)
            {
                box = BoundingBox.CreateMerged(box, new(Groups[n].Center, Groups[n].Center));
                most = Math.Max(most, Groups[n].Radius);
            }
            blocks.Add(new(i, n - i, (box.Min + box.Max) / 2, Vector3.Distance(box.Min, box.Max) / 2 + most));
            i = n;
        }
        Blocks = blocks.ToArray();
    }

    Vector3 Center(Copy p) => Vector3.Transform((Model.Box.Min + Model.Box.Max) / 2, p.Turn) + new Vector3(p.Place.X, p.Place.Y, p.Place.Z);

    /// <summary>Finds the runs in view. shift: from the batch's point to that of the eye. A section that would be smaller than so many pixels is left out.</summary>
    internal void FindRuns(BoundingFrustum view, Vector3 eye, Vector3 shift, float pixelsPerMeter, float smallest)
    {
        Runs.Clear();
        shift += new Vector3(Places[0].Place.X, Places[0].Place.Y, Places[0].Place.Z);
        for (int i = 0; i < Model.Sections.Length; i++)
        {
            if (Hidden?[i] == true) continue;
            ref readonly var p = ref Model.Sections[i];
            var center = p.Center + shift;
            if (Vector3.Distance(center, eye) - p.Radius > p.Radius * pixelsPerMeter / smallest || view.Contains(new BoundingSphere(center, p.Radius)) == ContainmentType.Disjoint) continue;
            Add(Runs, p);
        }
    }

    static void Add(List<(int First, int Count)> runs, in CelModel.Section p)
    {
        if (runs.Count > 0 && runs[^1] is var (first, count) && first + count == p.First) runs[^1] = (first, count + p.Count);
        else runs.Add((p.First, p.Count));
    }

    /// <summary>Finds the runs that can throw a shadow in map c, see CelRenderer.Casts.</summary>
    internal void FindShadowRuns(int c, Vector3 shift, in Matrix light, Vector4[] cascades, List<Vector3> sides)
    {
        ShadowRuns[c].Clear();
        shift += new Vector3(Places[0].Place.X, Places[0].Place.Y, Places[0].Place.Z);
        foreach (ref readonly var p in Model.Sections.AsSpan())
            if (CelRenderer.Casts(Vector3.Transform(p.Center + shift, light), p.Radius, cascades, c, sides)) Add(ShadowRuns[c], p);
    }

    /// <summary>Its copies look like this from now on. For a batch that moves.</summary>
    internal void Become(CelModel model) => (Model, Radius) = (model, Vector3.Distance(model.Box.Min, model.Box.Max) / 2);

    /// <summary>from: what its place counts from, which is one point for all copies.</summary>
    public void Move(int i, Copy copy, System.Numerics.Vector2 from) => (Places[i], Centers[i], From) = (copy, Center(copy), from);
}

/// <summary>A small picture besides the main one, drawn before it. Finish makes it from the large one, in Into. Without: what isn't in it. Reach: how far it shows the city, in meters.
/// Shadows: where each of its shadow maps begins and the last one ends; beyond, everything is in the sun.</summary>
public sealed record SmallPicture(RenderTarget2D Into, Action<Texture2D> Finish, Batch? Without, float Reach, float[] Shadows);

/// <summary>Draws instanced batches: four shadow cascades, solids, sky, then outlines.</summary>
public sealed class CelRenderer : IDisposable
{
    public const int CascadeCount = 4;
    const int ShadowSize = 2048;
    public const float Near = .3f;
    const float DepthStart = 4;              // where depth begins at the latest
    const int Super = 2;                     // render at twice the size, on top of 4x MSAA: keeps thin road lines whole far away
    const float DepthRange = 1200;
    float[] _splits;                // where each cascade begins and the last one ends, in meters from the eye
    internal static readonly float[] LineBands = { 25, 80, 250, 500, 1000, 1e9f };     // farthest distance of each level of detail
    internal const int FarBand = 3;          // the first with the far models. Beyond it only the outlines get fewer

    readonly GraphicsDevice _device;
    readonly Effect _fx;
    readonly RenderTarget2D _shadow;
    readonly SpriteBatch _sprites;
    RenderTarget2D? _big, _bigSmall;         // of the main picture, and of the small one
    readonly float[] _mainSplits;
    int _maps = CascadeCount;                // shadow maps of this picture
    Point _size;                             // of this picture
    bool _more;                              // the small picture was just drawn, and the counts go on from it
    DynamicVertexBuffer _instances;
    readonly VertexBuffer _screen;
    Copy[] _places;
    int[] _found;                   // while culling: the copies in view, batch by batch, and their level of detail
    byte[] _band;
    readonly Occlusion _hidden = new();
    readonly List<Vector3> _sides = new();   // of the view along the sunbeams: where away from it, and how far out
    readonly Vector3[] _ends = new Vector3[8];
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly Vector4[] _cascades = new Vector4[CascadeCount];
    readonly BoundingFrustum _frustum = new(Matrix.Identity);
    Matrix _lightView, _paintedView, _paintedWorld;
    Vector3 _sunNow, _around;                // the shadow maps reach DepthRange / 2 from here
    System.Numerics.Vector2 _origin;         // of the world that the shaders see, and of the view
    float _closest;                          // surface in the picture, in meters ahead
    readonly Vector4[] _tints = new Vector4[12];                      // light, mid and shade for each kind of Tinted
    readonly Vector3[] _bands = new Vector3[Look.Bands];
    readonly RayStreaks _streaks;
    /// <summary>The shade of the mountains.</summary>
    internal readonly HillMap Hills;
    float _gold;                             // of the light, for the streaks
    readonly EffectPass _solid, _glass, _caster, _outline, _sky, _fading, _nightFade, _ground, _nightGround;
    readonly GroundPaint _paint;
    /// <summary>Of the next pictures, from SetTime on.</summary>
    public Haze Haze { get; set; } = Haze.Default;
    readonly EffectParameter _contour, _behind, _keep, _viewProjection, _depths, _near, _cascadeClip, _cascadeParam, _eye, _ppm, _half, _scale, _right, _up, _forward;
    readonly EffectParameter _lightParam, _sun, _strength, _shadeAt, _fade, _tintLight, _tintMid, _tintShade, _glint, _glintStrength, _glintFrom, _room, _ink, _leafInk, _skyParam, _disc, _discColor, _discSize, _aloft, _air, _airColor, _airLow;

    static readonly VertexDeclaration PlaceDeclaration = new(
        new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2),
        new VertexElement(32, VertexElementFormat.Single, VertexElementUsage.TextureCoordinate, 3));
    static readonly bool Clip = OperatingSystem.IsBrowser();                     // MonoGame can't turn it off there: the page does, see index.html
    static readonly RasterizerState FrontFaces = new() { CullMode = CullMode.CullClockwiseFace, MultiSampleAntiAlias = true, DepthClipEnable = Clip };
    static readonly RasterizerState AllFaces = new() { CullMode = CullMode.None, MultiSampleAntiAlias = true, DepthClipEnable = Clip };
    static readonly RasterizerState BothSides = new() { CullMode = CullMode.None, MultiSampleAntiAlias = true };
    /// <summary>Solids write into the stencil where the picture shows a car, so that the lines around cars know what is behind them.</summary>
    static readonly DepthStencilState Cars = new() { StencilEnable = true, StencilPass = StencilOperation.Replace, ReferenceStencil = 1 };
    static readonly DepthStencilState NoCars = new() { StencilEnable = true, StencilPass = StencilOperation.Replace, ReferenceStencil = 0 };
    static readonly DepthStencilState AroundCars = new() { DepthBufferWriteEnable = false, StencilEnable = true, StencilFunction = CompareFunction.NotEqual, ReferenceStencil = 1 };
    static readonly DepthStencilState OverCars = new() { DepthBufferWriteEnable = false, StencilEnable = true, StencilFunction = CompareFunction.Equal, ReferenceStencil = 1 };
    const float CarLength = 3;               // m. A line that is drawn so much farther away is hidden by the car that it belongs to, and not by the car behind that

    /// <summary>Lets the glass show through the reflections on it. Alpha becomes the blend factor, whatever the opacity.</summary>
    static readonly BlendState Glass = new()
    {
        ColorSourceBlend = Blend.SourceAlpha, ColorDestinationBlend = Blend.InverseSourceAlpha,
        AlphaSourceBlend = Blend.BlendFactor, AlphaDestinationBlend = Blend.InverseSourceAlpha,
    };

    internal NightLights? Night;
    double _hour;
    bool _night;                             // now

    public int DrawCalls { get; private set; }
    public int Triangles { get; private set; }

    /// <summary>For so many copies in all batches together.</summary>
    [MemberNotNull(nameof(_places), nameof(_found), nameof(_band), nameof(_instances))]
    public void MakeRoom(int copies)
    {
        if (_found?.Length >= copies && _places != null && _band != null && _instances != null) return;
        _instances?.Dispose();
        _places = new Copy[copies * (1 + CascadeCount)];
        (_found, _band) = (new int[copies], new byte[copies]);
        _instances = new DynamicVertexBuffer(_device, PlaceDeclaration, _places.Length, BufferUsage.WriteOnly);
    }

    public CelRenderer(GraphicsDevice device, Effect fx, int maxCopies, float sharp = 13)
    {
        _splits = _mainSplits = new[] { Near, sharp, 42, 130, 420 };
        (_device, _fx) = (device, fx);
        _shadow = new RenderTarget2D(device, ShadowSize * CascadeCount, ShadowSize, false, SurfaceFormat.Single, DepthFormat.Depth24);
        _sprites = new SpriteBatch(device);
        MakeRoom(maxCopies);
        _screen = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), 4, BufferUsage.WriteOnly);
        _screen.SetData(new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0) });
        _streaks = new RayStreaks(device, fx);
        Hills = new HillMap(device, fx);
        _paint = new GroundPaint(device, fx);
        (_solid, _glass, _caster, _outline, _sky, _fading, _nightFade, _ground, _nightGround) = (Pass("Solid"), Pass("Glass"), Pass("Caster"), Pass("Outline"), Pass("Sky"), Pass("Fade"), Pass("NightFade"), Pass("Ground"), Pass("NightGround"));
        var p = fx.Parameters;
        (_keep, _contour, _behind) = (p["Keep"], p["Contour"], p["Behind"]);
        (_viewProjection, _cascadeClip, _cascadeParam, _eye, _ppm) = (p["ViewProjection"], p["CascadeClip"], p["Cascades"], p["Eye"], p["PixelsPerMeter"]);
        (_half, _scale, _right, _up, _forward) = (p["HalfViewport"], p["LineScale"], p["RayRight"], p["RayUp"], p["RayForward"]);

        (_lightParam, _sun, _strength, _shadeAt, _fade, _tintLight, _tintMid, _tintShade) = (p["LightView"], p["Sun"], p["SunStrength"], p["ShadeAt"], p["Fade"], p["TintLight"], p["TintMid"], p["TintShade"]);
        (_glint, _ink, _leafInk, _skyParam, _disc, _discColor, _discSize) = (p["Glint"], p["Ink"], p["LeafInk"], p["Sky"], p["SunDisc"], p["SunColor"], p["SunSize"]);
        (_air, _airColor, _airLow) = (p["Air"], p["AirColor"], p["AirLow"]);
        (_glintStrength, _glintFrom, _room, _aloft) = (p["GlintStrength"], p["GlintFrom"], p["MarkRoom"], p["Aloft"]);
        SetTime(14, Look.Painted());
        _room.SetValue(1f);
        (_depths, _near) = (p["Depths"], p["Near"]);
        p["Super"].SetValue((float)Super);
        p["ShadowSize"].SetValue((float)ShadowSize);
        p["ShadowMap"].SetValue(_shadow);

        EffectPass Pass(string name) => fx.Techniques[name].Passes[0];
    }

    public void Dispose()
    {
        _streaks.Dispose();
        Hills.Dispose();
        foreach (var r in new GraphicsResource?[] { _shadow, _big, _bigSmall, _sprites, _instances, _screen }) r?.Dispose();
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
        (_hour, _night) = (hour, Night != null && CityCelTest.Night.At(hour));
        bool moon = Night != null && CityCelTest.Night.Moonlit(hour);
        if (moon) (sun, disc) = (CityCelTest.Night.MoonWay, CityCelTest.Night.MoonSeen);
        Hills.SetTime(hour, !moon);
        _sunNow = sun;
        AimLight();
        _sun.SetValue(sun);
        _strength.SetValue(moon ? CityCelTest.Night.MoonStrength(hour) : SunPath.Strength(hour));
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
        _airColor.SetValue(FarAir.Color(look, hour));
        _airLow.SetValue(FarAir.Low(Haze));
        _glint.SetValue(Look.Apply(look.Shadow, new(164 / 255f, 228 / 255f, 236 / 255f)));
        _ink.SetValue(look.Ink);
        _leafInk.SetValue(Look.Apply(look.Shadow, new(14 / 255f, 72 / 255f, 56 / 255f)));
        (_tints[0], _tints[1], _tints[2]) = (look.Light, look.Mid, look.Shadow);
        _gold = Math.Min(look.Light.W / .55f, 1);
        _tints[3] = _tints[4] = _tints[5] = look.Clouds;
        _tints[6] = _tints[7] = _tints[8] = look.Mountain;
    }

    /// <summary>origin: the point of the world, close by, that view, eye and effects count from.</summary>
    public void Draw(Batch[] batches, in Matrix view, in Matrix projection, Vector3 eye, EffectBuffers? effects = null, System.Numerics.Vector2 origin = default, SunRays? rays = null, float rayStrength = 0, SpotCircles? circles = null, SmallPicture? small = null)
    {
        if (!_more) DrawCalls = Triangles = 0;
        _more = small != null;
        _size = small == null ? new(_device.PresentationParameters.BackBufferWidth, _device.PresentationParameters.BackBufferHeight) : new(small.Into.Width, small.Into.Height);
        _splits = small?.Shadows ?? _mainSplits;
        _maps = _splits.Length - 1;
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
        _paint.Apply(origin, effects?.Time ?? 0);                      // before the shadows: what floats moves
        Cull(batches, viewProjection, eye, projection.M22 * _size.Y / 2, small);

        if (_night) DrawCalls += Night!.Prepare(_hour, eye, new(-view.M13, -view.M23, -view.M33), origin);

        effects?.FindPuffs(eye, _frustum, origin);
        var smoke = effects?.Smoke;

        // ---- shadows: every cascade side by side in one texture
        _device.SetRenderTarget(_shadow);
        _device.Clear(Color.White);
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = BothSides;
        for (int c = 0; c < _maps; c++)
        {
            _device.Viewport = new Viewport(c * ShadowSize, 0, ShadowSize, ShadowSize);
            _cascadeClip.SetValue(new Vector4(_cascades[c].X, _cascades[c].Y, _cascades[c].Z * 2, 0));
            _caster.Apply();
            foreach (var b in batches)
                if (b.CastsShadow && c < b.ShadowMaps && b.ShadowCount[c] > 0)
                {
                    var model = b.Caster(c).Model;
                    if (model.Sections.Length == 0) Instanced(model.Solid, model.SolidIndex, model.TrianglesFrom(_cascades[c].W), b.ShadowStart[c], b.ShadowCount[c]);        // nothing smaller than a texel
                    else foreach (var (from, count) in b.ShadowRuns[c]) Instanced(model.Solid, model.SolidIndex, count, b.ShadowStart[c], 1, from);
                }
            // the last one shows places so far away that smoke is hardly seen there
            if (smoke is { } cloud && c < CascadeCount - 1 && Casts(Vector3.Transform(cloud.Center, _lightView), cloud.Radius, _cascades, c, _sides)) DrawCalls += effects!.DrawSmokeShadow();
        }

        // ---- the scene
        int w = _size.X, h = _size.Y;
        ref var big = ref small == null ? ref _big : ref _bigSmall;
        if (big == null || big.Width != w * Super || big.Height != h * Super)
        {
            big?.Dispose();
            big = new RenderTarget2D(_device, w * Super, h * Super, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 4, RenderTargetUsage.DiscardContents);
        }
        _device.SetRenderTarget(big);
        var vp = _device.Viewport;
        _device.Clear(Color.Black);
        var turn = view;
        turn.Translation = Vector3.Zero;
        _viewProjection.SetValue(turn * projection);
        float start = DepthFrom(_closest);
        _near.SetValue(start);
        _depths.SetValue(Depths(start, projection.M43 / (projection.M33 + 1)));
        _cascadeParam.SetValue(_cascades);
        _eye.SetValue(eye);
        _ppm.SetValue(projection.M22 * vp.Height / 2);
        _half.SetValue(new Vector2(vp.Width, vp.Height) / 2);
        _scale.SetValue(small == null ? vp.Height / 720f * (Stage.Now?.Lines ?? 1) : Super * .8f * _device.PresentationParameters.BackBufferHeight / 720f);      // lines nearly as wide as in the main picture
        _right.SetValue(new Vector3(view.M11, view.M21, view.M31) / projection.M11);
        _up.SetValue(new Vector3(view.M12, view.M22, view.M32) / projection.M22);
        _forward.SetValue(new Vector3(-view.M13, -view.M23, -view.M33));

        _device.RasterizerState = FrontFaces;
        _device.DepthStencilState = NoCars;
        effects?.Prepare();
        Hills.Apply(origin);
        _device.BlendState = BlendState.Opaque;
        Solids(false);
        Fading();
        _device.BlendState = Glass;
        _device.BlendFactor = new Color(Vector4.One * _room.GetValueSingle());
        Solids(true);

        void Solids(bool glass)
        {
            int tinted = -1;
            float strength = -1;
            bool own = false, ground = false;
            foreach (var b in batches)
            {
                _device.DepthStencilState = b.Model.Car || b.Tinted == Tinted.Lamp ? Cars : NoCars;      // a lit blinker lies on its car
                if (glass && b.Model.Reflections == b.Model.Triangles || b.Full > 0 && (glass || b.Shown == 0)) continue;
                int t = (int)b.Tinted * 3;
                if (t != tinted || b.GlintStrength != strength || _night && b.Own != own || b.Model.Ground != ground)
                {
                    if (_night) Night!.Own(own = b.Own);
                    (tinted, strength) = (t, b.GlintStrength);
                    _aloft.SetValue(b.Tinted == Tinted.Clouds ? 1e5f : 0);            // clouds stand higher than any shade
                    _air.SetValue(b.Tinted == Tinted.Clouds ? Vector3.Zero : FarAir.Values(Haze));     // they belong to the sky
                    _tintLight.SetValue(_tints[t]);
                    _tintMid.SetValue(_tints[t + 1]);
                    _tintShade.SetValue(_tints[t + 2]);
                    // the painted reflections show the bright sky of the day
                    _glintStrength.SetValue(_night && b.Tinted == Tinted.City ? strength * MathHelper.Lerp(1, .22f, CityCelTest.Night.Lamps(_hour)) : strength);
                    ground = b.Model.Ground;
                    (glass ? _glass : _night && t == 0 ? ground && CityCelTest.Night.Pools && CityCelTest.Night.Beam ? _nightGround : Night!.Solid : ground ? _ground : _solid).Apply();
                }
                if (b.Full > 0)
                {
                    Instanced(b.Model.Solid, b.Model.SolidIndex, b.Model.Triangles, 0, b.Round, 0, b.Fixed);
                    Instanced(b.Far!.Solid, b.Far.SolidIndex, b.Far.Triangles, b.Round, b.Shown - b.Round, 0, b.Fixed);
                    continue;
                }
                var triangles = glass ? b.LodReflections : b.LodTriangles;
                for (int k = 0; k < LineBands.Length;)
                {
                    int n = 0, first = k;
                    for (; k < LineBands.Length && b.At(k) == b.At(first) && triangles[k] == triangles[first]; k++) n += b.ViewCount[k];
                    var model = b.At(first);
                    if (model.Sections.Length == 0 || n == 0) Instanced(model.Solid, model.SolidIndex, triangles[first], b.ViewStart[first], n, glass ? model.Reflections : 0);
                    else foreach (var (from, count) in b.Runs) Instanced(model.Solid, model.SolidIndex, count, b.ViewStart[first], 1, from);
                }
            }
        }

        // trees that change their model: first the one that goes, then the one that comes
        void Fading()
        {
            _device.DepthStencilState = NoCars;
            if (!Array.Exists(batches, b => b.ViewCount[^1] + b.ViewCount[^2] > 0)) return;
            _tintLight.SetValue(_tints[0]);
            _tintMid.SetValue(_tints[1]);
            _tintShade.SetValue(_tints[2]);
            _aloft.SetValue(0f);
            _air.SetValue(FarAir.Values(Haze));
            if (_night) Night!.Own(false);
            foreach (int keep in new[] { 1, -1 })
            {
                _keep.SetValue((float)keep);
                (_night ? _nightFade : _fading).Apply();
                foreach (var b in batches)
                    for (int c = 0; c < 2; c++)
                    {
                        int level = FarBand + c - (keep > 0 ? 1 : 0);
                        if (c == 1 && keep < 0 && b.Small) continue;                         // nothing comes
                        if (b.ViewCount[LineBands.Length + c] is > 0 and var n) Instanced(b.At(level).Solid, b.At(level).SolidIndex, b.LodTriangles[level], b.ViewStart[LineBands.Length + c], n);
                    }
            }
        }

        _device.RasterizerState = AllFaces;
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        DrawCalls += effects?.DrawMarks() ?? 0;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        (_night ? Night!.Sky : _sky).Apply();
        _device.SetVertexBuffer(_screen);
        _device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
        DrawCalls++;
        if (_night)
        {
            _device.BlendState = BlendState.AlphaBlend;
            DrawCalls += Night!.DrawStars();
            _device.BlendState = BlendState.Opaque;
        }

        _aloft.SetValue(0f);
        _air.SetValue(FarAir.Values(Haze));
        // puffs are solid and hide the lines behind them, so they come before them
        _tintLight.SetValue(_tints[0]);
        _tintShade.SetValue(_tints[2]);
        DrawCalls += effects?.DrawPuffs() ?? 0;
        DrawCalls += circles?.Draw(origin) ?? 0;

        _device.BlendState = BlendState.AlphaBlend;
        // around a car the line is thicker than on it: where there is no car behind it, and where there is one, but not this one
        _contour.SetValue(1f);
        Outlines(true, AroundCars, 0);
        Outlines(true, OverCars, CarLength);
        _contour.SetValue(0f);
        Outlines(false, DepthStencilState.DepthRead, 0);

        void Outlines(bool contour, DepthStencilState where, float behind)
        {
            _device.DepthStencilState = where;
            _behind.SetValue(behind);
            _outline.Apply();
            foreach (var b in batches)
                for (int k = 0; k < LineBands.Length && b.Full == 0 && (b.Model.Car || !contour);)
                {
                    int n = 0, first = k;
                    for (; k < LineBands.Length && b.At(k) == b.At(first) && b.LodEdges[k] == b.LodEdges[first]; k++) n += b.ViewCount[k];
                    if (b.At(first) is { Lines: not null } model) Instanced(model.Lines, model.LineIndex!, b.LodEdges[first] * 2, b.ViewStart[first], n);
                }
        }

        if (_night) DrawCalls += Night!.DrawPoints(eye, origin);
        if (rays != null && rayStrength > 0) DrawCalls += _streaks.Draw(rays, rayStrength, _gold);

        if (small != null)
        {
            _device.SetRenderTarget(small.Into);
            small.Finish(big);
            _device.SetRenderTarget(null);
            DrawCalls += 2;
            return;
        }

        // ---- shrink to the window
        _device.SetRenderTarget(null);
        _sprites.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
        _sprites.Draw(big, new Rectangle(0, 0, w, h), Color.White);
        _sprites.End();
        DrawCalls++;
    }

    /// <summary>
    /// How far ahead depth begins. Its steps grow with the square of the distance and shrink as it begins farther away: from .3 m they are 5 cm at
    /// 500 m, as much as a window stands out of its wall. So it begins right before the closest surface in the picture. What has no surface, puffs and wires, may be closer: it isn't cut off.
    /// </summary>
    internal static float DepthFrom(float closest) => Math.Clamp(closest * .99f, Near, DepthStart);

    /// <summary>How much farther away a point in a corner of the picture is than it is ahead.</summary>
    internal static float Corner(in Matrix viewProjection) =>
        MathF.Sqrt(1 + 1 / new Vector3(viewProjection.M11, viewProjection.M21, viewProjection.M31).LengthSquared() + 1 / new Vector3(viewProjection.M12, viewProjection.M22, viewProjection.M32).LengthSquared());

    /// <summary>Clip depth for each meter ahead, and at the camera.</summary>
    internal static Vector2 Depths(float start, float far) => new(far / (far - start), -start * far / (far - start));

    void Instanced(VertexBuffer vertices, IndexBuffer indices, int triangles, int start, int count, int from = 0, VertexBuffer? places = null)
    {
        if (count == 0 || triangles == 0) return;
        _bind[0] = new VertexBufferBinding(vertices);
        _bind[1] = new VertexBufferBinding(places ?? _instances, start, 1);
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
        for (int c = _maps; c < CascadeCount; c++) _cascades[c] = new(1e9f, 1e9f, 1, 1);          // nothing is in it
        for (int c = 0; c < _maps; c++)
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

    /// <summary>For tests: also what stands in the shade of hills throws a shadow.</summary>
    internal static bool AllShadows;

    /// <summary>
    /// Picks the copies to draw. What would be smaller than a few pixels is left out, and of far copies the features smaller than one.
    /// </summary>
    void Cull(Batch[] batches, in Matrix viewProjection, Vector3 eye, float pixelsPerMeter, SmallPicture? small)
    {
        const float smallest = 2.5f;                                    // pixels from the middle of a copy to its edge
        _frustum.Matrix = viewProjection;
        int at = 0;
        _looked = false;
        _closest = DepthStart;                                          // more makes no difference
        float wide = Corner(viewProjection);
        int all = 0;                                                    // copies found
        // Trees after everything else: most of those on hills stand behind buildings, and are passed over group by group
        for (int turn = 0; turn < 2; turn++)
        {
        if (turn == 1) AddWalls(batches, viewProjection, eye, pixelsPerMeter);
            foreach (var b in batches)
            {
                bool late = b.Trees && b.Groups.Length > 0;
                if (late != (turn == 1)) continue;
                if (b.Full > 0) { FindFar(b, eye, small != null); continue; }
                float last = Math.Min(b.Radius * pixelsPerMeter / smallest, small != null && (b.Tinted is Tinted.City or Tinted.Lamp) ? small.Reach : float.MaxValue);
                var shift = new Vector3(b.From.X - _origin.X, b.From.Y - _origin.Y, 0);     // from the batch's point to the renderer's
                // ---- the view: which copies, and in which band
                b.Found = (all, all);
                if (small?.Without == b || b.AtNight && !_night) continue;
                for (int g = 0, next = 0; g < Math.Max(b.Groups.Length, 1); g++)
                {
                    int from = 0, to = b.Count;
                    bool whole = false;
                    if (b.Groups.Length > 0)
                    {
                        if (next < b.Blocks.Length && b.Blocks[next] is var block && g == block.Start)
                        {
                            next++;
                            if (Vector3.Distance(block.Center + shift, eye) - block.Radius > last || _frustum.Contains(new BoundingSphere(block.Center + shift, block.Radius)) == ContainmentType.Disjoint) { g += block.Count - 1; continue; }
                        }
                        ref readonly var group = ref b.Groups[g];
                        var center = group.Center + shift;
                        if (Vector3.Distance(center, eye) - group.Radius > last) continue;
                        var seen = _frustum.Contains(new BoundingSphere(center, group.Radius));
                        if (seen == ContainmentType.Disjoint) continue;
                        whole = seen == ContainmentType.Contains;
                        if (late && !_hidden.Open && _hidden.Hides(center, group.Half)) continue;
                        (from, to) = (group.Start, group.Start + group.Count);
                    }
                    for (int i = from; i < to; i++)
                    {
                        var center = b.Centers[i] + shift;
                        float d = Math.Max(Vector3.Distance(center, eye) - b.Radius, 0);
                        if (d > last || !whole && _frustum.Contains(new BoundingSphere(center, b.Radius)) == ContainmentType.Disjoint) continue;
                        if (d < _closest * wide) _closest = b.Model.Closest(b.Places[i].By(shift), eye, viewProjection, _closest);
                        int k = 0;
                        float counts = b.Trees ? Math.Min(d * Batch.Counts(b.Places[i]), Batch.Farthermost) : d;
                        if (b.Small && counts > LineBands[FarBand] * (1 + Batch.Soft)) continue;
                        while (counts >= LineBands[k]) k++;
                        for (int c = 0; c < 2 && b.Trees && b.Far != null; c++)
                            if (Math.Abs(counts / LineBands[FarBand - 1 + c] - 1) < Batch.Soft && (c == 0 || b.Farthest != null || b.Small)) k = LineBands.Length + c;
                        (_found[all], _band[all++]) = (i, (byte)k);
                    }
                }
                b.Found.End = all;
            }
        }
        LeaveOutHidden(batches, eye);
        _frustum.GetCorners(_ends);
        _ends[3] = eye;                                                 // and the far corners come after it
        Outline(_ends.AsSpan(3), _lightView, _sides);

        // ---- what is drawn: the copies of the view band by band, then those of each cascade
        Span<int> count = stackalloc int[LineBands.Length + 2];
        foreach (var b in batches)
        {
            if (b.Full > 0) continue;
            var shift = new Vector3(b.From.X - _origin.X, b.From.Y - _origin.Y, 0);
            int groups = Math.Max(b.Groups.Length, 1), found = b.Found.End - b.Found.Start;
            count.Clear();
            for (int n = b.Found.Start; n < b.Found.End; n++) count[_band[n]]++;
            float near = 0;
            for (int k = 0; k < LineBands.Length; k++)
            {
                b.ViewStart[k] = at;
                b.ViewCount[k] = count[k];
                at += count[k];
                b.LodEdges[k] = b.Trees && k >= FarBand ? 0 : b.At(k).EdgesFrom(5 * near / pixelsPerMeter);      // the shader has fully faded features under 5 pixels
                b.LodTriangles[k] = k > FarBand && b.At(k) == b.At(FarBand) ? b.LodTriangles[FarBand] : b.At(k).TrianglesFrom(Math.Min(near, LineBands[FarBand]) / pixelsPerMeter);
                b.LodReflections[k] = k > FarBand ? b.LodReflections[FarBand] : b.At(k).ReflectionsFrom(near / pixelsPerMeter);
                near = LineBands[k];
                count[k] = b.ViewStart[k];
            }
            for (int k = LineBands.Length; k < count.Length; k++)
            {
                (b.ViewStart[k], b.ViewCount[k]) = (at, count[k]);
                at += count[k];
                count[k] = b.ViewStart[k];
            }
            for (int n = b.Found.Start; n < b.Found.End; n++)
            {
                ref var place = ref _places[count[_band[n]]++];
                place = b.Places[_found[n]].By(shift);
                if (_band[n] >= LineBands.Length) place.Lean = (Math.Max(Vector3.Distance(b.Centers[_found[n]] + shift, eye) - b.Radius, 0) * Batch.Counts(place) / LineBands[FarBand - 1 + _band[n] - LineBands.Length] - 1) / Batch.Soft / 2 + .5f;
            }

            if (b.Model.Sections.Length > 0 && found > 0) b.FindRuns(_frustum, eye, shift, pixelsPerMeter, smallest);
            if (!b.CastsShadow) continue;
            if (b.AtNight && !_night) { Array.Clear(b.ShadowCount); continue; }
            for (int c = 0; c < Math.Min(_maps, b.ShadowMaps); c++)
            {
                b.ShadowStart[c] = at;
                float down = b.Caster(c).Down;
                for (int g = 0, next = 0; g < groups; g++)
                {
                    int from = 0, to = b.Count;
                    if (b.Groups.Length > 0)
                    {
                        if (next < b.Blocks.Length && b.Blocks[next] is var block && g == block.Start)
                        {
                            next++;
                            if (!Casts(Vector3.Transform(block.Center + shift, _lightView), block.Radius, _cascades, c, _sides)) { g += block.Count - 1; continue; }
                        }
                        ref readonly var group = ref b.Groups[g];
                        if (!Casts(Vector3.Transform(group.Center + shift, _lightView), group.Radius, _cascades, c, _sides) || !AllShadows && b.Shaded(g, Hills)) continue;
                        (from, to) = (group.Start, group.Start + group.Count);
                    }
                    for (int i = from; i < to; i++)
                        if (Casts(Vector3.Transform(b.Centers[i] + shift, _lightView), b.Radius, _cascades, c, _sides))
                        {
                            _places[at] = b.Places[i].By(shift);
                            if (b.Trees) _places[at].Lean = down;
                            at++;
                        }
                }
                b.ShadowCount[c] = at - b.ShadowStart[c];
                if (b.Model.Sections.Length == 0 || b.ShadowCount[c] == 0) continue;
                b.FindShadowRuns(c, shift, _lightView, _cascades, _sides);
                _places[at - 1] = _places[at - 1].By(-_sunNow * Batch.SetLand);
            }
        }
        _instances.SetData(_places, 0, at, SetDataOptions.Discard);
    }

    bool _looked;                            // at a square, in this picture, see LandWoods.Sight
    /// <summary>How many of the trees of a square far away are in the picture. One group, so two draws at most.</summary>
    void FindFar(Batch b, Vector3 eye, bool small)
    {
        (b.Shown, b.Round, b.Found) = (0, 0, default);
        if (small) return;
        b.Left = b.Going ? Math.Max(b.Left - .011f, 0) : 1;
        ref readonly var group = ref b.Groups[0];
        var center = group.Center + new Vector3(b.From.X - _origin.X, b.From.Y - _origin.Y, 0);
        int shown = (int)(group.Count * Math.Min(LandWoods.Share(Vector3.Distance(center, eye)) / b.Full, 1) * b.Left);
        if (shown == 0 || _frustum.Contains(new BoundingSphere(center, group.Radius)) == ContainmentType.Disjoint || !_hidden.Open && _hidden.Hides(center, group.Half)) return;
        if (b.Sight is { } sight)
        {
            var at = eye + new Vector3(_origin.X, _origin.Y, 0);
            if (sight.Old(at) && !_looked)
            {
                sight.Look(at);
                _looked = true;
            }
            if (!sight.Seen) return;
        }
        (b.Shown, b.Round) = (shown, (int)(shown * LandWoods.Round(Vector3.Distance(center, eye))));
        if (b.Fixed != null && b.FixedFrom == _origin) return;
        var shift = new Vector3(b.From.X - _origin.X, b.From.Y - _origin.Y, 0);
        var places = new Copy[b.Places.Length];
        for (int i = 0; i < places.Length; i++) places[i] = b.Places[i].By(shift);
        (b.Fixed ??= new VertexBuffer(_device, PlaceDeclaration, places.Length, BufferUsage.WriteOnly)).SetData(places);
        b.FixedFrom = _origin;
    }

    /// <summary>Draws the walls of what was found in the view, except of trees, which have none.</summary>
    void AddWalls(Batch[] batches, in Matrix viewProjection, Vector3 eye, float pixelsPerMeter)
    {
        const float large = 50;                                         // pixels from the middle of a copy to its edge: smaller ones hide little
        _hidden.Begin(viewProjection, eye, (float)_size.X / _size.Y);
        foreach (var b in batches)
        {
            if (b.Trees || b.Found.Start == b.Found.End || b.Model.Walls.Length == 0 && (b.Far == null || b.Far.Walls.Length == 0)) continue;
            var shift = new Vector3(b.From.X - _origin.X, b.From.Y - _origin.Y, 0);
            for (int n = b.Found.Start; n < b.Found.End; n++)
                if (Vector3.Distance(b.Centers[_found[n]] + shift, eye) * large < b.Radius * pixelsPerMeter) _hidden.Add(b.At(Math.Min(_band[n], LineBands.Length - 1)).Walls, b.Places[_found[n]].By(shift));
        }
    }

    /// <summary>Takes the copies that stand behind walls out of what was found in the view. They still throw their shadows.</summary>
    void LeaveOutHidden(Batch[] batches, Vector3 eye)
    {
        const int Many = 8;
        if (_hidden.Open) return;
        foreach (var b in batches)
        {
            var shift = new Vector3(b.From.X - _origin.X, b.From.Y - _origin.Y, 0);
            int kept = b.Found.Start, g = 0;
            for (int n = b.Found.Start; n < b.Found.End; n++)
            {
                // woods: thousands of copies, most of them behind something together
                if (b.Groups.Length > 0 && _found[n] >= b.Groups[g].Start)
                {
                    while (_found[n] >= b.Groups[g].Start + b.Groups[g].Count) g++;
                    ref readonly var group = ref b.Groups[g];
                    int end = group.Start + group.Count, last = n;
                    while (last < b.Found.End && _found[last] < end) last++;
                    if (last - n > Many && !b.Trees && _hidden.Hides(new(-group.Half, group.Half), new Copy(new Vector4(group.Center + shift, 0)))) { n = last - 1; continue; }
                    // far away each is so few triangles that testing it takes longer than drawing it
                    if (last - n > Many && Vector3.Distance(group.Center + shift, eye) - group.Radius > LineBands[FarBand])
                    {
                        for (; n < last; n++) (_found[kept], _band[kept++]) = (_found[n], _band[n]);
                        n--;
                        continue;
                    }
                    if (++g == b.Groups.Length) g--;
                }
                ref readonly var place = ref b.Places[_found[n]];
                bool hides;
                if (b.Trees)
                {
                    var (middle, half) = b.Around(place);
                    hides = _hidden.Hides(new Vector3(place.Place.X, place.Place.Y, place.Place.Z) + shift + middle, half);
                }
                else hides = _hidden.Hides(b.Box, place.By(shift));
                if (!hides) (_found[kept], _band[kept++]) = (_found[n], _band[n]);
            }
            b.Found.End = kept;
        }
    }

    /// <summary>
    /// Can a ball throw a shadow on something in the view that takes its shadows from cascade c? at: as the sun sees it. Pixels take the sharpest cascade
    /// they are in, but far ones never the third (FarModels in Cel.fx), so what is well inside a sharper one isn't needed in this one.
    /// </summary>
    internal static bool Casts(Vector3 at, float radius, Vector4[] cascades, int c, List<Vector3> sides)
    {
        var own = cascades[c];
        radius += 4 * own.W;                                            // the filter reaches a few texels
        float half = .5f / own.Z + radius;
        if (Math.Abs(at.X - own.X) > half || Math.Abs(at.Y - own.Y) > half) return false;
        if (c > 0)
        {
            var sharper = cascades[c == CascadeCount - 1 ? c - 2 : c - 1];
            float inside = .49f / sharper.Z - radius;
            if (Math.Abs(at.X - sharper.X) < inside && Math.Abs(at.Y - sharper.Y) < inside) return false;
        }
        foreach (var side in sides) if (side.X * at.X + side.Y * at.Y > side.Z + radius) return false;
        return true;
    }

    /// <summary>The outline of the view as the sun sees it: for each side the way out, and how far out it is. ends: the eye and the four far corners.</summary>
    internal static void Outline(ReadOnlySpan<Vector3> ends, in Matrix light, List<Vector3> sides)
    {
        sides.Clear();
        Span<Vector2> p = stackalloc Vector2[ends.Length];
        for (int i = 0; i < p.Length; i++)
        {
            var at = Vector3.Transform(ends[i], light);
            p[i] = new(at.X, at.Y);
        }
        foreach (var a in p)
            foreach (var b in p)
            {
                var along = b - a;
                if (along.LengthSquared() < 1) continue;
                var away = Vector2.Normalize(new(along.Y, -along.X));
                float at = Vector2.Dot(away, a), most = float.MinValue;
                foreach (var q in p) most = Math.Max(most, Vector2.Dot(away, q));
                if (most < at + .01f) sides.Add(new(away, most));
            }
    }
}
