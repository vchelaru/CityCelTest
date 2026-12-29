using CityGen;
using Microsoft.Xna.Framework;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>What the small map shows of one region, sorted for painting it. It never changes, so it can be made on any thread.</summary>
public sealed class MiniMapLand
{
    internal const float Cell = 128;                             // meters
    enum Layer { Ground, TrackEdge, Track, Road, Grove, Edge, Building }
    internal static readonly int LayerCount = Enum.GetValues<Layer>().Length;
    internal readonly record struct Quad(Flat A, Flat B, Flat C, Flat D, Color Color);

    /// <summary>What to paint of one layer: large pieces, and the others by the cell that their middle is in.</summary>
    internal sealed class Pieces
    {
        public readonly List<Quad> Large = new();
        public readonly Dictionary<(int, int), List<Quad>> Small = new();
    }
    internal readonly Pieces[] Layers = Enum.GetValues<Layer>().Select(_ => new Pieces()).ToArray();
    internal readonly List<(Slab Top, int Level, Color Color)> Slabs = new();
    internal readonly MiniMapPlace[] Places;
    internal int Levels { get; private set; }

    public MiniMapLand(Region region) : this(MiniMapPlace.In(region)) { foreach (var _ in Make(region)) { } }
    MiniMapLand(MiniMapPlace[] places) => Places = places;

    /// <summary>The same in short steps, see Beside.</summary>
    public static IEnumerable<MiniMapLand?> Steps(Region region)
    {
        var made = new MiniMapLand(MiniMapPlace.In(region));
        foreach (var _ in made.Make(region)) yield return null;
        yield return made;
    }

    IEnumerable<object?> Make(Region region)
    {
        int n = 0;
        CityMap.Shape? run = null;                               // ground in small squares: as one piece as long as it goes on
        foreach (var s in CityMap.Shapes(region))
        {
            if (n++ % 1000 == 999) yield return null;
            if (run is { } r)
            {
                if (s.On == CityMap.On.Ground && s.Top == null && r.Color == s.Color && r.X == s.X && r.Length == s.Length && Math.Abs(s.Y - s.Width / 2 - r.Y - r.Width / 2) < .01)
                {
                    run = r with { Y = r.Y + s.Width / 2, Width = r.Width + s.Width };
                    continue;
                }
                Add(Layer.Ground, r, 0, r.Color);
                run = null;
            }
            if (s.Top is { } top)
            {
                int of = 1;
                foreach (var p in Places) if (p.Land.Contains(s.X, s.Y)) of = p.Levels;
                int level = MiniMapView.Level((top.A.Z + top.B.Z + top.C.Z + top.D.Z) / 4, of);
                Slabs.Add((top, level, s.Color));
                Levels = Math.Max(Levels, level + 1);
            }
            else if (s.On == CityMap.On.Ground) run = s;
            else if (s.On == CityMap.On.Track)
            {
                Add(Layer.TrackEdge, s, 1, new Color(150, 118, 78));
                Add(Layer.Track, s, 0, s.Color);
            }
            else if (s.On == CityMap.On.Road) Add(Layer.Road, s, 1.2f, s.Color);
            else if (s.On == CityMap.On.Grove) Add(Layer.Grove, s, 0, s.Color);
            else if (s.On == CityMap.On.Building)
            {
                // houses that nearly touch become one block, with one line around it
                Add(Layer.Edge, s, 2.4f, new Color(96, 100, 116));
                Add(Layer.Building, s, 1.3f, Color.Lerp(s.Color, new Color(236, 236, 226), s.Color == CityMap.Landmark ? .1f : .45f));
            }
        }
        if (run is { } last) Add(Layer.Ground, last, 0, last.Color);
    }

    void Add(Layer layer, CityMap.Shape s, float grow, Color color)
    {
        Flat middle = new((float)s.X, (float)s.Y), along = new Flat(s.Way.X, s.Way.Y) * (s.Length / 2 + grow), across = new Flat(-s.Way.Y, s.Way.X) * (s.Width / 2 + grow);
        var quad = new Quad(middle - along - across, middle + along - across, middle + along + across, middle - along + across, color);
        var to = Layers[(int)layer];
        if (along.Length() + across.Length() > Cell / 2) to.Large.Add(quad);
        else (to.Small.TryGetValue(At(middle), out var list) ? list : to.Small[At(middle)] = new()).Add(quad);
    }

    internal static (int, int) At(Flat p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));
}
