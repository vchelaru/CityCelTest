using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using CityGen;

namespace CityCelTest;

/// <summary>
/// The ground around the car as it was made for the last start, in files that are not committed: reading a square takes milliseconds, and making it a second or two of a processor.
/// Each file has a hash of all that the ground follows from: the land, the outlines and heights of the towns, the roads with their rails, the colors, and the source files that make it.
/// What stands in a town is no part of it. Of a played game only the squares that it waits for before anybody drives are kept, of hidden pictures all. Those that were not used for the longest time go when there are more than Most.
/// </summary>
sealed class LandKept(string folder, Region region, Palette palette)
{
    /// <summary>All files together, in bytes. The squares around one place take about 140 MB.</summary>
    internal const long Most = 500_000_000;
    /// <summary>The source files that the ground follows from, all that they call included. LandKeptTests finds one that is missing.</summary>
    internal static readonly string[] Ours =
        ["CelModel.cs", "CityFiles.cs", "CityMesh.cs", "GroundPaint.cs", "LandCut.cs", "LandKept.cs", "LandLook.cs", "LandMesh.cs", "LandThings.cs", "LandTile.cs", "LandTrees.cs", "NightPaint.cs", "Palette.cs", "Playground.cs", "GroundPoint.cs"],
        Towns = ["Beside.cs", "BuildingType.cs", "Catalog.cs", "Curve.cs", "GroundMap.cs", "Kept.cs", "Land.cs", "LandRoads.cs", "LandWater.cs", "Landscape.cs", "Layout.cs", "Plan.cs", "RailLine.cs", "Region.cs", "RegionBuilder.cs"];
    /// <summary>Constants in other files that those name, so that such a file can change otherwise.</summary>
    internal static readonly (string Name, object Value)[] Constants =
        [("CelRenderer.Near", CelRenderer.Near), ("CityBuilder.StationDepth", CityBuilder.StationDepth), ("CityBuilder.StationWidth", CityBuilder.StationWidth), ("Countryside.Tiles", Countryside.Tiles), ("LandFar.N", LandFar.N), ("LandFar.Over", LandFar.Over), ("LandFar.Wall", LandFar.Wall), ("LandWays.PortalBefore", LandWays.PortalBefore), ("LandWays.PortalWide", LandWays.PortalWide), ("PlatformPlan.Least", PlatformPlan.Least), ("PlatformPlan.Most", PlatformPlan.Most), ("PlatformPlan.Usual", PlatformPlan.Usual), ("Railway.Flush", Railway.Flush), ("Railway.Half", Railway.Half), ("Railway.Land", Railway.Land), ("Railway.Stands", Railway.Stands), ("Railway.Top", Railway.Top), ("Things.Part", Things.Part)];

    readonly string _from = From(region, palette);

    /// <summary>What every square of this land follows from, as a hash.</summary>
    internal static string From(Region region, Palette palette) => From(region, palette, Sources.Value);
    internal static readonly Lazy<string[]> Sources = new(() => [.. Ours.Select(f => Kept.Source(typeof(LandKept).Assembly, f)), .. Towns.Select(f => Kept.Source(typeof(Land).Assembly, f))]);

