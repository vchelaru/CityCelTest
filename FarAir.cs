using Daylight;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>A light atmosphere: far things turn a little toward the color of the sky at the horizon, so that ridges behind each other separate. How much: Haze. See Aired in Cel.fx.</summary>
static class FarAir
{
    public static Vector3 Values(Haze haze) => new(haze.Begins, 1 / haze.Deep, haze.Most);
    /// <summary>How much more of it there is at height 0, and 1 / meters up to where that is mostly gone. Never more than all.</summary>
    public static Vector2 Low(Haze haze) => new(Math.Min(.2f, 1 / Math.Max(haze.Most, .01f) - 1), 1 / 120f);

    public static Vector3 Color(Look look, double hour)
    {
        var low = Vector3.Lerp(look.Sky[0], look.Sky[2], .35f);
        // Yellow over the dark green of the evening would be gray. A little higher the sky is rose and violet, which stay clear on it. In the morning the violet is higher up
        float morning = hour < 12 ? MathHelper.Clamp((float)hour / 3 - .7f, 0, 1) : 0, warm = MathHelper.Clamp((low.X - low.Z) * (2 + 4 * morning), 0, 1);
        return Vector3.Lerp(low, Vector3.Lerp(Vector3.Lerp(look.Sky[3], look.Sky[4], .8f), Vector3.Lerp(look.Sky[5], look.Sky[6], .4f), morning), warm);
    }
}
