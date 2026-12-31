using CityCelTest;
using Xunit;

/// <summary>Whether a gamepad is one of Nintendo's, from what it says of itself, and the names of its buttons in the hints.</summary>
public class PadNameTests
{
    [Theory]
    [InlineData("Nintendo Switch Pro Controller", "00000003-057e-0000-0920-000000000000", PadKind.Nintendo)]    // as SDL and MonoGame give it over USB
    [InlineData("Nintendo Switch Joy-Con (L)", null, PadKind.Nintendo)]
    [InlineData("Nintendo Switch Joy-Con (R)", "", PadKind.Nintendo)]
    [InlineData("Pro Controller", null, PadKind.Nintendo)]
    [InlineData("PowerA NSW Wired", "030000007e0500000920000000000000", PadKind.Nintendo)]                      // by the vendor alone, in SDL's own writing
    [InlineData("Wireless Gamepad", "9d2b0005-057E-0000-0920-000001000000", PadKind.Nintendo)]                  // over Bluetooth, with the check sum that SDL puts in front
    [InlineData("HORIPAD for nintendo switch", "00000003-0f0d-0000-c100-000000000000", PadKind.Nintendo)]
    [InlineData("Pro Controller (STANDARD GAMEPAD Vendor: 057e Product: 2009)", null, PadKind.Nintendo)]        // as a browser calls it
    [InlineData("Xbox One Controller", "00000003-045e-0000-ea02-000000000000", PadKind.Xbox)]
    [InlineData("XInput Controller", "78696e70-7574-0100-0000-000000000000", PadKind.Xbox)]
    [InlineData("PS5 Controller", "00000003-054c-0000-e60c-000000000000", PadKind.Xbox)]
    [InlineData("Controller", "0000057e-045e-0000-057e-000000000000", PadKind.Xbox)]                            // 057e elsewhere than at the vendor
    [InlineData("", "057e", PadKind.Xbox)]
    [InlineData(null, null, PadKind.Xbox)]
    public void A_gamepad_is_of_Nintendo_by_its_name_or_its_vendor(string? name, string? id, PadKind kind) => Assert.Equal(kind, PadNames.Kind(name, id));

    [Theory]
    [InlineData("LB", "L"), InlineData("RB", "R"), InlineData("LT", "ZL"), InlineData("RT", "ZR"), InlineData("Back", "-"), InlineData("Start", "+")]
    [InlineData("A", "A"), InlineData("B", "B"), InlineData("X", "X"), InlineData("Y", "Y"), InlineData("D-pad down", "D-pad down"), InlineData("Left stick", "Left stick")]
    [InlineData("LB RB", "L R")]
    public void The_buttons_have_the_names_that_are_printed_on_the_pad(string xbox, string nintendo)
    {
        Assert.Equal(xbox, PadNames.Of(xbox, PadKind.Xbox));
        Assert.Equal(nintendo, PadNames.Of(xbox, PadKind.Nintendo));
    }

    [Fact]
    public void The_recording_says_what_was_plugged_in_and_what_was_made_of_it() =>
        Assert.Equal("gamepad name=\"Nintendo Switch Pro Controller\" id=00000003-057e-0000-0920-000000000000 type=GamePad kind=Nintendo",
            PadNames.Met("Nintendo Switch Pro Controller", "00000003-057e-0000-0920-000000000000", "GamePad", PadNames.Kind("Nintendo Switch Pro Controller", null)));
}
