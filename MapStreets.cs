using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>A street or a road between towns that the map can name. Points: its middle, Apart meters from each other. Half: of its width.</summary>
public sealed record MapStreet(string Name, float Half, Vector2[] Points)
{
    public const float Apart = 6;

    /// <summary>All that a region has, the widest first.</summary>
    public static MapStreet[] In(Region region)
    {
        var all = new List<MapStreet>();
        foreach (var hub in region.Plan.Hubs)
            foreach (var r in hub.Roads.Where(r => r.Class != "railway"))
                all.Add(new(r.Name.Replace('_', ' '), (float)r.Half, Along(r.B - r.A, u => r.At(r.A + u, 0) is var (x, y) ? (x + hub.X, y + hub.Y) : default)));
        foreach (var f in region.Freeways) all.Add(new(f.Plan.Name.Replace('_', ' '), (float)f.Half, Along(f.Line.Length, s => f.Line.At(s))));
        return all.OrderByDescending(s => s.Half).ToArray();

        static Vector2[] Along(double length, Func<double, (double X, double Y)> at)
        {
            int n = Math.Max((int)(length / Apart), 1);
            return Enumerable.Range(0, n + 1).Select(i => at(length * i / n)).Select(p => new Vector2((float)p.X, (float)p.Y)).ToArray();
        }
    }
}
