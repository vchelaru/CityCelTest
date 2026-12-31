using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>One region as it is built, with the playground and the countryside that are hubs of it.</summary>
public sealed record BuiltRegion(Region Region, Playground? Playground = null, Countryside? Country = null)
{
    /// <summary>All of the source's regions together are the world, and this is where most of this one lies.</summary>
    public Vector2 Middle => new(MathF.Round((float)(Region.Land.Bounds.X0 + Region.Land.Bounds.X1) / 2 / 4096) * 4096, MathF.Round((float)(Region.Land.Bounds.Y0 + Region.Land.Bounds.Y1) / 2 / 4096) * 4096);

    /// <summary>The land that it lies on, in squares. Null where that is level.</summary>
    public LandTiles? Tiles { get; } = Region.Plan.Land == null ? null : new(Region);
    /// <summary>The hubs, the land between them, which on a land means the roads there, and the squares of the land.</summary>
    public int Areas => Region.Hubs.Count + 1 + (Tiles?.Count ?? 0);

    /// <summary>Whether this is the hub that the playground or the countryside at such a place is.</summary>
    public static bool Is(Layout hub, Vector2? at) => hub.Start != null && at is { } p && hub.Bounds.Contains(p.X, p.Y);
}

/// <summary>Where the world comes from. It is built region by region, each only when somebody asks for it. From any thread. No graphics.</summary>
public interface IWorldSource
{
    /// <summary>All regions, from the beginning: their plans, with every hub, road and freeway, and the land that they take up, roughly.</summary>
    IReadOnlyList<(RegionPlan Plan, Rect Land)> Regions { get; }

    /// <summary>Begins to build one, unless somebody still has its task. Whoever needs it now waits for the result, and keeps the task for as long as the region is near.</summary>
    Task<BuiltRegion> Ask(int region);

    /// <summary>Waits for all that is being built, so that the building types can change.</summary>
    void Rest();
}

public static class WorldSources
{
    /// <summary>Only the region. It is there in the same moment, also where one thread does it all.</summary>
    public static Task<Region> AskRegion(this IWorldSource source, int region) =>
        source.Ask(region).ContinueWith(b => b.GetAwaiter().GetResult().Region, TaskContinuationOptions.ExecuteSynchronously);
}

/// <summary>The world of city.txt, which is one region. at: where copies of it stand, to try a larger world.</summary>
public sealed class CitySource : IWorldSource
{
    readonly Func<int, IEnumerable<BuiltRegion?>> _build;            // in short steps
    readonly WeakReference<Task<BuiltRegion>>?[] _built;
    public IReadOnlyList<(RegionPlan Plan, Rect Land)> Regions { get; }

    /// <summary>The building types in the texts are the ones from now on.</summary>
    public CitySource((string Name, string Text)[] texts, Playground playground, Countryside country, params Vector2[] at)
    {
        CityFiles.Use(texts);
        if (at.Length == 0) at = [Vector2.Zero];
        Regions = at.Select(a =>
        {
            var plan = RegionPlan.Read(texts[0].Text, new(), CityFiles.Sections(texts));
            plan.Land = CityFiles.Land(texts);
            plan.Move(a.X, a.Y);
            Playground.Enter(plan, playground.At + a);
            plan.Hubs.Add(Countryside.Plan(country.At + a));
            return (plan, Around(plan));
        }).ToArray();
        _built = new WeakReference<Task<BuiltRegion>>?[at.Length];
        _build = Build;

        IEnumerable<BuiltRegion?> Build(int i)
        {
            var (ramps, valley) = (playground, country);
            if (at[i] != Vector2.Zero)
            {
                foreach (var step in Playground.Steps(playground.At + at[i]))
                {
                    if (step != null) ramps = step;
                    yield return null;
                }
                foreach (var step in Countryside.Steps(country.At + at[i]))
                {
                    if (step != null) valley = step;
                    yield return null;
                }
            }
            foreach (var region in CityFiles.Steps(texts[0].Text, ramps, valley, at[i], CityFiles.Land(texts), CityFiles.Drawn(texts), CityFiles.Sections(texts))) yield return region == null ? null : new(region, ramps, valley);
        }
    }

    /// <summary>A region that is there already, as the only one.</summary>
    public CitySource(Region region) : this(new BuiltRegion(region)) { }
    public CitySource(BuiltRegion built) => (Regions, _built, _build) = ([(built.Region.Plan, Around(built.Region.Plan))], new WeakReference<Task<BuiltRegion>>?[1], _ => [built]);

    public Task<BuiltRegion> Ask(int region)
    {
        lock (_built)
        {
            if (_built[region] is { } known && known.TryGetTarget(out var task)) return task;
            task = Beside.Do(_build(region));
            _built[region] = new(task);
            return task;
        }
    }

    public void Rest()
    {
        while (Beside.Step()) { }
        foreach (var built in _built)
            if (built != null && built.TryGetTarget(out var task)) Task.WaitAny(task);          // a mistake is told to who asked
    }

    static Rect Around(RegionPlan plan)
    {
        if (plan.Land is { } on) return on.Land.Bounds;
        const double beside = 480;                                   // the open land around hubs and freeways
        var parts = plan.Hubs.SelectMany(h => h.Roads.SelectMany(r => r.Points.Append(r.At(r.A, 0)).Append(r.At(r.B, 0))).DefaultIfEmpty().Select(p => (X: p.Item1 + h.X, Y: p.Item2 + h.Y))).Concat(plan.Freeways.SelectMany(f => f.Via)).ToArray();
        return new Rect(parts.Min(p => p.X), parts.Min(p => p.Y), parts.Max(p => p.X), parts.Max(p => p.Y)).Grow(beside);
    }
}
