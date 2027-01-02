using Xunit;

namespace CityCli.Tests;

/// <summary>The quests of quests/ in the game.</summary>
public class QuestTests
{
    static readonly string Plan = Folder.Plan[..Folder.Plan.IndexOf("hub Beta")] + """
        place home on Side at 20 west
        place doctor on Back at 100 north
        """;
    const string Night = """
        point,place,action,who,details
        home,home,start,,Night
        ,,fade,,out
        ,,hour,,23:30
        ,,weather,,storm
        ,,traffic,,none
        ,,car,,oldhatch
        ,,lights,,off
        ,,lights,,on
        ,,look,,
        ,,fade,,in 0.2
        ,,say,Dad (worried),"Is it time, dear?"
        ,doctor,look,,home 0.2
        ,,wait,,0.1
        ,,lights,,on
        ,,say,Neighbor,"Get in, ""now""!"
        ,,fade,,out 0.2
        drive,home,car,,oldhatch
        ,,traffic,,normal
        ,,fade,,in 0.2
        ,,fail,Dad,hit over 5: Be sure to drive safely.
        ,,fail,Mom,off the way over 30: Let's get there quickly!
        ,doctor,drive,,Drive to the doctor
        arrive,,look,,
        ,,say,Neighbor,Here we are.
        ,,fade,,out 0.2
        ,,ask,,name
        ,,end,,waking
        """;
    const string Morning = """
        point,place,action,who,details
        morning,home,start,,Morning
        ,,fade,,out
        ,,hour,,"9:00, goes on"
        ,,weather,,clear
        ,,car,,
        ,,look,,close
        ,,fade,,in 0.2
        ,,say,Mom (happy),"Good morning, {player}!"
        ,,look,,"car, in 0.5"
        ,,end,,
        """;

    internal static Folder City()
    {
        var f = new Folder(Plan);
        f.Write("quests/night.csv", Night);
        f.Write("quests/waking.csv", Morning);
        return f;
    }

    [Theory]
    [InlineData("keys")]
    [InlineData("pad")]
    public void A_quest_plays_from_Story_Mode_of_the_title_screen_to_its_end_and_a_hard_hit_or_a_detour_starts_its_drive_over(string with)
    {
        using var f = City();
        var told = f.Draw("quest", with);
        Assert.True(told.Code == 0, told.Text);
        const string day = "14:00, rain 0.0, wind 12, car 0, damage 0, traffic normal, dark 0.0, clock goes, lights as ever, engine on;", night = "rain 0.8, wind 26, car 2, ", ride = "at 158 70: 23:00, " + night + "damage 0, traffic normal, dark 0.0, clock stands, lights 2 lit, engine on; quest [Night / Drive to the doctor]";
        Assert.Equal($"""
            before: {day}
            Main Title screen
            Title Story Mode
            first: 23:00, {night}damage 0, traffic none, dark 0.0, clock stands, lights 1 lit, engine off; talk Dad: Is it time, dear? (more)
            second: 23:00, {night}damage 0, traffic none, dark 0.0, clock stands, lights 2 lit, engine off; talk Neighbor: Get in, "now"! (more)
            drive, {ride}
            gas: drives
            keys: {(with == "pad" ? "RT, LT, Left stick" : "W, S, A D")} True, the distance below the hints, after some seconds False
            hit: damage 5, goes on
            hit: damage 11, fails
            hit: 12:00, {night}damage 11, traffic normal, dark 1.0, clock stands, lights 2 lit, engine on; talk Dad: Be sure to drive safely. (more)
            again, {ride}
            a wrong turn: goes on
            detour: 23:00, {night}damage 0, traffic normal, dark 1.0, clock stands, lights 2 lit, engine on; talk Mom: Let's get there quickly! (more)
            once more, {ride}
            arrived: 23:00, {night}damage 0, traffic normal, dark 0.0, clock stands, lights 2 lit, engine on; talk Neighbor: Here we are. (more)
            asks: 23:00, {night}damage 0, traffic normal, dark 1.0, clock stands, lights 2 lit, engine on;
            no name: Type your name first, in English letters or digits., {(with == "pad" ? "Named types 0, A: type     X: erase     B: done" : "Named box 0, Enter: go on")}
            typed: {(with == "pad" ? "AB" : "WR")}, stands, closed
            morning: 9:00, rain 0.0, wind 12, car 0 hidden, damage 0, traffic normal, dark 0.0, clock stands, lights as ever, engine off; talk Mom: Good morning, {(with == "pad" ? "AB" : "WR")}! (more)
            the camera goes to the car without a cut
            after: {day.Replace("14:00", "9:00")}
            """, told.Text);
    }

    const string Repair = """
        point,place,action,who,details
        wait,doctor,start,,Repair
        ,,open,,damage over 8
        ,,say,Aunt,"Oh dear, your car!"
        ,,end,,
        """;