    internal static string From(Region region, Palette palette, string[] sources)
    {
        var land = region.Plan.Land!.Land;
        var all = new StringBuilder(land.Made).Append('\0').Append(palette.Text).Append('\0').Append(RuntimeInformation.FrameworkDescription).Append(RuntimeInformation.ProcessArchitecture);
        foreach (var f in sources) all.Append('\0').Append(f);
        foreach (var (name, value) in Constants) all.Append(CultureInfo.InvariantCulture, $"\n{name} {value}");
        // R: every bit of a number
        void Add(params ReadOnlySpan<double> numbers) { foreach (double n in numbers) all.Append(' ').Append(n.ToString("R", CultureInfo.InvariantCulture)); }
        foreach (var h in region.Hubs) { all.Append("\nhub"); Add(h.Bounds.X0, h.Bounds.Y0, h.Bounds.X1, h.Bounds.Y1, h.Rise); }
        foreach (var f in region.Ways)
        {
            all.Append(f.Rail != null ? "\nbed " : "\nroad ").Append(f.Plan.Name).Append(' ').Append(f.Narrow).Append(' ').Append(f.Lanes);
            Add(f.Half, f.Line.Length);
            foreach (var e in f.Rail != null ? [] : new[] { f.Plan.From, f.Plan.To })
            {
                var (u, paved, at, way) = e.Place();
                all.Append(' ').Append(e.Road.Class);
                Add(u, paved, at.X, at.Y, way.X, way.Y, e.Road.Half);
            }
            // it follows from these ends and the land, but a mistake in that would leave old ground beside a new road
            for (double s = 0; s < f.Line.Length; s += 2)
            {
                var (x, y) = f.Line.At(s);
                Add(x, y, f.Z(s));
                all.Append(f.Over!.Kind(s));
                if (f.Rail != null) Add(f.HalfAt(s));
            }
        }
        foreach (var m in region.Land.Marks.Where(m => m.Kind == "road")) { all.Append("\nmark"); Add(m.Area.X0, m.Area.Y0, m.Area.X1, m.Area.Y1); }
        foreach (var s in region.Stands) { all.Append("\nstands"); Add(s.At.X, s.At.Y, s.Yard); }
        foreach (var r in region.Land.Rails) { all.Append("\nrail ").Append(r.Kind).Append(' ').Append(region.Freeways.FindIndex(f => f.Line == r.Line)); Add(r.S0, r.S1, r.Off0, r.Off1); }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(all.Replace("\r", "").ToString())));
    }

    /// <summary>The triangles of a square and all that LandTile holds of it, which the tile then has.</summary>
    public Ground Of(LandTile tile, Func<Ground> make)
    {
        string name = FormattableString.Invariant($"land_{tile.X0}_{tile.Y0}");
        byte[] Get() => Kept.Get(folder, name, [_from, name], () => Whole(Written(tile, make())));
        var all = Get();
        if (!IsWhole(all))                                           // the computer went off while it was written
        {
            File.Delete(Path.Combine(folder, name + ".bin"));
            all = Get();
        }
        else Touch(Path.Combine(folder, name + ".bin"));
        return Read(tile, all.AsSpan(SHA256.HashSizeInBytes));
    }

    static byte[] Whole(byte[] what) => [.. SHA256.HashData(what), .. what];
    static bool IsWhole(ReadOnlySpan<byte> all) => all.Length > SHA256.HashSizeInBytes && SHA256.HashData(all[SHA256.HashSizeInBytes..]).AsSpan().SequenceEqual(all[..SHA256.HashSizeInBytes]);

    /// <summary>Corners, triangles and lines of its model, as CelModel takes them.</summary>
    internal readonly record struct Ground(SolidVertex[] Corners, int[] Index, Edge[] Lines, int[] Sections);

    static byte[] Written(LandTile tile, Ground ground) => Kept.Bytes(w =>
    {
        void Put<T>(ReadOnlySpan<T> of) where T : unmanaged { w.Write(of.Length); w.Write(MemoryMarshal.AsBytes(of)); }
        Put<SolidVertex>(ground.Corners);
        Put<int>(ground.Index);
        Put<Edge>(ground.Lines);
        Put<int>(ground.Sections);
        Put<LandTile.Corner>(tile.Corners);
        Put<int>(tile.Fine.Keys.ToArray());
        foreach (var fine in tile.Fine.Values) Put<LandTile.Corner>(fine);
        var models = tile.Trees.Concat(tile.Things).Select(t => t.Model).Distinct().ToArray();
        w.Write(models.Length);
        foreach (var m in models) { var name = Encoding.UTF8.GetBytes(m); Put<byte>(name); }
        var number = models.Select((m, i) => (m, i)).ToDictionary(m => m.m, m => m.i);
        foreach (var trees in new[] { tile.Trees, tile.Things }) Put<Standing>(Array.ConvertAll(trees, t => new Standing(t.X, t.Y, t.Z, number[t.Model], t.Turn, t.East, t.North, t.Sizes)));
    });

    /// <summary>A LandTrees.Tree with the number of its model.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    readonly record struct Standing(double X, double Y, double Z, int Model, int Turn, float East, float North, int Sizes);

    static Ground Read(LandTile tile, ReadOnlySpan<byte> all)
    {
        var ground = new Ground(Take<SolidVertex>(ref all), Take<int>(ref all), Take<Edge>(ref all), Take<int>(ref all));
        var corners = Take<LandTile.Corner>(ref all);
        var fine = Array.ConvertAll(Take<int>(ref all), at => (at, Array.Empty<LandTile.Corner>()));
        for (int i = 0; i < fine.Length; i++) fine[i].Item2 = Take<LandTile.Corner>(ref all);
        var models = new string[MemoryMarshal.Read<int>(all)];
        all = all[sizeof(int)..];
        for (int i = 0; i < models.Length; i++) models[i] = Encoding.UTF8.GetString(Take<byte>(ref all));
        LandTrees.Tree[] Trees(Standing[] of) => Array.ConvertAll(of, t => new LandTrees.Tree(models[t.Model], t.X, t.Y, t.Z, t.Turn, t.East, t.North, t.Sizes));
        tile.Take(corners, fine, Trees(Take<Standing>(ref all)), Trees(Take<Standing>(ref all)));
        return ground;

        static T[] Take<T>(ref ReadOnlySpan<byte> from) where T : unmanaged
        {
            int bytes = MemoryMarshal.Read<int>(from) * Marshal.SizeOf<T>();
            var made = MemoryMarshal.Cast<byte, T>(from.Slice(sizeof(int), bytes)).ToArray();
            from = from[(sizeof(int) + bytes)..];
            return made;
        }
    }

    static void Touch(string file)
    {
        try { File.SetLastWriteTimeUtc(file, DateTime.UtcNow); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }          // another game writes or deletes it right now
    }

    /// <summary>Deletes the files that were not used for the longest time, so that all together stay below most, and what a game left that was stopped while it wrote.</summary>
    internal static void Clean(string folder, long most = Most)
    {
        long all = 0;
        var now = DateTime.UtcNow;
        foreach (var f in new DirectoryInfo(folder) is { Exists: true } d ? d.GetFiles().OrderByDescending(f => f.LastWriteTimeUtc) : Enumerable.Empty<FileInfo>())
            if (f.Extension == ".tmp" ? now - f.LastWriteTimeUtc > TimeSpan.FromMinutes(10) : (all += f.Length) > most)
                try { f.Delete(); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    public void Clean() => Clean(folder);
}
