using System.Numerics;
using CityGen;
using Effects;

namespace CityCelTest;

/// <summary>Where the steam of the city comes out: the steam lines in buildings/, at every copy of those buildings. ground: its height at a place.</summary>
public static class SteamOutlets
{
    public static SteamOutlet[] Of(Region region, Func<double, double, float> ground)
    {
        var found = new List<SteamOutlet>();
        for (int h = 0; h < region.Hubs.Count; h++)
            foreach (var lot in region.Hubs[h].Sections)
                foreach (var p in lot.Pieces)
                {
                    if (Catalog.OwnType(p.Name) is not { } type) continue;
                    foreach (var s in type.Steam)
                    {
                        var (x, y) = Piece.Rotate(s.X, s.Y, p.Turn);
                        found.Add(new(new((float)(p.X + x), (float)(p.Y + y), ground(p.X, p.Y) + (float)(p.Z + s.Z)), (float)s.Strength, new((float)s.Width, (float)s.Depth), p.Turn * MathF.PI / 180,
                            Number($"{region.Plan.Hubs[h].Name}/{lot.Title}/{s.X}/{s.Y}")));
                    }
                }
        return found.ToArray();
    }

    // string.GetHashCode is different in every run
    static uint Number(string id) => id.Aggregate(2166136261, (n, c) => (n ^ c) * 16777619);
}
