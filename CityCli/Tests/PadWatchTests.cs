using CityCelTest;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

public class PadWatchTests
{
    static GamePadState Pad(Vector2 stick = default, float right = 0, params Buttons[] down) => new(stick, default, 0, right, down);
    readonly List<string> _notes = [];

    [Fact]
    public void A_pad_that_says_nothing_is_called_silent_and_then_its_first_input_is_told_once()
    {
        var watch = new PadWatch(_notes.Add);
        watch.Look(0, default, false, true, 0);
        Assert.Empty(_notes);
        for (double now = 1; now <= 12; now += .5) watch.Look(0, Pad(), true, true, now);
        Assert.Equal(["gamepad plugged at=0 used=1", "gamepad silent at=0 seconds=10 used=1 window=front"], _notes);
        watch.Look(0, Pad(down: Buttons.A), true, true, 13);
        watch.Look(0, Pad(right: 1), true, true, 14);
        watch.Look(0, Pad(), true, true, 200);
        watch.Look(0, default, false, true, 201);
        Assert.Equal(["gamepad first at=0 input=A used=1 window=front", "gamepad gone at=0 spoke=1"], _notes.Skip(2));
    }

    [Theory]
    [InlineData(true, false, "window behind")]
    [InlineData(false, true, "another gamepad is used")]
    public void Input_that_the_game_does_not_take_is_told_with_why(bool used, bool front, string why)
    {
        var watch = new PadWatch(_notes.Add);
        for (int i = 0; i < 3; i++) watch.Look(1, Pad(new Vector2(.5f, 0)), used, front, i);
        Assert.Equal(1, _notes.Count(n => n.StartsWith("gamepad first at=1 input=")));
        Assert.Equal($"gamepad ignored at=1 why={why}", _notes[^1]);
        Assert.Equal(3, _notes.Count);
    }
}
