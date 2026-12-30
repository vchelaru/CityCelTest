using System.Numerics;

namespace Daylight;

/// <summary>
/// The colors of one moment. Turn: how a painted color c changes, xyz + w: c * (1 - w) + brightness of c * xyz, so (0, 0, 0, 0)
/// leaves it alone. Sky: the 8 bands from the horizon up. All sRGB, 0 to 1.
/// </summary>
public sealed class Look
{
    public const int Bands = 8;
    public readonly Vector3[] Sky = new Vector3[Bands];
    public Vector4 Light, Mid, Shadow, Clouds, Mountain;
    public Vector3 Ink, Sun;
    /// <summary>The rings around the sun: a color, and how much of the sky it covers, 0 to 1.</summary>
    public Vector4 Outer, Inner;

    /// <summary>Everything as it was painted, under a blue sky.</summary>
    public static Look Painted()
    {
        var look = new Look { Ink = Color("#161826"), Sun = Vector3.One };
        look.SetSky(new[] { Color("#58B8FF"), Color("#0C48D0") });
        return look;
    }

    public static Vector3 Color(string hex) => new(Convert.ToInt32(hex[1..3], 16) / 255f, Convert.ToInt32(hex[3..5], 16) / 255f, Convert.ToInt32(hex[5..7], 16) / 255f);

    public static Vector4 Turn(Vector3 color, float how) => new(color * 2 * how, how);

    public static Vector3 Apply(Vector4 turn, Vector3 c) => c * (1 - turn.W) + new Vector3(turn.X, turn.Y, turn.Z) * (c.X * .299f + c.Y * .587f + c.Z * .114f);

    /// <summary>Spreads some colors over the bands, blended as light rather than as numbers on a screen.</summary>
    public void SetSky(Vector3[] colors)
    {
        for (int i = 0; i < Bands; i++)
        {
            float at = i / (Bands - 1f) * (colors.Length - 1);
            int k = Math.Min((int)at, colors.Length - 2);
            Sky[i] = Each(Vector3.Lerp(Each(colors[k], ToLinear), Each(colors[k + 1], ToLinear), at - k), v => MathF.Pow(v, 1 / 2.4f) * 1.055f - .055f);
        }
        static Vector3 Each(Vector3 c, Func<float, float> f) => new(f(c.X), f(c.Y), f(c.Z));
        static float ToLinear(float c) => c <= .04045f ? c / 12.92f : MathF.Pow((c + .055f) / 1.055f, 2.4f);
    }

    /// <summary>Becomes the blend of two others.</summary>
    public void Blend(Look a, Look b, float f)
    {
        for (int i = 0; i < Bands; i++) Sky[i] = Vector3.Lerp(a.Sky[i], b.Sky[i], f);
        (Light, Mid, Shadow) = (Vector4.Lerp(a.Light, b.Light, f), Vector4.Lerp(a.Mid, b.Mid, f), Vector4.Lerp(a.Shadow, b.Shadow, f));
        (Clouds, Mountain) = (Vector4.Lerp(a.Clouds, b.Clouds, f), Vector4.Lerp(a.Mountain, b.Mountain, f));
        (Outer, Inner) = (Vector4.Lerp(a.Outer, b.Outer, f), Vector4.Lerp(a.Inner, b.Inner, f));
        (Ink, Sun) = (Vector3.Lerp(a.Ink, b.Ink, f), Vector3.Lerp(a.Sun, b.Sun, f));
    }
}
