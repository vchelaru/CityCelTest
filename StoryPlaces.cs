using System.Globalization;
using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>The files of talks/, and the places that they name. No graphics.</summary>
public static class StoryPlaces
{
    public static (string Name, string Text)[] Texts() => Path.Combine(CityFiles.Root, "talks") is var folder && Directory.Exists(folder)
        ? Directory.GetFiles(folder, "*.txt").Order(StringComparer.Ordinal).Select(f => ("talks/" + Path.GetFileName(f), File.ReadAllText(f))).ToArray() : [];

    /// <summary>"hub x,y", "hub.road at position" (the middle of the road there), or "x,y" of the whole land. Null when there is no such place.</summary>
    public static Vector2? Find(Region region, string text)
    {
        var w = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w is [var land]) return Pair(land);
        if (w is [var name, var at] && region.Plan.Hubs.Find(h => h.Name == name) is { } hub && Pair(at) is { } p) return p + new Vector2((float)hub.X, (float)hub.Y);
        if (w is [var on, "at", var position] && on.Split('.') is [var town, var way] && Number(position) is { } u
            && region.Plan.Hubs.Find(h => h.Name == town) is { } of && of.Roads.Find(r => r.Name == way) is { } road && u >= road.A && u <= road.B)
            return road.At(u, 0) is var (x, y) ? new((float)(of.X + x), (float)(of.Y + y)) : null;
        return null;

        static float? Number(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && float.IsFinite(v) ? v : null;
        static Vector2? Pair(string s) => s.Split(',') is [var a, var b] && Number(a) is { } x && Number(b) is { } y ? new(x, y) : null;
    }
}
