using CityCelTest;
using Xunit;

/// <summary>When the rear-view mirror comes and goes.</summary>
public class MirrorTests
{
    static float After(MirrorSlide mirror, bool reverse, float seconds)
    {
        for (int i = 0; i < MathF.Round(seconds * 60); i++) mirror.Step(reverse, 1 / 60f);
        return mirror.Share;
    }

    [Fact]
    public void It_comes_in_reverse_and_leaves_a_moment_after_driving_forward()
    {
        var mirror = new MirrorSlide();
        Assert.Equal(0, After(mirror, false, 1));
        Assert.InRange(After(mirror, true, .1f), .1f, .9f);
        Assert.Equal(1, After(mirror, true, .3f));
        Assert.Equal(1, After(mirror, false, .8f));
        Assert.Equal(0, After(mirror, false, .7f));
    }

    [Fact]
    public void It_stays_while_a_car_goes_back_and_forth_to_park()
    {
        var mirror = new MirrorSlide();
        After(mirror, true, .5f);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(1, After(mirror, false, .8f));
            Assert.Equal(1, After(mirror, true, .3f));
        }
        mirror.Away();
        Assert.Equal(0, mirror.Share);
    }

    [Fact]
    public void Its_picture_is_drawn_in_every_second_frame_and_at_once_when_it_comes_or_changes_its_size()
    {
        var mirror = new MirrorSlide();
        string Frames(string frames) => string.Concat(frames.Select(f => mirror.Draws(f != '-', f == 's') ? 'd' : '.'));
        Assert.Equal("d.d.", Frames("++++"));
        Assert.Equal("d.", Frames("++"));
        Assert.Equal("d..d.", Frames("+--++"));
        Assert.Equal("ddd.", Frames("+ss+"));
        Frames("-+");
        mirror.Away();
        Assert.Equal("d", Frames("+"));
    }
}
