using System.Globalization;
using System.Numerics;
using CityGen;

namespace CityCelTest;

/// <summary>The files of talks/, and the places that they name. No graphics.</summary>
public static class StoryPlaces
{
    public static (string Name, string Text)[] Texts() => Path.Combine(CityFiles.Root, "talks") is var folder && Directory.Exists(folder)
        ? Directory.GetFiles(folder, "*.txt").Order(StringComparer.Ordinal).Select(f => ("talks/" + Path.GetFileName(f), File.ReadAllText(f))).ToArray() : [];

    /// <summary>The files of quests/.</summary>
    public static (string Name, string Text)[] Quests() => Path.Combine(CityFiles.Root, "quests") is var folder && Directory.Exists(folder)
        ? Directory.GetFiles(folder, "*.csv").Order(StringComparer.Ordinal).Select(f => ("quests/" + Path.GetFileName(f), File.ReadAllText(f))).ToArray() : [];

    /// <summary>The names of the quests of quests/, which a spot of talks/ can wait for: "if aunt done".</summary>
    public static IEnumerable<string> Played() => Quests().Select(q => Path.GetFileNameWithoutExtension(q.Name));

    /// <summary>The places that a town names, see "place" in city.txt.</summary>
    public static IEnumerable<Stories.QuestPlace> Named(Plan town)
    {
        foreach (var p in town.Places)
        {
            var r = p.Road;
            Vector2 At(double u, double off) => r.At(Math.Clamp(u, r.A, r.B), off) is var (x, y) ? new((float)(town.X + x), (float)(town.Y + y)) : default;
            yield return new(p.Name, At(p.At, p.Side * (r.Half - 1.8)), At(p.At, p.Side * (r.Front + 3)), At(p.At + 7 * p.Side, -p.Side * (r.Half + r.Walk / 2)));
        }
    }

    /// <summary>
    /// How high the eye of this place has to be to see what stands there over a car in the lane before it, and how high up in the middle of what stands there it looks. The eye is where the foot of that
    /// still shows over the roof of the car, and the roof is at the lower edge. length, width, roof: of the car. low: the tangent of the angle from the middle of the picture down to that edge.
    /// </summary>
    public static (float Eye, float Target) OverCar(Stories.QuestPlace at, float length, float width, float roof, float low)
    {
        Vector2 way = at.Front - at.Eye, road = Vector2.Normalize(new(-(at.Front - at.Stop).Y, (at.Front - at.Stop).X)), side = new(-road.Y, road.X);
        float far = way.Length(), close = 0;
        way /= far;
        foreach (int s in new[] { -1, 1 })
            foreach (int t in new[] { -1, 1 })
                close = Math.Max(close, Vector2.Dot(at.Stop - at.Eye + road * (s * length / 2) + side * (t * width / 2), way));
        float over = roof + .2f, eye = over * far / (far - close);                       // a little above the roof, for the mirrors and the springs
        return (eye, eye - far * MathF.Tan(MathF.Atan(eye / far) - MathF.Atan(low)));
    }

    /// <summary>"hub x,y", "hub.road at position" (the middle of the road there), "x,y" of the whole land, or the name of a "place" line of a town, which is where a car stops for it. Null when there is no such place.</summary>
    public static Vector2? Find(RegionPlan plan, string text)
    {
        var w = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w is [var land]) return Pair(land) ?? plan.Hubs.SelectMany(Named).FirstOrDefault(p => p.Name == land)?.Stop;
        if (w is [var name, var at] && plan.Hubs.Find(h => h.Name == name) is { } hub && Pair(at) is { } p) return p + new Vector2((float)hub.X, (float)hub.Y);
        if (w is [var on, "at", var position] && on.Split('.') is [var town, var way] && Number(position) is { } u
            && plan.Hubs.Find(h => h.Name == town) is { } of && of.Roads.Find(r => r.Name == way) is { } road && u >= road.A && u <= road.B)
            return road.At(u, 0) is var (x, y) ? new((float)(of.X + x), (float)(of.Y + y)) : null;
        return null;

        static float? Number(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && float.IsFinite(v) ? v : null;
        static Vector2? Pair(string s) => s.Split(',') is [var a, var b] && Number(a) is { } x && Number(b) is { } y ? new(x, y) : null;
    }
}
