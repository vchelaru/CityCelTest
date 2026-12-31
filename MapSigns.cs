using System.Globalization;
using System.Numerics;

namespace CityCelTest;

/// <summary>
/// The small signs of the map that M opens: flat shapes with one dark line around them, by the name that a landmark has in city.txt or a place in land.txt.
/// Whatever has no sign of its own here gets the one of a tall building, so a new landmark needs nothing. No graphics.
/// </summary>
public static class MapSigns
{
    const float Grid = 32, Outline = 2.2f;

    const string Red = "E03C34", White = "FFF8E8", Dark = "3C4664", Blue = "4C8CDC", Glass = "A8E0F4", Yellow = "FFD23C", Stone = "A8A898", Green = "3C9C50";

    // each shape: a color and the corners, on a square of 32, y down. A later one lies on the earlier ones
    static readonly Dictionary<string, (Vector3 Color, Vector2[] Corners)[]> All = new()
    {
        // the front of a train
        ["station"] = Shapes($"{White} 9,4 23,4 26,8 26,24 23,27 9,27 6,24 6,8", $"{Blue} 6,18 26,18 26,24 23,27 9,27 6,24", $"{Dark} 9,8 15,8 15,15 9,15", $"{Dark} 17,8 23,8 23,15 17,15", $"{Yellow} 9,20 12,20 12,23 9,23", $"{Yellow} 20,20 23,20 23,23 20,23"),
        // a torii
        ["shrine"] = Shapes($"{Red} 3,5 9,7 23,7 29,5 28,11 4,11", $"{Red} 6,14.5 26,14.5 26,18 6,18", $"{Red} 8,10 12,10 11.5,28 7,28", $"{Red} 20,10 24,10 25,28 20.5,28", $"{Red} 14.5,10 17.5,10 17.5,16 14.5,16"),
        ["radiotower"] = Shapes($"{Red} 15,2 17,2 18.5,12 24,29 19,29 16,21 13,29 8,29 13.5,12", $"{White} 14.2,8 17.8,8 18.5,12 13.5,12", $"{White} 12.3,16 19.7,16 21,20 11,20", $"{Yellow} 10.5,12 21.5,12 20.5,15.5 11.5,15.5"),
        // of the harbor, with its load on the rope
        ["crane"] = Shapes($"{Yellow} 3,8 29,8 29,12 3,12", $"{Yellow} 15,3 18,3 28,9 24,9 17,6 9,9 6,9", $"{Yellow} 13,10 17,10 17,29 13,29", $"{Yellow} 21,10 25,10 25,29 21,29", $"{Yellow} 14,18 24,18 24,21 14,21", $"{Dark} 6.2,12 7.4,12 7.4,18 6.2,18", $"{Red} 3,18 11,18 11,24 3,24"),
        ["pagoda"] = Shapes($"{Yellow} 15,1 17,1 17,7 15,7", $"{White} 12,8 20,8 20,28 12,28", $"{Green} 16,4 24,10.5 8,10.5", $"{Green} 12,12.5 20,12.5 26,18 6,18", $"{Green} 11,20 21,20 28,26 4,26", $"{Red} 10,26 22,26 22,29 10,29"),
        // with the clock over the door
        ["school"] = Shapes($"{White} 3,14 29,14 29,28 3,28", $"{White} 11,9 21,9 21,28 11,28", $"{Red} 16,2.5 23,9.5 9,9.5", $"{Yellow} 14,11 18,11 19,13 18,16 14,16 13,13", $"{Blue} 5,17 9,17 9,20 5,20", $"{Blue} 23,17 27,17 27,20 23,20", $"{Blue} 5,22.5 9,22.5 9,25.5 5,25.5", $"{Blue} 23,22.5 27,22.5 27,25.5 23,25.5", $"{Dark} 13.5,20 18.5,20 18.5,28 13.5,28"),
        ["castle"] = Shapes($"{Stone} 7,23 25,23 28,29 4,29", $"{White} 8,16 24,16 24,23 8,23", $"{White} 11,8 21,8 21,15 11,15", $"{Dark} 8,14 24,14 28,18.5 4,18.5", $"{Dark} 16,2 24,9.5 8,9.5", $"{Yellow} 14.5,2 17.5,2 17.5,4.5 14.5,4.5"),
        ["volcano"] = Shapes($"{White} 18,1 23,2 24,5 20,6.5 16,5", $"{Blue} 13,8 19,8 30,28 2,28", $"{White} 13,8 19,8 23.4,16 20,14.5 18,18 15.5,14.5 12,18 8.6,16"),
        // a road that winds up to the gap between two mountains
        ["pass"] = Shapes($"{Green} 10,5 17,18 22,8 30,28 2,28", $"{Yellow} 15.5,17 18,17 17,20 22,23 18,28 12,28 16.5,23.5 12.5,20.5"),
        // two towers and the ropes between them
        ["bridge"] = Shapes($"{Red} 1,20 31,20 31,24 1,24", $"{Red} 7,5 11,5 11,28 7,28", $"{Red} 21,5 25,5 25,28 21,28", $"{White} 9,5 10.5,5 13,12 16,14 19,12 21.5,5 23,5 20,14.5 16,17 12,14.5", $"{White} 8,5 9,8 3,20 1,20", $"{White} 24,5 23,8 29,20 31,20"),
        // a wide brush with fresh paint
        ["paint_shop"] = Shapes($"{Yellow} 13.5,2 18.5,2 19.5,13 12.5,13", $"{Dark} 7,12 25,12 25,18 7,18", $"{Red} 7,18 25,18 25,27 21,25 18,29.5 14,26 10.5,28 7,25"),
        // a pump with its hose
        ["gas_station"] = Shapes($"{Dark} 20,9 24,6 28,10 28,25 25,28 21,25 21,18 23.5,18 23.5,23.5 25.5,23.5 25.5,12 22,11", $"{Red} 5,3 20,3 20,26 5,26", $"{Glass} 8,6 17,6 17,13 8,13", $"{White} 5,17 20,17 20,20 5,20", $"{Dark} 3,26 22,26 22,29.5 3,29.5"),
        // a wrench
        ["repair_shop"] = Shapes($"{Yellow} 11,14.5 14.5,11 28,24.5 28.5,27.5 27.5,28.5 24.5,28", $"{Yellow} 3,8 8.5,13.5 13.5,8.5 8,3 13,3 18,8 17,15.5 15.5,17 8,18 3,13"),
        ["place"] = Shapes($"{Yellow} 16,2 20,11.5 30,12.2 22.3,18.7 24.8,28.5 16,23 7.2,28.5 9.7,18.7 2,12.2 12,11.5"),
        [Other] = Shapes($"{Glass} 12,3 20,3 23,29 9,29", $"{Blue} 16,3 20,3 23,29 16,29", $"{White} 11.3,8 20.7,8 21,10.5 11,10.5", $"{White} 10.6,14 21.4,14 21.7,16.5 10.3,16.5", $"{White} 9.9,20 22.1,20 22.4,22.5 9.6,22.5"),
    };
    const string Other = "";

