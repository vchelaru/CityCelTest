using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>
/// Which land is where on the round map of the dashboard: the way the car points is up, and the car is below the middle. On the dial, x is to the
/// right and y down, and the rim is at 1. Car: counted from any point, which is best a near one. Ahead: meters from the car to the rim before it. No graphics.
/// </summary>
public readonly record struct MiniMapView(Vector2 Car, float Heading, float Ahead)
{
    public const float Low = .42f;                                // of the car below the middle
    const float InTown = 120, AmongDecks = 80;
    /// <summary>From the middle to the rim, in meters.</summary>
    public float Radius => Ahead / (1 + Low);

    public Vector2 ToLand(Vector2 dial)
    {
        var (sin, cos) = MathF.SinCos(Heading);
        float right = dial.X * Radius, ahead = (Low - dial.Y) * Radius;
        return Car + new Vector2(cos * ahead + sin * right, sin * ahead - cos * right);
    }

    public Vector2 ToDial(Vector2 land)
    {
        var (sin, cos) = MathF.SinCos(Heading);
        var d = land - Car;
        return new((d.X * sin - d.Y * cos) / Radius, Low - (d.X * cos + d.Y * sin) / Radius);
    }

    /// <summary>How far to turn an arrow that points right so that it points on the dial where something with this heading points in the world,
    /// in degrees against the clock. own: the heading of the car, which is up.</summary>
    public static float Turn(float own, float heading) => 90 + (heading - own) * 180 / MathF.PI;

    /// <summary>The place on the rim that lies north of the middle.</summary>
    public static Vector2 North(float heading) => new(-MathF.Cos(heading), -MathF.Sin(heading));

    /// <summary>Closer where decks and ramps lie over each other, changing over some meters around them.</summary>
    public static float AheadAt(MiniMapPlace[] places, Vector2 car)
    {
        float far = 1;
        foreach (var p in places)
        {
            if (p.Levels < 2) continue;
            var r = p.Land;
            float x = (float)Math.Max(Math.Max(r.X0 - car.X, car.X - r.X1), 0), y = (float)Math.Max(Math.Max(r.Y0 - car.Y, car.Y - r.Y1), 0);
            far = Math.Min(far, MathF.Sqrt(x * x + y * y) / 50);
        }
        return AmongDecks + (InTown - AmongDecks) * far * far * (3 - 2 * far);
    }

    // ------------------------------------------------------------ levels
    const float Story = 3.4f, Slack = .4f;                        // between two levels of decks

    /// <summary>The level that something so far above the ground belongs to: 0 is the ground, and of is the highest one there.</summary>
    public static int Level(float height, int of) => Math.Clamp((int)MathF.Floor(height / Story + .5f), 0, of);

    /// <summary>The level of a car that was on another one: it changes half way up, and back only a little further down.</summary>
    public static int Level(float height, int of, int was) => Level(height - Slack, of) > was ? Level(height - Slack, of) : Level(height + Slack, of) < was ? Level(height + Slack, of) : was;

    /// <summary>The same for a car anywhere: on the ground where no place has decks. height: as in the world.</summary>
    public static int Level(MiniMapPlace[] places, Vector2 car, float height, int was)
    {
        foreach (var p in places) if (p.Land.Contains(car.X, car.Y)) return Level(height - (p.Ground?.Drawn(car.X, car.Y) ?? 0), p.Levels, was);
        return 0;
    }
}

/// <summary>A place where roads lie above the ground.</summary>
public readonly record struct MiniMapPlace(Rect Land, Relief? Ground, int Levels)
{
    public static MiniMapPlace[] In(Region region) => region.All.Where(l => l.Decks.Count > 0 || l.Marks.Any(m => m.Top != null)).Select(l => new MiniMapPlace(l.Relief?.Land ?? l.Bounds, l.Relief, l.Levels)).ToArray();
}
