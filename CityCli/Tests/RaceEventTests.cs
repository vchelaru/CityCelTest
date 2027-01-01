using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class RaceEventTests
{
    // only in a game do the window of Esc, the map, the grid and the round meet, so all of it is one run. PICTURES: a folder for pictures of it
    [Fact]
    public void A_race_from_the_window_of_Esc_to_the_times_at_the_end_alone_and_with_a_second_player()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0\nroad Side street 60,0 -> 60,80\nroad Back street 0,80 -> 400,80\nroad East street 340,0 -> 340,80", here: false);
        var (text, code) = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["race-event", pictures] : ["race-event"]);
        Assert.True(code == 0, text);
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "race-event.txt"), text);                  // every line of the run, for when something below fails
        var lines = text.Split('\n');
        // the closest lane to each click, a few meters from it, and a grid for as many as can play
        var made = System.Text.RegularExpressions.Regex.Match(lines.First(l => l.StartsWith("made:")), @"start (\d+) m from the click, end (\d+) m from the click, grid of (\d+)");
        Assert.InRange(int.Parse(made.Groups[1].Value), 0, 8);
        Assert.InRange(int.Parse(made.Groups[2].Value), 0, 8);
        Assert.InRange(int.Parse(made.Groups[3].Value), 2, Online.Party.Players);
        // every step: the row with keys and gamepad, M does nothing while the map asks, Esc and B go one step back, what is refused, the page, the grid, the countdown that holds the car,
        // what is off, the time at the end alone; then with a guest beside the host in the next lane, who arrives first, and a race that the host stops
        Assert.Equal("""
            row: True, Main Create a race
            asked: menu closed, map True, Start, asks Where does the race start?, flags , keys Click: choose     Drag or W A S D: move     Wheel or + and -: zoom     Esc: back
            M: map True, Start
            Esc: menu Main Resume, map False, race none
            Esc Esc: menu closed
            pad row: True
            pad asked: map True, Start, asks Where does the race start?, flags , keys Left stick: move     Right stick: zoom     A: choose     B: back
            pad A: End
            pad B: Start, map True
            pad B B: menu Main Resume, map False, race none
            start chosen: End, asks Where does it end?, flags Start, keys Click: choose     Drag or W A S D: move     Wheel or + and -: zoom     Esc: back
            end too close: The end must be at least 200 m from the start, End
            sure: Sure, menu Asks Start, says From Main, Alpha to Main, Alpha, 270 m. | All players are put on the road at the start. The first at the end wins, by any way: the line shows the shortest.
            sure Esc: menu closed, End, flags Start
            sure Esc Esc: Start
            left: menu closed, map False, race none
            Start: round Ready, menu closed, map False
            placed: 0.0 m and 0 degrees off, stage Ready, says Race in, with W 0.0 m/s, line to the end yes
            go: stage On, moves yes, says Race
            F: says Not during the race
            before the end: stage On
            at the end: stage Over, winner 0, says You win the race, lines 1   You   T
            after: round none, moved 0 m, jumps False
            two placed: 0.0 m and 0 degrees off, the guest 0.0 m behind and 2.8 m beside, 0 degrees off, its end 0.0 m off
            map jump: Not during the race, jumps False
            the guest is there: stage On, first True, says Ann is first: T, ends in the grace, lines Race   T / It ends in T
            both there: stage Over, winner the guest, says Ann wins the race, lines 1   Ann   T / 2   Host   T, the guest heard Over itself
            stop row: True, no row to create one True
            stopped: stage Over, winner 253, says The race is over, menu closed
            """.ReplaceLineEndings("\n"), string.Join('\n', lines.Where(l => !l.StartsWith("made:"))));
    }
}
