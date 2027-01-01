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
        foreach (var p in town.Places) yield return Of(town, p.Name, p.Road, p.At, p.Side);
    }

    /// <summary>The place that such a line names, whether or not a map has it.</summary>
    internal static Stories.QuestPlace Of(Plan town, string name, Road r, double at, int side)
    {
        Vector2 At(double u, double off) => r.At(Math.Clamp(u, r.A, r.B), off) is var (x, y) ? new((float)(town.X + x), (float)(town.Y + y)) : default;
        return new(name, At(at, side * (r.Half - 1.8)), At(at, side * (r.Front + 3)), At(at + 7 * side, -side * (r.Half + r.Walk / 2)));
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

    /// <summary>How a car shows in a picture with the box of a talk: all of its body above the box, none of it in the picture, or cut by the box or an edge.</summary>
    public enum Shows { Whole, Out, Cut }

    /// <summary>
    /// eye, target: of the camera, with heights over the road. car, heading, length, width, roof: where the car stands on that road, and its size. lens: the tangent of half the angle of the picture from side to side.
    /// tall: its height by its width. covers: the share of its height that the box of a talk covers at its lower edge. Counted is the body at half its height: wheels behind the box are how every look has them.
    /// </summary>
    public static Shows Sees(Vector3 eye, Vector3 target, Vector2 car, float heading, float length, float width, float roof, float lens, float tall, float covers)
    {
        Vector3 ahead = Vector3.Normalize(target - eye), right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitZ)), up = Vector3.Cross(right, ahead);
        Vector2 along = new(MathF.Cos(heading), MathF.Sin(heading)), side = new(-along.Y, along.X);
        int above = 0, outside = 0;
        foreach (int s in new[] { -1, 1 })
            foreach (int t in new[] { -1, 1 })
            {
                Vector3 p = new Vector3(car + along * (s * length / 2) + side * (t * width / 2), roof / 2) - eye;
                float far = Vector3.Dot(p, ahead), x = Vector3.Dot(p, right) / far, y = Vector3.Dot(p, up) / far;
                if (far <= .1f || MathF.Abs(x) > lens || y > lens * tall || y < -lens * tall) outside++;
                else if (y >= -lens * tall * (1 - 2 * covers)) above++;
            }
        return above == 4 ? Shows.Whole : outside == 4 ? Shows.Out : Shows.Cut;
    }

    /// <summary>
    /// The place with an eye for "look" that doesn't have the box of a talk cut the car: its own, when the car shows whole from there or not at all, as it does for a car in the stop.
    /// A car that arrived from the other end stands in the lane below that eye. Then the eye is another point of the same side of the road, from which the car shows whole, or else not at all.
    /// high, to: the heights of the eye and of what it looks at over the road. The rest as Sees.
    /// </summary>
    public static Stories.QuestPlace Framed(Stories.QuestPlace at, float high, float to, Vector2 car, float heading, float length, float width, float roof, float lens, float tall, float covers)
    {
        Shows From(Vector2 eye) => Sees(new(eye, high), new(at.Front, to), car, heading, length, width, roof, lens, tall, covers);
        if (From(at.Eye) != Shows.Cut) return at;
        Vector2 across = Vector2.Normalize(at.Front - at.Stop), road = new(-across.Y, across.X), own = at.Eye - at.Stop;
        float along = Vector2.Dot(own, road), over = Vector2.Dot(own, across);
        var others = new[] { -1f, 1.7f, -1.7f, 2.4f, -2.4f }.Select(k => at.Stop + across * over + road * (along * k)).ToArray();
        return others.Where(e => From(e) == Shows.Whole).Concat(others.Where(e => From(e) == Shows.Out)).Select(e => at with { Eye = e }).FirstOrDefault(at);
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