    /// <summary>Nothing shows a quest that lies in wait, and no key starts it: the car stops at its place in the state that it names.</summary>
    [Fact]
    public void A_quest_that_lies_in_wait_begins_once_when_a_damaged_car_stops_at_its_place()
    {
        using var f = City();
        f.Write("quests/repair.csv", Repair);
        var told = f.Draw("quest-waits");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("""
            a whole car stops at the doctor: damage 0, 0 circles, nothing plays
            a damaged car stops there: asks Repair | [Yes] | [No]
            not now: closed, Offered
            it comes back: asks Repair | [Yes] | [No]
            it comes back: damage 12, 0 circles, plays repair; talk Aunt: Oh dear, your car! (more)
            read: nothing plays, Done; over [Repair / Done!]
            it stops there again: damage 12, 0 circles, nothing plays
            """, told.Text);
    }

    [Fact]
    public void Talk_lists_what_a_quest_waits_for_names_a_condition_that_nobody_knows_and_plays_it_with_a_car_in_that_state()
    {
        using var f = City();
        f.Write("quests/repair.csv", Repair.Replace("damage over 8", "after night and money over 8"));
        var wrong = f.Run("talk");
        Assert.Equal(1, wrong.Code);
        Assert.Contains("quests/repair.csv, row 3: 'money over 8' is no condition: write 'after <quest>', 'before <quest>', 'damage over <percent>', 'damage from <percent>', 'damage under <percent>', 'times <quest> over <number>', 'times <quest> from <number>', 'times <quest> under <number>', 'times <quest> today over <number>', 'times <quest> today from <number>', 'times <quest> today under <number>', 'hour 6:00 to 12:00', 'can pay the repair', 'can't pay the repair', 'the car is <look>', 'the car isn't <look>', with 'and' between several", wrong.Text);
        f.Write("quests/repair.csv", Repair);
        Assert.Contains("quest repair of quests/: Repair. Points: wait (row 2). Waits at doctor: damage over 8", f.Run("talk").Text);
        f.Write("quests/repair.csv", Repair.Replace("over 8", "over 40"));           // so much that it loses parts
        var told = f.Draw("talk", "repair", "--dir", Path.Combine(f.Root, "out", "seen"));
        Assert.True(told.Code == 0, told.Text);
        var lines = told.Text.Split('\n').Select(l => l[(l.IndexOf(".png  ") is >= 0 and var at ? at + 6 : 0)..]).ToArray();
        Assert.Equal("a whole car stops at doctor with no quest finished: nothing begins, as repair waits for: damage over 40", lines[0]);
        // it was wrecked elsewhere: a line would say so if what it lost lay around it, as it never does for a player who drove there
        Assert.Matches(@"^the car stands at doctor, where repair waits for: damage over 40, with damage (4[1-9]|5\d) %$", lines[1]);
        Assert.EndsWith("the offer: Repair | [Yes] | [No]", lines[2]);
        Assert.Equal("wait, row 4: Aunt: Oh dear, your car!", lines[3]);
    }

    /// <summary>A spot that opens a place gets a sign on the map, and the sign says what the player does there.</summary>
    [Fact]
    public void Check_and_talk_refuse_a_spot_that_opens_a_place_without_saying_what_the_player_does_there()
    {
        using var f = City();
        f.Write("talks/shop.txt", "spot gas\n  place Alpha.Main at 40\n  opens gas_station\n");
        foreach (var command in new[] { "check", "talk" })
        {
            var told = f.Run(command);
            Assert.Equal(1, told.Code);
            Assert.Contains("talks/shop.txt, line 1: spot gas opens gas_station without saying what the player does there: write action <what to do>", told.Text);
        }
        f.Write("talks/shop.txt", "spot gas\n  place Alpha.Main at 40\n  action Buy gas\n  name Yuki's\n  opens gas_station\n");
        Assert.DoesNotContain("spot gas", f.Run("check").Text);
    }

    /// <summary>The sign on the map shows what the place is called, never what the player does there.</summary>
    [Theory]
    [InlineData("  action Buy gas\n", "talks/shop.txt, line 1: spot gas has a sign on the map and no name for it: write name <what the place is called>, such as: name Oki's Repair Shop")]
    [InlineData("  action Buy gas\n  name Buy gas\n", "talks/shop.txt, line 4: 'Buy gas' says what to do there, which is the action. A name is what the place is called")]
    public void Check_and_talk_refuse_a_spot_with_a_sign_and_no_name_and_a_name_that_is_an_action(string lines, string says)
    {
        using var f = City();
        f.Write("talks/shop.txt", $"spot gas\n  place Alpha.Main at 40\n{lines}  opens gas_station\n");
        foreach (var command in new[] { "check", "talk" })
        {
            var told = f.Run(command);
            Assert.Equal(1, told.Code);
            Assert.Contains(says, told.Text);
        }
        f.Write("talks/shop.txt", "spot gas\n  place Alpha.Main at 40\n  action Buy gas\n  name Kenji's Gas Station\n  opens gas_station\n");
        Assert.DoesNotContain("spot gas", f.Run("check").Text);
    }