    static (Vector3, Vector2[])[] Shapes(params string[] all) => all.Select(text =>
    {
        var w = text.Split(' ');
        int c = int.Parse(w[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (new Vector3(c >> 16, c >> 8 & 255, c & 255) / 255, w[1..].Select(p => p.Split(',')).Select(p => new Vector2(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture))).ToArray());
    }).ToArray();

    public static bool Has(string kind) => kind != Other && All.ContainsKey(kind);

    /// <summary>The sign as a square of so many pixels, each red, green, blue and how much it covers, already multiplied by that.</summary>
    public static Vector4[] Paint(string kind, int size)
    {
        var shapes = All.GetValueOrDefault(kind) ?? All[Other];
        var pixels = new Vector4[size * size];
        float pixel = Grid / size;
        for (int i = 0; i < pixels.Length; i++)
        {
            var p = new Vector2(i % size + .5f, i / size + .5f) * pixel;
            float nearest = float.MaxValue;
            var color = new Vector3(26, 28, 44) / 255;
            foreach (var (paint, corners) in shapes)
            {
                float away = Away(p, corners);
                nearest = Math.Min(nearest, away);
                color = Vector3.Lerp(color, paint, Math.Clamp(.5f - away / pixel, 0, 1));
            }
            float covers = Math.Clamp(.5f - (nearest - Outline) / pixel, 0, 1);
            pixels[i] = new(color * covers, covers);
        }
        return pixels;
    }

    /// <summary>How far a point is from a shape, less than 0 inside.</summary>
    static float Away(Vector2 p, Vector2[] corners)
    {
        float least = float.MaxValue;
        bool inside = false;
        for (int i = 0, k = corners.Length - 1; i < corners.Length; k = i++)
        {
            Vector2 a = corners[i], along = corners[k] - a, to = p - a;
            least = Math.Min(least, (to - along * Math.Clamp(Vector2.Dot(to, along) / along.LengthSquared(), 0, 1)).LengthSquared());
            if (a.Y > p.Y != corners[k].Y > p.Y && p.X < along.X * (p.Y - a.Y) / along.Y + a.X) inside = !inside;
        }
        return MathF.Sqrt(least) * (inside ? -1 : 1);
    }
}
