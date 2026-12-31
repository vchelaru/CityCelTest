using Daylight;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>A light atmosphere: far things turn a little toward the color of the sky at the horizon, so that ridges behind each other separate. How much: Haze. See Aired in Cel.fx.</summary>
static class FarAir
{
    public static Vector3 Values(Haze haze) => new(haze.Begins, 1 / haze.Deep, haze.Most);
    /// <summary>How much more of it there is at height 0, and 1 / meters up to where that is mostly gone. Never more than all.</summary>
    public static Vector2 Low(Haze haze) => new(Math.Min(.2f, 1 / Math.Max(haze.Most, .01f) - 1), 1 / 120f);

    /// <summary>The haze for what shines: in a thicker one than the default it gets this many times as far as other things before it fades.</summary>
    public const float Farther = 8;
    public static Haze Lights(Haze haze) => haze with { Deep = Math.Max(haze.Deep, Math.Min(haze.Deep * Farther, Haze.Default.Deep)) };

    /// <summary>How much of a light gets through, as Through in Cel.fx: all of it in the default haze.</summary>
    public static float Through(Haze haze, float far, float height)
    {
        float Clear(Haze h, float low) => 1 - (1 - MathF.Exp(Math.Min(h.Begins - far, 0) / h.Deep)) * h.Most * (1 + low * MathF.Exp(-Math.Max(height, 0) * Low(h).Y));
        return MathHelper.Clamp(Clear(Lights(haze), Low(haze).X) / Clear(Haze.Default, Low(Haze.Default).X), 0, 1);
    }

    public static Vector3 Color(Look look, double hour)
    {
        var low = Vector3.Lerp(look.Sky[0], look.Sky[2], .35f);
        // Yellow over the dark green of the evening would be gray. A little higher the sky is rose and violet, which stay clear on it. In the morning the violet is higher up
        float morning = hour < 12 ? MathHelper.Clamp((float)hour / 3 - .7f, 0, 1) : 0, warm = MathHelper.Clamp((low.X - low.Z) * (2 + 4 * morning), 0, 1);
        return Vector3.Lerp(low, Vector3.Lerp(Vector3.Lerp(look.Sky[3], look.Sky[4], .8f), Vector3.Lerp(look.Sky[5], look.Sky[6], .4f), morning), warm);
    }
}