    [Fact]
    public void Check_and_talk_refuse_a_quest_with_a_name_that_is_on_no_map()
    {
        using var f = City();
        f.Write("quests/night.csv", Night.Replace("arrive,,look", "arrive,\"100,50\",look"));
        foreach (var command in new[] { "check", "talk" })
        {
            var told = f.Run(command);
            Assert.Equal(1, told.Code);
            Assert.Contains("quests/night.csv, row 24: there is no place '100,50' on any map", told.Text);
        }
    }

    /// <summary>A row that lights a house where none stands, or one without a window, did nothing and said nothing: the dark house showed only in the picture of the arrival.</summary>
    [Fact]
    public void Talk_names_a_row_lights_on_that_lights_nothing_and_the_house_of_a_merchant_has_a_window_to_light()
    {
        using var f = new Folder(Plan + "\nlot on Back at 40 north = yard\nplace park on Back at 40 north\nlot on Main centered at 30 south = mushiko\nplace aunt on Main at 30 south");
        f.Write("buildings/mushiko.txt", File.ReadAllText(Path.Combine(Folder.Real, "buildings", "mushiko.txt")));
        f.Write("quests/lit.csv", "point,place,action,who,details\na,park,start,,Lit\n,,lights,,on\n,aunt,lights,,on\n,,lights,,off\n,,say,Dad,Hello.\n,,end,,\n");
        var told = f.Run("talk");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("quests/lit.csv, row 3: lights on at park lights nothing: no house stands there", string.Join(" | ", told.Text.Split('\n').Where(l => l.Contains("lights on")).Select(l => l[(l.IndexOf("quests/"))..])));
    }

    /// <summary>Whether the lamps are on at the end of a drive shows only in a picture of its end, at the hour that it has there.</summary>
    [Fact]
    public void The_sheet_has_the_start_the_middle_and_the_end_of_a_drive_each_at_its_hour()
    {
        using var f = City();
        f.Write("quests/dusk.csv", "point,place,action,who,details\na,home,start,,Dusk\n,,hour,,\"17:00, 18:30 at arrival\"\n,,car,,\n,,say,Dad,Go.\nb,doctor,on the way,Mom (happy),after 1: Nearly there.\n,,drive,,Drive\n,,say,Dad,Here.\n,,end,,\n");
        var told = f.Draw("talk", "dusk", "--dir", Path.Combine(f.Root, "out", "dusk"));
        Assert.True(told.Code == 0, told.Text);
        // a line that is said on the way has its picture, and the drive goes on to its end under it
        Assert.Contains("b, row 7: on the way: Mom (happy): Nearly there.", told.Text.Split('\n').Select(l => l[(l.IndexOf(".png  ") is >= 0 and var at ? at + 6 : 0)..]));
        Assert.Contains(told.Text.Split('\n'), l => l.StartsWith("arrived after"));
        var hours = told.Text.Split('\n').Where(l => l.Contains(": driving, ")).Select(l => TimeOnly.Parse(l[(l.LastIndexOf(" at ") + 4)..]).ToTimeSpan().TotalHours).ToArray();
        Assert.True(hours.Length == 3 && hours[0] < 17.1 && hours[1] is > 17.5 and < 18 && hours[2] > 18.2, string.Join(" ", hours));
        // 17:36 and 17:54 (Night.Lamps) of 17:00 to 18:30 are 40 % and 60 % of the way, whatever its length
        var lights = System.Text.RegularExpressions.Regex.Match(told.Text, @"\nthe street lights come on at (\d+) % of the way \(17:3\d\) and are fully on at (\d+) % of the way \(17:5\d\)");
        Assert.True(lights.Success && int.Parse(lights.Groups[1].Value) is >= 39 and <= 42 && int.Parse(lights.Groups[2].Value) is >= 59 and <= 62, told.Text);
    }

    /// <summary>Who writes a line about the street lights on a drive reads where they come on in the answer of the run, and not from the hours in the table.</summary>
    [Fact]
    public void Talk_says_where_on_a_drive_the_street_lights_come_on()
    {
        static (float, double)[] Way(double from, double to) => Enumerable.Range(0, 101).Select(i => (i / 100f, from + (to - from) * i / 100)).ToArray();
        Assert.Equal("the street lights come on at 41 % of the way (17:37) and are fully on at 60 % of the way (17:54)", CityCli.Commands.QuestShow.Lights(Way(17, 18.5)));
        Assert.Equal("the street lights come on at 81 % of the way (17:36) and are not fully on at the arrival", CityCli.Commands.QuestShow.Lights(Way(17, 17.75)));
        Assert.Equal("the street lights are never on", CityCli.Commands.QuestShow.Lights(Way(14, 14)));
        Assert.Equal("the street lights are on from the start", CityCli.Commands.QuestShow.Lights(Way(23.5, 23.5)));
        Assert.Equal("the street lights are on from the start", CityCli.Commands.QuestShow.Lights(Way(17.75, 19)));
        Assert.Equal("", CityCli.Commands.QuestShow.Lights([]));
    }

