using System.Numerics;
using CarPhysics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// The round trip over all freeways, on the left side of the road, and a simple driver that follows it. For automatic runs and tests.
/// A hub is crossed along its main road, from the end where one freeway arrives to the end where the next begins.
/// </summary>
public sealed class Tour
{
    public readonly record struct Leg(Freeway Freeway, int From, int To);          // From and To: points of the path
    public readonly List<Vector2> Path = new();
    public readonly List<Leg> Legs = new();
    int _at;

    /// <summary>lane: 0 is next to the barrier, 1 is the outer one. only: this freeway alone, and a little of the main road at both ends.</summary>
    public Tour(Region region, bool forward, int lane, Freeway? only = null)
    {
        if (only != null) Path.Add(Beyond(only, 0, 20));
        foreach (var f in only != null ? new[] { only } : forward ? region.Freeways : region.Freeways.AsEnumerable().Reverse())
        {
            Straight(Point(f, 0));
            int from = Path.Count;
            for (double s = 0; s < f.Line.Length; s += 4) Path.Add(Point(f, s));
            Path.Add(Point(f, f.Line.Length));
            Legs.Add(new(f, from, Path.Count - 1));
        }
        if (only != null) { Straight(Beyond(only, only.Line.Length, 40)); return; }
        Straight(Path[0]);

        Vector2 Point(Freeway f, double driven)
        {
            double s = forward ? driven : f.Line.Length - driven, off = f.Lane(lane, s);
            var (x, y) = f.Line.At(s, forward ? off : -off);
            return new((float)x, (float)y);
        }
        // straight on from one of its ends
        Vector2 Beyond(Freeway f, double driven, float far)
        {
            var p = Point(f, driven);
            return p + Vector2.Normalize(p - Point(f, driven == 0 ? 2 : driven - 2)) * far;
        }
        void Straight(Vector2 to)
        {
            if (Path.Count == 0) return;
            var from = Path[^1];
            int n = (int)(Vector2.Distance(from, to) / 4);
            for (int i = 1; i < n; i++) Path.Add(Vector2.Lerp(from, to, (float)i / n));
        }
    }

    public int At => _at;
    public float Heading(int i) { var d = Path[(i + 1) % Path.Count] - Path[i % Path.Count]; return MathF.Atan2(d.Y, d.X); }
    public void Begin(int i) => _at = i % Path.Count;

    /// <summary>How fast a good driver is here at most, in m/s: slow enough for the bends ahead.</summary>
    public float Fast(float most)
    {
        const float grip = 3, brakes = 3;
        for (int k = 2; k < 30; k++)
        {
            int i = Math.Min(_at + k, Path.Count - 3);
            float bend = MathF.Sqrt(grip * 4 / MathF.Max(MathF.Abs(MathF.IEEERemainder(Heading(i + 1) - Heading(i), MathF.Tau)), 1e-4f));
            most = MathF.Min(most, MathF.Sqrt(bend * bend + 2 * brakes * MathF.Max(k * 4 - 8, 0)));
        }
        return most;
    }

    /// <summary>What a calm driver does now to stay on the path at this speed, in m/s. The path goes round.</summary>
    public DriverInput Follow(CarState car, float speed)
    {
        for (int k = 0; k < 40 && Distance(_at + 1) <= Distance(_at); k++) _at = (_at + 1) % Path.Count;
        var d = Path[(_at + (car.Speed < 10 ? 2 : 2 + (int)(car.Speed * .15f))) % Path.Count] - car.InWorld;
        float off = MathF.IEEERemainder(MathF.Atan2(d.Y, d.X) - car.Heading, 2 * MathF.PI);
        return new(Math.Clamp((speed - car.Speed) * 3, -1, 1), Math.Clamp(off * 3, -1, 1));

        float Distance(int i) => Vector2.DistanceSquared(Path[i % Path.Count], car.InWorld);
    }
}
