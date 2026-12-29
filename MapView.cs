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

    /// <summary>All hubs and freeways, and some land around them. beside: how much.</summary>
    public static Rect Around(Region region, double? beside = null)
    {
        var ends = region.Hubs.Select(h => h.Bounds).Concat(region.Freeways.SelectMany(f => Enumerable.Range(0, (int)f.Line.Length / 20).Select(i => f.Line.At(i * 20)).Select(p => new Rect(p.X, p.Y, p.X, p.Y)))).ToList();
        return new Rect(ends.Min(r => r.X0), ends.Min(r => r.Y0), ends.Max(r => r.X1), ends.Max(r => r.Y1)).Grow(beside ?? (region.Plan.Land == null ? 170 : 420));
    }
}
