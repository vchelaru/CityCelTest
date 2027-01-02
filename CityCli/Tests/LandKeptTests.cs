using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using CityCli.Tests;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The ground that is kept for the next start: old ground under a changed land would be worse than a slow start.</summary>
public class LandKeptTests
{
    /// <summary>A file that the makers of the ground call, a constant that they name or a thing that they read of a region: whoever adds one is told here to add it to LandKept.</summary>
    [Fact]
    public void All_that_the_ground_follows_from_is_in_its_hash()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        static MethodBase[] Of(Type t, params string[] names) => names.Length == 0 ? t.GetConstructors(all) : t.GetMethods(all).Where(m => names.Contains(m.Name)).ToArray();
        var made = new Sources([typeof(LandKept).Assembly, typeof(Land).Assembly, typeof(CarPhysics.Car).Assembly, typeof(Effects.CarEffects).Assembly],
            [.. Of(typeof(LandTile), "Steps"), .. Of(typeof(CityMesh), "Tile").Where(m => m.IsPrivate), .. Of(typeof(LandLook)), .. Of(typeof(LandGround)), .. Of(typeof(Land)), .. Of(typeof(Landscape), "Lay", "Pass"), .. Of(typeof(Palette))]);
        var files = made.Files.ToDictionary(f => Path.GetFileName(f.Key), f => f.Value);
        Assert.Contains("LandCut.cs", files.Keys);                                                         // only a step of a step calls it
        var hashed = LandKept.Ours.Concat(LandKept.Towns).ToHashSet();
        Assert.True(files.Keys.All(hashed.Contains), "not in the lists of LandKept: " + string.Join("; ", files.Where(f => !hashed.Contains(f.Key))));
        var constants = made.Constants.Where(c => !Array.Exists(LandKept.Constants, k => k.Name == c) && !hashed.Contains(c.Split('.')[0] + ".cs"));
        Assert.True(!constants.Any(), "not in LandKept.Constants: " + string.Join("; ", constants));

