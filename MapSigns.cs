using System.Globalization;
using System.Numerics;

namespace CityCelTest;

/// <summary>
/// The small signs of the map that M opens: flat shapes with one dark line around them. A sign is on the map only where the player can do something today,
/// so there is one for each place that a spot of talks/ opens and one for a talk, and none for a building. The one exception is the house: it marks where the player lives. See MAP-LEARNINGS.md. No graphics.
/// </summary>
public static class MapSigns
{
    const float Grid = 32, Outline = 2.2f;

    const string Red = "E03C34", White = "FFF8E8", Dark = "3C4664", Blue = "4C8CDC", Glass = "A8E0F4", Yellow = "FFD23C", Box = "D89850", Lid = "EBB878";

    // each shape: a color and the corners, on a square of 32, y down. A later one lies on the earlier ones.
    // The most important sign comes first: where two would overlap on the map, the later one goes.
    static readonly Dictionary<string, (Vector3 Color, Vector2[] Corners)[]> All = new()
    {
        // a house with a red roof, a chimney, a door and a window: where the player lives
        [Stories.StoryBook.House] = Shapes($"{Dark} 22,4 26.5,4 26.5,13 22,13", $"{White} 5,15 27,15 27,29.5 5,29.5", $"{Red} 16,2 31,15 29,18 16,7.5 3,18 1,15", $"{Dark} 9,20 14.5,20 14.5,29.5 9,29.5", $"{Glass} 18,20 23.5,20 23.5,25 18,25"),
        // somebody has something to say: a speech bubble
        [Talk] = Shapes($"{White} 5,4 27,4 30,7 30,19 27,22 16,22 8,29 9.5,22 5,22 2,19 2,7", $"{Dark} 11.7,13.0 11.1,14.6 9.5,15.2 7.9,14.6 7.3,13.0 7.9,11.4 9.5,10.8 11.1,11.4", $"{Dark} 18.2,13.0 17.6,14.6 16.0,15.2 14.4,14.6 13.8,13.0 14.4,11.4 16.0,10.8 17.6,11.4", $"{Dark} 24.7,13.0 24.1,14.6 22.5,15.2 20.9,14.6 20.3,13.0 20.9,11.4 22.5,10.8 24.1,11.4"),
        // a box with a tape around it: something to deliver, for pay
        [Job] = Shapes($"{Box} 3,10 29,10 29,28 3,28", $"{Lid} 6,4 26,4 29,10 3,10", $"{White} 13,4 19,4 19.5,10 19.5,17 12.5,17 12.5,10", $"{Dark} 21,21 26,21 26,25 21,25"),
        // a bed from the side under a moon: the player sleeps here
        [Stories.StoryBook.Bed] = Shapes($"{Yellow} 28.8,8.9 27.8,10.6 26.2,11.9 24.3,12.5 22.3,12.5 20.4,11.7 18.9,10.3 18.1,8.4 17.9,6.4 18.5,4.5 19.7,2.9 21.5,1.8 23.4,1.4 22.3,2.7 21.7,4.4 21.8,6.1 22.6,7.7 23.8,8.9 25.4,9.5 27.2,9.5", $"{Dark} 2,12 5.5,12 5.5,29 2,29", $"{Dark} 26.5,19 30,19 30,29 26.5,29", $"{Dark} 2,21.5 30,21.5 30,25 2,25", $"{White} 6.5,16 12,16 13,17 13,21.5 6.5,21.5", $"{Blue} 14,15.5 25,15.5 26.5,17 26.5,21.5 14,21.5"),
        // a pump with its hose
        ["gas_station"] = Shapes($"{Dark} 20,9 24,6 28,10 28,25 25,28 21,25 21,18 23.5,18 23.5,23.5 25.5,23.5 25.5,12 22,11", $"{Red} 5,3 20,3 20,26 5,26", $"{Glass} 8,6 17,6 17,13 8,13", $"{White} 5,17 20,17 20,20 5,20", $"{Dark} 3,26 22,26 22,29.5 3,29.5"),
        // a wrench
        ["repair_shop"] = Shapes($"{Yellow} 11,14.5 14.5,11 28,24.5 28.5,27.5 27.5,28.5 24.5,28", $"{Yellow} 3,8 8.5,13.5 13.5,8.5 8,3 13,3 18,8 17,15.5 15.5,17 8,18 3,13"),
        // a car and a gear: parts for it
        ["mod_shop"] = Shapes($"{Blue} 1.5,24 2.5,18.5 8,17 11.5,12 21,12 25,17 29.5,18.5 30.5,24 30.5,27 1.5,27", $"{Glass} 12.5,13.8 15.5,13.8 15.5,17 10.3,17", $"{Glass} 17.3,13.8 20.2,13.8 22.6,17 17.3,17", $"{Dark} 11.9,27.0 11.4,28.7 10.2,29.9 8.5,30.4 6.8,29.9 5.6,28.7 5.1,27.0 5.6,25.3 6.8,24.1 8.5,23.6 10.2,24.1 11.4,25.3", $"{Dark} 26.9,27.0 26.4,28.7 25.2,29.9 23.5,30.4 21.8,29.9 20.6,28.7 20.1,27.0 20.6,25.3 21.8,24.1 23.5,23.6 25.2,24.1 26.4,25.3", $"{Yellow} 28.5,6.4 30.7,6.4 30.7,8.6 28.5,8.6 28.0,9.8 29.5,11.5 28.0,13.0 26.3,11.5 25.1,12.0 25.1,14.2 22.9,14.2 22.9,12.0 21.7,11.5 20.0,13.0 18.5,11.5 20.0,9.8 19.5,8.6 17.3,8.6 17.3,6.4 19.5,6.4 20.0,5.2 18.5,3.5 20.0,2.0 21.7,3.5 22.9,3.0 22.9,0.8 25.1,0.8 25.1,3.0 26.3,3.5 28.0,2.0 29.5,3.5 28.0,5.2", $"{Dark} 25.9,7.5 25.3,8.8 24.0,9.4 22.7,8.8 22.1,7.5 22.7,6.2 24.0,5.6 25.3,6.2"),
        // a paint roller, and the stripe it has just painted
        ["paint_shop"] = Shapes($"{Dark} 23,6 29.5,6 29.5,17.5 17.5,17.5 17.5,21 14.5,21 14.5,14.5 26.5,14.5 26.5,9 23,9", $"{Red} 3,3 24,3 24,12 3,12", $"{White} 3,3 6.5,3 6.5,12 3,12", $"{Yellow} 13,20 19,20 19,30 13,30"),
    };
    /// <summary>The sign of a spot that starts a talk.</summary>
    public const string Talk = "talk";
    /// <summary>The sign of a spot that plays a quest.</summary>
    public const string Job = Stories.StoryBook.Job;
    /// <summary>After a kind: the same sign in gray, for a place that is closed at this hour.</summary>
    public const string Closed = " closed";
    /// <summary>The kind of a sign, whether or not the place is closed.</summary>
    public static string Kind(string sign) => sign.EndsWith(Closed) ? sign[..^Closed.Length] : sign;

