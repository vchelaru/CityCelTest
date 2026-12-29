using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>One region as it is built, with the playground and the countryside that are hubs of it.</summary>
public sealed record BuiltRegion(Region Region, Playground? Playground = null, Countryside? Country = null)
{
    /// <summary>All of the source's regions together are the world, and this is where most of this one lies.</summary>
    public Vector2 Middle => new(MathF.Round((float)(Region.Land.Bounds.X0 + Region.Land.Bounds.X1) / 2 / 4096) * 4096, MathF.Round((float)(Region.Land.Bounds.Y0 + Region.Land.Bounds.Y1) / 2 / 4096) * 4096);

    /// <summary>Whether this is the hub that the playground or the countryside at such a place is.</summary>
    public static bool Is(Layout hub, Vector2? at) => hub.Start != null && at is { } p && hub.Bounds.Contains(p.X, p.Y);
}

/// <summary>Where the world comes from. It is built region by region, each only when somebody asks for it. From any thread. No graphics.</summary>
public interface IWorldSource
{
    /// <summary>All regions, from the beginning: their plans, with every hub, road and freeway, and the land that they take up, roughly.</summary>
    IReadOnlyList<(RegionPlan Plan, Rect Land)> Regions { get; }

    /// <summary>Begins to build one, unless somebody still has it. Whoever needs it now waits for the result, and lets go of it when it is no longer near.</summary>
    Task<BuiltRegion> Ask(int region);
}
