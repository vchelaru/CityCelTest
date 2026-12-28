using System.Runtime.CompilerServices;
using CityGen;

/// <summary>The plan in city.txt may use the types in buildings/.</summary>
static class OwnBuildings
{
    [ModuleInitializer]
    internal static void Load() => Catalog.Use(BuildingType.Load(Path.Combine(AppContext.BaseDirectory, "buildings")));
}
