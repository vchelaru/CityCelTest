using CarPhysics;
using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Flat = System.Numerics.Vector2;

namespace CityCli;

/// <summary>How many draws the game would take at a place, without driving there: the world around it and its culling are the real ones, and only the graphics card is missing.</summary>
sealed class DrawEstimate(IWorldSource source, Palette palette, CarValues car) : IDisposable
{
    readonly Surroundings _around = new(source, palette, true, null, null, _ => { });
    readonly Culling _culling = new();

    /// <summary>Loads what is around a place, up to 1250 m with everything on the ground.</summary>
    public void Load(Flat at) => _around.Need(new(at, 0), new(at, 0), true);

    /// <summary>Of what stands still, from behind a car at a place that isn't far from what was loaded.</summary>
    public int At(Flat at, Flat way)
    {
        var now = _around.Now!;
        var origin = Car.Near(at);
        var ahead = new Vector3(way.X, way.Y, 0);
        var place = new Vector3(at.X - origin.X, at.Y - origin.Y, now.World.StreetAt(at));
        var eye = place - ahead * car.CameraDistance + Vector3.UnitZ * car.CameraHeight;
        var look = DrawCount.Look(eye, place + ahead * (car.CameraDistance / 2) + Vector3.UnitZ * (car.CameraHeight * .46f), origin);
        _culling.MakeRoom(now.Batches.Sum(b => b.Full > 0 ? 0 : b.Places.Length));
        _culling.Find(now.Batches, look, null, null);
        return DrawCount.Of(now.Batches, look);
    }

    public void Dispose() => _around.Dispose();

    /// <summary>Traffic, people, clouds and the driven car, which are not in the estimate: the middle of 1144 frames of 12 drives through 8 towns. 90 % of them had 15 to 100 more than it. See PERFORMANCE.md.</summary>
    const int Moving = 65, Off = 50;
    const float Step = 25, Outside = 500;                   // m between two places; m beside the town from where a road to it counts

    /// <summary>For people: the most draws in a town, on all its streets and on the roads that lead there. section: only its streets. Afterwards the region is the one that the game has, see CityGame.Play.</summary>
    public static IEnumerable<string> Report(Region region, int hub, string? section)
    {
        var (plan, box) = (region.Plan.Hubs[hub], region.Hubs[hub].Bounds);
        var places = new List<(string Name, Flat At, Flat Way)>();
        // on the left of the road, as cars drive
        void Add((double X, double Y) at, (double X, double Y) way, double off, string name) => places.Add((name, new((float)(at.X - way.Y * off), (float)(at.Y + way.X * off)), new((float)way.X, (float)way.Y)));
        foreach (var r in plan.Roads.Where(r => section == null || r.Section == section))
            for (double u = r.A + Step / 2; u < r.B; u += Step)
            {
                var ((x, y), (wx, wy)) = (r.At(u, 0), r.Way(u));
                Add((x + plan.X, y + plan.Y), (wx, wy), r.Half / 2, FormattableString.Invariant($"{plan.Name}.{r.Name} at {u:0} {r.Ways.Plus}"));
                Add((x + plan.X, y + plan.Y), (-wx, -wy), r.Half / 2, FormattableString.Invariant($"{plan.Name}.{r.Name} at {u:0} {r.Ways.Minus}"));
            }
        foreach (var f in region.Freeways.Where(f => section == null && (f.Plan.From.Hub == plan || f.Plan.To.Hub == plan)))
            for (double s = Step / 2; s < f.Line.Length; s += Step)
            {
                var ((x, y), (wx, wy)) = (f.Line.At(s, 0), f.Line.Way(s));
                if (!box.Grow(Outside).Contains(x, y)) continue;
                int side = f.Plan.To.Hub == plan ? 1 : -1;
                Add((x, y), (wx * side, wy * side), f.Lane(1, s), FormattableString.Invariant($"{f.Plan.Name} at {s:0} toward {plan.Name}"));
            }
        if (places.Count == 0) yield break;
        using var estimate = new DrawEstimate(new CitySource(CityGame.Play(region)), new Palette(CityFiles.Materials), City.Car().Values);
        estimate.Load(new((float)(box.X0 + box.X1) / 2, (float)(box.Y0 + box.Y1) / 2));
        foreach (var line in Lines(places.ConvertAll(p => (p.Name, p.At, estimate.At(p.At, p.Way) + Moving)))) yield return line;
    }

    /// <summary>The most, and with too many the three worst places, each 100 m or more from the others.</summary>
    internal static IEnumerable<string> Lines(IReadOnlyList<(string Name, Flat At, int Draws)> places)
    {
        var worst = new List<(string Name, Flat At, int Draws)>();
        foreach (var p in places.OrderByDescending(p => p.Draws)) if (worst.Count < 3 && !worst.Exists(w => Flat.Distance(w.At, p.At) < 100)) worst.Add(p);
        int most = worst[0].Draws;
        yield return $"draws, estimated: at most about {most} in a frame, give or take {Off}, at {worst[0].Name}. A frame may have {FrameTimer.MostDraws}";
        if (most <= FrameTimer.MostDraws) yield break;
        yield return $"PROBABLY OVER THE DRAW LIMIT: use fewer different models in view from there, and measure it with \"drive\"{(worst.Count > 1 ? $". Next: {string.Join(", ", worst.Skip(1).Select(w => $"{w.Draws} at {w.Name}"))}" : "")}";
    }
}
