using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>A town as boxes, one for each building, for where its models are too far away. No graphics.</summary>
sealed class FarTown(Layout hub, Flat from, FarTown.Box[] boxes)
{
    public Layout Hub => hub;
    /// <summary>The point of the world that the boxes count from.</summary>
    public Flat From => from;
    public Box[] Boxes => boxes;
    public readonly BoundingSphere Around = BoundingSphere.CreateFromPoints(boxes.Select(b => new Vector3(b.Model.X, b.Model.Y, b.Model.Z)));
    public readonly float Largest = boxes.Max(b => b.Model.W), Smallest = boxes.Min(b => b.Model.W);

    /// <summary>Model: the ball around the model it stands for, as Batch has it, w: its radius. Foot: the middle of the box on the ground, w: its heading. Size: half its width and depth, and its height. The alpha of WallMid: how much of the walls is glass.</summary>
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct Box
    {
        public Vector4 Model, Foot;
        public Vector3 Size;
        public Color WallLight, WallMid, WallShade, RoofLight, RoofMid, RoofShade;
    }
}

/// <summary>
/// Beyond some distance the buildings of a town are drawn as boxes, by day and by night. Each has the average colors of its model from the side and from above, so that nobody sees it change.
/// A building changes on its own, before the distance where the culling leaves out its model. On the way there both are drawn, each with a share of the pixels, as trees do: see Batch.Boxed and BoxIn in Cel.fx.
/// </summary>
static class FarTowns
{
    /// <summary>m from the eye. All models of a town are there well before that, see Surroundings.Far.</summary>
    public const float From = 3400;
    /// <summary>m that a box goes into the ground, which is rougher far away.</summary>
    const float Deep = 3;

    public static bool Has(string piece) => Catalog.IsBuilding(piece) || Catalog.Kind(piece) == "tower";

    /// <summary>In short steps, see Beside. place: where the copy of a piece stands, counted from a point. atOnce: the game waits for it, so the models are read on all processors.</summary>
    public static IEnumerable<FarTown?> Of(Region region, Palette palette, Flat from, Func<Layout, Piece, Vector4> place, bool atOnce = false)
    {
        var shapes = new Dictionary<string, Shape>();
        if (atOnce && !Beside.Alone)
        {
            var names = region.Hubs.SelectMany(h => h.Pieces).Select(p => p.Name).Distinct().Where(Has).ToArray();
            shapes = names.Zip(Beside.Each(names.Length, i => new Shape(names[i], palette))).ToDictionary();
        }
        foreach (var hub in region.Hubs)
        {
            var boxes = new List<FarTown.Box>();
            foreach (var p in hub.Pieces)
            {
                if (!Has(p.Name)) continue;
                if (!shapes.TryGetValue(p.Name, out var shape))
                {
                    shapes[p.Name] = shape = new Shape(p.Name, palette);
                    yield return null;
                }
                boxes.Add(shape.At(place(hub, p), p, palette));
            }
            if (boxes.Count > 0) yield return new FarTown(hub, from, boxes.ToArray());
        }
    }

    /// <summary>What a box takes from its model.</summary>
    sealed class Shape
    {
        readonly BoundingBox _model;
        readonly Vector3 _min, _max;
        // as seen from the side and from above, and in that of what each paint of a copy covers, or none: its colors times their area, and its area
        readonly Vector3[,,] _colors = new Vector3[2, 4, 3];
        readonly float[,] _areas = new float[2, 4];
        readonly byte _glass;                                         // its share of the sides