    /// <summary>Who writes "damage over 40" sees what 40 looks like beside the numbers around it, in one run. It needs the game: only there a car gets dents.</summary>
    [Fact]
    public void Talk_shows_the_car_at_several_damages_on_one_sheet()
    {
        using var f = City();
        var told = f.Draw("talk", "--damage", "10,40", "--at", "doctor", "--dir", Path.Combine(f.Root, "out", "dents"));
        Assert.True(told.Code == 0, told.Text);
        Assert.Matches(@"doctor_damage\.png  the car at doctor with damage 1\d %, 4\d %, each with its number$", told.Text);
        Assert.True(new FileInfo(Path.Combine(f.Root, "out", "dents", "doctor_damage.png")).Length > 10000);
        Assert.Contains("--damage needs --at <place>, with a name that \"citycli talk\" lists: there is no place 'harbor'", f.Refuses("talk", "--damage", "10", "--at", "harbor"));
        Assert.Contains("in rising order", f.Refuses("talk", "--damage", "40,10", "--at", "doctor"));
    }

    /// <summary>The sheet of places is what somebody needs who moves a quest, so a quest that names a place that is gone doesn't stop it.</summary>
    [Fact]
    public void The_places_are_listed_while_a_quest_names_one_that_is_gone_with_one_line_for_it()
    {
        using var f = City();
        f.Write("quests/night.csv", Night.Replace(",doctor,", ",clinic,"));
        f.Write("talks/bed.txt", "spot bed\n  place clinic\n  action Sleep\n  name Yuki's\n  opens bed\n  if night done\nspot gas\n  place Alpha.Main at 40\n  name Yuki's\n  opens gas_station\n");
        var told = f.Run("talk", "--places", "Alpha", "--text");
        Assert.Equal(0, told.Code);
        Assert.Equal(["MISSING: talks/bed.txt, line 2: there is no place 'clinic'", "MISSING: quests/night.csv, row 13, 23: there is no place 'clinic' on any map", "and 1 other mistake in talks/ and quests/, which \"citycli talk\" names", "Alpha: 2 places"], told.Text.Split('\n').Take(4));
        Assert.Equal(1, f.Run("talk").Code);
    }

    [Fact]
    public void The_buildings_of_a_street_or_of_one_type_are_listed_as_lines_to_copy()
    {
        using var f = City();
        var (street, code) = f.Run("talk", "--places", "Alpha.Main");
        Assert.True(code == 0, street);
        Assert.Matches(@"(?m)^  place main_\d+_\w+ on Main at \d+ \w+  # \w+", street);
        string type = System.Text.RegularExpressions.Regex.Match(street, @"# (\w+)").Groups[1].Value;
        var only = f.Run("talk", "--places", "Alpha", "--type", type).Text.Split('\n').Where(l => l.StartsWith("  place")).ToArray();
        Assert.NotEmpty(only);
        Assert.All(only, l => Assert.Contains($"# {type}", l));
        Assert.Contains($"{type} ", f.Run("talk", "--places", "Alpha", "--type", "castle").Text);
        Assert.Contains("Alpha has no road 'Mian'", f.Refuses("talk", "--places", "Alpha.Mian"));
        Assert.Contains("--type is for --places", f.Refuses("talk", "--type", type));
    }

