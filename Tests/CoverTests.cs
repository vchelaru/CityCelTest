using System.Numerics;
using CityCelTest;
using Xunit;

/// <summary>The dark of a scene or of sleep and the cover of a jump, as plain numbers: what the window shows of a bright picture in each frame.</summary>
public sealed class CoverTests
{
    static readonly Vector3 Ink = new Vector3(26, 28, 44) / 255, Day = Vector3.One;

    /// <summary>As in a bed with a parking spot, or a scene that fades out and then puts the player in a car: the picture is black, and then the jump covers it, holds and uncovers it.</summary>
    [Fact]
    public void AJumpInTheDarkShowsNothing()
    {
        for (float cover = 0; cover <= 1; cover += .125f)
            Assert.Equal(Vector3.Zero, Covers.Shown(Day, Ink, cover, 1));
    }

    /// <summary>While the dark goes, a cover that is still there never makes the picture brighter than the ink or the picture itself.</summary>
    [Fact]
    public void WakingUpUnderACoverOnlyGetsBrighter()
    {
        float last = 0;
        for (int i = 0; i <= 20; i++)
        {
            float dark = 1 - i / 20f, cover = Math.Max(1 - i / 4f, 0);
            float now = Covers.Shown(Day, Ink, cover, dark).X;
            Assert.True(now >= last, $"frame {i}: {now} after {last}");
            last = now;
        }
    }

    /// <summary>A jump in daylight is as before: all ink when it covers, and the picture when it doesn't.</summary>
    [Fact]
    public void AJumpByDayHasTheInkOfTheMap()
    {
        Assert.Equal(Ink, Covers.Shown(Day, Ink, 1, 0));
        Assert.Equal(Day, Covers.Shown(Day, Ink, 0, 0));
    }
}
