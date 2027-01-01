namespace CityCelTest;

/// <summary>How far it still is to a destination, as the dashboard writes it: "850 m" in steps of 10 m below a kilometer, "2.4 km" in steps of 100 m from there on.</summary>
public static class DistanceText
{
    /// <summary>The meters that are written for this many: the text changes only when this does.</summary>
    public static int Shown(float meters)
    {
        int tens = (int)MathF.Round(MathF.Max(meters, 0) / 10) * 10;
        return tens < 1000 ? tens : (int)MathF.Round(meters / 100) * 100;
    }

    /// <summary>shown: from Shown.</summary>
    public static string Of(int shown) => shown < 1000 ? $"{shown} m" : $"{shown / 1000}.{shown % 1000 / 100} km";

    public static string Of(float meters) => Of(Shown(meters));
}