    /// <summary>Nobody copies another quest to begin one: the new file has every row that the game needs, and only its lines are missing.</summary>
    [Fact]
    public void New_quest_writes_a_quest_that_talk_accepts_and_talk_names_every_line_that_is_still_to_write()
    {
        using var f = new Folder(Plan);
        var (text, code) = f.Run("new-quest", "trip", "home", "doctor", "home");
        Assert.True(code == 0, text);
        var written = File.ReadAllText(Path.Combine(f.Root, "quests", "trip.csv"));
        Assert.Equal("""
            point,place,action,who,details
            begin,home,start,,trip (to write)
            ,,car,,
            ,,say,,(to write)
            to_doctor,doctor,fail,,hit over 5: (to write)
            ,,fail,,off the way over 100: (to write)
            ,,drive,,To doctor
            at_doctor,,say,,(to write)
            to_home,home,fail,,hit over 5: (to write)
            ,,fail,,off the way over 100: (to write)
            ,,drive,,To home
            at_home,,say,,(to write)
            ,,end,,

            """.ReplaceLineEndings("\n"), written);
        Assert.Contains(" 11  ,,drive,,To home", text);
        Assert.Contains("the lines in rows 4, 5, 6, 8, 9, 10, 12.", text);

        var told = f.Run("talk");
        Assert.True(told.Code == 0, told.Text);
        Assert.Contains("quest trip of quests/: trip (to write). Points: begin (row 2), to_doctor (row 5), at_doctor (row 8), to_home (row 9), at_home (row 12)", told.Text);
        Assert.Contains("  look at this, though it is no mistake: quests/trip.csv still has (to write) in row 2, 4, 5, 6, 8, 9, 10, 12\n", told.Text);
        Assert.EndsWith("no mistakes", told.Text);

        // and Story Mode of the title screen plays it to its end
        var played = f.Draw("draft");
        Assert.True(played.Code == 0, played.Text);
        Assert.Equal(["Title Story Mode", "plays: trip (to write)", "says: (to write)", "drive: To doctor", "says: (to write)", "drive: To home", "says: (to write)", "at the end: Done"], played.Text.Split('\n'));

        // on the sheet each drive has its own two failures, and begins again by itself
        var sheet = f.Draw("talk", "trip", "--dir", Path.Combine(f.Root, "out", "trip"));
        Assert.True(sheet.Code == 0, sheet.Text);
        Assert.Equal(["to_doctor, row 7: the failure of row 5", "to_doctor, row 7: the failure of row 6", "to_home, row 11: the failure of row 9", "to_home, row 11: the failure of row 10"],
            sheet.Text.Split('\n').Where(l => l.Contains("made to happen")).Select(l => l[(l.IndexOf(".png  ") + 6)..].Split(", made")[0]));
        Assert.Equal(2, sheet.Text.Split('\n').Count(l => l.StartsWith("arrived after")));

        // a written line isn't named any more, and a quest that is there stays as it is
        f.Write("quests/trip.csv", written.Replace("begin,home,start,,trip (to write)", "begin,home,start,,A trip"));
        Assert.Contains("still has (to write) in row 4, 5,", f.Run("talk").Text);
        Assert.Contains("is there already", f.Refuses("new-quest", "trip", "doctor", "home"));
        Assert.Equal("begin,home,start,,A trip", File.ReadLines(Path.Combine(f.Root, "quests", "trip.csv")).ElementAt(1));
        Assert.Contains("there is no place 'harbor' on any map. \"citycli talk --places <town> --text\" lists the places of a town. Towns with places: Alpha", f.Refuses("new-quest", "far", "home", "harbor"));
        Assert.False(f.Has("quests", "far.csv"));
        Assert.Contains("can't be the name of a quest", f.Refuses("new-quest", "My Trip", "home", "doctor"));
        Assert.Contains("something is missing", f.Refuses("new-quest", "short", "home"));
    }

    /// <summary>More than fit: the list moves along with the chosen one, which is always in view.</summary>
    [Theory]
    [InlineData("keys")]
    [InlineData("pad")]
    public void The_list_of_stories_shows_every_file_and_scrolls(string with)
    {
        using var f = new Folder(Plan);
        for (int i = 1; i <= 30; i++) f.Write($"quests/s{i:00}.csv", $"point,place,action,who,details\na,home,start,,Story number {i}\n,,say,Dad,Number {i}.\n,,end,,");
        var told = f.Draw("stories", with);
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal($"""
            first: Story number 1, 1 to 7, {(with == "pad" ? "D-pad: choose     A: start     B: back" : "Up, Down: choose     Enter: start     Esc: back")}
            6 down: Story number 7, 1 to 7
            7 down: Story number 8, 2 to 8
            29 down: Story number 30, 24 to 30
            30 down: Back, 24 to 30
            31 down: Story number 1, 1 to 7
            2 up: Story number 30, 24 to 30
            9 up: Story number 23, 23 to 29
            the wheel: Story number 24, 24 to 30
            back: Main Resume
            begins: Number 8.
            leave: Main Leave the story: Story number 8
            left: closed, nothing plays
            """, told.Text);
    }

    /// <summary>Every test, tool and game with others starts with arguments and goes straight into the game.</summary>
    [Fact]
    public void Only_a_start_without_arguments_opens_on_the_title_screen()
    {
        Assert.True(CityCelTest.CityGame.OpensOnTitle([]));
        foreach (string[] args in new string[][] { ["--hidden"], ["--together", "host", "0", "1", "a", "b"], ["--drive", "drive.txt"], ["--shots", "out"], ["--night"], ["--plan", "town.txt"], ["--car", "van"], ["join=ABCD"] })
            Assert.False(CityCelTest.CityGame.OpensOnTitle(args), args[0]);
    }

