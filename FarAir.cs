using Daylight;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>A light atmosphere: far things turn a little toward the color of the sky at the horizon, so that ridges behind each other separate. See Aired in Cel.fx.</summary>
static class FarAir
{
    /// <summary>Meters from the eye. Nothing closer changes.</summary>
    public const float Begins = 600;
    /// <summary>After so many meters more, 63% of Most is reached.</summary>
    const float Deep = 2600;
    /// <summary>The share of the sky's color very far away.</summary>
    const float Most = .42f;
    /// <summary>For tests: none of it.</summary>
    internal static bool Off;
    public static Vector3 Values => Off ? Vector3.Zero : new(Begins, 1 / Deep, Most);
    /// <summary>How much more of it there is at height 0, and 1 / meters up to where that is mostly gone.</summary>
    public static readonly Vector2 Low = new(.2f, 1 / 120f);

    public static Vector3 Color(Look look, double hour)
    {
        var low = Vector3.Lerp(look.Sky[0], look.Sky[2], .35f);
        // Yellow over the dark green of the evening would be gray. A little higher the sky is rose and violet, which stay clear on it. In the morning the violet is higher up
        float morning = hour < 12 ? MathHelper.Clamp((float)hour / 3 - .7f, 0, 1) : 0, warm = MathHelper.Clamp((low.X - low.Z) * (2 + 4 * morning), 0, 1);
        return Vector3.Lerp(low, Vector3.Lerp(Vector3.Lerp(look.Sky[3], look.Sky[4], .8f), Vector3.Lerp(look.Sky[5], look.Sky[6], .4f), morning), warm);
    }
}
