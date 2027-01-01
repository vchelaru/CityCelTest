using System.Globalization;

namespace CityCelTest;

/// <summary>
/// Buildings that differ only in how many floors they have are copies of one model, that of the highest one, so that all of a width are one draw. A copy says how much lower it is:
/// Lowered in Cel.fx leaves out the upper floors and lets the roof down. CelModel.Lower has the shapes of the lower ones, for everything that isn't drawn.
/// </summary>
/// <param name="Ground">m: how high the ground floor is.</param>
/// <param name="Floor">m: and each of the others.</param>
/// <param name="Most">How many floors the model has.</param>
sealed record Tall(string Kind, float Ground, float Floor, int Most)
{
    static readonly Tall[] All = [new("zakkyo", 3.6f, 3, 9), new("office", 4.6f, 3.3f, 16)];                  // see art/japan.py and art/hubs.py

    /// <summary>For tests: every height is drawn with its own model.</summary>
    internal static bool Off;

    /// <summary>What begins so far below the end of the walls belongs to the roof. As in Cel.fx.</summary>
    const float Rim = .06f;
    /// <summary>Where the walls end.</summary>
    float Top => Ground + (Most - 1) * Floor;

    /// <summary>For the name of a building such as zakkyo_56x5, or null: how it is made from which model, and how many floors less it has.</summary>
    static (Tall Of, string Model, int Less)? Find(string piece)
    {
        int x = piece.LastIndexOf('x'), end = piece.Length;
        var of = Array.Find(All, t => piece.StartsWith(t.Kind + "_"));
        while (end > x + 1 && !char.IsAsciiDigit(piece[end - 1])) end--;             // what follows the floors is a style, as the a of office_120x9a: each has a model of its own
        return Off || of == null || !int.TryParse(piece.AsSpan(x + 1, end - x - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int floors) || floors < 2 || floors > of.Most ? null : (of, piece[..(x + 1)] + of.Most + piece[end..], of.Most - floors);
    }

    /// <summary>The model that this piece is drawn with.</summary>
    public static string Model(string piece) => Find(piece)?.Model ?? piece;

    /// <summary>For Paint.Z of its copies, which such buildings don't need for a color: 0, or below 0 two numbers in one, in decimeters: a thousand times Top, and how much lower it is.</summary>
    public static float Lower(string piece) => Find(piece) is (var of, _, > 0 and var less) ? -(MathF.Round(of.Top * 10) * 1000 + MathF.Round(less * of.Floor * 10)) : 0;

    /// <summary>For a model of the highest: how the lower ones are made, those with one floor less first.</summary>
    public static (Tall Of, string[] Names)? Lowers(string model) => Find(model) is (var of, _, 0) ? (of, Enumerable.Range(1, of.Most - 2).Select(less => model[..(model.LastIndexOf('x') + 1)] + (of.Most - less) + model[(model.LastIndexOf('x') + 1 + of.Most.ToString(CultureInfo.InvariantCulture).Length)..]).ToArray()) : null;

    static readonly string[] Boards = ["indigo", "teal", "blue", "vermilion"];
    /// <summary>The color of the board over the door of an office, which its name draws: the one model of all heights has it as its second paint. Null for any other piece.</summary>
    public static string? Board(string piece) => piece.StartsWith("office_") ? Boards[piece.Sum(c => c) % Boards.Length] : null;

    /// <summary>The number of its shape in CelModel.Lower, for a Paint.Z below 0.</summary>
    public int Less(float paint) => (int)MathF.Round(-paint % 1000 / 10 / Floor);

    /// <summary>The height of a point of the model on a building with so many floors less, or null where that has none.</summary>
    public float? At(float z, int less)
    {
        float top = Top - Rim, down = less * Floor;
        return z > top ? z - down : z > top - down ? null : z;
    }
}