    /// <summary>
    /// The game opens on its name with Story Mode, Free Mode and Exit. Free Mode is the city with its shops and without quests and talks, Story Mode begins the first quest that wasn't played,
    /// and never one that lies in wait. The window of Esc has the row Stories only in Story Mode, without a job that can be taken again and again, and its row Title screen leads back. The map's jump, R and the row Restart are only in Free Mode, and Story Mode doesn't offer them. PICTURES: a folder for pictures of it.
    /// </summary>
    [Theory]
    [InlineData("keys")]
    [InlineData("pad")]
    [InlineData("mouse")]
    public void The_title_screen_starts_the_story_or_the_city_without_it_and_the_window_of_Esc_leads_back(string with)
    {
        using var f = City();
        f.Write("quests/a_repair.csv", Repair);
        f.Write("quests/b_job.csv", Repair.Replace("damage over 8", "\"damage over 8, every time\"").Replace("Repair", "Job"));
        f.Write("talks/one.txt", "talk hello\nMika: Hi.\nspot mika\n  place Alpha.Main at 60\n  radius 3\n  starts hello\nspot shop\n  place Alpha.Main at 20\n  radius 4\n  action Repair your car\n  name Mori's\n  opens repair_shop\n");
        string jump = with == "pad" ? "X" : "double click";
        var told = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["title-screen", with, Path.Combine(pictures, with)] : ["title-screen", with]);
        Assert.True(told.Code == 0, told.Text);
        const string rows = "Create a race, Host a game, Join a game, Key hints: on, Sharpness: 2x, Title screen, Exit";
        Assert.Equal($"""
            {(with == "keys" ? "loaded with an argument: closed\n" : "")}loaded after a plain start: Title Story Mode
            {(with == "mouse" ? "" : "rows: Story Mode, Free Mode, Exit\n")}back: Title Story Mode, {(with == "pad" ? "D-pad: choose     A: do it" : "W, S: choose     Enter: do it")}
            Free Mode: closed, just driving, 0 quests, 0 talks, 1 places, nothing plays
            {(with == "mouse" ? "" : $"{(with == "pad" ? "X" : "G")} in Free Mode: the own car, the cars, another car, hint True\n{jump} on the map in Free Mode: map open, jumps, offered True\n{(with == "pad" ? "" : "R in Free Mode: back at the start, hint True\n")}Esc: Resume, Restart, {rows}\n")}Title screen: Title Story Mode
            Story Mode: closed, the story, 4 quests, 1 talks, 1 places, plays night{(with == "mouse" ? "" : $"\nEsc in a quest: Resume, Leave the story: Night, Stories, {rows}\nStories: Night, Morning, Back\nthe second one: closed, the story, 4 quests, 1 talks, 1 places, plays waking\n{(with == "pad" ? "X" : "G")} in Story Mode: the own car, nothing, the own car, hint False\n{jump} on the map in Story Mode: map open, no jump, offered False{(with == "pad" ? "" : "\nR in Story Mode: nothing, hint False")}")}
            """, told.Text);
    }

    /// <summary>
    /// The title screen of a player whose story was begun has Continue and Restart in place of Story Mode. Continue goes on with the next quest and all that is kept. Restart asks once, with No chosen:
    /// No, Esc and B lead back and change nothing, and Yes begins at the first quest with the money of a new player, no quest played and nothing bought. Then the title screen has Story Mode again. PICTURES: a folder for pictures of it.
    /// </summary>
    [Theory]
    [InlineData("keys")]
    [InlineData("pad")]
    public void The_title_screen_goes_on_with_a_story_that_was_begun_or_restarts_it_after_asking(string with)
    {
        using var f = City();
        f.Write("quests/a_repair.csv", Repair);
        f.Write("quests/b_job.csv", Repair.Replace("damage over 8", "\"damage over 8, every time\"").Replace("Repair", "Job"));
        var told = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["title-story", with, Path.Combine(pictures, with)] : ["title-story", with]);
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal($"""
            no story: Story Mode, Free Mode, Exit
            a story: Continue, Restart, Free Mode, Exit, {(with == "pad" ? "D-pad: choose     A: do it" : "W, S: choose     Enter: do it")}
            Continue: closed, finished night, played b_job 3, money 500, gas 3, plays waking
            Restart: Asks No, Restart the story? | {CityCelTest.PauseMenu.RestartLoses} | [Yes] | [No], {(with == "pad" ? "D-pad: choose     A: go on     B: back" : "Up, Down: choose     Enter: go on     Esc: back")}
            No: Title Continue, as before
            {(with == "pad" ? "B" : "Esc")}: Title Continue, as before
            up: Asks Yes
            Yes: closed, finished , played , money 0, gas 0, plays night, the money of a new player True
            afterwards: Story Mode, Free Mode, Exit
            """, told.Text);
    }

    /// <summary>Nobody has to work out the line of a new place: P writes it for where the car stands.</summary>
    [Fact]
    public void P_writes_the_line_of_a_place_for_where_the_car_stands_and_talk_names_the_list()
    {
        using var f = City();
        var told = f.Draw("place-key");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("""
            keys: M, J, G, F, Space, Q E, R, T, C, Arrow + Home End, V, K, I, P, Esc
            screen: place new_place on Side at 20 west   for city.txt, and kept in out/places.txt
            list: # in city.txt: | place new_place on Side at 20 west
            talk: a new place: stop the car before it in the game and press P. Its line for city.txt or towns/ is on the screen and in out/places.txt | place new_place on Side at 20 west   (city.txt)
            """, told.Text);
    }

    /// <summary>Nobody has to crash or to take a detour to see what a failure says, and the quest that begins at the end is on the same sheet.</summary>
    [Fact]
    public void Talk_shows_a_quest_with_each_failure_and_the_quest_that_follows_on_one_sheet_or_one_point_of_it()
    {
        using var f = City();
        var told = f.Draw("talk", "night", "--dir", Path.Combine(f.Root, "out", "seen"));
        Assert.True(told.Code == 0, told.Text);
        var lines = told.Text.Split('\n').Select(l => l[(l.IndexOf(".png  ") is >= 0 and var at ? at + 6 : 0)..]).ToArray();
        Assert.Equal([
            "home, row 12: Dad (worried): Is it time, dear?",
            "home, row 16: Neighbor: Get in, \"now\"!",
            "drive, row 23: the failure of row 21, made to happen: Dad: Be sure to drive safely., the scene is dark",
            "drive, row 23: the drive begins again after the failure of row 21",
            "drive, row 23: the failure of row 22, made to happen: Mom: Let's get there quickly!, the scene is dark",
            "drive, row 23: the drive begins again after the failure of row 22",
        ], lines.Where(l => !l.Contains("the camera moves")).Take(6));
        // a move of the camera is one picture that shows it from its start to its end, and not three
        Assert.Equal(["home, row 13: the camera moves", "morning, row 10: the camera moves"], lines.Where(l => l.Contains("the camera moves")).Select(l => l.Split(": ")[0] + ": " + l.Split(": ")[1]));
        Assert.All(lines.Where(l => l.Contains("the camera moves")), l => Assert.Matches(@": [2-4] moments of it in one picture, from its start to its end$", l));
        Assert.Contains("the quest waking begins", lines);
        Assert.Contains("morning, row 9: Mom (happy): Good morning, Alex!", lines);
        Assert.Equal("the end: after it", lines[^2]);
        int pictures = told.Text.Split('\n').Count(l => l.Contains(".png  ")) - 1;
        Assert.Equal($"all {pictures} pictures, each with its number, point and row", lines[^1]);
        Assert.True(new FileInfo(Path.Combine(f.Root, "out", "seen", "night_sheet.png")).Length > 10000);
        Assert.Equal(pictures, Directory.GetFiles(Path.Combine(f.Root, "out", "seen"), "night_??.png").Length);

        Assert.Contains("night has no point 'nowhere'. It has: home, drive, arrive", f.Refuses("talk", "night", "--only", "nowhere"));
        var part = f.Draw("talk", "night", "--only", "arrive", "--dir", Path.Combine(f.Root, "out", "part"));
        Assert.Equal(["arrive, row 25: Neighbor: Here we are.", "arrive, row 27: asks the name, the scene is dark", "all 2 pictures, each with its number, point and row"], part.Text.Split('\n').Select(l => l[(l.IndexOf(".png  ") + 6)..]));
        // a player with a gamepad gets the letters, and the morning after them: no second screen that could only be confirmed
        // and a spot of talks/ that is there only after the quest: one line says that it isn't before, and one that it is after
        f.Write("talks/bed.txt", "spot bed\n  place home\n  action Sleep\n  name Yuki's\n  opens bed\n  if night done\n");
        var pad = f.Draw("talk", "night", "--from", "arrive", "--pad", "--dir", Path.Combine(f.Root, "out", "pad"));
        // and whether the quest leaves the car in its circle: what a quest opens is reached without driving back
        Assert.Equal("spot bed (opens bed): there after it, and the car stands in its circle", pad.Text.Split('\n').Single(l => l.StartsWith("spot bed (opens bed): there after it")));
        Assert.Equal("23 m from where the quest leaves the car: SO CLOSE THAT THE PLAYER IS SENT BACK, end the quest in its circle", CityCli.Commands.QuestShow.Reached(22.8f, 9));
        Assert.Equal("800 m from where the quest leaves the car", CityCli.Commands.QuestShow.Reached(800, 5));
        Assert.Equal(["spot bed (opens bed) waits for night: not there before it", "arrive, row 25: Neighbor: Here we are.", "arrive, row 27: asks the name with letters to choose, the scene is dark", "the quest waking begins", "morning, row 9: Mom (happy): Good morning, Alex!"],
            pad.Text.Split('\n').Where(l => !l.StartsWith("spot bed (opens bed): there after it")).Select(l => l[(l.IndexOf(".png  ") is >= 0 and var at ? at + 6 : 0)..]).Take(5));
    }

    /// <summary>The strings of the drive and of the arrival are those of the test that plays up to them.</summary>
    [Fact]
    public void A_quest_that_begins_at_a_point_has_what_the_rows_above_it_leave_behind()
    {
        using var f = City();
        var told = f.Draw("quest-from");
        Assert.True(told.Code == 0, told.Text);
        const string night = "23:00, rain 0.8, wind 26, car 2, damage 0, traffic normal, ", rest = "clock stands, lights 2 lit, engine on;", ride = "at 158 70: " + night + "dark 0.0, " + rest + " quest [Night / Drive to the doctor]";
        const string arrived = "at the doctor: " + night + "dark 0.0, " + rest + " talk Neighbor: Here we are. (more)";
        Assert.Equal($"""
            from arrive: {arrived}
            Esc: names the keys
            Page Up: {ride}
            fails: at 158 70: {night}dark 1.0, {rest} talk Mom: Let's get there quickly! (more)
            again: {ride}
            Page Up: at 158 70: 23:00, rain 0.8, wind 26, car 2, damage 0, traffic none, dark 0.0, clock stands, lights 1 lit, engine off; talk Dad: Is it time, dear? (more)
            Page Up at the first point: at 158 70: 23:00, rain 0.8, wind 26, car 2, damage 0, traffic none, dark 0.0, clock stands, lights 1 lit, engine off; talk Dad: Is it time, dear? (more)
            Page Down: {ride}
            Page Down: {arrived}
            left: all as before
            """, told.Text);
    }

    /// <summary>A leftover would show in the free drive after it.</summary>
    [Fact]
    public void Left_at_any_row_it_leaves_nothing_behind()
    {
        using var f = City();
        var told = f.Draw("quest-left");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("all as before", told.Text);
    }

    /// <summary>All tests share one game. What a run did to the car and never gave back is not there in the next one, nor is the shop that it was in, or the hint of that.</summary>
    [Fact]
    public void The_next_run_in_the_shared_game_has_nothing_of_a_car_that_the_run_before_left_dented_and_off_in_a_shop()
    {
        using var f = City();
        f.Write("talks/shops.txt", "spot shop\nplace Alpha.Back at 100\nradius 5\naction Go in\nname Yuki's\nopens paint_shop");
        var told = f.Draw("quest-after");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("""
            left: damage some, engine off, hint [Enter] Go in, in the shop
            the next run: 14:00, rain 0.0, wind 12, car 0, damage 0, traffic normal, dark 0.0, clock goes, lights as ever, engine on, outside
            """, told.Text);
    }

    const string Dusk = """
        point,place,action,who,details
        leave,home,start,,Dusk
        ,,hour,,"17:00, 18:20 at arrival"
        ,,car,,
        ,doctor,drive,,Drive to the doctor
        arrive,,say,Aunt,You made it!
        ,,end,,
        """;

    /// <summary>The hour follows the way of the drive and not the time it takes, so everybody arrives in the same light.</summary>
    [Fact]
    public void An_hour_at_arrival_gets_later_with_the_way_that_is_driven_and_not_with_the_time()
    {
        using var f = City();
        f.Write("quests/dusk.csv", Dusk);
        var told = f.Draw("quest-later");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("""
            the drive begins: 17:00, clock stands
            after some meters: later, and long before 18:20
            while the car stands: the same hour
            arrived: 18:20, clock stands
            begun after the drive: 18:20, clock stands
            after the end: 18:20, clock goes
            """, told.Text);
        Assert.Equal(.25f, CityCelTest.CityGame.ShareDriven(300, 400, 0));
        Assert.Equal(.25f, CityCelTest.CityGame.ShareDriven(390, 400, .25f));                       // a detour doesn't turn the clock back
        Assert.Equal(1, CityCelTest.CityGame.ShareDriven(0, 400, .9f));
        f.Write("quests/dusk.csv", Dusk.Replace("18:20 at arrival", "16:00 at arrival"));
        Assert.Contains("is no time", f.Run("talk").Text);
    }

    /// <summary>Out and back: the second drive begins in the frame in which the first one ends.</summary>
    [Fact]
    public void Talk_drives_each_of_two_drives_in_a_row_to_its_own_place()
    {
        using var f = City();
        f.Write("quests/round.csv", """
            point,place,action,who,details
            out,home,start,,Out and back
            ,,car,,
            ,doctor,drive,,Drive to the doctor
            back,home,drive,,Home
            ,,end,,
            """);
        var told = f.Draw("talk", "round", "--dir", Path.Combine(f.Root, "out", "round"));
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal(2, told.Text.Split('\n').Count(l => l.StartsWith("arrived after")));
    }
}
