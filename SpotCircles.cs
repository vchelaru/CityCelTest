using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Stories;

namespace CityCelTest;

/// <summary>The circles of the spots around the car. Each is made once, over some frames, and again when the ground around the car was loaded anew.</summary>
public sealed class SpotCircles(GraphicsDevice device, Effect fx, Color color, Func<Spot, bool> open, Func<Spot, float> radius) : IDisposable
{
    internal static readonly VertexDeclaration Declaration = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.Position, 0));
    const double Most = .001;                             // seconds of a frame

    sealed class Circle(Spot spot)
    {
        public readonly Spot Spot = spot;
        public World? World;
        public SpotMesh? Mesh, Next;
        public IEnumerator<bool>? Steps;
        public VertexBuffer? Vertices;
        public IndexBuffer? Index;
        public void Clear() { Vertices?.Dispose(); Index?.Dispose(); }
    }

    static readonly Vector3 Closed = new(.56f, .57f, .6f);  // gray: nothing to do there at this hour
    readonly List<Circle> _all = new();
    readonly EffectPass _pass = fx.Techniques["Spot"].Passes[0];
    readonly EffectParameter _at = fx.Parameters["SpotAt"], _radius = fx.Parameters["SpotRadius"], _color = fx.Parameters["SpotColor"];

    public void Dispose() { foreach (var c in _all) c.Clear(); }

    /// <summary>Every frame. whole: whatever is missing is there right away.</summary>
    public void Follow(List<Spot> shown, World world, bool whole)
    {
        for (int i = _all.Count - 1; i >= 0; i--)
        {
            if (Has(shown, _all[i].Spot)) continue;
            _all[i].Clear();
            _all.RemoveAt(i);
        }
        for (int i = 0; i < shown.Count; i++) if (Find(shown[i]) == null) _all.Add(new(shown[i]));
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < _all.Count; i++)
        {
            var c = _all[i];
            if (c.World != world) (c.World, c.Next, c.Steps) = (world, new(world, c.Spot, radius(c.Spot)), null);
            if (c.Next == null) continue;
            c.Steps ??= c.Next.Steps().GetEnumerator();
            while (c.Steps.MoveNext()) if (!whole && Stopwatch.GetElapsedTime(start).TotalSeconds > Most) return;
            Finish(c);
        }
    }

    static bool Has(List<Spot> all, Spot spot)
    {
        for (int i = 0; i < all.Count; i++) if (ReferenceEquals(all[i], spot)) return true;
        return false;
    }

    Circle? Find(Spot spot)
    {
        for (int i = 0; i < _all.Count; i++) if (ReferenceEquals(_all[i].Spot, spot)) return _all[i];
        return null;
    }

    void Finish(Circle c)
    {
        c.Clear();
        (c.Mesh, c.Next, c.Steps) = (c.Next, null, null);
        c.Vertices = new VertexBuffer(device, Declaration, VulkanSpike.Some(c.Mesh!.Vertices.Count), BufferUsage.WriteOnly);
        c.Vertices.SetData(c.Mesh.Vertices.ToArray());
        c.Index = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, VulkanSpike.Some(c.Mesh.Index.Count), BufferUsage.WriteOnly);
        c.Index.SetData(c.Mesh.Index.ToArray());
    }

    /// <summary>Whether a car at a place is on the same ground as the circle, and not on a deck above it or a street below.</summary>
    public bool Holds(Spot spot, System.Numerics.Vector2 car, float height) => Find(spot)?.Mesh?.Floor(car - spot.Place) is { } z && MathF.Abs(z - height) < 1.5f;

    /// <summary>For who writes a quest: why a car that stands at a place doesn't count as there.</summary>
    public string WhyNot(Spot spot, System.Numerics.Vector2 car, float height) => Find(spot) is not { } c ? "the place has no circle" : c.Mesh is not { } mesh ? "its circle isn't made yet"
        : mesh.Floor(car - spot.Place) is not { } z ? System.FormattableString.Invariant($"the ground of its circle doesn't reach the car: water, a step or a wall lies between the place and {car - spot.Place} from it, and the circle has {mesh.Index.Count / 3} triangles")
        : System.FormattableString.Invariant($"the circle lies at {z:0.0} m there and the car at {height:0.0} m");

    public bool HasRims
    {
        get
        {
            for (int i = 0; i < _all.Count; i++) if (_all[i].Vertices != null) return true;
            return false;
        }
    }

    /// <summary>The paint on the ground, after the sky and before the outlines, which stay on top of it. Returns the number of draw calls.</summary>
    public int DrawGround(System.Numerics.Vector2 origin) => Draw(origin, false);

    /// <summary>The rims, after the outlines: they are see-through and stand up, so lines behind them would be drawn on top. Returns the number of draw calls.</summary>
    public int DrawRims(System.Numerics.Vector2 origin) => Draw(origin, true);

    int Draw(System.Numerics.Vector2 origin, bool rims)
    {
        int calls = 0;
        device.BlendState = BlendState.AlphaBlend;
        device.DepthStencilState = DepthStencilState.DepthRead;
        for (int i = 0; i < _all.Count; i++)
        {
            var c = _all[i];
            if (c.Vertices == null) continue;
            var (from, count) = rims ? (c.Mesh!.Ground, c.Index!.IndexCount - c.Mesh.Ground) : (0, c.Mesh!.Ground);
            if (count == 0) continue;
            var at = c.Spot.Place - origin;
            _at.SetValue(new Vector3(at.X, at.Y, 0));
            _radius.SetValue(c.Mesh.Radius);
            _color.SetValue(open(c.Spot) ? color.ToVector3() : Closed);
            _pass.Apply();
            device.SetVertexBuffer(c.Vertices);
            device.Indices = c.Index;
            device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, from, count / 3);
            calls++;
        }
        return calls;
    }
}