        public Shape(string piece, Palette palette)
        {
            var file = new MeshFile(CityFiles.Model(piece), palette);
            _model = file.Box;
            if (CityFiles.HasFar(piece)) file = new MeshFile(CityFiles.Model("far_" + piece), palette);
            var (v, ix) = (file.Corners, file.Index);
            bool[] panes = file.Are("glassdark", "glass", "towerglass");
            float glass = 0;
            var corners = new List<(Vector3 At, float Area)>();
            for (int i = 0; i < ix.Length; i += 3)
            {
                ref var c = ref v[ix[i]];
                Vector3 a = c.Position, b = v[ix[i + 1]].Position, d = v[ix[i + 2]].Position, across = Vector3.Cross(b - a, d - a);
                float area = across.Length();
                // what lies on the ground is no part of the building, and what looks down is not seen
                if (area < 1e-6f || Math.Max(a.Z, Math.Max(b.Z, d.Z)) < 1 || across.Z < -.5f * area || Palette.IsReflection(c)) continue;
                foreach (var p in new[] { a, b, d }) corners.Add((p, area));
                int paint = c.Mid.A is < 4 and var slot ? slot : 0;
                float side = new Vector2(across.X, across.Y).Length();
                if (panes[file.Of[ix[i]]]) glass += side;
                // of what faces up, sills and floors in the lower half are not the roof
                foreach (var (from, seen) in new[] { (0, side), (1, a.Z + b.Z + d.Z > 1.5f * _model.Max.Z ? Math.Max(across.Z, 0) : 0) })
                {
                    _areas[from, paint] += seen;
                    _colors[from, paint, 0] += c.Light.ToVector3() * seen;
                    _colors[from, paint, 1] += c.Mid.ToVector3() * seen;
                    _colors[from, paint, 2] += c.Shade.ToVector3() * seen;
                }
            }
            _glass = (byte)(255 * glass / Enumerable.Range(0, 4).Sum(k => _areas[0, k]));
            // without what sticks out, such as eaves, signs and masts
            float all = corners.Sum(c => c.Area);
            float Reaches(Func<Vector3, float> by, float share)
            {
                float sum = 0;
                foreach (var (at, area) in corners.OrderBy(c => by(c.At))) if ((sum += area) >= all * share) return by(at);
                return 0;
            }
            (_min, _max) = (new(Reaches(p => p.X, .04f), Reaches(p => p.Y, .04f), 0), new(Reaches(p => p.X, .96f), Reaches(p => p.Y, .96f), Reaches(p => p.Z, .85f)));
        }

        /// <summary>place: as of a Copy.</summary>
        public FarTown.Box At(Vector4 place, Piece piece, Palette palette)
        {
            Vector3 Out(Vector3 p) => Vector3.Transform(p, Matrix.CreateRotationZ(place.W)) + new Vector3(place.X, place.Y, place.Z);
            Color Mean(int from, int step)
            {
                var sum = Vector3.Zero;
                float all = 0;
                for (int k = 0; k < 4; k++)
                {
                    all += _areas[from, k];
                    if (k == 0 || piece.Paint.Length < k || piece.Paint[k - 1] == "") { sum += _colors[from, k, step]; continue; }
                    var (light, mid, shade) = palette[piece.Paint[k - 1]];
                    sum += (step == 0 ? light : step == 1 ? mid : shade).ToVector3() * _areas[from, k];
                }
                return new Color(sum / all);
            }
            var mid = Mean(0, 1);
            mid.A = _glass;
            var middle = Out((_model.Min + _model.Max) / 2);
            var foot = Out(new((_min.X + _max.X) / 2, (_min.Y + _max.Y) / 2, -Deep));
            return new()
            {
                Model = new(middle, Vector3.Distance(_model.Min, _model.Max) / 2), Foot = new(foot, place.W), Size = new((_max.X - _min.X) / 2, (_max.Y - _min.Y) / 2, _max.Z + Deep),
                WallLight = Mean(0, 0), WallMid = mid, WallShade = Mean(0, 2), RoofLight = Mean(1, 0), RoofMid = Mean(1, 1), RoofShade = Mean(1, 2),
            };
        }
    }
}

