using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>Where a place on the land is on a picture of it from above, north up, and back. X0, Y1: the land at the top left corner. No graphics.</summary>
public readonly record struct MapView(double X0, double Y1, double Scale)
{
    /// <summary>The largest view that shows all of this land in the middle of a picture.</summary>
    public static MapView Fit(Rect land, int width, int height)
    {
        double scale = Math.Min(width / (land.X1 - land.X0), height / (land.Y1 - land.Y0));
        return new((land.X0 + land.X1 - width / scale) / 2, (land.Y0 + land.Y1 + height / scale) / 2, scale);
    }

    public Vector2 ToPicture(double x, double y) => new((float)((x - X0) * Scale), (float)((Y1 - y) * Scale));
    public Vector2 ToLand(Vector2 p) => new((float)(X0 + p.X / Scale), (float)(Y1 - p.Y / Scale));

    /// <summary>The land on a picture of this size.</summary>
    public Rect Seen(int width, int height) => new(X0, Y1 - height / Scale, X0 + width / Scale, Y1);

    /// <summary>So much closer. The land under this pixel stays there.</summary>
    public MapView Zoom(Vector2 at, double by) => new(X0 + at.X / Scale * (1 - 1 / by), Y1 - at.Y / Scale * (1 - 1 / by), Scale * by);

    /// <summary>The land goes along by so many pixels.</summary>
    public MapView Move(Vector2 by) => new(X0 - by.X / Scale, Y1 + by.Y / Scale, Scale);

    /// <summary>The closest one that shows nothing outside of what another one shows on a picture of the same size.</summary>
    public MapView Within(MapView whole, int width, int height)
    {
        if (Scale <= whole.Scale) return whole;
        double right = whole.X0 + width / whole.Scale - width / Scale, bottom = whole.Y1 - height / whole.Scale + height / Scale;
        return this with { X0 = Math.Clamp(X0, whole.X0, right), Y1 = Math.Clamp(Y1, bottom, whole.Y1) };
    }

    /// <summary>All hubs, freeways and railways, and some land around them. beside: how much.</summary>
    public static Rect Around(Region region, double? beside = null)
    {
        var ends = region.Hubs.Select(h => h.Bounds).Concat(region.Ways.SelectMany(f => Enumerable.Range(0, (int)f.Line.Length / 20).Select(i => f.Line.At(i * 20)).Select(p => new Rect(p.X, p.Y, p.X, p.Y)))).ToList();
        return new Rect(ends.Min(r => r.X0), ends.Min(r => r.Y0), ends.Max(r => r.X1), ends.Max(r => r.Y1)).Grow(beside ?? (region.Plan.Land == null ? 170 : 420));
    }
}
