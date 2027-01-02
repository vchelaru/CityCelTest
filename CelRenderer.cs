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
    /// <summary>The same for what no wind bends, such as rocks.</summary>
    public const float Stiff = 32;
    /// <summary>The Paint of what grows on a field, whose models have no slots: how much it bends in the wind, above .5. from: it hangs so high, and swings there instead. See Waved in Cel.fx.</summary>
    public static Vector4 Waving(float bends, float from) => new(0, -bends, from, 0);
    /// <summary>Bytes, as in PlaceDeclaration.</summary>
    internal const int Size = 36;
    /// <summary>The Lean of a tree: how far each of its up to five trees has burnt, 0 to 7, from the lowest three bits on. See Burnt in Cel.fx. Culling adds its own number to it.</summary>
    public static float Burnt(int levels) => levels * 4;
    readonly bool Leans => Paint.X < -.5f && Paint.Y < Floats && (Paint.Y != 0 || Paint.Z != 0);

    /// <summary>The same copy, counted from another point.</summary>
    public readonly Copy By(Vector3 shift) => new(Place + new Vector4(shift, 0), Paint, Lean);

    /// <summary>One that is turned in any way. paint: of all its slots, because a car that isn't the player's has one color.</summary>
    public static Copy Turned(System.Numerics.Vector3 at, System.Numerics.Quaternion turn, float paint)
    {
        System.Numerics.Vector3 x = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, turn), y = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, turn), z = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, turn);
        // straight up or down, its heading and its lean are the same thing
        var (heading, lean) = MathF.Abs(x.Z) < .9999f ? (MathF.Atan2(x.Y, x.X), MathF.Atan2(y.Z, z.Z)) : (MathF.Atan2(-y.X, y.Y), 0);
        return new(new Vector4(at.X, at.Y, at.Z, heading), new Vector4(paint, paint, 0, MathF.Asin(Math.Clamp(-x.Z, -1, 1))), lean);
    }

    /// <summary>As Stand in Cel.fx.</summary>
    public readonly Matrix Turn
    {
        get
        {
            // most stand upright
            var turn = Paint.X < -.5f || Lean == 0 && Paint.W == 0 ? Matrix.CreateRotationZ(Place.W) : Matrix.CreateRotationX(Lean) * Matrix.CreateRotationY(Paint.W) * Matrix.CreateRotationZ(Place.W);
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
    /// <summary>Of trees, from the last level on: as the woods beyond the land around the car, see LandWoods.</summary>
    public CelModel? Distant;
    internal const int DistantBand = 5;
    /// <summary>Its copies are trees: each changes its model at a distance of its own, so that no border runs over a hill, and has Copy.Leaning.</summary>
    public readonly bool Trees;
    /// <summary>The wind moves its copies, so culling leaves room, see Sights.Room.</summary>
    internal bool Sways => Trees || Places.Length > 0 && Places[0].Paint.Y < -.5f;
    /// <summary>m from the eye to the middle of a copy. Farther away it is a box, see FarTowns.</summary>
    public float Until = float.MaxValue;
    /// <summary>The same for a view: where a copy gets too small, if that is closer.</summary>
    internal float End(float pixelsPerMeter, float radius) => Until == float.MaxValue ? Until : Math.Min(Until, radius * (1 + pixelsPerMeter / Culling.Smallest));
    /// <summary>How much of a copy is a box already, 0 to 1. It changes over the last 2 * Soft of the way to the end, as trees do.</summary>
    internal static float Boxed(float distance, float end) => (distance / end - 1) / Soft / 2 + 1;
    /// <summary>Small things among the trees: after Far they are gone, as softly as a tree changes.</summary>
    public bool Small;
    /// <summary>For the woods far away, see LandWoods: the share of all trees that its copies are. They are one group, and those that are drawn first come first. 0: another batch.</summary>
    public float Full;
    /// <summary>The square has its own trees now: these go one by one, in about 1.5 seconds, so that nobody sees all of them change at once.</summary>
    public bool Going;
    internal float Left = 1;
    /// <summary>Its copies on the graphics card, counted from FixedFrom: they are too many to be picked and sent in every picture. Shown: how many of them, from the first one, are in this one.</summary>
    internal VertexBuffer? Fixed;
    /// <summary>Counts up when one of its copies changes, so that WoodsDraws takes them anew.</summary>
    internal int Changed;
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
    /// <summary>The least that Counts gives.</summary>
    internal const float CountsLeast = Sooner * (1 - Spread);
    internal static float Counts(in Copy tree) => tree.Place.W / MathF.Tau is var share ? Math.Max(-tree.Paint.X, 1) * Sooner * (1 + Spread * (2 * (share - MathF.Floor(share)) - 1)) : 1;
    /// <summary>How many meters down the beam the far models of trees lie in the shadow maps: more than they stand out of the full one.</summary>
    const float Set = 1, SetFarthest = 2.5f;
    /// <summary>For tests: the full models throw all shadows, as it would be best.</summary>
    internal static bool FullShadows;
    /// <summary>For tests: no tree counts as farther away than this.</summary>
    internal static float Farthermost = float.MaxValue;
    /// <summary>What throws the shadows in map c, and how far down the beam.</summary>
    internal (CelModel Model, float Down) Caster(int c) => c < FarShadows || FullShadows || Far == null ? (Model, 0) : c == CelRenderer.CascadeCount - 1 && Farthest != null ? (Farthest, SetFarthest) : (Far, Trees ? Set : 0);
    /// <summary>The same for the land. Its normals are smoother than its triangles, and those of rock are made up, so the bias doesn't fit them: it would be speckled with its own shade. Only for the sides that the sun shines on, see CasterVS in Cel.fx.</summary>
    internal const float SetLand = 1;
    /// <summary>The first level of detail with it.</summary>
    public int FarFrom = CelRenderer.FarBand;
    /// <summary>The batches whose copies it draws from FarFrom on, with its own far model: all whose far models are the same, see FarKin. None: one of those draws its copies there. Null: only its own.</summary>
    internal Batch[]? Afar;
    /// <summary>The batches whose outlines it draws, with its own models: all whose outlines are the same, see LineKin. None: one of those draws them. Null: only its own.</summary>
    internal Batch[]? Outlined;
    /// <summary>For one that draws the outlines of others: the copies of all of them in view, level by level, as ViewStart and ViewCount are for its own.</summary>
    internal readonly int[] LineStart = new int[CelRenderer.LineBands.Length], LineCount = new int[CelRenderer.LineBands.Length];
    internal CelModel At(int band) => band >= DistantBand && Distant != null ? Distant : band > FarFrom && Farthest != null ? Farthest : band >= FarFrom && Far != null ? Far : Model;
    /// <summary>An upright box around a tree, which holds it at any size and turn. Its middle counts from the place.</summary>
    internal (Vector3 Middle, Vector3 Half) Around(in Copy tree)
    {
        if (_wide == 0) (_box, _wide) = (Box, Model.Wide > 0 ? Math.Max(Model.Wide, Math.Max(Far?.Wide ?? 0, Farthest?.Wide ?? 0)) : new Vector2(Math.Max(Box.Max.X, -Box.Min.X), Math.Max(Box.Max.Y, -Box.Min.Y)).Length());
        float slope = Model.Wide > 0 && tree.Paint.Y < Copy.Floats ? 5 * (MathF.Abs(tree.Paint.Y) + MathF.Abs(tree.Paint.Z)) : 0;           // its trunks stand up to 5 m from the middle
        float high = _box.Max.Z * (Model.Wide > 0 ? (float)LandTrees.Highest : 1) + slope, low = _box.Min.Z - slope;
        return (new(0, 0, (high + low) / 2), new(_wide, _wide, (high - low) / 2));
    }
    float _wide;
    BoundingBox _box;
    internal BoundingBox Box => Far == null ? Model.Box : BoundingBox.CreateMerged(Model.Box, Far.Box);
    public readonly Copy[] Places;
    /// <summary>So many of them are in use, for one without groups.</summary>
    public int Count;
    public readonly bool CastsShadow;
    /// <summary>Any of its copies may move. Beyond the closest two shadow maps such things don't shade each other or themselves, see FarMaps.</summary>
    public bool Moves { get; internal set; }
    /// <summary>In how many of the shadow maps, from the closest one on.</summary>
    public int ShadowMaps = CelRenderer.CascadeCount;
    /// <summary>The first of the shadow maps that its far model is in. Under a low sun thousands of trees throw shadows into the view.</summary>
    public int FarShadows = CelRenderer.CascadeCount - 1;
    public Tinted Tinted;                    // which colors of the day it takes
    public bool Own;                         // the body of the driven car
    public bool AtNight;                     // it is there only while the night shaders draw
    public float GlintStrength = .6f;        // of the reflections on glass, 0 to 1. Cars and clouds: 1
    /// <summary>Its reflections lie on nothing: they are see-through by themselves, as much as GlintStrength says, such as a propeller that turns. They are drawn after all that is behind them, the lines too.</summary>
    public bool Sheer;
    /// <summary>The point of the world that the places count from.</summary>
    public System.Numerics.Vector2 From;
    internal readonly Vector3[] Centers;     // bounding spheres, from the same point
    internal float Radius { get; private set; }
    /// <summary>Of each copy, where they are not as high as each other, see Tall. Radius is that of the highest.</summary>
    readonly float[]? _radii;
    internal float RadiusOf(int copy) => _radii == null ? Radius : _radii[copy];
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
    /// <summary>For each of the first sections, the squares of the rough land: whether hills hide it. See LandWoods.Sight.</summary>
    internal LandWoods.Sight[]? Sights;
    int _look;                               // from this section on, the next one is looked at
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
    /// <summary>How many edges and triangles each level has. They change only with the size of the picture, its lens and the models.</summary>
    internal void FindLevels(float pixelsPerMeter)
    {
        var made = (pixelsPerMeter, Model, Far, Farthest);
        if (_levels == made) return;
        _levels = made;
        const int far = CelRenderer.FarBand;
        float near = 0;
        for (int k = 0; k < CelRenderer.LineBands.Length; k++)
        {
            LodEdges[k] = Trees && k >= far ? 0 : At(k).EdgesFrom(5 * near / pixelsPerMeter);      // the shader has fully faded features under 5 pixels
            LodTriangles[k] = k > far && At(k) == At(far) ? LodTriangles[far] : At(k).TrianglesFrom(Math.Min(near, CelRenderer.LineBands[far]) / pixelsPerMeter);
            LodReflections[k] = k > far ? LodReflections[far] : At(k).ReflectionsFrom(near / pixelsPerMeter);
            near = CelRenderer.LineBands[k];
        }
    }
    (float, CelModel, CelModel?, CelModel?) _levels;
    /// <summary>While culling: which entries of the list of copies in view are its own.</summary>
    internal (int Start, int End) Found;
    /// <summary>For each entry of ViewCount: meters from the eye to the middle of the closest copy.</summary>
    internal readonly float[] Near = new float[CelRenderer.LineBands.Length + 3];
    internal readonly int[] ViewStart = new int[CelRenderer.LineBands.Length + 3], ViewCount = new int[CelRenderer.LineBands.Length + 3];       // the last three: trees that change from Model to Far, and from Far to Farthest, or buildings from Far to a box, and trees to Distant
    internal readonly int[] ShadowStart = new int[CelRenderer.CascadeCount], ShadowCount = new int[CelRenderer.CascadeCount];

    public Batch(CelModel model, Vector4[] places, bool castsShadow) : this(model, Array.ConvertAll(places, p => new Copy(p)), castsShadow) { }

    /// <summary>All copies of these batches of one model, with as little work as possible. from: the point that they count from.</summary>
    public Batch(Batch[] parts, System.Numerics.Vector2 from)
    {
        Sources = [this];
        (Model, Far, CastsShadow, Tinted, GlintStrength, Radius, From) = (parts[0].Model, parts[0].Far, parts[0].CastsShadow, parts[0].Tinted, parts[0].GlintStrength, parts[0].Radius, from);
        (FarShadows, Farthest, Distant, Trees, Small, ShadowMaps, Until) = (parts.Min(p => p.FarShadows), Array.Find(parts, p => p.Farthest != null)?.Farthest, Array.Find(parts, p => p.Distant != null)?.Distant, parts[0].Trees, parts[0].Small, parts.Max(p => p.ShadowMaps), parts[0].Until);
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
        if (Model.Lower.Length > 0) _radii = parts.SelectMany(p => p._radii!).ToArray();
        Count = count;
        (Groups, Blocks) = count > Few ? (groups.ToArray(), blocks.ToArray()) : ([], []);
    }

    /// <summary>The batches whose copies are drawn with this model: itself, or the shop fronts, see Fronts. Those are looked for one by one, and draw nothing themselves.</summary>
    internal readonly Batch[] Sources;
    /// <summary>The batches whose copies it draws into the shadow maps, with its own model: its sources, or all that throw the same shadows as it, see CasterKin. None: one of those draws its copies.</summary>
    internal Batch[] Casters { get => _casters ?? Sources; set => _casters = value; }
    Batch[]? _casters;
    internal bool Joined { get; private set; }
    Fronts.Front _front;
    /// <summary>One of its copies for the model that it shares.</summary>
    internal Copy Shared(Copy copy) => Joined ? new(copy.Place, _front.Paint, _front.Width) : copy;

    /// <summary>All shop fronts of these batches, whose models are parts of this one. fronts: which part, for each.</summary>
    internal Batch(CelModel model, Batch[] sources, Fronts.Front[] fronts) : this(model, Array.Empty<Copy>(), true)
    {
        Sources = sources;
        for (int i = 0; i < sources.Length; i++) (sources[i].Joined, sources[i]._front) = (true, fronts[i]);
    }

    const int Few = 8;                       // copies that need no groups

    /// <summary>moves: any of them may move, so they keep their order and form no groups. part: it becomes a part of a batch, so it has groups in any case. cell: the size of a group, in meters, or infinite for a single one. trees: see Trees.</summary>
    public Batch(CelModel model, Copy[] places, bool castsShadow, bool moves = false, bool part = false, float cell = 100, bool trees = false)
    {
        Sources = [this];
        Moves = moves;
        float block = Math.Max(800, cell);
        static (int, int) Square(Copy p, float size) => ((int)MathF.Floor(p.Place.X / size), (int)MathF.Floor(p.Place.Y / size));
        (int, int) Cell(Copy p) => Square(p, cell);
        moves |= places.Length <= Few && !part;
        if (!moves) places = places.OrderBy(p => Square(p, block)).ThenBy(Cell).ToArray();
        (Model, Places, CastsShadow, Count) = (model, places, castsShadow, places.Length);
        Radius = Vector3.Distance(model.Box.Min, model.Box.Max) / 2 * (trees ? 1.6f : 1);           // room for a slope and for tall ones, the same for all, because the levels of detail count from it
        Trees = trees;
        if (model.Lower.Length > 0) _radii = Array.ConvertAll(places, p => model.Of(p).Box is var box ? Vector3.Distance(box.Min, box.Max) / 2 : 0);
        Centers = Array.ConvertAll(places, Center);
        var groups = new List<Group>();
        for (int i = 0; !moves && i < places.Length;)
        {
            int n = i;
            var box = new BoundingBox(Centers[i], Centers[i]);
            float widest = 0;
            for (; n < places.Length && Cell(places[n]) == Cell(places[i]); n++) (box, widest) = (BoundingBox.CreateMerged(box, new(Centers[n], Centers[n])), Math.Max(widest, RadiusOf(n)));
            groups.Add(new(i, n - i, (box.Min + box.Max) / 2, Vector3.Distance(box.Min, box.Max) / 2 + widest, (box.Max - box.Min) / 2 + new Vector3(widest)));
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

    Vector3 Center(Copy p) => Vector3.Transform((Model.Of(p).Box.Min + Model.Of(p).Box.Max) / 2, p.Turn) + new Vector3(p.Place.X, p.Place.Y, p.Place.Z);

    /// <summary>Meters from the eye to the closest section in view.</summary>
    internal float NearRun { get; private set; }

    /// <summary>Finds the runs in view. shift: from the batch's point to that of the eye. A section that would be smaller than so many pixels is left out.</summary>
    internal void FindRuns(BoundingFrustum view, Vector3 eye, Vector3 shift, float pixelsPerMeter, float smallest)
    {
        Runs.Clear();
        NearRun = float.MaxValue;
        var at = eye - shift + new Vector3(From.X, From.Y, 0);          // in the world
        int looked = -1, looks = 2, gap = 0;
        shift += new Vector3(Places[0].Place.X, Places[0].Place.Y, Places[0].Place.Z);
        for (int i = 0; i < Model.Sections.Length; i++)
        {
            if (Hidden?[i] == true) { gap = 0; continue; }
            ref readonly var p = ref Model.Sections[i];
            var center = p.Center + shift;
            if (Vector3.Distance(center, eye) - p.Radius > p.Radius * pixelsPerMeter / smallest || view.Contains(new BoundingSphere(center, p.Radius)) == ContainmentType.Disjoint) continue;
            if (Sights is { } sights && i < sights.Length)
            {
                // a few in each picture, all of them in turn: each takes about 0.03 ms
                if (looks > 0 && i >= _look && sights[i].OldGround(at))
                {
                    sights[looked = i].Look(at);
                    looks--;
                }
                if (sights[i].HidesGround(at)) continue;
            }
            Add(Runs, p, gap);
            gap = GapTriangles;
            NearRun = Math.Min(NearRun, Math.Max(Vector3.Distance(center, eye) - p.Radius, 0));
        }
        _look = looks == 0 ? looked + 1 : 0;
    }

    /// <summary>Two runs with so many triangles between them become one draw, which costs more than those triangles do. Never across a hidden section: there something finer stands.</summary>
    internal const int GapTriangles = 16000;

    static void Add(List<(int First, int Count)> runs, in CelModel.Section p, int gap = 0)
    {
        if (runs.Count > 0 && runs[^1] is var (first, count) && p.First >= first + count && p.First - first - count <= gap) runs[^1] = (first, p.First + p.Count - first);
        else runs.Add((p.First, p.Count));
    }

    /// <summary>Finds the runs that can throw a shadow in map c, see CelRenderer.Casts.</summary>
    internal void FindShadowRuns(int c, Vector3 shift, in Matrix light, Vector4[] cascades, List<Vector4> sides, float moves)
    {
        ShadowRuns[c].Clear();
        shift += new Vector3(Places[0].Place.X, Places[0].Place.Y, Places[0].Place.Z);
        foreach (ref readonly var p in Model.Sections.AsSpan())
            if (CelRenderer.Casts(Vector3.Transform(p.Center + shift, light), p.Radius, cascades, c, sides, moves)) Add(ShadowRuns[c], p);
    }

    /// <summary>Its copies look like this from now on. For a batch that moves.</summary>
    internal void Become(CelModel model) => (Model, Radius) = (model, Vector3.Distance(model.Box.Min, model.Box.Max) / 2);

    /// <summary>from: what its place counts from, which is one point for all copies.</summary>
    public void Move(int i, Copy copy, System.Numerics.Vector2 from) => (Places[i], Centers[i], From) = (copy, Center(copy), from);
}

/// <summary>A small picture besides the main one, drawn before it. Finish makes it from the large one, in Into. Without: what isn't in it. Reach: how far it shows the city, in meters.
/// Shadows: where each of its shadow maps begins and the last one ends; beyond, everything is in the sun.
/// Inside: it becomes a part of the main one, pixel for pixel. Without it is for a menu, and drawn larger than Into.</summary>
public sealed record SmallPicture(RenderTarget2D Into, Action<Texture2D> Finish, Batch? Without, float Reach, float[] Shadows, bool Inside = false);

/// <summary>Draws instanced batches: four shadow cascades, solids, sky, then outlines.</summary>
public sealed class CelRenderer : IDisposable
{
    public const int CascadeCount = 4;
    internal const int ShadowSize = 2048;
    public const float Near = .3f;
    internal const float DepthStart = 4;              // where depth begins at the latest
    /// <summary>The picture has so many times the size of the window, on top of MSAA. Twice keeps thin road lines whole far away.</summary>
    public float Super { get; set; } = 2;
    /// <summary>How large the one picture is that everything is drawn into: the scene, the mirror, the dials, the menus and the map. ToWindow brings it to the size of the window.</summary>
    public Point Picture => new((int)MathF.Round(_device.PresentationParameters.BackBufferWidth * Super), (int)MathF.Round(_device.PresentationParameters.BackBufferHeight * Super));
    /// <summary>Of MSAA, for each pixel that is drawn, the mirror's too.</summary>
    internal int Samples => Sharpness.Samples(Super, OtherSamples);
    /// <summary>Another number than Sharpness.Samples, for measurements and pictures: --msaa, --no-msaa.</summary>
    internal int? OtherSamples;
    /// <summary>For tests: the samples that the scene was drawn with.</summary>
    internal int DrawnSamples => _big?.MultiSampleCount ?? 0;
    /// <summary>For tests: the size that the scene was drawn at.</summary>
    internal Point Drawn => _big == null ? default : new(_big.Width, _big.Height);
    /// <summary>And the last small picture.</summary>
    internal Point SmallDrawn => _bigSmall == null ? default : new(_bigSmall.Width, _bigSmall.Height);
    internal const float DepthRange = 1200;
    float[] _splits;                // where each cascade begins and the last one ends, in meters from the eye
    internal static readonly float[] LineBands = { 25, 80, 250, 500, 1000, 1e9f };     // farthest distance of each level of detail
    internal const int FarBand = 3;          // the first with the far models. Beyond it only the outlines get fewer
    /// <summary>How many times farther than LineBands says a model changes its level, the far model at 250 m included: by as much as the picture is drawn with more pixels than one 720 high through the game's lens, for which the far models were made. Else what a far model leaves out is several pixels wide where it takes over (mark 150: the ribs of a roof at 3840 x 2089). Never closer: a small or soft picture keeps the distances. Above a sharpness of 1 the pixels of the window count, into each of which the drawn ones are mixed, as for the lines that fade (LineVS in Cel.fx). pixelsPerMeter: at 1 m, of the window. super: pixels drawn for each of those.</summary>
    internal static float Farther(float pixelsPerMeter, float super) => Math.Max(pixelsPerMeter * Math.Min(super, 1) / MadeFor, 1);
    /// <summary>Pixels for a meter at 1 m in a picture 720 high with the lens of the game, 70 degrees across.</summary>
    internal const float MadeFor = 360 * (16 / 9f) / CameraAim.Lens;

    readonly GraphicsDevice _device;
    internal GraphicsDevice Device => _device;
    /// <summary>What drew the copy that stands at this place of the world in the last picture, see Culling.Draws.</summary>
    internal List<string> Draws(Batch[] batches, Vector3 inWorld) => _culling.Draws(batches, new(inWorld.X - _origin.X, inWorld.Y - _origin.Y, inWorld.Z));
    /// <summary>Where depth began in the last picture, in meters ahead, see DepthFrom.</summary>
    internal float DepthBegins { get; private set; }
    /// <summary>Where a point of the world was in the last picture, in pixels of the window, and how far ahead. Null: behind the eye.</summary>
    internal Vector3? InWindow(Vector3 inWorld)
    {
        var at = Vector4.Transform(new Vector4(inWorld.X - _origin.X, inWorld.Y - _origin.Y, inWorld.Z, 1), _culling.View.Matrix);
        if (at.W <= 0) return null;
        return new((at.X / at.W + 1) / 2 * _device.PresentationParameters.BackBufferWidth, (1 - at.Y / at.W) / 2 * _device.PresentationParameters.BackBufferHeight, at.W);
    }
    readonly Effect _fx;
    readonly RenderTarget2D _shadow;
    readonly SpriteBatch _sprites;
    readonly Texture2D _white;
    RenderTarget2D? _big, _bigSmall;         // of the main picture, and of the small one
    readonly float[] _mainSplits;
    int _maps = CascadeCount;                // shadow maps of this picture
    readonly FarMaps _far = new();
    readonly bool[] _old = new bool[CascadeCount];                             // the maps that are not drawn in this picture, but read as they are
    Point _size;                             // of this picture, in pixels of the window
    bool _more;                              // the small picture was just drawn, and the counts go on from it
    DynamicVertexBuffer _instances;
    readonly VertexBuffer _screen;
    readonly Culling _culling = new();
    readonly Vector4[] _cascades = new Vector4[CascadeCount];
    Matrix _lightView, _paintedView, _paintedWorld;
    Vector3 _sunNow, _around;                // the shadow maps reach DepthRange / 2 from here
    System.Numerics.Vector2 _origin;         // of the world that the shaders see, and of the view
    readonly Vector4[] _tints = new Vector4[12];                      // light, mid and shade for each kind of Tinted
    readonly Vector3[] _bands = new Vector3[Look.Bands];
    readonly RayStreaks _streaks;
    /// <summary>The shade of the mountains.</summary>
    internal readonly HillMap Hills;
    float _gold;                             // of the light, for the streaks
    readonly EffectPass _solid, _glass, _caster, _outline, _sky, _fading, _nightFade, _ground, _nightGround, _hailGround, _nightHailGround, _inMist, _larger;
    readonly GroundPaint _paint;
    /// <summary>Of the next pictures, from SetTime on.</summary>
    public Haze Haze { get; set; } = Haze.Default;
    /// <summary>The second haze, of the far land, see AirFar in Cel.fx: meters from the eye where it begins, 1 / meters until it is thick, and the most of it. 0: none.</summary>
    public Vector3 FarHaze { get; set; }
    readonly EffectParameter _airFar;
    /// <summary>The towns that are too far away for their models.</summary>
    internal readonly FarBoxes Towns;
    /// <summary>What they turn to with the distance, and w: how far, 0 to 1.</summary>
    public Vector4 TownColor { get; set; }
    /// <summary>How the wind moves the plants in the next pictures.</summary>
    public Sway Sway { get; set; }
    /// <summary>Null: a sky without clouds.</summary>
    public Clouds? Clouds { get; set; }
    /// <summary>Null: no lightning.</summary>
    public Bolts? Bolts { get; set; }
    /// <summary>Null: no rain.</summary>
    public RainBuffers? Rain { get; set; }
    Look _look = Look.Painted();
    readonly EffectParameter _breeze, _rhythm, _swayEnds, _wireWind, _fronts, _gusts, _contour, _riding, _sunk, _behind, _inkFrom, _keep, _leaving, _viewProjection, _depths, _near, _cascadeClip, _cascadeParam, _eye, _ppm, _half, _scale, _right, _up, _forward, _super;
    readonly EffectParameter _lightParam, _sun, _strength, _shadeAt, _fade, _tintLight, _tintMid, _tintShade, _glint, _glintStrength, _glintFrom, _room, _ink, _leafInk, _skyParam, _disc, _discColor, _discSize, _ringSize, _ringOuter, _ringInner, _aloft, _air, _airColor, _airLow, _lightAir;

    internal static readonly VertexDeclaration PlaceDeclaration = new(
        new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2),
        new VertexElement(32, VertexElementFormat.Single, VertexElementUsage.TextureCoordinate, 3));
    static readonly bool Clip = OperatingSystem.IsBrowser();                     // MonoGame can't turn it off there: the page does, see index.html
    static readonly RasterizerState FrontFaces = new() { CullMode = CullMode.CullClockwiseFace, MultiSampleAntiAlias = true, DepthClipEnable = Clip };
    static readonly RasterizerState AllFaces = new() { CullMode = CullMode.None, MultiSampleAntiAlias = true, DepthClipEnable = Clip };
    static readonly RasterizerState BothSides = new() { CullMode = CullMode.None, MultiSampleAntiAlias = true };
    /// <summary>Solids write into the stencil where the picture shows a car, so that the lines around cars know what is behind them.</summary>
    static readonly BlendState NoColor = new() { ColorWriteChannels = ColorWriteChannels.None };
    static readonly DepthStencilState Emptied = new() { DepthBufferFunction = CompareFunction.Always };
    static readonly DepthStencilState Cars = new() { StencilEnable = true, StencilPass = StencilOperation.Replace, ReferenceStencil = 1 };
    static readonly DepthStencilState NoCars = new() { StencilEnable = true, StencilPass = StencilOperation.Replace, ReferenceStencil = 0 };
    static readonly DepthStencilState AroundCars = ByCars(CompareFunction.NotEqual, false), OverCars = ByCars(CompareFunction.Equal, false), AroundCarsWriting = ByCars(CompareFunction.NotEqual, true), OverCarsWriting = ByCars(CompareFunction.Equal, true);
    /// <summary>They compare the 1 of a car, and leave a 2 where the line around a car is, for <see cref="OffCarLines"/>.</summary>
    static DepthStencilState ByCars(CompareFunction where, bool writes) => new() { DepthBufferWriteEnable = writes, StencilEnable = true, StencilFunction = where, ReferenceStencil = 3, StencilMask = 1, StencilWriteMask = 2, StencilPass = StencilOperation.Replace };
    /// <summary>For the lights of the night, which come after the lines: not on the line around a car or the plane. Half of that line lies outside of its
    /// thing, where the depth is that of the town behind it, so the lights of the town shone on the ink (mark 144).</summary>
    internal static readonly DepthStencilState OffCarLines = new() { DepthBufferWriteEnable = false, StencilEnable = true, StencilFunction = CompareFunction.Equal, ReferenceStencil = 0, StencilMask = 2, StencilWriteMask = 0 };
    const float CarLength = 3;               // m. A line that is drawn so much farther away is hidden by the car that it belongs to, and not by the car behind that

    /// <summary>
    /// Lets the glass show through the reflections on it. Alpha isn't written: it stays what the glass below left there, MarkRoom, whatever the opacity.
    /// No blend factor for that: Intel's Arc driver 31.0.101.5007 loses the blend color that MonoGame sets back to white while the blend state of the tire marks is on.
    /// It reports white and blends with 0, so the reflections left 1 - opacity in alpha, and wet tracks, which read it, painted every reflection in their color.
    /// </summary>
    static readonly BlendState Glass = new()
    {
        ColorSourceBlend = Blend.SourceAlpha, ColorDestinationBlend = Blend.InverseSourceAlpha,
        ColorWriteChannels = ColorWriteChannels.Red | ColorWriteChannels.Green | ColorWriteChannels.Blue,
    };

    internal NightLights? Night;
    double _hour;
    Vector3 _airNow;
    bool _night;                             // now

    public int DrawCalls { get; private set; }
    public int Triangles { get; private set; }

    /// <summary>For so many copies in all batches together.</summary>
    [MemberNotNull(nameof(_instances))]
    public void MakeRoom(int copies)
    {
        if (!_culling.MakeRoom(copies) && _instances != null && _instances.VertexCount >= _culling.Places.Length) return;
        _instances?.Dispose();
        _instances = new DynamicVertexBuffer(_device, PlaceDeclaration, VulkanSpike.Some(_culling.Places.Length), BufferUsage.WriteOnly);
    }

    public CelRenderer(GraphicsDevice device, Effect fx, int maxCopies, float sharp = 13)
    {
        _splits = _mainSplits = new[] { Near, sharp, 42, 130, 420 };
        (_device, _fx, _own) = (device, fx, OwnDraws.Of(device));
        _shadow = new RenderTarget2D(device, ShadowSize * CascadeCount, ShadowSize, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
        _sprites = new SpriteBatch(device);
        (_white = new Texture2D(device, 1, 1)).SetData(new[] { Color.White });
        MakeRoom(maxCopies);
        _screen = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), VulkanSpike.Some(4), BufferUsage.WriteOnly);
        _screen.SetData(new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0) });
        _streaks = new RayStreaks(device, fx);
        Hills = new HillMap(device, fx);
        _paint = new GroundPaint(device, fx);
        Towns = new FarBoxes(device, fx);
        (_solid, _glass, _caster, _outline, _sky, _fading, _nightFade, _ground, _nightGround, _hailGround, _nightHailGround, _inMist, _larger) = (Pass("Solid"), Pass("Glass"), Pass("Caster"), Pass("Outline"), Pass("Sky"), Pass("Fade"), Pass("NightFade"), Pass("Ground"), Pass("NightGround"), Pass("HailGround"), Pass("NightHailGround"), Pass("CloudMistLayer"), Pass("Larger"));
        var p = fx.Parameters;
        (_breeze, _rhythm, _swayEnds, _wireWind, _fronts, _gusts) = (p["Breeze"], p["Rhythm"], p["SwayEnds"], p["WireWind"], p["Fronts"], p["Gusts"]);
        (_keep, _contour, _behind, _leaving, _inkFrom) = (p["Keep"], p["Contour"], p["Behind"], p["Leaving"], p["Solid"]);
        (_viewProjection, _cascadeClip, _cascadeParam, _eye, _ppm) = (p["ViewProjection"], p["CascadeClip"], p["Cascades"], p["Eye"], p["PixelsPerMeter"]);
        (_half, _scale, _right, _up, _forward) = (p["HalfViewport"], p["LineScale"], p["RayRight"], p["RayUp"], p["RayForward"]);

        (_lightParam, _sun, _strength, _shadeAt, _fade, _tintLight, _tintMid, _tintShade) = (p["LightView"], p["Sun"], p["SunStrength"], p["ShadeAt"], p["Fade"], p["TintLight"], p["TintMid"], p["TintShade"]);
        (_ringSize, _ringOuter, _ringInner) = (p["RingSize"], p["RingOuter"], p["RingInner"]);
        (_glint, _ink, _leafInk, _skyParam, _disc, _discColor, _discSize) = (p["Glint"], p["Ink"], p["LeafInk"], p["Sky"], p["SunDisc"], p["SunColor"], p["SunSize"]);
        (_air, _airColor, _airLow, _lightAir) = (p["Air"], p["AirColor"], p["AirLow"], p["LightAir"]);
        _airFar = p["AirFar"];
        p["ClearAir"].SetValue(new Vector4(FarAir.Values(Haze.Default), FarAir.Low(Haze.Default).X));
        (_glintStrength, _glintFrom, _room, _aloft) = (p["GlintStrength"], p["GlintFrom"], p["MarkRoom"], p["Aloft"]);
        SetTime(14, Look.Painted());
        _room.SetValue(1f);
        (_depths, _near, _riding, _sunk, _super) = (p["Depths"], p["Near"], p["Riding"], p["Sunk"], p["Super"]);
        p["ShadowSize"].SetValue((float)ShadowSize);
        p["ShadowMap"].SetValue(_shadow);

        EffectPass Pass(string name) => fx.Techniques[name].Passes[0];
    }

    public void Dispose()
    {
        _streaks.Dispose();
        Hills.Dispose();
        Clouds?.Dispose();
        Bolts?.Dispose();
        Towns.Dispose();
        _woods.Dispose();
        foreach (var r in new GraphicsResource?[] { _shadow, _big, _bigSmall, _sprites, _white, _instances, _screen }) r?.Dispose();
    }

    /// <summary>colors: light, mid and shade of each paint, one after the other. The shader gets the three of a paint in one vector, see Paints in Cel.fx.</summary>
    public void SetPaints(Vector4[] colors) => _fx.Parameters["Paints"].SetValue(Packed(colors));

    internal static Vector4[] Packed(Vector4[] colors)
    {
        static float One(Vector4 c) => MathF.Round(c.X * 255) + 256 * MathF.Round(c.Y * 255) + 65536 * MathF.Round(c.Z * 255);       // a float holds it exactly
        var packed = new Vector4[colors.Length / 3];
        for (int i = 0; i < packed.Length; i++) packed[i] = new(One(colors[i * 3]), One(colors[i * 3 + 1]), One(colors[i * 3 + 2]), 0);
        return packed;
    }

    /// <summary>xy in meters, z 0..1 over DepthRange along the sunbeams.</summary>
    internal static Matrix LightSpace(Vector3 sun) => Matrix.CreateLookAt(sun * DepthRange / 2, Vector3.Zero, Vector3.UnitZ) * Matrix.CreateScale(1, 1, -1 / DepthRange);

    /// <summary>The place in the world that the shadow maps are around. It follows the eye in large steps, so it depends on where the eye was before, and a mark keeps it.</summary>
    internal System.Numerics.Vector2 ShadesAround
    {
        get => new(_around.X + _origin.X, _around.Y + _origin.Y);
        set
        {
            _around = new(value.X - _origin.X, value.Y - _origin.Y, 0);
            AimLight();
        }
    }

    void AimLight()
    {
        var there = Matrix.CreateTranslation(-_around);
        _paintedView = there * LightSpace(SunPath.Painted);
        _paintedWorld = Matrix.Invert(_paintedView);
        _lightView = there * LightSpace(_sunNow);
        _lightParam.SetValue(_lightView);
    }

    readonly Look _deepLook = new();

    /// <summary>Puts the sun where it is at an hour, and gives everything the colors of the day.</summary>
    public void SetTime(double hour, Look look)
    {
        if (Night != null && CityCelTest.Night.At(hour)) look = CityCelTest.Night.Stars.Sky(look, _deepLook, hour);
        Vector3 sun = SunPath.Light(hour), disc = SunPath.Disc(hour);
        (_hour, _night) = (hour, Night != null && CityCelTest.Night.At(hour));
        bool moon = Night != null && CityCelTest.Night.Moonlit(hour);
        if (moon) (sun, disc) = (CityCelTest.Night.MoonWay, CityCelTest.Night.MoonSeen);
        Hills.SetTime(hour, !moon);
        _look = look;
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
        _discSize.SetValue(MathF.Cos(SunPath.Radius(disc.Z)));
        _discColor.SetValue(look.Sun);
        // they come and go with the light of the sun, and the moon has none
        float rings = moon ? 0 : SunPath.Strength(hour), radius = SunPath.Radius(disc.Z);
        _ringSize.SetValue(new Vector2(MathF.Cos(radius * SunPath.Outer), MathF.Cos(radius * SunPath.Inner)));
        _ringOuter.SetValue((Vector4)look.Outer * new Vector4(1, 1, 1, rings));
        _ringInner.SetValue((Vector4)look.Inner * new Vector4(1, 1, 1, rings));
        for (int i = 0; i < _bands.Length; i++) _bands[i] = look.Sky[i];
        _skyParam.SetValue(_bands);
        _airNow = FarAir.Color(look, hour);
        if (Clouds != null) _airNow = CityCelTest.Clouds.Air(look, Clouds.Plan, Clouds.Plan.Dark(Clouds.Sky), _airNow);
        _airColor.SetValue(_airNow);
        _airLow.SetValue(FarAir.Low(Haze));
        _airFar.SetValue(FarHaze);
        _lightAir.SetValue(FarAir.Values(FarAir.Lights(Haze)));
        _glint.SetValue(Look.Apply(look.Shadow, new(164 / 255f, 228 / 255f, 236 / 255f)));
        _ink.SetValue(look.Ink);
        _leafInk.SetValue(Look.Apply(look.Shadow, new(14 / 255f, 72 / 255f, 56 / 255f)));
        float gloom = Clouds == null ? 0 : Clouds.Plan.Closed(Clouds.Plan.Dark(Clouds.Sky)) * CityCelTest.Night.Day(hour);
        Vector4 Under(System.Numerics.Vector4 light) => gloom == 0 ? light : Clouds!.Plan.Gloomy(light, gloom);
        (_tints[0], _tints[1], _tints[2]) = (Under(look.Light), Under(look.Mid), Under(look.Shadow));
        _gold = Math.Min(look.Light.W / .55f, 1);
        _tints[3] = _tints[4] = _tints[5] = look.Clouds;
        _tints[6] = _tints[7] = _tints[8] = Under(look.Mountain);
    }

    /// <summary>origin: the point of the world, close by, that view, eye and effects count from. more: something is drawn over it into the same picture, so the caller calls ToWindow after that.
    /// Until then nothing else may be drawn into, or the picture is lost.</summary>
    public void Draw(Batch[] batches, in Matrix view, in Matrix projection, Vector3 eye, EffectBuffers? effects = null, System.Numerics.Vector2 origin = default, SunRays? rays = null, float rayStrength = 0, SpotCircles? circles = null, SmallPicture? small = null, bool more = false)
    {
        if (!_more) DrawCalls = Triangles = 0;
        if (!_more && Tally is { Alone: true }) Tally.Clear();
        if (!_more) _own.Count();
        _more = small != null;
        float super = small is { Inside: false } ? Math.Clamp(Super, 1, 2) : Super;
        _size = small == null ? new(_device.PresentationParameters.BackBufferWidth, _device.PresentationParameters.BackBufferHeight)
            : small.Inside ? new((int)MathF.Round(small.Into.Width / super), (int)MathF.Round(small.Into.Height / super)) : new(small.Into.Width, small.Into.Height);
        _splits = small?.Shadows ?? _mainSplits;
        _maps = _splits.Length - 1;
        if (origin != _origin)
        {
            _around -= new Vector3(origin.X - _origin.X, origin.Y - _origin.Y, 0);
            _origin = origin;
            AimLight();
        }
        _glintFrom.SetValue((float)(((double)origin.X + origin.Y) * .055 % 1));
        Unbind(_device);
        var viewProjection = view * projection;
        const float jump = 512;                                       // seldom, because the texels of the shadow maps shift with it
        if (Math.Abs(eye.X - _around.X) > jump * .75f || Math.Abs(eye.Y - _around.Y) > jump * .75f)
        {
            _around = new(MathF.Round(eye.X / jump) * jump, MathF.Round(eye.Y / jump) * jump, 0);
            AimLight();
        }
        FitCascades(view, projection);
        Array.Clear(_old);
        if (small == null) _far.Choose(new(_lightView, _origin, batches, Hills.Shown, _night), _culling.Ends(viewProjection, eye), _cascades, _old);
        _paint.Apply(origin, effects?.Time ?? 0);                      // before the shadows: what floats moves, and what grows bends close to the eye
        _eye.SetValue(eye);
        _breeze.SetValue(Sway.Breeze);
        _rhythm.SetValue(Sway.Rhythm);
        _swayEnds.SetValue(Sway.Ends);
        _wireWind.SetValue(Sway.Wires);
        _fronts.SetValue(Sway.Fronts);
        _gusts.SetValue(Sway.Gusts);
        _culling.Find(batches, new(viewProjection, eye, projection.M22 * _size.Y / 2, (float)_size.X / _size.Y, _origin, _lightView, _sunNow, _cascades, _maps, _night, _old, Sway.Most, Farther(projection.M22 * _size.Y / 2, super)), Hills, small);
        if (WoodsDraws.Apart) { foreach (var b in batches) if (b.Full > 0 && b.Shown > 0) Fix(b); }
        else if (small == null) _woods.Fit(batches, _origin);
        if (_instances.VertexCount < _culling.Places.Length) MakeRoom(0);              // batches that share their outlines came, see LineKin
        int filled = Crash.OnPurpose ? _culling.Places.Length + 1 : _culling.Count;
        // SetData throws when it is given nothing: a frame with nothing in the view or in the shadows, see Tests/empty.py
        if (filled > 0)
        {
            try { _instances.SetData(_culling.Places, 0, filled, SetDataOptions.Discard); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                // MonoGame only says that a size is wrong. Which ones they were names the cause, see issue 79
                throw new InvalidOperationException(Crash.Filling("the places of everything drawn (CelRenderer._instances)", _instances.VertexCount, _culling.Places.Length, filled, batches.Length), e);
            }
        }

        if (Tally != null && small == null) foreach (var b in batches) Tally.Saw(b.Model.Name, b.Full > 0 ? b.Shown : b.Found.End - b.Found.Start);
        if (_night) Counted("lights at night", Night!.Prepare(_hour, eye, new(-view.M13, -view.M23, -view.M33), origin, Haze));

        if (Clouds == null) CityCelTest.Clouds.None(_fx);
        else Counted("shadows of clouds", Clouds.Prepare(origin, _sunNow, _look, Haze, _airNow));

        effects?.FindPuffs(eye, _culling.View, origin);
        var smoke = effects?.Smoke;

        SlowFrames.Did(FramePart.Find);
        // ---- shadows: every cascade side by side in one texture
        _device.SetRenderTarget(_shadow);
        bool some = Array.IndexOf(_old, true) >= 0 || small != null;          // the others stay
        if (!some) _device.Clear(Color.White);
        for (int c = 0; c < _maps; c++)
        {
            if (_old[c]) continue;
            _device.Viewport = new Viewport(c * ShadowSize, 0, ShadowSize, ShadowSize);
            if (Tally != null) _pass = (small != null ? "mirror shadow " : "shadow ") + c;
            if (some) Empty();
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = BothSides;
            _cascadeClip.SetValue(new Vector4(_cascades[c].X, _cascades[c].Y, _cascades[c].Z * 2, 0));
            Apply(_caster);
            bool rides = false;
            foreach (var b in batches)
                if (b.CastsShadow && c < b.ShadowMaps && b.ShadowCount[c] > 0)
                {
                    if ((b.Moves && small == null && FarMaps.Has(c)) != rides)
                    {
                        _riding.SetValue((rides = !rides) ? 1f : 0);
                        Apply(_caster);
                    }
                    var model = b.Caster(c).Model;
                    Tally?.By(b, b.Casters);
                    if (model.Sections.Length == 0) Instanced(model.Solid, model.CasterIndex, model.CastersFrom(_cascades[c].W), b.ShadowStart[c], b.ShadowCount[c]);        // nothing smaller than a texel
                    else if (model.Ground && NoLandShadows) { }
                    else if (model.Ground)
                    {
                        _sunk.SetValue(Batch.SetLand);
                        Apply(_caster);
                        foreach (var (from, count) in b.ShadowRuns[c]) Instanced(model.Solid, model.SolidIndex, count, b.ShadowStart[c], 1, from);
                        _sunk.SetValue(0f);
                        Apply(_caster);
                    }
                    else foreach (var (from, count) in b.ShadowRuns[c]) Instanced(model.Solid, model.SolidIndex, count, b.ShadowStart[c], 1, from);       // what stands along a road, see LandMesh.Alongside
                }
            _riding.SetValue(0f);
            // the last one shows places so far away that smoke is hardly seen there
            if (smoke is { } cloud && c < CascadeCount - 1 && Casts(Vector3.Transform(cloud.Center, _lightView), cloud.Radius, _cascades, c, _culling.SidesOf(c))) Counted("smoke", effects!.DrawSmokeShadow(), 0, true);
        }

        SlowFrames.Did(FramePart.Shadows);
        // ---- the scene
        var (across, down) = small == null ? Picture : small.Inside ? new(small.Into.Width, small.Into.Height) : new((int)MathF.Round(_size.X * super), (int)MathF.Round(_size.Y * super));
        ref var big = ref small == null ? ref _big : ref _bigSmall;
        if (big == null || big.Width != across || big.Height != down || big.MultiSampleCount != Samples)
        {
            big?.Dispose();
            big = new RenderTarget2D(_device, across, down, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, Samples, RenderTargetUsage.DiscardContents);
        }
        _device.SetRenderTarget(big);
        var vp = _device.Viewport;
        _device.Clear(Color.Black);
        var turn = view;
        turn.Translation = Vector3.Zero;
        _viewProjection.SetValue(turn * projection);
        float start = DepthFrom(_culling.Closest);
        if (small == null) DepthBegins = start;
        _near.SetValue(start);
        _depths.SetValue(Depths(start, projection.M43 / (projection.M33 + 1)));
        _cascadeParam.SetValue(_cascades);
        _ppm.SetValue(projection.M22 * vp.Height / 2);
        _half.SetValue(new Vector2(vp.Width, vp.Height) / 2);
        _super.SetValue(super);
        _scale.SetValue(small == null ? vp.Height / 720f * (Stage.Now?.Lines ?? 1) : super * .8f * _device.PresentationParameters.BackBufferHeight / 720f);      // lines nearly as wide as in the main picture
        _right.SetValue(new Vector3(view.M11, view.M21, view.M31) / projection.M11);
        _up.SetValue(new Vector3(view.M12, view.M22, view.M32) / projection.M22);
        _forward.SetValue(new Vector3(-view.M13, -view.M23, -view.M33));

        _device.RasterizerState = FrontFaces;
        _device.DepthStencilState = NoCars;
        effects?.Prepare();
        if (effects != null) effects.Night = _night;
        Hills.Apply(origin);
        _device.BlendState = BlendState.Opaque;
        bool counts = Coloring != null && small == null;
        bool sheers = false;                     // something that is see-through by itself is in view
        if (counts) Coloring!.Begin();
        Solids(false);
        if (counts)
        {
            Coloring!.End();
            Colorings = 1.0 / across / down / big.MultiSampleCount;
        }
        if (small == null) FarOnes();
        Fading();
        _device.BlendState = Glass;
        Solids(true);

        void Solids(bool glass, bool sheer = false)
        {
            if (Tally != null) _pass = (small != null ? "mirror " : "") + (sheer ? "see-through" : glass ? "glass" : "solid");
            int tinted = -1;
            float strength = -1;
            bool own = false, ground = false, rides = false, lies = false, hails = Rain?.Lies > 0;
            int parts = glass ? batches.Length : NearFirst(batches);
            for (int n = 0; n < parts; n++)
            {
                var (b, part) = glass ? (batches[n], 0) : (batches[(int)(_order[n] >> 8 & 0xffffff)], (int)(_order[n] & 0xff));
                if (glass && b.Sheer != sheer)
                {
                    for (int k = 0; k < LineBands.Length && b.Sheer && b.GlintStrength > 0 && !sheers; k++) sheers = b.ViewCount[k] > 0;
                    continue;
                }
                _device.DepthStencilState = sheer ? DepthStencilState.DepthRead : b.Model.Car || b.Tinted == Tinted.Lamp ? Cars : NoCars;      // a lit blinker lies on its car
                if (glass && b.Model.Reflections == b.Model.Triangles || b.Full > 0 && (glass || b.Shown == 0)) continue;
                int t = (int)b.Tinted * 3;
                if (t != tinted || b.GlintStrength != strength || _night && b.Own != own || b.Model.Ground != ground || b.Moves != rides || hails && b.Model.Land != lies)
                {
                    _riding.SetValue((rides = b.Moves) ? 1f : 0);
                    if (_night) Night!.Own(own = b.Own);
                    (tinted, strength) = (t, b.GlintStrength);
                    _aloft.SetValue(b.Tinted == Tinted.Clouds ? 1e5f : 0);            // clouds stand higher than any shade
                    _air.SetValue(b.Tinted == Tinted.Clouds ? Vector3.Zero : FarAir.Values(b.Tinted == Tinted.Lamp ? FarAir.Lights(Haze) : Haze));     // clouds belong to the sky
                    _airFar.SetValue(b.Tinted == Tinted.Clouds ? Vector3.Zero : FarHaze);
                    _tintLight.SetValue(_tints[t]);
                    _tintMid.SetValue(_tints[t + 1]);
                    _tintShade.SetValue(_tints[t + 2]);
                    // the painted reflections show the bright sky of the day
                    _glintStrength.SetValue(_night && b.Tinted == Tinted.City && !sheer ? strength * MathHelper.Lerp(1, .22f, CityCelTest.Night.Lamps(_hour)) : strength);
                    (ground, lies) = (b.Model.Ground, b.Model.Land);
                    bool white = hails && lies;
                    Apply(glass ? _glass : _night && t == 0 ? (ground || white) && CityCelTest.Night.Pools && CityCelTest.Night.Beam ? white ? _nightHailGround : _nightGround : Night!.Solid : white ? _hailGround : ground ? _ground : _solid);
                }
                Tally?.By(b, null);
                if (b.Full > 0 && !WoodsDraws.Apart)
                {
                    // all squares together, when the first one with this model comes
                    if (_woods.With(b) is not { } kind) continue;
                    var places = _woods.Buffer(_device, PlaceDeclaration);
                    Instanced(b.Model.Solid, b.Model.SolidIndex, b.Model.Triangles, kind.Start, kind.Round, 0, places);
                    Instanced(b.Far!.Solid, b.Far.SolidIndex, b.Far.Triangles, kind.Start + kind.Round, kind.Plain, 0, places);
                    continue;
                }
                if (b.Full > 0)
                {
                    Instanced(b.Model.Solid, b.Model.SolidIndex, b.Model.Triangles, 0, b.Round, 0, b.Fixed);
                    Instanced(b.Far!.Solid, b.Far.SolidIndex, b.Far.Triangles, b.Round, b.Shown - b.Round, 0, b.Fixed);
                    continue;
                }
                var triangles = glass ? b.LodReflections : b.LodTriangles;
                for (int k = part, first = k; k < LineBands.Length && (glass || first == part); first = k)
                {
                    int copies = 0;
                    for (; k < LineBands.Length && b.At(k) == b.At(first) && triangles[k] == triangles[first]; k++) copies += b.ViewCount[k];
                    var model = b.At(first);
                    if (first >= b.FarFrom) Tally?.By(b, b.Afar);
                    if (model.Sections.Length == 0 || copies == 0) Instanced(model.Solid, model.SolidIndex, triangles[first], b.ViewStart[first], copies, glass ? model.Reflections : 0);
                    else foreach (var (from, count) in b.Runs) Instanced(model.Solid, model.SolidIndex, count, b.ViewStart[first], 1, from);
                }
            }
            _riding.SetValue(0f);
        }

        void FarOnes()
        {
            _device.DepthStencilState = NoCars;
            _tintLight.SetValue(_tints[0]);
            _tintMid.SetValue(_tints[1]);
            _tintShade.SetValue(_tints[2]);
            _aloft.SetValue(0f);
            _air.SetValue(FarAir.Values(Haze));
            _airFar.SetValue(FarHaze);
            if (_night) Night!.Own(false);
            int towns = Towns.Draw(origin, eye, _culling.View, _ppm.GetValueSingle() / super / Culling.Smallest, TownColor, _night);
            Counted("far towns", towns, Towns.Triangles);
        }

        // trees that change their model, and buildings that become a box: first the one that goes, then the one that comes. The boxes are drawn already
        void Fading()
        {
            _device.DepthStencilState = NoCars;
            if (Tally != null) _pass = small != null ? "mirror fading" : "fading";
            if (!Array.Exists(batches, b => b.ViewCount[^1] + b.ViewCount[^2] + b.ViewCount[^3] > 0)) return;
            _tintLight.SetValue(_tints[0]);
            _tintMid.SetValue(_tints[1]);
            _tintShade.SetValue(_tints[2]);
            _aloft.SetValue(0f);
            _air.SetValue(FarAir.Values(Haze));
            _airFar.SetValue(FarHaze);
            if (_night) Night!.Own(false);
            foreach (int keep in new[] { 1, -1 })
            {
                _keep.SetValue((float)keep);
                Apply(_night ? _nightFade : _fading);
                foreach (var b in batches)
                    for (int c = 0; c < 3; c++)
                    {
                        int level = FarBand + c - (keep > 0 ? 1 : 0);
                        if (c == 1 && keep < 0 && (b.Small || !b.Trees)) continue;                         // nothing comes
                        Tally?.By(b, b.Afar);
                        if (b.ViewCount[LineBands.Length + c] is > 0 and var n) Instanced(b.At(level).Solid, b.At(level).SolidIndex, b.LodTriangles[level], b.ViewStart[LineBands.Length + c], n);
                    }
            }
        }

        _device.RasterizerState = AllFaces;
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        SlowFrames.Did(FramePart.Solids);
        Counted("marks on the road", effects?.DrawMarks() ?? 0);
        SlowFrames.Did(FramePart.Marks);
        if (Clouds != null)
        {
            int clouds = Clouds.Draw(origin, eye, _culling.View, _ppm.GetValueSingle() / super, projection.M43 / (projection.M33 + 1), small != null);
            Counted("clouds", clouds, Clouds.Triangles);
            _device.RasterizerState = AllFaces;
        }
        SlowFrames.Did(FramePart.Clouds);
        _device.DepthStencilState = DepthStencilState.DepthRead;
        (_night ? Night!.Sky : _sky).Apply();
        _device.SetVertexBuffer(_screen);
        _device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
        Counted("sky", 1);
        if (_night)
        {
            _device.BlendState = BlendState.AlphaBlend;
            Counted("stars", Night!.DrawStars());
            _device.BlendState = BlendState.Opaque;
        }
        Counted("clouds", Clouds?.DrawCover(origin, eye, _sunNow, _screen) ?? 0);
        Counted("lightning", Bolts?.Draw(origin, eye, projection.M22 * 360) ?? 0);

        _aloft.SetValue(0f);
        _air.SetValue(FarAir.Values(Haze));
        _airFar.SetValue(FarHaze);
        SlowFrames.Did(FramePart.Sky);
        // puffs are solid and hide the lines behind them, so they come before them
        _tintLight.SetValue(_tints[0]);
        _tintShade.SetValue(_tints[2]);
        Counted("smoke", effects?.DrawPuffs() ?? 0);
        Counted("ground circles", circles?.DrawGround(origin) ?? 0);

        _device.BlendState = BlendState.AlphaBlend;
        // Ink never writes depth: it is soft at its rim, and the rim of one edge's line would cut a seam into the line of the next edge (mark 140).
        // The line around a car comes after the other lines, which lay on its outer half: those of a town far behind the plane are pale from the air
        // (mark 143). Half of it lies outside of the car, where something see-through that comes later and is behind the car would cover it. So before
        // dust or the rim of a circle, the pixels that are ink by more than half write depth in draws of their own. The thin lines of other things don't
        bool writes = (effects?.HasDust ?? false) || (circles?.HasRims ?? false);
        Outlines(false, DepthStencilState.DepthRead, 0);
        // buildings that turn into boxes
        _leaving.SetValue(1f);
        Apply(_outline);
        foreach (var b in batches)
            if (!b.Trees && b.ViewCount[^2] > 0 && b.At(LineBands.Length - 1) is { Lines: not null } model && (Tally == null || By(b, b.Afar))) Instanced(model.Lines, model.LineIndex!, b.LodEdges[^1] * 2, b.ViewStart[^2], b.ViewCount[^2]);
        _leaving.SetValue(0f);
        _contour.SetValue(1f);
        Outlines(true, AroundCars, 0);
        Outlines(true, OverCars, CarLength);
        if (writes)
        {
            _device.BlendState = NoColor;
            _inkFrom.SetValue(.5f);
            Outlines(true, AroundCarsWriting, 0);
            Outlines(true, OverCarsWriting, CarLength);
            _inkFrom.SetValue(0f);
            _device.BlendState = BlendState.AlphaBlend;
        }
        _contour.SetValue(0f);
        Counted("ground circles", circles?.DrawRims(origin) ?? 0);
        Counted("dust", effects?.DrawDust() ?? 0);
        if (sheers)
        {
            // What is see-through by itself comes after all that is seen through it, and hides nothing. Its faces are closed shapes, so without their backs none covers another
            (_device.BlendState, _device.RasterizerState) = (Glass, FrontFaces);
            Solids(true, true);
            (_device.BlendState, _device.RasterizerState, _device.DepthStencilState) = (BlendState.AlphaBlend, AllFaces, DepthStencilState.DepthRead);
            _aloft.SetValue(0f);
            _air.SetValue(FarAir.Values(Haze));
            _tintLight.SetValue(_tints[0]);
            _tintShade.SetValue(_tints[2]);
        }

        void Outlines(bool contour, DepthStencilState where, float behind)
        {
            if (Tally != null) _pass = (small != null ? "mirror " : "") + (contour ? "lines of cars" : "lines");
            _device.DepthStencilState = where;
            _behind.SetValue(behind);
            Apply(_outline);
            foreach (var b in batches)
            {
                if (b.Outlined is { Length: 0 }) continue;                        // another one draws them, see LineKin
                var (starts, copies) = b.Outlined == null ? (b.ViewStart, b.ViewCount) : (b.LineStart, b.LineCount);
                for (int k = 0; k < LineBands.Length && b.Full == 0 && (b.Model.Car || !contour);)
                {
                    if (copies[k] == 0) { k++; continue; }
                    int n = 0, first = k, end = k + 1;
                    Tally?.By(b, b.Outlined ?? (first >= b.FarFrom ? b.Afar : null));
                    while (end < LineBands.Length && b.At(end) == b.At(first)) end++;
                    for (end = LinesUntil(b.LodEdges, copies, first, end); k < end; k++) n += copies[k];
                    if (b.At(first) is { Lines: not null } model) Instanced(model.Lines, model.LineIndex!, b.LodEdges[first] * 2, starts[first], n);
                }
            }
        }

        SlowFrames.Did(FramePart.Lines);
        if (_night) Counted("lights at night", Night!.DrawPoints(eye, origin));
        if (rays != null && rayStrength > 0) Counted("rays of the sun", _streaks.Draw(rays, rayStrength, _gold));

        SlowFrames.Did(FramePart.Finish);
        if (small == null) Counted("rain", Rain?.Draw() ?? 0);
        SlowFrames.Did(FramePart.Rain);

        if (Clouds is { Mist: > 0 })
        {
            Counted("clouds", Clouds.DrawClose());
            _device.RasterizerState = AllFaces;
            // evenly over everything, near or far
            _device.DepthStencilState = DepthStencilState.None;
            _device.BlendState = BlendState.NonPremultiplied;
            _inMist.Apply();
            _device.SetVertexBuffer(_screen);
            _device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
            Counted("mist", 1);
        }

        if (small != null)
        {
            _device.SetRenderTarget(small.Into);
            small.Finish(big);
            Capture.ToScreen(_device);
            Counted("mirror to the picture", 2);
            return;
        }

        if (!more) ToWindow();
    }

    /// <summary>The picture without a scene, black, for what fills the window by itself: the map. The caller draws into it and calls ToWindow after that.</summary>
    public void Blank()
    {
        var (across, down) = Picture;
        if (_big == null || _big.Width != across || _big.Height != down || _big.MultiSampleCount != Samples)
        {
            _big?.Dispose();
            _big = new RenderTarget2D(_device, across, down, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, Samples, RenderTargetUsage.DiscardContents);
        }
        _device.SetRenderTarget(_big);
        _device.Clear(Color.Black);
    }

    /// <summary>The picture, at the size of the window.</summary>
    public void ToWindow()
    {
        var size = _device.PresentationParameters;
        Capture.ToScreen(_device);
        if (_big.Width < size.BackBufferWidth)
        {
            (_device.BlendState, _device.DepthStencilState, _device.RasterizerState) = (BlendState.Opaque, DepthStencilState.None, RasterizerState.CullNone);
            _fx.Parameters["SmallMap"].SetValue(_big);
            _fx.Parameters["SmallSize"].SetValue(new Vector2(_big.Width, _big.Height));
            _larger.Apply();
            _device.SetVertexBuffer(_screen);
            _device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, 2);
        }
        else
        {
            _sprites.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
            _sprites.Draw(_big, new Rectangle(0, 0, size.BackBufferWidth, size.BackBufferHeight), Color.White);
            _sprites.End();
        }
        Counted("to the window", 1);
        AtWindow = _device.Metrics.DrawCount;
    }

    /// <summary>For tests: how many draws the frame had when the picture was on the window. What is drawn after that is as sharp as the window, whatever the sharpness is.</summary>
    internal long AtWindow { get; private set; }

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

    /// <summary>For --costs: counts the samples that the solids of the main picture color. Times Colorings: how often a pixel is colored on average, those of the sky with 0.</summary>
    internal OcclusionQuery? Coloring;
    internal double Colorings { get; private set; }

    ulong[] _order = [];                     // what is drawn: from the top a distance (a positive float sorts as its bits do), the number of its batch, and its first level of detail

    /// <summary>
    /// Puts what stands on the ground in order by its closest copy, then the ground, so that the graphics card doesn't color what something closer covers later. The picture is the same.
    /// One entry for each draw, as the levels of a batch are far apart. Returns how many.
    /// What stands is drawn kind by kind, the kind with the closest thing first: all that Solids draws with the same uniforms and states. Between two kinds MonoGame has to draw,
    /// which costs several times as much as OwnDraws, and cars among houses changed the kind at every turn.
    /// </summary>
    int NearFirst(Batch[] batches)
    {
        if (_order.Length < batches.Length * LineBands.Length) (_order, _kind) = (new ulong[batches.Length * LineBands.Length], new byte[batches.Length * LineBands.Length]);
        Span<int> kinds = stackalloc int[Kinds];
        Span<float> nearest = stackalloc float[Kinds];
        Span<byte> rank = stackalloc byte[Kinds];
        int n = 0, count = 0;
        for (int i = 0; i < batches.Length; i++)
        {
            var b = batches[i];
            // the finer land lies on the ground of a town, and the woods far away stand behind both
            // what stands along a road has sections too, but stands on the ground as a thing
            bool stands = b.Model.Sections.Length > 0 && !b.Model.Ground && b.CastsShadow;
            float ground = b.Full > 0 ? 3e9f : stands ? 0 : b.Model.Sections.Length > 0 ? 1e9f : b.Model.Ground ? 2e9f : 0;
            for (int k = 0; k < LineBands.Length;)
            {
                int first = k, copies = 0;
                float near = float.MaxValue;
                for (; k < LineBands.Length && b.At(k) == b.At(first) && b.LodTriangles[k] == b.LodTriangles[first]; k++)
                    if (b.ViewCount[k] > 0) (copies, near) = (copies + b.ViewCount[k], Math.Min(near, b.Near[k]));
                if (b.Full == 0 && copies == 0) continue;
                float far = ground > 0 ? ground : b.Own ? 0 : stands ? b.NearRun : near;
                int kind = Kinds;                                     // the ground: after everything, in the order it had
                if (ground == 0)
                {
                    int key = HashCode.Combine((int)b.Tinted, b.GlintStrength, b.Own, b.Moves, b.Model.Land, b.Model.Car || b.Tinted == Tinted.Lamp);
                    for (kind = 0; kind < count && kinds[kind] != key; kind++) { }
                    if (kind == Kinds) kind--;                      // more kinds than there is room for: the last ones are drawn mixed, as all were before
                    else if (kind == count) (kinds[count++], nearest[kind]) = (key, far);
                    nearest[kind] = Math.Min(nearest[kind], far);
                }
                _kind[n] = (byte)kind;
                // a positive float sorts as its bits do, also without the last four
                _order[n++] = (ulong)(BitConverter.SingleToUInt32Bits(far) >> 4) << 32 | (uint)i << 8 | (uint)first;
                if (b.Full > 0) break;
            }
        }
        for (int k = 0; k < count; k++)
        {
            rank[k] = 0;
            for (int o = 0; o < count; o++) if (nearest[o] < nearest[k] || nearest[o] == nearest[k] && o < k) rank[k]++;
        }
        for (int k = 0; k < n; k++) _order[k] |= (ulong)(_kind[k] == Kinds ? Kinds : rank[_kind[k]]) << 60;
        Array.Sort(_order, 0, n);
        return n;
    }

    const int Kinds = 15;
    byte[] _kind = [];

    /// <summary>A draw of outlines may carry so many edges more than its copies need, in all.</summary>
    internal const int ExtraEdges = 3000;

    /// <summary>Outlines: the level after the last one that goes into the draw of level first, with the edges of that one. Each level in a draw of its own costs more than a few edges that the shader has faded out.
    /// A level without edges has no draw, so it never comes along. end: where another model begins.</summary>
    internal static int LinesUntil(ReadOnlySpan<int> edges, ReadOnlySpan<int> copies, int first, int end)
    {
        int k = first + 1;
        for (long extra = 0; k < end && edges[k] > 0 && edges[k] <= edges[first] && (extra += (long)(edges[first] - edges[k]) * copies[k]) <= ExtraEdges; k++) ;
        return k;
    }

    void Instanced(VertexBuffer vertices, IndexBuffer indices, int triangles, int start, int count, int from = 0, VertexBuffer? places = null)
    {
        if (count == 0 || triangles == 0) return;
        places ??= _instances;
        bool theirs = !_own.Instanced(vertices, indices, places, start, from * 3, triangles, count);
        DrawCalls++;
        Triangles += triangles * count;
        Tally?.Add(_pass, vertices.Name ?? "?", triangles, count, theirs);
    }

    /// <summary>
    /// Takes away the textures that whoever drew before has left in the slots. A shader sets the slots it reads and leaves the others as they are. MonoGame's OpenGL keeps how a texture
    /// is read with the texture, so one that is left in two slots which read differently is set up again for each of them at every draw, about 10 calls each: the interface's
    /// white point stayed in three slots through all shadow maps.
    /// </summary>
    internal static void Unbind(GraphicsDevice device)
    {
        for (int i = 0; i < Slots; i++) if (device.Textures[i] != null) device.Textures[i] = null;
    }
    const int Slots = 16;

    /// <summary>Before the draws of Instanced, in place of pass.Apply(): OwnDraws has to know of it.</summary>
    void Apply(EffectPass pass)
    {
        pass.Apply();
        _own.Applied(pass);
    }

    readonly OwnDraws _own;
    readonly WoodsDraws _woods = new();
    /// <summary>The draws and triangles of this frame that MonoGame's Metrics don't have, see OwnDraws.</summary>
    internal (int Draws, int Triangles) Own => (_own.Draws, _own.Triangles);

    /// <summary>For --costs --list: what each pass draws, by model. Null while nobody asks.</summary>
    internal static DrawTally? Tally;
    string _pass = "";

    /// <summary>Draws that belong to no model: each kind of them is a row of the tally.</summary>
    void Counted(string what, int draws, int triangles = 0, bool shadow = false)
    {
        DrawCalls += draws;
        Triangles += triangles;
        Tally?.Other(what, draws, triangles, shadow);
    }

    static bool By(Batch b, Batch[]? kin)
    {
        Tally!.By(b, kin);
        return true;
    }

    /// <summary>Empties the shadow map that is drawn next, and only that one. Clear empties all of the texture.</summary>
    void Empty()
    {
        _sprites.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, Emptied, BothSides);
        _sprites.Draw(_white, new Rectangle(0, 0, ShadowSize, ShadowSize), null, Color.White, 0, Vector2.Zero, SpriteEffects.None, .99999f);
        _sprites.End();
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

    /// <summary>The trees of a square far away, on the graphics card.</summary>
    void Fix(Batch b)
    {
        if (b.Fixed != null && b.FixedFrom == _origin) return;
        var shift = new Vector3(b.From.X - _origin.X, b.From.Y - _origin.Y, 0);
        var places = new Copy[b.Places.Length];
        for (int i = 0; i < places.Length; i++) places[i] = b.Places[i].By(shift);
        (b.Fixed ??= new VertexBuffer(_device, PlaceDeclaration, VulkanSpike.Some(places.Length), BufferUsage.WriteOnly)).SetData(places);
        b.FixedFrom = _origin;
    }

    /// <summary>For tests: also what stands in the shade of hills throws a shadow.</summary>
    internal static bool AllShadows;
    /// <summary>For tests: the land throws no shadows, so that a picture with them shows which ones it does throw.</summary>
    internal static bool NoLandShadows;

    /// <summary>
    /// Can a ball throw a shadow on something in the view that takes its shadows from cascade c? at: as the sun sees it. Pixels take the sharpest cascade
    /// they are in, but far ones never the third (FarModels in Cel.fx), so what is well inside a sharper one isn't needed in this one.
    /// moves: how far that one can move until this one is drawn again.
    /// </summary>
    internal static bool Casts(Vector3 at, float radius, Vector4[] cascades, int c, List<Vector4> sides, float moves = 0)
    {
        var own = cascades[c];
        radius += 4 * own.W;                                            // the filter reaches a few texels
        float half = .5f / own.Z + radius;
        if (Math.Abs(at.X - own.X) > half || Math.Abs(at.Y - own.Y) > half) return false;
        if (c > 0)
        {
            var sharper = cascades[c == CascadeCount - 1 ? c - 2 : c - 1];
            float inside = .49f / sharper.Z - radius - moves;
            if (Math.Abs(at.X - sharper.X) < inside && Math.Abs(at.Y - sharper.Y) < inside) return false;
        }
        foreach (var side in sides) if (side.X * at.X + side.Y * at.Y + side.Z * (at.Z * DepthRange - Deeper * own.W) > side.W + radius) return false;
        return true;
    }

    /// <summary>A pixel compares its depth in the shadow map with what a slope has a few texels away (Sunlight in Cel.fx), so what is up to so many texels farther down the beam can still count.</summary>
    internal const float Deeper = 32;

    /// <summary>
    /// What limits the things whose shadow can be in view: for each side the way out as the sun sees it, z in meters down the beam, and how far out it is. First the outline of the view, then
    /// the sides of the view through which the beams leave it: what is outside of those has its shadow outside, too. ends: the eye and the four far corners, in turn.
    /// </summary>
    internal static void Outline(ReadOnlySpan<Vector3> ends, in Matrix light, List<Vector4> sides)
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
                if (most < at + .01f) sides.Add(new(away, 0, most));
            }
        Span<Vector3> space = stackalloc Vector3[ends.Length];
        for (int i = 0; i < space.Length; i++) space[i] = Vector3.Transform(ends[i], light) * new Vector3(1, 1, DepthRange);
        for (int i = 1; i < space.Length; i++)
        {
            var away = Vector3.Normalize(Vector3.Cross(space[i] - space[0], space[i % (space.Length - 1) + 1] - space[0]));
            if (Vector3.Dot(away, space[(i + 1) % (space.Length - 1) + 1] - space[0]) > 0) away = -away;
            if (away.Z > 0) sides.Add(new(away, Vector3.Dot(away, space[0])));
        }
    }
}
