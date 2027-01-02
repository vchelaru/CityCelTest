using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class TalkTests
{
    const string Talks = """
        quest milk: Fresh milk
        step bring: Bring it to Beta
          place Beta.Gate at 60
          radius 15
        spot shop
          place Alpha.Side at 40
          starts shop
          if milk new
        spot corner
          place Alpha.Main at 30
          radius 15
          driving
          starts call
          if milk active and not called
        talk shop
        Mika: LONG
        ? No, thank you. -> end
        ? I'll bring the milk to Beta. -> yes
        part yes
        start milk
        radio call
        set called
        Mika: Don't shake it!
        ? I won't. -> end
        ? Too late. -> end
        """;
    /// <summary>Only the signs over a freeway have no model in the repository, and without them no test here needs Blender.</summary>
    static readonly string NoFreeway = Folder.Plan[..Folder.Plan.IndexOf("freeway")];
    static readonly string Long = string.Join(' ', Enumerable.Range(1, 90).Select(i => $"word{i}"));

    [Theory]
    [InlineData("Dad", "worried", "dad_worried.png")]
    [InlineData("Dad", "kind", "dad.png")]
    [InlineData("Dad", "", "dad.png")]
    [InlineData("Mika", "worried", null)]
    [InlineData("Mr. Sato", "sleepy", "neighbor_sleepy.png")]
    [InlineData("Mr. Sato", "kind", "neighbor.png")]
    [InlineData("Aunt Mari", "kind", null)]
    [InlineData("Neighbor", "", "neighbor.png")]
    public void A_line_shows_the_face_of_its_mood_or_the_usual_one_or_none(string speaker, string mood, string? file)
    {
        using var f = new Folder(NoFreeway);
        foreach (var name in new[] { "dad", "dad_worried", "neighbor", "neighbor_sleepy" }) f.Write($"Content/Portraits/{name}.png", "");
        f.Write("faces.txt", "# who = face\nMr. Sato = Neighbor   # next door\n\nAunt Mari = aunt\n");
        Assert.Equal(file, Path.GetFileName(CityFiles.Portrait(speaker, mood, f.Root)));
    }

    [Fact]
    public void Talk_lists_the_names_on_the_boxes_and_one_line_for_each_face_that_is_missing()
    {
        var names = CityFiles.ReadFaces("Mr. Sato = neighbor\nAunt Mari = aunt\nno face here\n").ToArray();
        Assert.Equal([(1, "Mr. Sato", "neighbor"), (2, "Aunt Mari", "aunt"), (3, "no face here", "")], names);
        (string, int, string, string)[] said = [("night", 4, "Dad", "worried"), ("night", 5, "Mr. Sato", "sleepy"), ("night", 6, "Mr. Sato", "angry"), ("night", 7, "", ""), ("night", 8, "Aunt Mari", "kind"), ("night", 9, "Ken", ""), ("night", 11, "Ken", "glad"), ("night", 12, "Mr. Sato", "angry")];
        Assert.Equal([
            "  who: Dad (worried); Mr. Sato (sleepy). Anybody else speaks with the face of nobody.png. faces.txt gives a name the face of a file that is called otherwise",
            "  look at this, though it is no mistake: Aunt Mari has no face yet: there is no Content/Portraits/aunt.png",
            "  look at this, though it is no mistake: quests/night.csv, row 6, 12: 'Mr. Sato (angry)', and Content/Portraits has no face of that mood",
            "  look at this, though it is no mistake: quests/night.csv, row 9, 11: Ken has no face yet: there is no Content/Portraits/ken.png",
        ], Commands.TalkCommand.Faces(names, ["dad", "dad_worried", "neighbor", "neighbor_sleepy"], said));
    }

    [Fact]
    public void A_talk_hides_the_kept_picture_of_dials_and_hints_and_they_come_back_after_it()
    {
        using var f = new Folder(NoFreeway);
        f.Write("talks/test.txt", Talks.Replace("LONG", "Milk?"));
        var told = f.Draw("kept-talk");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal(["before: talks False, hints True, faces True", "in the talk: talks True, hints False, faces False", "after: talks False, hints True, faces True", "recorded: 3 of 3 dials covered"], told.Text.Split('\n'));
    }

    [Fact]
    public void A_gamepad_does_what_the_keys_do_in_a_talk_and_the_hint_names_its_button()
    {
        using var f = new Folder(NoFreeway);
        f.Write("talks/test.txt", Talks.Replace("LONG", "Milk?"));
        var told = f.Draw("pad-talk");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("""
            keys: hint [Enter] Talk to Mika
            pad: hint [A] Talk to Mika
            keys again: hint [Enter] Talk to Mika
            behind the map: hint [A] Talk to Mika
            behind the menu: hint [A] Talk to Mika, open False
            asked: talk Mika: Milk?; >[No, thank you.] [I'll bring the milk to Beta.]
            chosen: talk Mika: Milk?; [No, thank you.] >[I'll bring the milk to Beta.]
            taken: quest [Fresh milk / Bring it to Beta]
            call: quest [Fresh milk / Bring it to Beta]; radio Mika: Don't shake it!; >[I won't.] [Too late.]
            call, chosen: quest [Fresh milk / Bring it to Beta]; radio Mika: Don't shake it!; [I won't.] >[Too late.]
            call, answered: quest [Fresh milk / Bring it to Beta]
            """, told.Text);
    }

    [Fact]
    public void The_game_shows_talks_calls_and_quests()
    {
        using var f = new Folder(NoFreeway);
        f.Write("talks/test.txt", Talks.Replace("LONG", Long));
        var told = f.Draw("story");
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).GroupBy(l => l[0]).ToDictionary(g => g.Key, g => g.Select(l => l[1]).ToArray());
        Assert.Equal("", said["away"][0]);
        Assert.Equal("hint [Enter] Talk to Mika", said["hint"][0]);
        Assert.EndsWith("...", said["typing"][0]);
        Assert.True(said["typing"][0].Length < 40, said["typing"][0]);
        Assert.Equal(["True", "True", "False"], said["keys taken"]);                                      // a talk takes the keys, and a call doesn't
        Assert.Equal(["cars False", "cars False", "cars True, list False, answered False"], said["screens"]);      // one at a time, and only that one has the keys
        // the column of keys only shows while they do what it says
        foreach (var (at, shows) in new[] { ("away", "True"), ("typing", "False"), ("chosen", "False"), ("quest", "True"), ("list", "False"), ("radio", "True"), ("cars", "False"), ("done", "True") })
            Assert.True(said["keys at " + at][0] == shows, $"{at}: {said["keys at " + at][0]}");
        // the long text comes in pages, without a word lost, and the choices only after the last one
        var pages = said.Where(s => s.Key == "hurried" || s.Key.StartsWith("page")).Select(s => s.Value[0].Split(';')[0].Replace("talk Mika: ", "").Replace(" (more)", "")).ToArray();
        Assert.InRange(pages.Length, 2, 5);
        Assert.Equal(Long, string.Join(' ', pages.SelectMany(p => p.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))));
        Assert.EndsWith(" (more)", said["hurried"][0]);
        Assert.All(said["turned"], t => Assert.EndsWith("...", t));                               // no sign for more while a page is typed
        Assert.EndsWith("[No, thank you.] >[I'll bring the milk to Beta.]", said["chosen"][0]);
        Assert.Equal("quest [Fresh milk / Bring it to Beta]", said["quest"][0]);
        Assert.Equal("list [Fresh milk / Bring it to Beta / ACTIVE / shown]", said["list"][0]);
        Assert.Equal("quest [Fresh milk / Bring it to Beta]; radio Mika: Don't shake it!; [I won't.] [Too late.]", said["radio"][0]);
        Assert.Equal("quest [Fresh milk / Bring it to Beta]", said["after"][0]);
        Assert.Equal("quest [Fresh milk / Done!]", said["done"][0]);
        foreach (var (name, open) in new[] { ("Esc", true), ("Esc again", false), ("Esc and Enter", false) })
            Assert.StartsWith(open ? "open True, car stands, clock stands" : "open False, car goes on, clock goes on", said["pause, " + name][0]);
        Assert.EndsWith("keys False", said["pause, Esc"][0]);
        Assert.StartsWith("open True, car stands, clock stands, talk stands", said["pause, in a talk"][0]);
        Assert.Contains("open False", said["pause, click on Resume"][0]);
        Assert.Contains("talk goes on", said["pause, click on Resume"][0]);
        // V opens the sliders of the haze over the running game, and V closes them
        Assert.Equal($"open True, 100 %, 0 m, 550 m, 45 % | {Haze.Default}", said["haze, open"][0]);
        Assert.Equal($"open True, 200 %, 0 m, 300 m, 95 % | {Haze.At(2)}", said["haze, dragged"][0]);
        Assert.Equal(said["haze, open"][0], said["haze, reset"][0]);
        Assert.StartsWith("open False", said["haze, again"][0]);
        // and K those of the clouds. One of the two is open at most
        Assert.StartsWith("open True, 0 %, 3.6 m/s, 0 m", said["clouds, open"][0]);
        Assert.StartsWith("open True, 100 %, 3.6 m/s, 0 m, 0 % | CloudSky { Much = 1,", said["clouds, dragged"][0]);
        // the dial of the wind lies as the round map does. It turns also beside it while the button is down, keeps the speed, and holds the way for a wind that comes back
        foreach (var (at, says, wind) in new[] { ("to N", "N  0°", "3.6 m/s"), ("to E", "E  90°", "3.6 m/s"), ("let go", "E  90°", "3.6 m/s"), ("to S without wind", "S  180°", "0 m/s"), ("to S again", "S  180°", "61 m/s  EF3") })
            Assert.Equal(("blows to " + says, wind), (said[$"clouds, {at} says"][0], said[$"clouds, {at}"][0].Split(", ")[2]));
        // the marks of the EF scale: a click on the track over each sets its wind, which is where the thumb is then, and no label touches the next
        var marks = said["clouds, marks"].Select(m => m.Split(' ')).Select(m => (Name: m[0], Left: Number(m[1]), Right: Number(m[2]), Thumb: Number(m[3]))).ToArray();
        Assert.Equal(new[] { "29 m/s  EF0", "38 m/s  EF1", "50 m/s  EF2", "61 m/s  EF3", "74 m/s  EF4", "90 m/s  EF5" }, marks.Select(m => said["clouds, " + m.Name][0].Split(", ")[2]));
        Assert.All(marks, m => Assert.Equal(m.Thumb, (m.Left + m.Right) / 2, .6f));
        Assert.All(marks.Zip(marks.Skip(1)), p => Assert.True(p.First.Right + 5 < p.Second.Left));
        Assert.EndsWith("Rain = 0, Hail = False }", said["clouds, open"][0]);
        Assert.EndsWith("Rain = 0.63, Hail = False }", said["clouds, rain"][0]);
        Assert.Equal(said["clouds, open"][0], said["clouds, reset"][0]);
        Assert.StartsWith("open False", said["clouds, again"][0]);
        Assert.Equal(new[] { "haze True, clouds False", "haze False, clouds True", "haze True, clouds False", "haze False, clouds False" }, said["panels"]);
        // C flies, with its own column of keys, and C drives again
        foreach (var (at, does) in new[] { ("before C", "False"), ("after C", "True"), ("W", "ahead"), ("S", "back"), ("A", "left"), ("D", "right"), ("E", "up"), ("Q", "down"), ("Left", "looks left"), ("Right", "looks right"), ("Up", "looks up"), ("Down", "looks down"), ("G", "cars True, list False, pause False, clock stands"), ("J", "cars False, list False, pause False, clock goes on"), ("Escape", "cars False, list False, pause True, clock stands"), ("speed", "9 m/s, 500 m higher 151"), ("C again", "False") })
            Assert.True(said["fly, " + at][0] == does, $"{at}: {said["fly, " + at][0]}");
        Assert.Equal("0", said["bytes of 200 frames"][0]);
    }

    static float Number(string text) => float.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void Talk_checks_the_files_and_takes_a_picture_of_every_line()
    {
        using var f = new Folder(NoFreeway);
        f.Write("talks/test.txt", Talks.Replace("LONG", "Milk?"));
        Assert.EndsWith("no mistakes", f.Run("talk").Text);
        Assert.Contains("there is no talk or radio 'nope'. There are: shop, call", f.Refuses("talk", "nope"));
        var (text, _) = f.Draw("talk", "shop", "--pick", "2");
        Assert.Equal(["Mika: Milk?", "after it"], text.Split('\n').Select(l => l.Split("  ")[1].Trim()));
        Assert.True(f.Has("out", "talks", "shop_01.png") && f.Has("out", "talks", "shop_02.png") && !f.Has("out", "talks", "shop_03.png"));
        f.Write("talks/test.txt", Talks.Replace("Alpha.Side at 40", "Alpha.Side at 400"));
        Assert.Equal(("talks/test.txt, line 6: there is no place 'Alpha.Side at 400': write the name of a place line, <hub> <x,y>, <hub>.<road> at <position>, or <x,y>", 1), f.Run("talk"));
    }
}
