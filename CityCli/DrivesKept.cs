using CarPhysics;
using CityCelTest;
using CityGen;

namespace CityCli;

/// <summary>
/// The roads between the towns that check drove without trouble, in files that are not committed, so that it drives only those again that a change can touch. One file for each road, with nothing in it but
/// a hash of all that the drives follow from: the ground between the towns and the source files, as LandKept has them, the car, and what lies or stands near the road.
/// A road with trouble has none, so that what check says about it always comes from a drive.
/// </summary>
sealed class DrivesKept(string folder, Region region, string[] car, string[]? sources = null) : CityChecks.IDriven
{
    /// <summary>The source files that a drive follows from, beside those of LandKept. DrivesKeptTests finds one that is missing.</summary>
    internal static readonly string[] Ours = ["Countryside.cs", "HeightField.cs", "LandFar.cs", "Terrain.cs", "Works.cs", "World.cs", "WorldArea.cs", "WorldSource.cs"],
        Checks = ["CityChecks.cs", "HeadlightShade.cs", "Tall.cs", "Tour.cs"],
        Towns = ["Mistakes.cs", "Platform.cs", "Plot.cs", "Relief.cs", "TownEdge.cs"],
        Physics = ["Car.cs", "CarBlows.cs", "CarThings.cs", "Guests.cs", "Handling.cs", "Movables.cs", "MovablesJolts.cs", "MovablesWind.cs", "Shelter.cs", "Solid.cs", "Tank.cs", "ThingBlows.cs"];

    /// <summary>All files together, in bytes: some hundred roads.</summary>
    const long Most = 10_000;

    internal static readonly Lazy<string[]> Sources = new(() =>
        [.. LandKept.Sources.Value, .. Ours.Select(f => Kept.Source(typeof(World).Assembly, f)), .. Checks.Select(f => Kept.Source(typeof(World).Assembly, f + ".check")), .. Towns.Select(f => Kept.Source(typeof(Land).Assembly, f)), .. Physics.Select(f => Kept.Source(typeof(Car).Assembly, f)), .. new[] { "DrivesKept.cs", "Nearby.cs", "Bits.cs" }.Select(f => Kept.Source(typeof(DrivesKept).Assembly, f))]);

    readonly Lazy<string> _land = new(() => LandKept.From(region, new Palette(CityFiles.Materials), sources ?? Sources.Value));
    readonly System.Collections.Concurrent.ConcurrentDictionary<Freeway, byte[]> _hashes = new();
    /// <summary>What all ground between the towns follows from, and the code of a drive, as a hash.</summary>
    internal string Land => _land.Value;

    /// <summary>For the city itself. Null for another plan or land, or for one without a land.</summary>
    public static DrivesKept? Of(Region region) => region.Plan.Land == null || CityFiles.OtherPlan != null || CityFiles.OtherLand != null ? null
        : new(Path.Combine(CityFiles.Root, "out", "driven"), region, City.CarTexts());

    static string Name(Freeway road) => "road_" + road.Plan.Name;
    public bool Has(Freeway road) => Kept.Known(folder, Name(road), _hashes[road] = Kept.Hash([_land.Value, road.Plan.Name, .. car, Near(road)])) != null;
    public void Keep(Freeway road)
    {
        Kept.Put(folder, Name(road), _hashes[road], []);
        LandKept.Clean(folder, Most);
    }

    /// <summary>A hash of all that a car on this road can feel of the towns and of what stands beside the road.</summary>
    string Near(Freeway road)
    {
        var all = new Bits();
        Nearby.Write(all, region, Nearby.Of(road));
        return Convert.ToHexString(all.Hash());
    }
}
