using Xunit;

namespace CityCli.Tests;

/// <summary>The bed that a spot of talks/ opens, in the game, with the real keys and with the gamepad.</summary>
public class SleepTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void The_player_chooses_the_hour_sleeps_and_wakes_up_where_the_car_parks()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")].Replace("hub Beta", "place home on Side at 40 east\nplace parking on Back at 30 north\nhub Beta"));
        f.Write("talks/home.txt", "spot home\nplace home\nradius 5\naction Sleep\nname Yuki's\nopens bed\nparks parking");
        var told = f.Draw("sleep");
        Assert.True(told.Code == 0, told.Text);
        output.WriteLine(told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        void Has(string step, params string[] parts) => Assert.All(parts, p => Assert.True(said[step].Contains(p), $"{step} without '{p}': {said[step]}"));
        int Parking(string step) => int.Parse(said[step].Split("from parking ")[1].Split(',')[0]);
        int Clouds(string step) => int.Parse(said[step].Split("clouds ")[1]);

        Assert.Equal(("clock 23:30", "clock 23:00", "clock 23:30", "clock 0:00", "clock 23:30"), (said["pad_on"], said["pad_back"], said["key_on"], said["key_on_twice"], said["key_back"]));       // from 23:00, half an hour a press

        Has("circle", "outside", "hint [Enter] Sleep", "clock 14:2", "from home 0,");
        Has("bed", "now 14:2", "; wake up at 7:00 tomorrow; 16 h ", " min of sleep; Enter Sleep", "clock 14:2");
        Has("earlier", "wake up at 6:00 tomorrow; 15 h ");
        Has("later", "wake up at 7:00 tomorrow");
        Has("left", "outside", "clock 14:2", "dark 0.0", "from home 0,");
        Has("chosen", "asleep", "clock 14:2");
        Has("morning", "outside", "clock 7:0", "dark 0.0");
        Has("morning_dark", "brightest 0 in some frames");                   // black all the time, also under the cover of the jump to the parking spot
        Assert.InRange(Parking("left"), 40, 70);
        Assert.InRange(Parking("morning"), 0, 3);                           // in the lane before it
        Assert.NotEqual(Clouds("left"), Clouds("morning"));                 // they went with the wind all night

        Has("pad_bed", "now 7:0", "wake up at 7:00 tomorrow; 2", "A Sleep");
        Has("pad_later", "wake up at 7:00 tomorrow");                       // the slider ends there
        Has("pad_left", "outside", "hint [A] Sleep", "clock 7:0");
        Has("pad_earlier", "wake up at 6:00 tomorrow; 2");
        Has("pad_chosen", "asleep");
        Has("pad_morning", "outside", "clock 6:0");
        Assert.InRange(Parking("pad_morning"), 0, 3);
        Has("guest", "outside, says The host has the time and the weather, clock 6:0");
    }

    /// <summary>Rule 13 of make-quest: the game asks only where the player went to be asked. Waking up is no such place, so a quest that the story gives there opens "without asking"; one without those words still asks.</summary>
    [Fact]
    public void A_quest_that_opens_without_asking_begins_on_waking_with_its_line_and_its_goal_and_another_one_still_asks()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")].Replace("hub Beta", "place home on Side at 40 east\nplace parking on Back at 30 north\nhub Beta"));
        // the bed is where the quests wait, and the first quest ends there by a drive, as the way to Aunt Mari's does: the car never leaves between that evening and the morning (mark 152)
        f.Write("talks/home.txt", "spot home\nplace parking\nradius 9\naction Sleep\nname Yuki's\nopens bed\nparks parking");
        f.Write("quests/a_news.csv", """
            point,place,action,who,details
            begin,parking,start,,News
            ,,open,,"hour 6:00 to 12:00, without asking"
            ,,say,Aunt,Good morning! Mika has work for you.
            go,home,drive,,To Mika's
            back,parking,drive,,Home
            ,,end,,
            """);
        f.Write("quests/b_job.csv", """
            point,place,action,who,details
            begin,parking,start,,Job
            ,,open,,after a_news and hour 6:00 to 12:00
            ,,say,Aunt,Off you go!
            ,,end,,
            """);
        var told = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["wakes", pictures] : ["wakes"]);
        output.WriteLine(told.Text);
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("""
            the first morning: no offer; a_news; talk Aunt: Good morning! Mika has work for you. (more)
            after her line: no offer; a_news; quest [News / To Mika's]
            the first quest: Done
            the second morning: asks Job | [Yes] | [No]; no quest
            after Yes: no offer; b_job; talk Aunt: Off you go! (more)
            """, told.Text);
    }
}
