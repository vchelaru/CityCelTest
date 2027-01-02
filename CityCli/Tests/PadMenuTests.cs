using Xunit;

namespace CityCli.Tests;

/// <summary>The shops, the quests, the cars and the pause with the buttons and the stick of a gamepad, and what the hints on the screen say.</summary>
public class PadMenuTests
{
    [Fact]
    public void Every_column_that_lists_the_keys_says_how_to_hide_it_with_a_key_and_a_button_that_do_nothing_else()
    {
        var hide = (CityCelTest.HintsShown.Key, "Hide these hints");
        var button = (CityCelTest.HintsShown.Button, "Hide these hints");
        foreach (var keys in new[] { CityCelTest.KeyHints.Driving, CityCelTest.KeyHints.Flying, CityCelTest.KeyHints.InEvent })
        {
            Assert.Contains(hide, keys);
            Assert.Equal(keys.Length, keys.Select(k => k.Key).Distinct().Count());
        }
        foreach (var buttons in new[] { CityCelTest.KeyHints.DrivingButtons, CityCelTest.KeyHints.FlyingButtons, CityCelTest.KeyHints.InEventButtons })
        {
            Assert.Contains(button, buttons);
            Assert.Equal(buttons.Length, buttons.Select(k => k.Key).Distinct().Count());
        }
        Assert.DoesNotContain(hide, CityCelTest.KeyHints.Quest);             // there only how to drive, for some seconds
    }

    [Fact]
    public void Everything_opens_chooses_pays_and_closes_with_the_gamepad()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")]);
        f.Write("talks/shops.txt", string.Join("\n", new[] { ("paint_shop", 40), ("gas_station", 10) }.Select((s, i) => $"spot shop{i}\nplace Alpha.Side at {s.Item2}\nradius 5\naction Go in\nname Yuki's\nopens {s.Item1}")));
        var told = f.Draw("pad");
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        void Has(string step, params string[] parts) => Assert.All(parts, p => Assert.True(said[step].Contains(p), $"{step} without '{p}': {said[step]}"));

        Has("keys", "outside, M, J, G, F, Space, Q E, R");
        Has("street", "outside, Back, D-pad up, X, D-pad down, B, LB RB, Y, Right stick + left stick, Press right stick, Start;", "gas 8.0");
        Has("filled", "gas 27.0", "money 999999999");

        Has("gas_keys", "Enter Buy", "gas 8.0");
        Has("gas_buttons", "Enter Buy");                                   // a stick that isn't at 0 is no use of it
        Has("gas_stick", "A Buy", "money 999999999");
        // paid at once; the bill stays while the bar fills, and A buys nothing more
        foreach (string step in new[] { "gas_paid", "gas_paid_A" }) Has(step, "Fill the tank ¥2,110", "A nothing", "bar +19.0 L", "money 999997889", "gas 27.0", "fills True");
        Has("gas_bought", "The tank is full", "A nothing", "money 999997889", "gas 27.0");
        Has("gas_left", "outside");

        Has("circle_cars", "cars 0");
        Has("circle_cars_A", "outside");
        Has("circle_pause", "pause, ");
        Has("circle_pause_A", "outside");
        Has("paint_in", ">[Plain red Owned]", "money 999997889");              // the A that went in bought nothing
        Has("paint_right", ">[Milk tea ¥5,000]", "A Buy");
        Has("paint_stick_down", ">[Night taxi ¥7,000]");                      // a row down, once
        Has("paint_stick_left", ">[Mint ice ¥6,000]");
        Has("paint_bought", ">[Mint ice Owned]", "A nothing");
        Has("paint_left", "outside");

        Has("refused", "limit 20 %. Repair it first (shop or D-pad down)", "A nothing");
        Has("refused_keys", "Repair it first (shop or F)", "Enter nothing");
        Assert.EndsWith("message, D-pad down", said["dry"]);
        Has("mended", "damage 0", "gas 27.0");

        Has("cars", "cars 0, D-pad: choose     A: drive it     B: close");
        Has("cars_stick", "cars 1");
        Has("cars_closed", "outside", "drives 0");
        Has("quests", "list, ", "B: close");
        Has("quests_up", "list, ");
        Has("quests_closed", "outside");
        Has("signal_left", "outside", "signal 1");
        Assert.Equal(["left", "none", "left"], said.Where(l => l.Key.StartsWith("signal_arrow")).Select(l => l.Value));
        Has("signal_right", "signal -1");
        Has("signal_off", "signal 0 none");
        Has("signal_again", "signal 1");
        Has("signal_corrected", "signal 1");
        Has("signal_steered", "signal 0 none");
        Has("signal_key", "signal -1");
        Has("signal_key_off", "signal 0 none");
        Assert.Equal("Space True, then False, B True, then False", said["hand_brake"]);
        Has("pause", "pause, D-pad: choose     A: do it     B: resume");
        Has("pause_closed", "outside");
        Has("quests_keys", "list, ", "J: close");

        // the hints are in the way of a picture: I, the right stick and the window of Esc take them away and bring them back, and the screen says how
        Assert.Equal("hints '', on screen False, says Key hints are off. I: show them, out of gas message, menu Main Key hints: off", said["hints_key"]);
        Assert.StartsWith("hints 'M, J, G, F, Space, Q E, R, T, C, Arrow + Home End, V, K, I, ", said["hints_key_again"]);
        Assert.EndsWith("on screen True, says , out of gas message, menu Main Key hints: on", said["hints_key_again"]);
        Assert.Equal("hints '', on screen False, says Key hints are off. Press right stick: show them, out of gas message, menu Main Key hints: off", said["hints_stick"]);
        Assert.EndsWith("Press right stick, Start', on screen True, says , out of gas message, menu Main Key hints: on", said["hints_stick_again"]);
        Assert.Equal("Main Key hints: off, W, S: choose     A, D: change     Esc: resume; closed: hints '', on screen False, says Key hints are off. I: show them, out of gas message, menu Main Key hints: off", said["hints_menu"]);
        Assert.Equal("Main Key hints: on; closed: hints 'M, J, G, F, Space, Q E, R, T, C, Arrow + Home End, V, K, I, P, Esc', on screen True, says , out of gas message, menu Main Key hints: on", said["hints_menu_D"]);

        Has("nintendo", "outside, -, D-pad up, X, D-pad down, B, L R, Y, Right stick + left stick, Press right stick, +;");               // the names that are printed on it
        Has("xbox_again", "outside, Back, D-pad up, X, D-pad down, B, LB RB, Y, Right stick + left stick, Press right stick, Start;");
        Assert.Equal("gamepad name=\"Nintendo Switch Pro Controller\" id=00000003-057e-0000-0920-000000000000 type=made up kind=Nintendo / gamepad button reported=Y / gamepad button reported=A"
            + " / gamepad name=\"Xbox One Controller\" id=00000003-045e-0000-ea02-000000000000 type=made up kind=Xbox", said["recorded"]);
    }
}