        // LandKept.From writes the values of these: what stands in a town is not among them
        string[] types = ["Region", "RegionPlan", "Layout", "Layout+Section", "Freeway", "FreewayPlan", "FreewayEnd", "Road", "Rail", "Strip", "Piece", "TownMouth"],
            written = ["Region.Hubs", "Region.Freeways", "Region.Land", "Region.Plan", "Region.Stands", "Region.Ways", "RegionPlan.Land", "Layout.Bounds", "Layout.Rise", "Layout.Marks", "Layout.Rails", "Layout+Section.Marks", "Layout+Section.Rails",
                "Freeway.Line", "Freeway.Narrow", "Freeway.Over", "Freeway.Plan", "Freeway.Rail", "FreewayPlan.From", "FreewayPlan.To", "FreewayPlan.Name", "FreewayEnd.Road", "Road.Half", "Rail.Kind", "Rail.Line", "Rail.Off0", "Rail.S0", "Rail.S1"];
        var read = made.Read.Where(r => types.Contains(r.Key.Split('.')[0]) && !written.Contains(r.Key));
        Assert.True(!read.Any(), "not in LandKept.From: " + string.Join("; ", read));
        Assert.Contains("Region.Hubs", made.Read.Keys);
    }

    internal const string Towns = """
        hub Kaede x at 0,0
        road Omote main 0,0 -> 60,8 -> 115,40 -> 150,95
        road Ura street 40,4 -> 25,60 -> 50,105 -> 95,112 -> 137.3,68.4
        hub Momiji x at 0,900 seed=2
        road Naname main 0,0 -> -130,-50
        road Kado street -22,-8 -> -50,65 -> -120,60 -> -152,8 -> -130,-50
        freeway Migi x Kaede.Omote ahead -> Momiji.Naname back
        freeway Hidari x Momiji.Naname ahead -> Kaede.Omote back

        """;
    internal const string Lands = """
        coast 3000,-3000 3000,4000
        plain 3 30
        ravines 3000 1500 1500
        range Ridge x -2500,-2000,300,1500 -2500,3000,300,1500
        town Kaede x 0,0 20 -80,-80 230,200
        town Momiji x 0,900 32 -230,-180 90,140
        road Migi x freeway 5 0,0 420,600 -> 0,900
        road Hidari x country 6 0,900 within=300 -350,450 -> 0,0
        """;

    internal static Region Read(string towns, string land)
    {
        var plan = RegionPlan.Parse(towns);
        plan.Land = CityFiles.Aside(() => new Landscape(new Land(land)));
        return CityFiles.Aside(() => RegionBuilder.Build(plan));
    }

    /// <summary>All of the square where the first town and both roads begin, as a hash. kept: from the files there.</summary>
    static string Ground(Region region, Palette colors, string? kept)
    {
        var tiles = new LandTiles(region);
        var tile = tiles[Enumerable.Range(0, tiles.Count).First(i => tiles.At(i).Contains(0, 0))];
        var mesh = new CityMesh(region, colors);
        if (kept == null) foreach (var _ in tile.Steps()) { }
        var model = (kept == null ? mesh.Tile(null, tile) : mesh.Tile(null, tile, new LandKept(kept, region, colors))).Last()!;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add<T>(T[] of) where T : unmanaged => hash.AppendData(MemoryMarshal.AsBytes(of.AsSpan()));
        Assert.True(model.Triangles > 1000 && tile.Trees.Length > 0);
        Add(model.Corners);
        Add(Enumerable.Range(0, model.Triangles * 3).Select(i => model.Corner(i / 3, i % 3)).ToArray());
        Add(model.Ink);
        hash.AppendData(Encoding.UTF8.GetBytes(string.Join(' ', model.Sections)));
        Add(tile.Corners);
        foreach (var (at, fine) in tile.Fine) { Add([at]); Add(fine); }
        foreach (var t in tile.Trees.Concat(tile.Things)) hash.AppendData(Encoding.UTF8.GetBytes(t.ToString()));
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    /// <summary>Each start after a change shows the ground that it would have made, and makes it only when the change is one of the ground. It takes some seconds, because it makes the ground of each.</summary>
    [Fact]
    public void Kept_ground_is_the_same_as_made_ground_after_every_change()
    {
        var folder = Directory.CreateTempSubdirectory("ground").FullName;
        var colors = Path.Combine(folder, "materials.txt");
        var texts = File.ReadAllText(Path.Combine(Folder.Real, "materials.txt"));
        try
        {
            Palette Colors(string text) { File.WriteAllText(colors, text); return new(colors); }
            string Start(Region region, Palette palette)
            {
                string made = Ground(region, palette, null);
                Assert.Equal(made, Ground(region, palette, folder));                                       // whatever was in the file: what it gives is always read back
                return made;
            }
            var (region, palette) = (Read(Towns, Lands), Colors(texts));
            string before = Start(region, palette), hash = LandKept.From(region, palette);
            // in a town
            var town = region;
            string more = "hub Momiji";
            foreach (var line in new[] { "lot on Ura at 60 left = konbini", "landmark shrine on Omote at 80 right", "trees Omote ginkgo", "area shopping 0,0 -> 90,60" })
            {
                var other = Read(Towns.Replace("hub Momiji", more = line + "\n" + more), Lands);
                Assert.True(town.Hubs[0].ToText() != other.Hubs[0].ToText(), line);
                Assert.True(hash == LandKept.From(town = other, palette), line);
            }
            Assert.Equal(before, Ground(town, palette, null));                                             // with all of them
            // of the ground
            foreach (var (what, towns, land, materials) in new[]
            {
                ("a road", Towns, Lands.Replace("420,600", "430,600"), texts), ("the end of a road", Towns.Replace("150,95\n", "152,95\n"), Lands, texts), ("the land", Towns, Lands.Replace("plain 3 30", "plain 3 31"), texts),
                ("trees along a road", Towns, Lands + "\ntrees Hidari cherry", texts), ("the height of a town", Towns, Lands.Replace("0,0 20 ", "0,0 21 "), texts),
                ("a color", Towns, Lands, System.Text.RegularExpressions.Regex.Replace(texts, @"(?m)^(grass\s+#)..", "${1}12")),
            })
            {
                var (other, painted) = (Read(towns, land), Colors(materials));
                Assert.True(hash != LandKept.From(other, painted), what);
                Assert.True(before != Start(other, painted), what);
            }
            // and of each source file
            foreach (int i in Enumerable.Range(0, LandKept.Sources.Value.Length))
                Assert.NotEqual(hash, LandKept.From(region, palette, [.. LandKept.Sources.Value.Select((s, k) => k == i ? s + " " : s)]));
        }
        finally { Directory.Delete(folder, true); }
    }

    /// <summary>Two games start at the same time with different roads, and one of them deletes what is old.</summary>
    [Fact]
    public void Two_games_may_write_and_delete_at_the_same_time()
    {
        var folder = Directory.CreateTempSubdirectory("ground").FullName;
        try
        {
            var palette = new Palette(Path.Combine(Folder.Real, "materials.txt"));
            Region[] regions = [Read(Towns, Lands), Read(Towns, Lands.Replace("420,600", "430,600"))];
            var made = Array.ConvertAll(regions, r => Ground(r, palette, null));
            Parallel.For(0, 6, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                Assert.Equal(made[i % 2], Ground(regions[i % 2], palette, folder));
                LandKept.Clean(folder, i % 3 == 0 ? 0 : LandKept.Most);
            });
            // the computer went off while it was written: its beginning is there, and the rest is empty
            Ground(regions[0], palette, folder);
            var file = Directory.GetFiles(folder).Single();
            var bytes = File.ReadAllBytes(file);
            Array.Clear(bytes, bytes.Length / 2, bytes.Length / 2);
            File.WriteAllBytes(file, bytes);
            Assert.Equal(made[0], Ground(regions[0], palette, folder));
        }
        finally { Directory.Delete(folder, true); }
    }

    /// <summary>A played game keeps the ground around its first place, hidden pictures that of every place they jump to. The ground is the same.</summary>
    [Fact]
    public void Hidden_pictures_keep_the_ground_around_every_place()
    {
        var folder = Directory.CreateTempSubdirectory("ground").FullName;
        try
        {
            CityFiles.FindRoot();
            // no roads between the towns: their gantries have no models
            static string Without(string text, string word) => string.Join('\n', text.Split('\n').Where(l => !l.StartsWith(word)));
            var region = Read(Without(Towns, "freeway "), Without(Lands, "road "));
            var palette = new Palette(Path.Combine(Folder.Real, "materials.txt"));
            // the files after the first and the second place, and the ground there
            (int First, int Second, string Ground) Jump(bool all)
            {
                using var around = new Surroundings(new CitySource(region), palette, true, null, null, _ => { }) { KeptIn = folder, KeepsAll = all };
                int Files() => Directory.GetFiles(folder).Length;
                around.Need(new(0, 0, 0), new(0, 0, 0), true);
                int first = Files();
                around.Need(new(0, 3900, 0), new(0, 3900, 0), true);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                foreach (var b in around.Now!.Batches) hash.AppendData(MemoryMarshal.AsBytes(b.Model.Corners.AsSpan()));
                return (first, Files(), Convert.ToHexString(hash.GetHashAndReset()));
            }
            var played = Jump(false);
            Assert.True(played.First > 0 && played.First == played.Second, $"{played}");
            var hidden = Jump(true);
            Assert.True(hidden.First == played.First && hidden.Second > hidden.First && hidden.Ground == played.Ground, $"{hidden}");
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void The_ground_that_was_not_used_for_the_longest_time_goes_first()
    {
        var folder = Directory.CreateTempSubdirectory("ground").FullName;
        try
        {
            foreach (var (name, days) in new[] { ("a.bin", 3), ("b.bin", 1), ("c.bin", 2), ("d.tmp", 1), ("e.tmp", 0) })
            {
                File.WriteAllBytes(Path.Combine(folder, name), new byte[100]);
                File.SetLastWriteTimeUtc(Path.Combine(folder, name), DateTime.UtcNow.AddDays(-days));
            }
            LandKept.Clean(folder, 250);
            Assert.Equal(["b.bin", "c.bin", "e.tmp"], Directory.GetFiles(folder).Select(Path.GetFileName).Order());
        }
        finally { Directory.Delete(folder, true); }
    }
}
