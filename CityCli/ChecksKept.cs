using System.Reflection;
using System.Runtime.InteropServices;
using CityCelTest;
using CityGen;
using Traffic;

namespace CityCli;

/// <summary>
/// The towns and the roads between them in which check found nothing wrong, in files that are not committed, so that after an edit it looks only at those again that it can touch. One file for each, with nothing in it but
/// a hash of all that the checks follow from: the land and the source files, as DrivesKept has them, the plan of the town, its lanes, and all that lies or stands in it and near it.
/// One with a mistake has none, so that what check says always comes from looking. Kept with it is that all its roads hang together, see CityChecks.Joined.
/// </summary>
sealed class ChecksKept(string folder, Region region, Func<string> land, string[]? sources = null) : CityChecks.IKnown
{
    /// <summary>The source files of the game that a check follows from, beside those of DrivesKept. All of CityGen, CarPhysics and Traffic count too. ChecksKeptTests finds one that is missing.</summary>
    internal static readonly string[] Checks = ["Spread.cs", "StreetChecks.cs"];
    internal static readonly Lazy<string[]> Sources = new(() =>
        [.. new[] { typeof(Land), typeof(CarPhysics.Car), typeof(RoadMap) }.SelectMany(t => SameWorld.Sources(t.Assembly)).Select(s => s.Text), .. Checks.Select(f => Kept.Source(typeof(World).Assembly, f + ".check")), Kept.Source(typeof(ChecksKept).Assembly, "ChecksKept.cs")]);

    const long Most = 10_000;                                // bytes, of all files together
    readonly Dictionary<string, byte[]> _hashes = new();

    /// <summary>For the city itself, as DrivesKept.Of.</summary>
    public static ChecksKept? Of(Region region, DrivesKept? driven) => driven == null ? null : new(Path.Combine(CityFiles.Root, "out", "checked"), region, () => driven.Land);

    static string Hub(string name) => "town_" + name;
    static string Road(string name) => "road_" + name;

    public CityChecks.Parts Open(RoadMap map)
    {
        var from = Task.Run(() => Convert.ToHexString(Kept.Hash([land(), .. sources ?? Sources.Value])));
        var parts = Enumerable.Range(0, region.Hubs.Count).Select(h => (Name: Hub(region.Plan.Hubs[h].Name), Hash: (Func<byte[]>)(() => OfHub(map, h))))
            .Concat(Enumerable.Range(0, region.Freeways.Count).Select(i => (Name: Road(region.Freeways[i].Plan.Name), Hash: (Func<byte[]>)(() => OfRoad(map, i))))).Append(("land", () => [])).ToArray();
        var hashes = parts.AsParallel().AsOrdered().Select(p => p.Hash()).ToArray();
        for (int i = 0; i < parts.Length; i++) _hashes[parts[i].Name] = Kept.Hash([from.Result, parts[i].Name, Convert.ToHexString(hashes[i])]);
        bool Unknown(string name) => Kept.Known(folder, name, _hashes[name]) == null;
        return new(Unknown("land"), [.. region.Plan.Hubs.Select(h => Unknown(Hub(h.Name)))], [.. region.Freeways.Select(f => Unknown(Road(f.Plan.Name)))]);
    }

    public void Keep(CityChecks.Parts looked)
    {
        void Put(string name) => Kept.Put(folder, name, _hashes[name], []);
        if (looked.Land && !looked.WrongLand) Put("land");
        for (int h = 0; h < looked.Hubs.Length; h++) if (looked.Hubs[h] && !looked.WrongHubs[h]) Put(Hub(region.Plan.Hubs[h].Name));
        for (int i = 0; i < looked.Roads.Length; i++) if (looked.Roads[i] && !looked.WrongRoads[i]) Put(Road(region.Freeways[i].Plan.Name));
        LandKept.Clean(folder, Most);
    }

    byte[] OfHub(RoadMap map, int h)
    {
        var (hub, layout, all) = (region.Plan.Hubs[h], region.Hubs[h], new Bits());
        all.Write(hub);
        foreach (var s in layout.Sections) all.Write((s.Title, s.Order, s.Landmark, s.On, s.Land)).Write(s.Pieces).Write(s.Marks).Write(s.Strips);
        var (a, b) = (layout.Bounds, TownEdge.End(layout));
        var reach = new Rect(Math.Min(a.X0, b.X0), Math.Min(a.Y0, b.Y0), Math.Max(a.X1, b.X1), Math.Max(a.Y1, b.Y1));
        foreach (var l in map.Hub(h).Links)
            foreach (float s in new[] { 0, l.Length }) if (l.At(s) is var p) reach = new(Math.Min(reach.X0, l.X + p.X), Math.Min(reach.Y0, l.Y + p.Y), Math.Max(reach.X1, l.X + p.X), Math.Max(reach.Y1, l.Y + p.Y));
        Nearby.Write(all, region, Nearby.Of(reach));
        Lanes(all, map, map.Hub(h));
        return all.Hash();
    }

    byte[] OfRoad(RoadMap map, int i)
    {
        var all = new Bits();
        Nearby.Write(all, region, Nearby.Of(region.Freeways[i]));
        Lanes(all, map, map.Freeway(i));
        return all.Hash();
    }

    static readonly FieldInfo Points = typeof(Link).GetField("_p", BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>The lanes of a network, and how those of others begin that they lead on to.</summary>
    static void Lanes(Bits all, RoadMap map, Network net)
    {
        foreach (var l in net.Links)
        {
            all.Write(l.Road).Write(l.Kind).Write(l.X).Write(l.Y).Write(l.Length).Write(l.Fastest).Write(l.Leaves).Write(l.Around).Write(l.Side).Write(l.Narrow).Write(l.Wide).Write(l.Number).Write(l.Network.Name);
            all.Write(MemoryMarshal.AsBytes(((System.Numerics.Vector3[])Points.GetValue(l)!).AsSpan()));
            foreach (var o in l.Next) all.Write(o.Number);
            // where the next one begins, which has to meet it
            if (l.Leaves is not { } gate || !map.Joined(gate.Freeway) || map.Over(l) is not { } to) continue;
            all.Write((to.Road, to.X, to.Y, to.At(0), to.Way(0), to.Around, to.Network.Name, to.Network.Hub >= 0 && map.Plan(to.Network.Hub).Roads.Exists(r => r.Course != null)));
        }
    }
}
