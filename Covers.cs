using System.Numerics;

namespace CityCelTest;

/// <summary>
/// The two covers over the picture. The dark of a scene or of sleep is black and lies over the city, the mirror and the dials, and under the windows with text to read. The cover of a jump has the ink of the map and lies over everything.
/// A jump in the dark, as to the parking spot of a bed or to the car of a scene, would show its ink over the black, so its cover is as much darker as the picture already is.
/// </summary>
public static class Covers
{
    /// <summary>How much of the picture is black at this dark, 0 to 1.</summary>
    public static float Black(float dark) => dark * dark * (3 - 2 * dark);

    /// <summary>The color of the cover of a jump, times its share as a SpriteBatch wants it. cover and dark: 0 to 1.</summary>
    public static Vector4 Jump(Vector3 ink, float cover, float dark) => new Vector4(ink * (1 - Black(dark)), 1) * (cover * cover);

    /// <summary>What the window shows of a color of the picture under both covers.</summary>
    public static Vector3 Shown(Vector3 picture, Vector3 ink, float cover, float dark)
    {
        var jump = Jump(ink, cover, dark);
        return picture * (1 - Black(dark)) * (1 - jump.W) + new Vector3(jump.X, jump.Y, jump.Z);
    }
}
