using System.Numerics;
using CityGen;
using Effects;

namespace CityCelTest;

/// <summary>Where the steam of the city comes out: the steam lines in buildings/, at every copy of those buildings. ground: its height at a place.</summary>
public static class SteamOutlets
{
    public static IEnumerable<SteamOutlet> Of(string hub, Layout layout, Func<double, double, float> ground)
    {
        foreach (var lot in layout.Sections)
            foreach (var p in lot.Pieces)
            {
                if (Catalog.OwnType(p.Name) is not { } type) continue;
                foreach (var s in type.Steam)
                {
                    var (x, y) = Piece.Rotate(s.X, s.Y, p.Turn);
                    yield return new(new((float)(p.X + x), (float)(p.Y + y), ground(p.X, p.Y) + (float)(p.Z + s.Z)), (float)s.Strength, new((float)s.Width, (float)s.Depth), p.Turn * MathF.PI / 180,
                        Number($"{hub}/{lot.Title}/{s.X}/{s.Y}"));
                }
            }
    }

    // string.GetHashCode is different in every run
    static uint Number(string id) => id.Aggregate(2166136261, (n, c) => (n ^ c) * 16777619);
}