    static (Vector3, Vector2[])[] Shapes(params string[] all) => all.Select(text =>
    {
        var w = text.Split(' ');
        int c = int.Parse(w[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (new Vector3(c >> 16, c >> 8 & 255, c & 255) / 255, w[1..].Select(p => p.Split(',')).Select(p => new Vector2(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture))).ToArray());
    }).ToArray();

    public static bool Has(string kind) => All.ContainsKey(kind);

    /// <summary>Every sign there is, the most important first.</summary>
    public static string[] Kinds { get; } = [.. All.Keys];

    /// <summary>The sign as a square of so many pixels, each red, green, blue and how much it covers, already multiplied by that.</summary>
    public static Vector4[] Paint(string kind, int size)
    {
        var shapes = All[Kind(kind)];
        bool closed = kind.EndsWith(Closed);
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
            if (closed) color = new(.25f + .5f * (color.X * .299f + color.Y * .587f + color.Z * .114f));
            pixels[i] = new(color * covers, covers);
        }
        return pixels;
    }

    // the digits 0 to 9, 3 wide and 5 high, a row in each 3 bits from the top
    static readonly int[] Digits = [0b111_101_101_101_111, 0b010_110_010_010_111, 0b111_001_111_100_111, 0b111_001_111_001_111, 0b101_101_111_001_001, 0b111_100_111_001_111, 0b111_100_111_101_111, 0b111_001_010_010_010, 0b111_101_111_101_111, 0b111_101_111_001_111];

    const int Across = 6;
    /// <summary>Where the sign with this number, from 0, begins on the sheet.</summary>
    public static (int X, int Y) OnSheet(int k, int size) => (k % Across * (size + 44) + 8, k / Across * (size + 44) + 26);

    /// <summary>
    /// All signs in one picture, as large as the map shows them and on its colors, each with a number beside it and no name: what somebody who knows nothing of the game is asked to name.
    /// Red, green, blue. The numbers count from 1 in the order of the kinds.
    /// </summary>
    public static (Vector3[] Pixels, int Wide, int High) Sheet(IReadOnlyList<string> kinds, int size)
    {
        const int dot = 3;
        int cell = size + 44, wide = Across * cell, high = (kinds.Count + Across - 1) / Across * cell + 12 * dot;
        var pixels = new Vector3[wide * high];
        Vector3 land = new Vector3(152, 212, 122) / 255, town = new Vector3(232, 184, 150) / 255, ink = new Vector3(26, 28, 44) / 255;
        Array.Fill(pixels, land);
        for (int k = 0; k < kinds.Count; k++)
        {
            int x0 = k % Across * (size + 44) + 8, y0 = k / Across * (size + 44) + 12, n = k + 1;
            // half of each on the color of houses, as in a town
            for (int y = -6; y < size + 6; y++)
                for (int x = size / 2; x < size + 6; x++) pixels[(y0 + 14 + y) * wide + x0 + x] = town;
            var sign = Paint(kinds[k], size);
            for (int i = 0; i < sign.Length; i++)
            {
                ref var to = ref pixels[(y0 + 14 + i / size) * wide + x0 + i % size];
                to = new Vector3(sign[i].X, sign[i].Y, sign[i].Z) + to * (1 - sign[i].W);
            }
            string text = n.ToString(CultureInfo.InvariantCulture);
            for (int c = 0; c < text.Length; c++)
                for (int bit = 0; bit < 15; bit++)
                    if ((Digits[text[c] - '0'] >> 14 - bit & 1) != 0)
                        for (int y = 0; y < dot; y++)
                            for (int x = 0; x < dot; x++) pixels[(y0 - 8 + bit / 3 * dot + y) * wide + x0 + size + 10 + c * 4 * dot + bit % 3 * dot + x] = ink;
        }
        return (pixels, wide, high);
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
