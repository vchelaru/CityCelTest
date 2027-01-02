using CityCelTest;
using Xunit;

namespace CityCli.Tests;

/// <summary>What pictures and the game itself show. They only draw, which another process does, and so run beside the other tests.</summary>
[Collection("pictures")]
public class PictureTests
{
    /// <summary>The colors are those of kit.py and, for the reflection on tower glass, of CelRenderer.</summary>
    [Fact]
    public void Glass_and_what_is_behind_it_show_through_reflections()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")] + "lot on Side at 40 west = office", here: false);      // no freeway, whose signs have no models
        int[] Between(string spot, params string[] pairs)
        {
            var (text, code) = f.Draw(pairs.Prepend(spot).Prepend("between").ToArray());
            Assert.True(code == 0, text);
            return text.Split('\n').Select(int.Parse).ToArray();
        }
        var shop = Between("Alpha.Side at 40 east", "A8DCDC-FFFFFF", "F4882C-FFFFFF", "5C98A8-FFFFFF");
        var tower = Between("Alpha.Side at 40 west", "3C9CB8-A4E4EC", "28708C-A4E4EC");
        string all = string.Join(' ', shop.Concat(tower));
        Assert.True(shop[0] + shop[2] > 500, all);       // glass in the sun or in shade
        Assert.True(shop[1] > 100, all);                 // orange goods on the shelves
        Assert.True(tower.Max() > 2000, all);
        int[] car = Between("Alpha.Main at 30 east", "D4F4EC-FFFFFF", "5C98A8-FFFFFF");       // full strength on cars
        Assert.True(car.Max() < 100, string.Join(' ', car));
    }

    [Fact]
    public void A_bathhouse_steams_unless_effects_txt_turns_steam_off()
    {
        using var f = new Folder(Folder.Plan.Replace("konbini", "bathhouse"), here: false);
        foreach (var file in Directory.GetFiles(Path.Combine(Folder.Real, "buildings"), "bathhouse.*")) f.Write(Path.Combine("buildings", Path.GetFileName(file)), File.ReadAllText(file));
        var text = File.ReadAllText(Path.Combine(f.Root, "effects.txt"));
        byte[] Picture(string amount)
        {
            f.Write("effects.txt", System.Text.RegularExpressions.Regex.Replace(text, @"(?m)^steam_amount\s+\S+", "steam_amount " + amount));
            var (path, code) = f.Draw("shot", "Alpha from above");
            Assert.True(code == 0, path);
            return File.ReadAllBytes(path.Split('\n')[^1]);
        }
        Assert.NotEqual(Picture("0"), Picture("1"));
    }

    [Fact]
    public void H_loads_the_plan_again_around_the_car()
    {
        const string spot = "Alpha.Side at 40 north";
        using var f = new Folder(here: false);
        f.Draw("shot", spot);                          // builds the signs of the freeway
        string Press(string plan)
        {
            f.Write("city.txt", Folder.Plan);
            f.Write("new.txt", plan);
            var (text, code) = f.Draw("press-H", spot, "new.txt");
            Assert.True(code == 0, text);
            return text;
        }
        Assert.Equal("car stayed\npicture changed", Press(Folder.Plan.Replace("= konbini", "= ramen")));
        // a mistake: the city from before stays, and the reason is on screen
        Assert.StartsWith("car stayed\npicture stayed\ncity.txt:5: 'castle' is not one of", Press(Folder.Plan.Replace("= konbini", "= castle")));
        // the konbini comes to stand on the car
        Assert.StartsWith("car is at the start\npicture changed", Press(Folder.Plan.Replace("at 100,50", "at 86,50")));
    }

    [Fact]
    public void The_playground_is_on_the_map_and_H_keeps_it_under_the_car()
    {
        using var f = new Folder(here: false);
        f.Draw("shot", "map");                         // builds the signs of the freeway
        var (text, code) = f.Draw("playground-H");
        Assert.True(code == 0, text);
        Assert.Equal("car at -60,0 heading 0\nstayed, still up there\nstayed, still up there", text);
    }

    [Fact]
    public void The_map_shows_the_city_that_is_loaded_and_the_car_waits_while_it_is_open()
    {
        using var f = new Folder(here: false);
        // the signs of both plans have to be there
        f.Write("city.txt", Folder.Plan.Replace("at 900,50", "at 900,300") + "\nsea 0,-3000 -> 800,-500");
        var first = f.Draw("shot", "map");
        Assert.True(first.Code == 0, first.Text);
        f.Write("new.txt", File.ReadAllText(Path.Combine(f.Root, "city.txt")));
        f.Write("city.txt", Folder.Plan);
        Assert.Equal(0, f.Draw("shot", "map").Code);
        var (text, code) = f.Draw("open-map", "new.txt");
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        Assert.Equal("sea on the map: False, then True", lines[0]);
        Assert.Matches("^car at 9(59|60|61),30[1-5] speed 0$", lines[1]);              // on Beta.Gate, where it is now, in the northern half: 960 is no crossing
        Assert.Equal("map open: stands, closed: drives", lines[2]);
    }

    [Fact]
    public void A_click_on_the_map_sets_a_destination_and_leaves_the_car_and_the_quest_gets_its_line_back_and_the_dashboard_says_how_far_it_is()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0\nroad West street 30,0 -> 30,60\nroad East street 100,0 -> 100,60\nroad Back street 30,60 -> 100,60", here: false);
        f.Write("talks/one.txt", "quest far: Far away\nstep there: Drive there\n  place Alpha.Main at 60\n  radius 3\n\ntalk begin\nMika: Go there.\nstart far\n");
        var (text, code) = f.Draw("map-goal");
        Assert.True(code == 0, text);
        Assert.Equal([
            "click: destination 198,70, line 198,70, map True, car stands",
            "on its flag: destination none, line none, map True, car stands",
            "map closed: 100 m above the round map, below the hints", "closer: 40 m above the round map, below the hints",
            "there: destination none, line none, map False, car is elsewhere", "there: none above the round map",
            "quest: destination none, line 160,50, map False, car stands", "quest: 60 m above the round map, below the hints",
            "A: the line leads there", "A, map closed: 220 m above the round map, below the hints",
            "there, with the quest: destination none, line 160,50, map False, car is elsewhere", "there, with the quest: 70 m above the round map, below the hints",
            "double click: destination none, line 160,50, map False, car is elsewhere", "at the closest road: True",
            "X: destination none, line 160,50, map False, car is elsewhere", "at the closest road: True",
            "in the first half second of a jump: 0 signs",
            "a jump of a second: \"Driving to Alpha\" on every frame from half a second on, 0 without it, gone after it",
            "recorded: jump to=Alpha, with its parts"], text.Split('\n'));
    }

    // only in a game do the heading that another player sends, the round map and its arrow meet. PICTURES: a folder for a picture of that map and one of the map on M
    [Fact]
    public void The_round_map_shows_another_player_as_an_arrow_that_points_where_their_car_does()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw(Environment.GetEnvironmentVariable("PICTURES") is { Length: > 0 } pictures ? ["others-on-maps", pictures] : ["others-on-maps"]);
        Assert.True(code == 0, text);
        Assert.Equal("turned on the round map: 180", text);                    // the own car points up, at 90
    }

    // only the game puts the spots of talks/ on the map, with what holds of their "if" lines
    [Fact]
    public void The_map_that_M_opens_has_a_sign_where_a_place_opens_or_a_talk_waits_and_none_for_a_landmark()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0\nlandmark shrine on Main at 30 north\nlandmark school on Main at 90 north", here: false);
        f.Write("talks/one.txt", "spot mods\n  place Alpha.Main at 20\n  radius 5\n  action Mods\n  name Yuki's\n  opens mod_shop\n\nspot first\n  place Alpha.Main at 60\n  radius 6\n  starts begin\n\n"
            + "spot later\n  place Alpha.Main at 100\n  radius 6\n  starts begin\n  if met\n\ntalk begin\nMika: Hello.\nset met\n");
        var (text, code) = f.Draw("map-town", "Alpha");
        Assert.True(code == 0, text);
        Assert.Equal("signs: Mika, Yuki's", text);
    }

    [Fact]
    public void Esc_and_B_close_the_map_and_the_window_of_the_pause_opens_only_without_it()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        f.Write("talks/one.txt", "spot first\n  place Alpha.Main at 60\n  radius 6\n  starts begin\n\ntalk begin\nMika: Hello.\n");
        var (text, code) = f.Draw("map-pad");
        Assert.True(code == 0, text);
        Assert.Equal(["Back: map True, pause False", "stick: ring moves, car stands", "B: map False, pause False", "Back twice: map False, pause False", "M, Esc: open True, then False, pause False",
            "G, Esc: open True, then False, pause False", "J, Esc: open True, then False, pause False", "Esc: map False, pause True", "Back, Start: map True, pause False", "Restart: map False, pause False", "car is back",
            "Enter and A on the map: talks False", "A while B closes it: map False, talks False", "Enter after it: talks True"], text.Split('\n'));
    }

    [Fact]
    public void Gums_grouped_order_draws_every_screen_of_the_interface_with_the_same_pixels_and_fewer_draws()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("orderers");
        Assert.True(code == 0, text);
        Assert.Equal(["BatchKeyGroupedOrderer", .. new[] { "driving", "clouds", "haze", "car", "pause", "flying", "map" }.Select(s => $"{s}: 0 pixels differ of many, fewer draws")], text.Split('\n'));
    }

    /// <summary>OwnDraws switches itself off when OpenGL or MonoGame isn't as it expects: then this says so, instead of the fast way being gone unseen.</summary>
    [Fact]
    public void Own_draws_give_the_same_pixels_as_MonoGames_and_are_really_used()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0\nlot on Main at 40 north = office\nlot on Main at 80 south = konbini", here: false);
        var (text, code) = f.Draw("own-draws");
        Assert.True(code == 0, text);
        // where they are the default they have to draw. Elsewhere they may switch themselves off, and the pictures are MonoGame's twice
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()) Assert.Equal(["14:00, 2 pictures: 0 pixels differ, drawn by OwnDraws", "21:00, 2 pictures: 0 pixels differ, drawn by OwnDraws"], text.Split('\n'));
        else Assert.All(text.Split('\n'), line => Assert.Contains(" 2 pictures: 0 pixels differ, ", line));
    }

    [Fact]
    public void The_kept_picture_of_dial_faces_and_key_hints_is_what_Gum_would_draw()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("kept");
        Assert.True(code == 0, text);
        Assert.Equal("dials and hints, at most one step apart", text);
    }

    [Fact]
    public void The_kept_picture_follows_the_size_of_the_window_to_full_screen_and_back()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("kept-sizes");
        Assert.True(code == 0, text);
        Assert.Equal(["1280 x 720: dials and hints, at most one step apart", "1920 x 1080: dials and hints, at most one step apart", "1600 x 900: dials and hints, at most one step apart",
            "1024 x 576: dials and hints, at most one step apart", "1280 x 720: dials and hints, at most one step apart, as at the beginning"], text.Split('\n'));
    }

    /// <summary>The rings of Z are drawn into the picture of the scene, which is smaller than the window at 0.5x. The mouse counts in pixels of the window.
    /// The number of a mark is there from its frame on, the ring after the frames that are kept of it.</summary>
    [Fact]
    public void A_coarse_picture_keeps_the_ring_of_a_mark_under_the_mouse()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("mouse-sharpness");
        Assert.True(code == 0, text);
        Assert.Equal(["before: no ring at the mouse, 0 pixels", "aiming: the ring is around the mouse", "marked: no ring at the mouse, 0 pixels", "marked: its number is at the top",
            "after its frames: the ring is around the mouse", "after its frames: its number is at the top", "mouse of the mark: 400,420"], text.Split('\n'));
    }

    /// <summary>The user, of the menu of Esc that stayed sharp at 0.5x: "Why isn't it rendering to a render target?" One sharpness is that of everything on the window: the menus, the map and the
    /// shops' windows go into the one picture, and nothing is drawn onto the window after it. The mouse still finds them, because only the drawing is smaller.</summary>
    [Fact]
    public void The_menu_the_map_and_a_shop_are_as_coarse_as_the_scene()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")], here: false);
        f.Write("talks/shops.txt", "spot mods\nplace Alpha.Side at 40\nradius 5\naction Mods\nname Yuki's\nopens mod_shop");
        var (text, code) = f.Draw("menus-in-picture");
        Assert.True(code == 0, text);
        Assert.Equal(["menu: 0 draws after the picture", "the marked row: drawn where the mouse finds it", "map: 0 draws after the picture", "the car: drawn where the mouse finds it", "shop: 0 draws after the picture"], text.Split('\n'));
    }

    /// <summary>
    /// After Z a button offers a note on the mark, for a click, N or the left stick of a gamepad. It opens a box with OK and Cancel, as the one for the name, behind which the game stands.
    /// The button and the box stay out of the frames that are kept of the mark.
    /// </summary>
    [Fact]
    public void A_mark_offers_a_button_for_a_note_which_is_typed_into_a_box_and_kept_with_the_mark()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("mark-note");
        Assert.True(code == 0, text);
        Assert.Equal(["mark 1: the button is at the top, in its frames False", "rolls: True",
            "click: Note box 0, Enter: OK     Esc: cancel, the game stands True, button gone", "keys of the game in the box: typed 'flickers when I brakeznmrw', 1 mark, Note box 0, the game stands True", "typed: flickers when I brake", "OK: closed, note 'flickers when I brake', rolls True",
            "mark 2: the button is at the bottom, in its frames False", "N in its frames: closed, frames in the list 1", "after them: Note box 0, typed '', frames in the list 2", "Esc: closed, no note",
            "left stick: Note types 3, A: type     X: erase     B: done", "A on two letters: BO", "B: Note OK, D-pad: choose     A: OK     B: cancel", "A: closed, note 'BO'",
            "N after its frames: Note box 0, typed ''", "Cancel: closed, no note",
            "in the list after: frames, frames", "read: 1 flickers when I brake, 2 -, 3 BO, 4 -", "citycli mark: note: flickers when I brake / note: BO"], text.Split('\n'));
    }

    /// <summary>
    /// The user: "Fix this spillover": in a small window the line under the name on Join a game ran beyond the window's edge.
    /// Gum wraps a text by the font of its size and draws it with the font for the window's size, which is wider at some sizes: 800 x 500 on macOS.
    /// </summary>
    [Fact]
    public void No_text_of_a_window_of_Esc_is_drawn_wider_than_the_window()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("window-text", Environment.GetEnvironmentVariable("WINDOW_TEXT_PICTURES") ?? "");
        Assert.True(code == 0, text);
        var all = text.Split('\n').SelectMany(l => l.Split(": ", 2)[1].Split(" | ").Select(t => (Where: l.Split(": ")[0], Text: t[..t.LastIndexOf(' ')], Over: int.Parse(t[(t.LastIndexOf(' ') + 1)..])))).ToList();
        Assert.Equal(["612 x 460", "612 x 460", "800 x 500", "800 x 500", "1600 x 900", "1600 x 900", "1280 x 720", "1280 x 720"], all.Where(t => t.Text == "No game foun").Select(t => t.Where));          // the short line and the long one of macOS
        Assert.True(all.All(t => t.Over <= 0), text);
    }

    /// <summary>The user: "I feel like on resize we lose our 0.5". It was kept: half of a window of 3816 x 2080 is 1908 x 1040, which looks sharp. The scene and the mirror stay at half the window, however it got its size.</summary>
    [Fact]
    public void A_window_of_another_size_keeps_the_sharpness_that_was_chosen()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("resize-sharpness");
        Assert.True(code == 0, text);
        Assert.Equal(["Main Sharpness: 0.5x", "first 1280 x 720: scene 640 x 360, mirror 278 x 77, the menu says 0.5x", "set 1920 x 1080: scene 960 x 540, mirror 417 x 116, the menu says 0.5x",
            "dragged 2265 x 1354: scene 1132 x 677, mirror 523 x 145, the menu says 0.5x", "dragged 1280 x 720: scene 640 x 360, mirror 278 x 77, the menu says 0.5x"], text.Split('\n'));
    }

    [Fact]
    public void How_sharp_the_picture_is_changes_at_once_with_keys_gamepad_and_mouse()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("sharpness");
        Assert.True(code == 0, text);
        Assert.Equal(["Escape, W, W, W: Main Sharpness: 2x, 2560 x 1440, 2 samples", "W, S: choose     A, D: change     Esc: resume",
            "D: Main Sharpness: 1.5x, 1920 x 1080, 4 samples", "Enter: Main Sharpness: 1x, 1280 x 720, 4 samples", "Left: Main Sharpness: 1.5x, 1920 x 1080, 4 samples",
            "DPadRight: Main Sharpness: 1x, 1280 x 720, 4 samples", "D-pad: choose, change     A: next     B: resume", "A: Main Sharpness: 0.75x, 960 x 540, 4 samples",
            "click: Main Sharpness: 0.5x, 640 x 360, 4 samples", "B: closed, 640 x 360, 4 samples", "beside 2x: the same picture", "the next pictures: 2560 x 1440"], text.Split('\n'));
    }

    [Fact]
    public void The_recording_says_how_long_frames_took_also_when_one_waits_for_many()
    {
        var times = new CityCelTest.FrameTimes();
        string? line = null;
        for (int i = 0; line == null; i++) line = times.Add(i % 10 == 9 ? 210 : 10, 1, i % 10 == 9 ? 201 : 1, .5f, 1280, 720, 640, 360);
        Assert.Equal("frames mean=30.0 worst1%=210.0 longest=210.0 main=8.0 present=1.0 card=21.0 screen=16.7 late=34 uneven=39.4 held=1:306,4+:34 unfocused=0 gc=0/0/0 garbage=0.0 garbagemain=0.0 sharpness=0.5 window=1280x720 picture=640x360", line);
    }

    /// <summary>Pops that no frame is long enough to show: the mean and the worst are the same in both, and fine.</summary>
    [Theory]
    [InlineData(144, 16.7, 16.7, " screen=6.9 late=599 uneven=0.0 held=2:599 ")]              // steady, but every picture stays two or three times on a fast screen
    [InlineData(60, 12, 21, " screen=16.7 late=0 uneven=9.0 held=1:607 ")]                    // no picture is late, and the camera turns in uneven steps
    [InlineData(60, 16.7, 16.7, " screen=16.7 late=0 uneven=0.0 held=1:599 ")]
    [InlineData(120, 8.3, 16.6, " screen=8.3 late=402 uneven=8.3 held=1:402,2:402 ")]         // every second picture stays twice
    [InlineData(120, 8.3, 2, " screen=8.3 late=0 uneven=6.3 held=0:971,1:971 ")]              // every second one is so short that it may never show
    public void The_recording_counts_the_frames_that_a_screen_shows_late_and_how_uneven_they_are(int hz, double one, double other, string says)
    {
        var times = new CityCelTest.FrameTimes();
        string? line = null;
        for (int i = 0; line == null; i++) line = times.Add(i % 2 == 0 ? one : other, 1, 1, 1, 1280, 720, 1280, 720, new CityCelTest.ScreenFacts { Hz = hz }.Period);
        Assert.Contains(says, line);
    }

    [Fact]
    public void The_recording_counts_the_frames_of_a_window_without_focus_and_begins_anew_after_each_line()
    {
        var times = new CityCelTest.FrameTimes();
        string? line = null;
        for (int i = 0; line == null; i++) line = times.Add(i < 100 ? 36 : 16, 1, 1, 1, 1280, 720, 1280, 720, focus: i >= 100);   // 100 frames in the background, each with the sleep of 20 ms
        Assert.Contains(" held=1:400,2:100 unfocused=100 gc=", line);
        for (line = null; line == null;) line = times.Add(16, 1, 1, 1, 1280, 720, 1280, 720);
        Assert.Contains(" unfocused=0 ", line);
    }

    [Fact]
    public void The_recording_counts_the_runs_of_the_garbage_collector_and_what_was_allocated_and_begins_anew_after_each_line()
    {
        var times = new CityCelTest.FrameTimes();
        string? line = null;
        // 625 frames: a run for the youngest generation in every 25th, which was one for the middle one in every 125th and for all in one, and 40 kB a frame, 30 of them on the thread that draws
        for (int i = 0; line == null; i++)
            line = times.Add(16, 1, 1, 1, 1280, 720, 1280, 720, garbage: new(i % 25 == 0 ? 1 : 0, i % 125 == 0 ? 1 : 0, i == 250 ? 1 : 0, 40_000, 30_000));
        Assert.Contains(" unfocused=0 gc=25/5/1 garbage=25.0 garbagemain=18.8 sharpness=", line);
        for (line = null; line == null;) line = times.Add(16, 1, 1, 1, 1280, 720, 1280, 720);
        Assert.Contains(" gc=0/0/0 garbage=0.0 garbagemain=0.0 ", line);
    }

    [Fact]
    public void The_line_of_the_screen_names_it_and_the_card_and_a_screen_that_does_not_say_counts_as_60()
    {
        var facts = new CityCelTest.ScreenFacts(165, 2560, 1440, 1280, 720, CityCelTest.ScreenFacts.ModeOf(0), true, 1, "NVIDIA GeForce RTX 4070/PCIe/SSE2", "NVIDIA Corporation", "4.6.0 NVIDIA 566.03");
        Assert.Equal("screen hz=165 size=2560x1440 window=1280x720 mode=window vsync=on swap=1 sleeps=0 card=\"NVIDIA GeForce RTX 4070/PCIe/SSE2\" vendor=\"NVIDIA Corporation\" driver=\"4.6.0 NVIDIA 566.03\"", facts.Line);
        Assert.Contains(" swap=1 sleeps=20 card=", (facts with { Sleeps = 20 }).Line);
        Assert.Equal(1000 / 165.0, facts.Period);
        Assert.Equal(1000 / 60.0, (facts with { Hz = 0 }).Period);
        Assert.EndsWith(" swap=unknown sleeps=0 card=\"\" vendor=\"\" driver=\"\"", (facts with { Swap = null, Card = null, Vendor = null, Driver = null }).Line);
        Assert.Equal(["window", "fullscreen", "borderless", "borderless", "window"], new uint[] { 4, 1 | 4, 0x1001, 0x10 | 4, 8 }.Select(CityCelTest.ScreenFacts.ModeOf));
    }

    /// <summary>Against the real SDL and OpenGL of this computer: a wrong call gives nonsense only there.</summary>
    [Fact]
    public void The_game_reads_its_screen_and_its_card()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")]);
        var (text, code) = f.Draw("screen", "Alpha.Side at 40 north");
        Assert.True(code == 0, text);
        var said = new CityCelTest.Session.Event(0, text, []);
        Assert.Equal(("screen", "1280x720", "window", "off"), (said.Kind, said.Value("window"), said.Value("mode"), said.Value("vsync")));       // a hidden game doesn't wait for the screen
        Assert.Contains(said.Value("swap"), new[] { "0", "1", "-1" });
        Assert.InRange(int.Parse(said.Value("hz")!), 24, 1000);
        Assert.All(said.Value("size")!.Split('x'), n => Assert.InRange(int.Parse(n), 480, 20000));
        Assert.Matches(" card=\"[^\"]+\" vendor=\"[^\"]+\" driver=\"[0-9][^\"]+\"$", text);
    }

    [Fact]
    public void How_sharp_the_picture_is_stays_for_the_next_game()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        string file = Path.Combine(f.Root, "out", "settings.txt");
        Assert.Equal(2, new CityCelTest.Sharpness(file).Now);
        Assert.Equal(.5f, new CityCelTest.Sharpness(file, CityCelTest.Sharpness.Playing).Now);
        new CityCelTest.Sharpness(file, 1).Turn(-1);
        Assert.Equal(1.5f, new CityCelTest.Sharpness(file, CityCelTest.Sharpness.Playing).Now);
        new CityCelTest.Sharpness(file).Turn(1);
        new CityCelTest.Sharpness(file).Turn(2);
        Assert.Equal(.5f, new CityCelTest.Sharpness(file).Now);
        File.WriteAllText(file, "sharpness 7\n");
        Assert.Equal(2, new CityCelTest.Sharpness(file).Now);
    }

    [Fact]
    public void A_gamepad_types_an_address_and_joins()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("pause-pad");
        Assert.True(code == 0, text);
        Assert.Equal(["Start: Main Resume", "Host: Host box 0", "B: Main Resume", "Type an address: Address box 0", "A: Address types 1", "up from the first letter 0: Address types 1", "held: goes on",
            "address 127.0.0.1, B: Address Join", "Join, asks the host: Address Cancel", "B cancels: Address box 0", "B, B, B: closed",
            "behind it: map False, destination none, car stands, hint D-pad: choose     A: do it     B: resume"], text.Split('\n'));
    }

    /// <summary>A pull while the game runs changes its files, and it still plays in the world from before. For a picture of the notes: the command "same-world" with a folder, see Program.cs.</summary>
    [Fact]
    public void A_game_says_what_its_world_is_made_of_and_plays_with_another_with_a_note()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("same-world");
        Assert.True(code == 0, text);
        const string note = "another version of the game. Some things may look different";
        Assert.Equal(["other ends of lines, H: nothing", "changed on disk: nothing", "H: text,land", $"list: Victor's game, 1 of {Online.Party.Players} players ()", $"the guest reads: Victor has {note}",
            $"the host reads: Ann is here, with {note}", "the host reads: Ben is here", "worlds recorded: 2, the last one is this: True", "search found: True", "the host has another: True"], text.Split('\n'));
    }

    /// <summary>For a picture of each page: the command "join" with "keys" or "pad" and a folder, see Program.cs. Two of its waits take their time: a host that doesn't answer is asked for 6 s.</summary>
    [Theory, InlineData("keys"), InlineData("pad")]
    public void Joins_from_the_list_and_at_an_address_with_a_code_and_hosts(string with)
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("join", with);
        Assert.True(code == 0, text);
        const string noName = "says Type your name first, in English letters or digits.";
        Assert.Equal(["Join a game: Join box 0", $"no name: Join box 0, {noName}",
            $"name ZOEQ, games Ben's game, {Online.Party.Players} of {Online.Party.Players} players (full), Christopher's game, 1 of {Online.Party.Players} players (host's is older), Victor's game, 1 of {Online.Party.Players} players",
            $"full: Join Ben's game, {Online.Party.Players} of {Online.Party.Players} players", $"chosen: Join Ben's game, {Online.Party.Players} of {Online.Party.Players} players, says {Online.Party.Players} play there already.", "joined without a code: True, closed, at the host Victor, ZOEQ",
            "again: name ZOEQ", "Type an address: Address box 0", "wrong address: Address box 0, says That is no address. It looks like 192.168.1.20 or 192.168.1.20:47800.",
            "wants a code: Code box 0", "none typed: Code box 0, says Type the code first.", "wrong code: Code box 0, says The code is wrong. The host sees it in the window of Esc.",
            "joined with the code: True, closed, at the host Victor, ZOEQ", "asks: Address Cancel, says Asking the host...",
            "nobody there: Address box 0, says Nobody answers there. Is the address right, does somebody host, and does that computer's firewall let the game through?", "still typed: 127.0.0.1",
            "back twice: Main Resume", $"hosts without a name: Host box 0, {noName}", "Start: Main Resume", "Players: ZOEQ (you)", "recorded: all", "names in it: 0"], text.Split('\n'));
        // different people play at one computer
        Assert.DoesNotContain(Directory.GetFiles(f.Root, "*.txt", SearchOption.AllDirectories), t => File.ReadAllText(t).Contains("ZOEQ"));
        if (with == "keys") Assert.Equal("name ''", f.DrawAnew("first-name"));
    }

    /// <summary>A browser can join by a code alone, so its window offers nothing else. CityWeb/join.mjs does it in a real page.</summary>
    [Fact]
    public void The_window_of_a_page_joins_by_a_code_and_offers_nothing_else()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("join-code", "page");
        Assert.True(code == 0, text);
        Assert.Equal(["rows: Main Join a game", "rows: Join Back, Join Join with a code, Join box 0", "no such game: Code box 0, says No game has that code. Is it typed right, and is the host still in the game?",
            "games at home are looked for: False, steps: True", "joined over the internet: True, closed, at the host Victor, ZOE"], text.Split('\n').Where(l => !l.StartsWith("step: ")));
        Assert.DoesNotContain("home network", text);
    }

    /// <summary>The command "join-code", see Program.cs: the signaling is Tests/signaling.py on this computer, and the channel is a real one, which there is for Windows only.</summary>
    [Theory, InlineData("keys"), InlineData("pad")]
    public void A_code_alone_finds_the_game_at_home_or_through_the_signaling_and_the_host_reads_whether_it_can_be_found(string with)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("join-code", with);
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        Assert.Equal(["Join with a code: Code box 0", "none typed: Code box 0, says Type the code first.", "looks: Looking for a game with that code on your home network...",
            "wrong code: Code box 0, says No game has that code. Is it typed right, and is the host still in the game?", .. with == "pad" ? Array.Empty<string>() : ["pasted: True, ' acde-fghj'"], "joined at home: True, closed, at the host Victor, ZOE",
            "joined over the internet: True, closed, at the host Victor, ZOE", "hosts: Main Resume", "host: Friends anywhere join with this code: Esc, Join a game, Join with a code.",
            $"before: says {(with == "pad" ? "A: copy it, to send it to a friend" : "Click or Enter: copy it, to send it to a friend")}", $"the row of the code: Main Code: XXXX-XXXX, in the clipboard True, says {PauseMenu.CopiedSays}",
            .. with == "pad" ? Array.Empty<string>() : [$"a click on the code: in the clipboard True, says {PauseMenu.CopiedSays}"],
            "host, signaling gone: Games over the internet can't be reached. Is this computer online?", "host, signaling gone: Friends at home can still join. Others need UDP port PORT passed on.", "recorded: all", "codes in it: 0"], lines.Where(l => !l.StartsWith("step: ")));
        // how long each step shows depends on the computer: the first is always there, and the host is asked every 2 s
        Assert.Equal("step: Looking for a game with that code on your home network...", lines.First(l => l.StartsWith("step: ")));
        Assert.Contains("step: Waiting for the host's answer...", lines);
    }

    [Fact]
    public void The_mouse_does_everything_on_the_pages_for_playing_together()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("join", "mouse");
        Assert.True(code == 0, text);
        const string noName = "says Type your name first, in English letters or digits.";
        // which row lies under the mouse after a page changes is the layout's: Exit after Back, so a second click that counted would end the game, and Create a race after Start, where it would open that page
        Assert.Equal([$"a game without a name: Join box 0, {noName}", $"full: Join box 0, says {Online.Party.Players} play there already.", $"the box again: Join box 0, says {Online.Party.Players} play there already.",
            "Back, name 4 letters: Main Exit", "a second click at once after Back: Main Exit, hosts False, the game goes on True", "joined: True, closed", "no address: Address box 0, says That is no address. It looks like 192.168.1.20 or 192.168.1.20:47800.", "Back: Join box 0",
            "joined with the code: True, closed", $"Start without a name: Host box 0, {noName}", "Start: Main Create a race, hosts True", "a second click at once after Start: Main Create a race, hosts True, the game goes on True"], text.Split('\n'));
    }

    /// <summary>Before the name is asked for, and again at Start, because it can be taken in between. The check itself leaves the port free.</summary>
    [Fact]
    public void Host_a_game_says_at_once_who_has_the_port()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0", here: false);
        var (text, code) = f.Draw("host-port");
        Assert.True(code == 0, text);
        Assert.Equal(["keys: Main Host a game, names the program", "mouse: Main Host a game, names the program", "gamepad: Main Host a game, names the program", "free: Host box 0, says nothing",
            "taken before Start: Main Resume, names the program", "Start: Main Resume, hosts",
            "when=chosen error=AddressAlreadyInUse", "when=chosen error=AddressAlreadyInUse", "when=chosen error=AddressAlreadyInUse", "when=start error=AddressAlreadyInUse", "holders recorded: 4"], text.Split('\n'));
    }

    [Fact]
    public void Map_and_shot_draw_what_they_print()
    {
        using var f = new Folder(here: false);
        var (text, code) = f.Draw("map", "Alpha");
        Assert.Equal((Path.Combine(f.Root, "out", "map_Alpha.png"), 0), (text, code));
        Assert.True(new FileInfo(text).Length > 5000);
        // the lanes are drawn over the same map
        var plain = File.ReadAllBytes(text);
        Assert.Equal(0, f.Draw("map", "Alpha", "--lanes").Code);
        Assert.NotEqual(plain, File.ReadAllBytes(text));
        (text, code) = f.Draw("map", "--out", "deep/all.png");
        Assert.Equal((Path.Combine(f.Root, "deep", "all.png"), 0), (text, code));

        (text, code) = f.Launch("shot", "Alpha.Main at 30 east", "Alpha.Side at 40 east", "--hour", "17:45", "--dir", "pics");
        Assert.Equal(0, code);
        var files = text.Split('\n', StringSplitOptions.TrimEntries)[^2..];
        Assert.Equal(new[] { "Alpha.Main_30_east_1745.png", "Alpha.Side_40_east_1745.png" }, files.Select(Path.GetFileName));
        Assert.All(files, p => Assert.True(new FileInfo(p).Length > 20000, p));
        Assert.NotEqual(File.ReadAllBytes(files[0]), File.ReadAllBytes(files[1]));
        // the hour counts, and one spot needs no quotes
        text = f.Draw("shot", "Alpha.Main", "at", "30", "east", "--hour", "9:00", "--dir", "pics").Text;
        Assert.NotEqual(File.ReadAllBytes(files[0]), File.ReadAllBytes(text));
    }

    /// <summary>A builder reads off it which line of the plan to change.</summary>
    [Fact]
    public void Shot_lists_what_the_draws_of_a_picture_are_made_of()
    {
        using var f = new Folder(here: false);
        var (text, code) = f.Draw("shot", "Alpha.Side at 10 north", "--draws");
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        int all = int.Parse(lines.Single(l => l.StartsWith("Alpha.Side at 10 north: ")).Split(' ')[4]);
        var rows = lines.SkipWhile(l => !l.StartsWith("  kind ")).Skip(1).Where(l => l != "  of no kind:").ToArray();
        Assert.StartsWith("  all rows ", rows[^1]);
        rows = rows[..^1];
        int Draws(string row) => int.Parse(row[22..].Split(' ', StringSplitOptions.RemoveEmptyEntries)[0]);
        // every draw of the frame is in a row that says what it is
        Assert.Equal(all, rows.Sum(Draws));
        Assert.Equal(all, Draws(lines[^1]));
        Assert.DoesNotContain(rows, r => r.Contains("NOT IN THIS LIST") || r.Contains("no model"));
        Assert.Contains(rows, r => r.StartsWith("  sky    "));
        var kinds = rows.TakeWhile(r => !r.Contains(" other kinds") && !r.StartsWith("  to the window") && !r.StartsWith("  sky ")).Select(Draws).ToArray();
        Assert.Equal(kinds.OrderDescending(), kinds);
        // one konbini stands there: its copies in view come before the plan's lines
        Assert.Matches(@"^  konbini +\d+ = +\d+ \+ +\d+ \+ +\d+ +\d\.\d\d +\d+ +[1-9]\d* +\S*city\.txt:", rows.Single(r => r.StartsWith("  konbini ")));
        int lot = Array.FindIndex(File.ReadAllLines(Path.Combine(f.Root, "city.txt")), l => l.Contains("lot on Side")) + 1;
        Assert.EndsWith($"city.txt:{lot} (1)", rows.Single(r => r.StartsWith("  konbini ")));
    }

    /// <summary>Signs share their draws from afar, and vending machines their outlines: the first model of such a group seemed to cost them all, and taking it out of a plan saved nothing.</summary>
    [Fact]
    public void A_draw_that_holds_several_kinds_is_listed_for_all_of_them_and_the_rows_add_up()
    {
        var tally = new CityCelTest.DrawTally();
        tally.Saw("sign_12", 30);
        tally.Saw("vending_1", 4);
        tally.Add("solid", "sign_12", 100, 30);
        tally.Add("solid", "vending_1", 50, 4);
        tally.Share(["vending", "sign", "sign"]);
        tally.Add("lines", "sign_12", 10, 34);
        tally.Add("shadow 0", "sign_12", 10, 34);
        tally.Share(["sign"]);                          // kin of one kind: still the kind's own draw
        tally.Add("solid", "far_sign_12", 2, 9);
        tally.Other("sky", 1, 0, false);
        tally.Other("smoke", 2, 0, true);
        var kinds = tally.Kinds();
        Assert.Equal(["sign", "sign, vending", "vending"], kinds.Select(k => k.Kind));
        Assert.Equal([("sign", 30), ("vending", 4)], kinds[1].Shared!);
        Assert.Equal((0, 1, 1, 680L), (kinds[1].Solid, kinds[1].Lines, kinds[1].Shadows, kinds[1].Triangles));
        Assert.Equal((2, 30, null), (kinds[0].Draws, kinds[0].InView, kinds[0].Shared));
        Assert.Equal([("smoke", 2, 2), ("sky", 1, 0)], tally.Others().Select(o => (o.Kind, o.Draws, o.Shadows)));
        Assert.Equal(8, kinds.Sum(k => k.Draws) + tally.Others().Sum(o => o.Draws));
    }

    [Fact]
    public void Shot_takes_the_map_and_the_place_that_a_click_on_it_leads_to()
    {
        using var f = new Folder(here: false);
        var (text, code) = f.Draw("shot", "map click 130,60", "map");
        Assert.True(code == 0, text);
        var files = text.Split('\n', StringSplitOptions.TrimEntries)[^2..];
        Assert.Equal(new[] { "map_click_130,60.png", "map.png" }, files.Select(Path.GetFileName));
        Assert.All(files, p => Assert.True(new FileInfo(p).Length > 20000, p));
    }
}