/// <summary>Draws them: one draw for each town in view.</summary>
sealed class FarBoxes : IDisposable
{
    readonly record struct Corner(Vector3 At, Vector3 Normal);
    internal static readonly VertexDeclaration CornerLook = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0), new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0));
    internal static readonly VertexDeclaration BoxLook = new([new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2),
        new VertexElement(32, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 3), .. Enumerable.Range(0, 6).Select(i => new VertexElement(44 + 4 * i, VertexElementFormat.Color, VertexElementUsage.Color, i))]);

    readonly GraphicsDevice _device;
    readonly VertexBuffer _corners;
    readonly IndexBuffer _index;
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly EffectPass _day, _night;
    readonly EffectParameter _at, _small, _color, _soft, _keep;
    VertexBuffer? _boxes;                                            // of all towns, one after the other
    FarTown[] _towns = [];
    IReadOnlySet<Layout> _there = new HashSet<Layout>();
    /// <summary>Of the last picture.</summary>
    public int Draws { get; private set; }
    public int Triangles { get; private set; }

    public FarBoxes(GraphicsDevice device, Effect fx)
    {
        _device = device;
        (_day, _night) = (fx.Techniques["Boxes"].Passes[0], fx.Techniques["NightBoxes"].Passes[0]);
        (_at, _small, _color, _soft, _keep) = (fx.Parameters["TownAt"], fx.Parameters["TownSmall"], fx.Parameters["TownColor"], fx.Parameters["TownSoft"], fx.Parameters["Keep"]);
        // a box without its bottom: 1 to each side, and from 0 to 1 high
        var corners = new List<Corner>();
        (float X, float Y)[] around = [(-1, -1), (1, -1), (1, 1), (-1, 1)];
        for (int i = 0; i < 4; i++)
        {
            var (a, b) = (around[i], around[(i + 1) % 4]);
            var way = new Vector3(a.X + b.X, a.Y + b.Y, 0) / 2;
            corners.AddRange([new(new(a.X, a.Y, 0), way), new(new(b.X, b.Y, 0), way), new(new(b.X, b.Y, 1), way), new(new(a.X, a.Y, 1), way)]);
        }
        corners.AddRange(around.Select(c => new Corner(new(c.X, c.Y, 1), Vector3.UnitZ)));
        (_corners = new(device, CornerLook, corners.Count, BufferUsage.WriteOnly)).SetData(corners.ToArray());
        (_index = new(device, IndexElementSize.SixteenBits, 30, BufferUsage.WriteOnly)).SetData(Enumerable.Range(0, 5).SelectMany(i => new[] { 0, 1, 2, 0, 2, 3 }.Select(k => (short)(i * 4 + k))).ToArray());
    }

    /// <summary>What is around the car has changed. there: the towns whose models are.</summary>
    public void Show(FarTown[] towns, IReadOnlySet<Layout> there)
    {
        _there = there;
        if (towns.SequenceEqual(_towns)) return;
        _towns = towns;
        _boxes?.Dispose();
        _boxes = null;
        if (towns.Length > 0) (_boxes = new(_device, BoxLook, towns.Sum(t => t.Boxes.Length), BufferUsage.WriteOnly)).SetData(towns.SelectMany(t => t.Boxes).ToArray());
    }

    /// <summary>Among the solids. smallest: meters for each one of its radius, from where the model of a building is too small to be drawn. color: that all of them turn to, w: how far. Returns the number of draw calls.</summary>
    public int Draw(Flat origin, Vector3 eye, BoundingFrustum view, float smallest, Vector4 color, bool night)
    {
        (Draws, Triangles) = (0, 0);
        int first = 0;
        foreach (var t in _towns)
        {
            int from = first;
            first += t.Boxes.Length;
            var shift = new Vector3(t.From.X - origin.X, t.From.Y - origin.Y, 0);
            var around = new BoundingSphere(t.Around.Center + shift, t.Around.Radius + t.Largest);
            bool there = _there.Contains(t.Hub);
            // none of its models is on the way to a box yet
            if (there && Vector3.Distance(around.Center, eye) + around.Radius < Math.Min(FarTowns.From, t.Smallest * (1 + smallest)) * (1 - 2 * Batch.Soft) || view.Contains(around) == ContainmentType.Disjoint) continue;
            _at.SetValue(new Vector4(shift, there ? FarTowns.From : 0));
            _small.SetValue(1 + smallest);
            _color.SetValue(color);
            _soft.SetValue(2 * Batch.Soft);
            _keep.SetValue(-1f);
            (night ? _night : _day).Apply();
            (_bind[0], _bind[1]) = (new(_corners), new(_boxes, from, 1));
            _device.SetVertexBuffers(_bind);
            _device.Indices = _index;
            _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, 10, t.Boxes.Length);
            Draws++;
            Triangles += 10 * t.Boxes.Length;
        }
        return Draws;
    }

    public void Dispose()
    {
        foreach (var r in new GraphicsResource?[] { _corners, _index, _boxes }) r?.Dispose();
    }
}
