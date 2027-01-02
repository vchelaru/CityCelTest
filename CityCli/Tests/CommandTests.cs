using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class CommandTests
{
    [Fact]
    public void Check_lists_all_mistakes_at_once_with_their_lines()
    {
        using var f = new Folder("""
            hub Alpha A at 0,0
            road Main main 0,0 -> 120,0
            road Bent street 10,0 -> 50,40 -> 55,0
            lot on Main at 30 nort = konbini
            lot on Main at 30 north = castle
            lot on Main at 60 north = konbini wall=blurple
            hub Beta B at 900,0
            road Gate main 0,0 -> 120,0
            landmark shrine on Gate at 900 north
            lot on Gate at 30 north = konbini
            lot on Gate at 31 north = ramen
            """);
        var (text, code) = f.Run("check");
        Assert.Equal(1, code);
        var lines = text.Split('\n').Where(l => l.StartsWith("city.txt:")).Select(l => int.Parse(l.Split(':')[1])).ToArray();
        Assert.Superset(new HashSet<int> { 3, 4, 5, 6, 9, 11 }, lines.ToHashSet());
        Assert.Equal(lines.Order(), lines);
        Assert.Contains("konbini, house", text);                   // what may stand there instead
        Assert.EndsWith($"{lines.Length} mistakes", text);
    }

    [Fact]
    public void Check_says_yes_to_a_good_plan_and_names_models_that_are_missing()
    {
        using var f = new Folder();
        f.FillModels();
        Assert.Equal(0, f.Run("check").Code);
        File.Delete(CityFiles.Model("konbini"));
        var (text, code) = f.Run("check");
        Assert.Equal(1, code);
        Assert.Contains("1 model is not exported yet", text);
        Assert.Contains(": konbini", text);
    }

    /// <summary>Also where the city has a land and a drawn.txt, which say nothing about another plan.</summary>
    [Fact]
    public void Check_reads_another_plan_and_leaves_city_txt_alone()
    {
        using var f = new Folder("no plan at all");
        f.Write("land.txt", "no land");
        f.Write("drawn.txt", "nothing: drawn");
        f.Write("towns/other.txt", Folder.Plan.Replace("Alpha", "Other"));
        Assert.Contains("towns/other.txt has no mistakes", f.Run("check", "--plan", "towns/other.txt").Text);
        f.Write("towns/other.txt", Folder.Plan.Replace("= konbini", "= castle"));
        Assert.StartsWith("towns/other.txt:5: 'castle'", f.Run("check", "--plan", "towns/other.txt").Text);
        foreach (var file in new[] { "land.txt", "drawn.txt" }) File.Delete(Path.Combine(f.Root, file));
        Assert.StartsWith("city.txt:1: ", f.Run("check").Text);
        Assert.Contains("there is no file", f.Refuses("check", "--plan", "towns/none.txt"));
    }

    [Fact]
    public void A_type_of_its_own_can_be_used_and_is_exported_again_after_a_change()
    {
        using var f = new Folder(Folder.Plan.Replace("= konbini", "= bathhouse wall=wall_mint"));
        Assert.Contains("'bathhouse' is not one of", f.Run("check").Text);
        f.Write("buildings/bathhouse.txt", "width 9\ndepth 8\nwall wall_cream\n");
        f.Write("buildings/bathhouse.py", "");
        Assert.Contains("bathhouse", f.Run("check").Text.Split("buildings/: ")[1]);
        f.FillModels();
        Assert.Equal(0, f.Run("check").Code);
        foreach (var (file, text) in new[] { ("buildings/bathhouse.txt", "width 9\ndepth 8\nwall wall_cream\n"), ("buildings/bathhouse.py", "") })
        {
            // a new time is no change: git gives every file one, in any order
            File.SetLastWriteTimeUtc(Path.Combine(f.Root, file), DateTime.UtcNow.AddMinutes(1));
            Assert.Equal(0, f.Run("check").Code);
            f.Write(file, text + "# changed\n");
            File.SetLastWriteTimeUtc(Path.Combine(f.Root, file), DateTime.UtcNow.AddYears(-1));
            Assert.Equal(1, f.Run("check").Code);
            f.Write(file, text);
        }
        Assert.Contains(City.Build().Hubs[0].Pieces, p => p.Name == "bathhouse" && p.Paint[0] == "wall_mint");
    }

    [Fact]
    public void A_line_of_the_plan_names_a_building_and_without_one_its_sign_names_no_town()
    {
        using var f = new Folder(Folder.Plan.Replace("= konbini", "= bathhouse name=松の湯"));
        f.Write("buildings/bathhouse.txt", "width 9\ndepth 8\nname 0 -1 5 3 1 銭湯 yellow\n");
        f.Write("buildings/bathhouse.py", "");
        f.FillModels();
        Assert.Contains("no mistakes", f.Run("check").Text);
        Assert.Contains(City.Build().Hubs[0].Pieces, p => p.Name == "lettering_30_10_松の湯_yellow" && p.Z == 5);
        f.Write("city.txt", File.ReadAllText(Path.Combine(f.Root, "city.txt")).Replace(" name=松の湯", ""));
        Assert.Contains(City.Build().Hubs[0].Pieces, p => p.Name == "lettering_30_10_銭湯_yellow");
        f.Write("city.txt", File.ReadAllText(Path.Combine(f.Root, "city.txt")).Replace("= bathhouse", "= bathhouse name=松_湯"));
        Assert.Contains("the name of a bathhouse has 12 letters at most", f.Run("check").Text);
    }

    [Fact]
    public void A_landmark_with_a_sign_takes_a_name_and_others_refuse_it()
    {
        string Of(string line) => string.Join("\n", CityGen.PlanCheck.Run($"hub Alpha A at 0,0\nroad Main main 0,0 -> 200,0\n{line}", null, out _).Select(m => m.Message));
        Assert.Equal("", Of("landmark school on Main at 100 north name=松小学校"));
        Assert.Contains("a shrine has no sign for a name", Of("landmark shrine on Main at 100 north name=松"));
    }

    [Fact]
    public void A_town_names_all_buildings_of_a_type_and_the_line_of_one_goes_before_it()
    {
        CityFiles.FindRoot();
        CityGen.Catalog.Use(CityGen.BuildingType.Load(CityFiles.Buildings));
        string Of(string names, string option = "") => string.Join(" ", CityGen.CityBuilder.Build(CityGen.Plan.Parse($"hub Alpha A at 0,0\n{names}\nroad Main main 0,0 -> 200,0\narea downtown 0,0 -> 200,90 office=0 zakkyo=0 pencil=0 terraces=0 oldbank=1\nlot on Main at 100 south = oldbank{option}"))
            .Pieces.Where(p => p.Name.StartsWith("lettering_")).Select(p => p.Name.Split('_')[3]).Distinct().Order(StringComparer.Ordinal));
        Assert.Equal("銀行", Of(""));
        Assert.Equal("松銀行", Of("names oldbank=松銀行"));
        Assert.Equal("松銀行 竹銀行", Of("names oldbank=松銀行", " name=竹銀行"));
        Assert.Contains("a konbini has no sign for a name", string.Join("\n", CityGen.PlanCheck.Run("hub Alpha A at 0,0\nnames konbini=松\nroad Main main 0,0 -> 200,0", null, out _).Select(m => m.Message)));
    }

    /// <summary>Otherwise the first picture that somebody takes builds them again, in the folder that the user plays from.</summary>
    [Fact]
    public void The_models_of_our_own_buildings_are_made_from_the_files_that_are_there()
    {
        using var f = new Folder();
        foreach (var file in Directory.GetFiles(Path.Combine(Folder.Real, "buildings"))) f.Write("buildings/" + Path.GetFileName(file), File.ReadAllText(file));
        City.Open();
        var own = Catalog.Own.SelectMany(t => t.Far ? new[] { t.Name, "far_" + t.Name } : [t.Name]).ToArray();
        Assert.Empty(CityFiles.ToExport(own));
        f.Write("buildings/diner.py", "changed");
        Assert.Equal(["diner", "far_diner"], CityFiles.ToExport(own).Order());               // and the one for far away follows from the same file
    }

    static CityRuns.Shot At(string spot) => Spot.Read(spot, City.Build());

    [Fact]
    public void A_spot_along_a_road_puts_the_car_in_the_left_lane()
    {
        using var f = new Folder();
        City.Open();
        // Alpha lies at 100,50
        Assert.Equal((130, 53, 0), (At("Alpha.Main at 30 east").X, At("Alpha.Main at 30 east").Y, At("Alpha.Main at 30 east").Degrees));
        Assert.Equal(47, At("Alpha.Main at 30 west").Y);
        Assert.Equal((158.3f, 90, 90), (At("Alpha.Side at 40 north").X, At("Alpha.Side at 40 north").Y, At("Alpha.Side at 40 north").Degrees));
        Assert.Null(At("Alpha.Main at 30 east").Eye);
    }

    [Fact]
    public void A_spot_across_a_road_looks_at_the_middle_of_the_ordered_building_from_the_other_side()
    {
        for (int at = 20; at <= 64; at += 2)
        {
            using var f = new Folder(Folder.Plan.Replace("at 40 east", $"at {at} east"));
            City.Open();
            var shop = City.Build().Hubs[0].Pieces.First(p => p.Name == "konbini");
            var s = At($"Alpha.Side at {at} east");
            Assert.True(Math.Abs(shop.Y - s.Eye!.Value.Y) < .01 && Math.Abs(shop.Y - s.Target.Y) < .01, $"at {at}: the shop is at {shop.Y}, the camera at {s.Eye.Value.Y}");
            Assert.True(s.Eye.Value.X < 160 && s.Target.X > 160 && s.Eye.Value.Z < 2);
        }
    }

    [Fact]
    public void Nothing_stands_right_in_front_of_the_camera_across_a_road()
    {
        using var f = new Folder();
        City.Open();
        var region = City.Build();
        int near = 0;
        for (int at = 10; at <= 110; at++)
        {
            var eye = Spot.Read($"Alpha.Main at {at} north", region).Eye!.Value;
            foreach (var p in region.Hubs[0].Pieces.Where(p => Catalog.Kind(p.Name) is "tree" or "pole" or "light"))
                Assert.False(Math.Abs(p.X - eye.X) < 2 && p.Y > eye.Y && p.Y < 50, $"{p} hides the view at {at}");
            if (eye.Y > 50 - region.Plan.Hubs[0].Roads[0].Half) near++;
        }
        Assert.InRange(near, 1, 99);                               // from the sidewalk where that is free
    }

    [Fact]
    public void A_spot_on_a_freeway_counts_from_the_first_hub_and_keeps_left()
    {
        using var f = new Folder();
        City.Open();
        var line = City.Build().Freeways[0].Line;
        var (on, back) = (At("Link at 200 toward Beta"), At("Link at 200 toward Alpha"));
        var (x, y) = line.At(200, 0);
        Assert.Equal((x, x), (on.X, back.X), (a, b) => Math.Abs(a.Item1 - b.Item1) < .5 && Math.Abs(a.Item2 - b.Item2) < .5);
        Assert.True(on.Y > y + 1 && back.Y < y - 1, $"{on.Y} {back.Y} beside {y}");
        Assert.Equal(180, Math.Abs(on.Degrees - back.Degrees), 1f);
    }

    [Fact]
    public void A_spot_on_the_land_is_a_place_and_a_heading()
    {
        using var f = new Folder();
        City.Open();
        var s = At("land -40,30.5 90");
        Assert.Equal((-40, 30.5f, 90, null), (s.X, s.Y, s.Degrees, s.Eye));
    }

    [Fact]
    public void A_spot_from_above_has_the_place_ahead_of_it()
    {
        using var f = new Folder();
        City.Open();
        var s = At("Alpha.Main at 30 east from above");
        Assert.True(s.Eye!.Value.Z > 30 && s.Eye.Value.X < 130 && s.Target.X > 130 && s.Target.Z == 0);
        var hub = City.Build().Hubs[0].Bounds;
        s = At("Alpha from above");
        Assert.Equal(new Vector3((float)(hub.X0 + hub.X1) / 2, (float)(hub.Y0 + hub.Y1) / 2, 0), s.Target);
        Assert.True(s.Eye!.Value.Y < hub.Y0 + 20 && s.Eye.Value.Z > 60);
    }

    /// <summary>For the plan of these tests: Alpha at 20 m, Beta at 32 m, and a road over the land between them.</summary>
    const string OnHills = """
        coast 3000,-3000 3000,4000
        plain 3 30
        ravines 3000 1500 1500
        range Ridge x -2500,-2000,300,1500 -2500,3000,300,1500
        town Alpha x 100,50 20 -80,-80 230,200
        town Beta x 900,50 32 -80,-80 230,200
        road Link x freeway 5 100,50 -> 900,50
        """;
    /// <summary>A river 300 m south of Alpha.</summary>
    static readonly string River = OnHills.Replace("\ntown Alpha", "\nriver Kawa x 10-20 -2000,-300,60,20 -500,-280,14,40 800,-300,8,60 2900,-300,1,60\ntown Alpha");

    [Fact]
    public void From_above_is_as_far_above_a_place_on_a_hill()
    {
        using var f = new Folder();
        f.Write("try/land.txt", OnHills);
        CityRuns.Shot[] Shots(string? land)
        {
            City.Open(null, land);
            return new[] { "Link at 330 toward Beta from above", "Beta.Gate at 60 east from above", "Beta.Gate at 60 north", "Beta from above" }.Select(At).ToArray();
        }
        var (level, high) = (Shots(null), Shots("try/land.txt"));
        double[] up = [City.Build().Freeways[0].Z(330), 32, 32, 32];
        Assert.True(up[0] > 10);
        for (int i = 0; i < up.Length; i++)
        {
            Assert.Equal(up[i], high[i].Target.Z - level[i].Target.Z, .01);
            Assert.Equal(up[i], high[i].Eye!.Value.Z - level[i].Eye!.Value.Z, .01);
        }
    }

    /// <summary>It was at the height that it has over level ground, so under the street of every town on a hill, where nothing flickers.</summary>
    [Fact]
    public void Flicker_looks_from_behind_a_car_that_stands_on_the_hill()
    {
        using var f = new Folder();
        f.Write("land.txt", OnHills);
        City.Open();
        var region = City.Build();
        var world = new World(region);
        foreach (var (spot, street) in new[] { ("Beta.Gate at 60 east", 32), ("Link at 330 toward Beta", region.Freeways[0].Z(330)) })
        {
            var shot = Commands.FlickerCommand.Shots(Spot.Read(spot, region), world).First();
            Assert.Equal(street + City.Car().Values.CameraHeight, shot.Eye!.Value.Z, .3);
            Assert.InRange(shot.Target.Z, street + .5, shot.Eye.Value.Z);
        }
    }

    /// <summary>A view from above counted only from the road, and so was inside of the hill over a tunnel.</summary>
    [Fact]
    public void From_above_a_tunnel_the_camera_is_over_the_hill()
    {
        using var f = new Folder();
        f.Write("land.txt", OnHills.Replace("\ntown Alpha", "\nrange Hill x 500,-400,160,250 500,500,160,250\ntown Alpha").Replace("5 100,50 -> 900,50", "5 100,50 350,50 tunnel 650,50 -> 900,50"));
        City.Open();
        var region = City.Build();
        var (road, land) = (region.Freeways[0], new LandGround(region));
        double at = Math.Round(road.Line.Length / 2);
        var shot = Spot.Read(FormattableString.Invariant($"Link at {at} toward Beta from above"), region);
        var eye = shot.Eye!.Value;
        double hill = land.At(eye.X, eye.Y).Z;
        Assert.True(road.Over!.Kind(at) == "tunnel" && hill > road.Z(at) + 40, $"the hill is {hill:0} m high and the road {road.Z(at):0}");
        Assert.True(eye.Z > hill + 30, $"the camera is at {eye.Z:0} m, the hill at {hill:0}");
    }

    [Theory]
    [InlineData("Gamma.Main at 3 north", "Hubs: Alpha, Beta. Freeways: Link")]
    [InlineData("Alpha.Foo at 3 north", "Its roads: Main, Side, Back")]
    [InlineData("Alpha.Main at 500 east", "Main runs from 0 to 120")]
    [InlineData("Alpha.Main at 30 up", "north, south, east, west")]
    [InlineData("Alpha.Main at x east", "'x' is not a number")]
    [InlineData("Alpha", "Alpha from above")]
    [InlineData("land 40 90", "land <x,y> <degrees>")]
    [InlineData("Link at 9000 toward Beta", "m long, counted from Alpha")]
    [InlineData("Link at 90 toward Gamma", "joins Alpha and Beta")]
    [InlineData("Alpha.Main", "<hub>.<road> at <position>")]
    public void A_wrong_spot_says_what_is_right(string spot, string says)
    {
        using var f = new Folder();
        Assert.Contains(says, f.Refuses("shot", spot));
    }

    [Theory]
    [InlineData("unknown command: paint", "paint")]
    [InlineData("there is no hub 'Gamma'. Hubs: Alpha, Beta", "map", "Gamma")]
    [InlineData("--hour needs a time such as 17:45", "shot", "Alpha from above", "--hour", "late")]
    [InlineData("unknown option --time", "shot", "Alpha from above", "--time", "9:00")]
    [InlineData("--out needs a value", "map", "--out")]
    [InlineData("--lanes needs a hub with roads", "map", "--lanes")]
    [InlineData("--heights needs a hub that has a town line in land.txt", "map", "Alpha", "--heights")]
    [InlineData("only small letters", "new-building", "Bath_House")]
    [InlineData("comes with the city", "new-building", "konbini")]
    public void A_wrong_call_says_what_to_change(string says, params string[] args)
    {
        using var f = new Folder();
        Assert.Contains(says, f.Refuses(args));
    }

    [Theory]
    [InlineData("map click")]
    [InlineData("map click 5")]
    [InlineData("map click 5,x")]
    [InlineData("map at 5,5")]
    public void A_wrong_place_on_the_map_says_what_is_right(string spot)
    {
        using var f = new Folder();
        Assert.Contains("write it as map, or map click <x,y>", f.Refuses("shot", spot));
    }

    [Fact]
    public void Nothing_is_drawn_from_a_plan_with_mistakes()
    {
        using var f = new Folder(Folder.Plan.Replace("= konbini", "= castle"));
        foreach (var args in new[] { new[] { "map" }, new[] { "shot", "Alpha from above" } }) Assert.Contains("city.txt:5:", f.Refuses(args));
    }

    [Fact]
    public void Every_command_has_help()
    {
        var overview = Cli.Run().Text;
        foreach (var name in Cli.Names)
        {
            Assert.Contains($"  {name}", overview);
            Assert.Contains($"citycli {name}", Cli.Run(name, "--help").Text);
        }
    }

    /// <summary>Needs Blender and the scripts that build the models.</summary>
    [Fact]
    public void New_building_can_be_placed_and_seen_at_once_and_a_broken_one_harms_nothing()
    {
        using var f = new Folder(Folder.Plan.Replace("= konbini", "= bathhouse"));
        var (text, code) = f.Run("new-building", "bathhouse");
        Assert.True(code == 0, text);
        Assert.True(f.Has("buildings", "bathhouse.txt") && f.Has("buildings", "bathhouse.py") && f.Has("Content", "Models", "City", "bathhouse.mesh"));
        Assert.Contains("lot on <road> at <position> <north|south|east|west> = bathhouse", text);
        Assert.DoesNotContain("bathhouse", f.Run("check").Text.Split("city.txt has no mistakes")[1]);            // exported
        Assert.Contains("is there already", f.Refuses("new-building", "bathhouse"));

        // the examples in it work as soon as their # is gone
        var own = Path.Combine(f.Root, "buildings", "bathhouse.txt");
        var kept = File.ReadAllText(own);
        var all = System.Text.RegularExpressions.Regex.Replace(kept, "(?m)^# (?=(paving|steam|area) )", "");
        File.WriteAllText(own, all);
        var type = CityGen.BuildingType.Parse("bathhouse", all);
        Assert.True(type.Paving != "" && type.Steam.Count == 1 && type.Areas.Count == 1);
        Assert.Contains("city.txt has no mistakes", f.Run("check").Text);
        File.WriteAllText(own, kept);

        // the size comes from the .txt alone
        var model = Path.Combine(f.Root, "Content", "Models", "City", "bathhouse.mesh");
        var before = File.ReadAllBytes(model);
        var size = Path.Combine(f.Root, "buildings", "bathhouse.txt");
        File.WriteAllText(size, File.ReadAllText(size).Replace("width   8", "width   11"));
        Assert.Matches("^exported first: .*bathhouse", f.Draw("shot", "Alpha.Side at 40 east").Text);
        Assert.Equal(0, f.Run("check").Code);
        var after = File.ReadAllBytes(model);
        Assert.NotEqual(before, after);

        File.AppendAllText(Path.Combine(f.Root, "buildings", "bathhouse.py"), "\nraise ValueError('no such roof')\n");
        (text, code) = f.Draw("shot", "Alpha.Side at 40 east");
        Assert.Equal(2, code);
        Assert.Contains("no such roof", text);
        Assert.Equal(after, File.ReadAllBytes(model));
        Assert.Empty(Directory.GetDirectories(Path.Combine(f.Root, "out"), "models-*"));
    }

    [Fact]
    public void The_number_of_a_mark_is_there_at_once_and_stays_and_its_ring_comes_once_after_the_frames()
    {
        // 60 frames a second: the frame of the mark, the 30 that are kept, and on until all is gone
        var note = new MarkNote();
        note.Start();
        var words = new List<bool>();
        var ring = new List<float>();
        for (int f = 0; f < 300; f++)
        {
            words.Add(note.Words);
            ring.Add(note.Ring(filming: f <= MarkFilm.Frames));
            note.Step(1 / 60.0);
        }
        Assert.All(words.Take(239), Assert.True);                                      // 4 seconds without a gap
        Assert.All(words.Skip(241), Assert.False);
        Assert.All(ring.Take(MarkFilm.Frames + 1), r => Assert.Equal(0, r));            // not in the frame of the mark either, which showed it once before
        Assert.All(ring.Skip(MarkFilm.Frames + 1).Take(140), r => Assert.Equal(1, r));
        Assert.All(ring.Skip(241), r => Assert.Equal(0, r));

        // the words are never where the frames are taken, wherever the mouse is, and always in the window
        var window = new Rectangle(0, 0, 1280, 720);
        for (int x = 0; x <= 1280; x += 40)
            for (int y = 0; y <= 720; y += 20)
            {
                var room = MarkNote.Place(window.Size, new(x, y), new(150, 30));
                var film = new Rectangle(Math.Clamp(x - MarkFilm.Half, 0, 1280 - 2 * MarkFilm.Half), Math.Clamp(y - MarkFilm.Half, 0, 720 - 2 * MarkFilm.Half), 2 * MarkFilm.Half, 2 * MarkFilm.Half);
                Assert.False(room.Intersects(film), $"mouse {x},{y}");
                Assert.True(window.Contains(room));
            }
        Assert.Equal(new Rectangle(565, 100, 150, 30), MarkNote.Place(window.Size, new(100, 400), new(150, 30)));
        Assert.Equal(new Rectangle(565, 590, 150, 30), MarkNote.Place(window.Size, new(640, 110), new(150, 30)));
    }

    [Fact]
    public void The_button_for_a_note_is_never_where_the_frames_of_the_mark_are_taken_and_its_box_waits_for_them()
    {
        var window = new Rectangle(0, 0, 1280, 720);
        for (int x = 0; x <= 1280; x += 40)
            for (int y = 0; y <= 720; y += 20)
            {
                var (words, button) = MarkNote.Places(window.Size, new(x, y), new(150, 30), new(220, 40));
                var film = new Rectangle(Math.Clamp(x - MarkFilm.Half, 0, 1280 - 2 * MarkFilm.Half), Math.Clamp(y - MarkFilm.Half, 0, 720 - 2 * MarkFilm.Half), 2 * MarkFilm.Half, 2 * MarkFilm.Half);
                Assert.False(words.Intersects(film) || button.Intersects(film), $"mouse {x},{y}");
                Assert.True(window.Contains(words) && window.Contains(button) && !words.Intersects(button));
            }
        Assert.Equal((new Rectangle(565, 100, 150, 30), new Rectangle(530, 136, 220, 40)), MarkNote.Places(window.Size, new(100, 400), new(150, 30), new(220, 40)));

        // offered with the words, until it is taken. The box opens after the frames, so that the game doesn't stand in them
        var note = new MarkNote();
        Assert.False(note.Offers);
        note.Ask();
        Assert.False(note.Opens(filming: false));
        note.Start();
        Assert.True(note.Offers);
        note.Ask();
        Assert.False(note.Offers);
        Assert.Equal((false, true, false), (note.Opens(filming: true), note.Opens(filming: false), note.Opens(filming: false)));
        note.Start();
        note.Step(MarkNote.Seconds);
        Assert.False(note.Offers);
    }

    [Fact]
    public void A_note_is_a_line_after_its_mark_and_a_list_without_notes_reads_as_before()
    {
        using var f = new Folder();
        City.Open();
        var first = Example.Add();
        File.AppendAllText(ZMark.List, "  frames: 30 after the mark, 96 pixels around it. None differs from the one before in over 2 % of the pixels. out/marks/1_frames.png\n");
        string before = File.ReadAllText(ZMark.List);                    // as every list was until now
        Assert.Null(ZMark.Read().Single().Note);
        Assert.Equal("1 open - " + Example.Under, f.Run("mark").Text.Trim());
        Assert.Equal("the wall flickers, while I brake", first.AddNote(" the wall flickers,\r\nwhile I brake ").Note);        // pasted with a line break
        Assert.Equal(before + "  note: the wall flickers, while I brake\n", File.ReadAllText(ZMark.List));
        Example.Add();
        Example.Add().AddNote("note: 3");                               // of a window too small for frames
        var marks = ZMark.Read();
        Assert.Equal(new[] { "the wall flickers, while I brake", null, "note: 3" }, marks.Select(m => m.Note));
        Assert.All(marks, m => Assert.Equal((Example.Under, Example.Mouse), (m.Under, m.Mouse)));
        Assert.Equal($"1 open - {Example.Under}\n  note: the wall flickers, while I brake\n2 open - {Example.Under}\n3 open - {Example.Under}\n  note: note: 3", f.Run("mark").Text.ReplaceLineEndings("\n").Trim());
    }

    static readonly ZMark Example = new(0, "open", new(155.25f, 90.5f, 1.7f), Vector3.Normalize(new(1, .25f, -.05f)), 69.98f, new(1280, 720), new(700, 300), 14.25, new(150, 52, 12.5f), "konbini at 1,2,3, near = nothing");

    [Fact]
    public void The_frames_after_a_mark_say_which_of_them_differ_and_the_list_reads_on_after_their_line()
    {
        // what comes and goes: there in the first two frames, gone in the third, back in the fourth
        Color[] With(bool there) => Enumerable.Range(0, 16 * 16).Select(i => there && i % 16 < 4 ? Color.Red : Color.SkyBlue).ToArray();
        var frames = new[] { With(true), With(true), With(false), With(true) };
        string line = MarkFilm.Text(frames, [2, 2, 1, 2], "board", "out/marks/1_frames.png");
        Assert.Equal("  frames: 4 after the mark, 16 pixels around it. 2 differ from the one before in over 2 % of the pixels: 3 (25 %), 4 (25 %). copies of board in view: 2 in 3, 1 in 1. out/marks/1_frames.png", line);
        Assert.Equal("  frames: 2 after the mark, 16 pixels around it. None differs from the one before in over 2 % of the pixels. out/marks/1_frames.png", MarkFilm.Text(frames[..2], [0, 0], null, "out/marks/1_frames.png"));
        var sheet = MarkFilm.Sheet(frames, 16, 3);
        Assert.Equal((3 * 16 * 2 * 16, Color.Red, Color.SkyBlue, Color.Red, default(Color)), (sheet.Length, sheet[0], sheet[2 * 16], sheet[16 * 3 * 16], sheet[16 * 3 * 16 + 16]));

        using var f = new Folder();
        City.Open();
        Example.Add();
        File.AppendAllText(ZMark.List, line + "\n");
        Assert.Equal(2, Example.Add().Number);
        Assert.Equal(new[] { 1, 2 }, ZMark.Read().Select(m => m.Number));
    }

    /// <summary>Marks 103 and 105 came and went only while the car drove, and every way to look at a mark again stood still.</summary>
    [Fact]
    public void A_mark_is_looked_at_again_from_a_camera_that_drives_along_the_ground()
    {
        var way = Vector3.Normalize(new Vector3(Example.Way.X, Example.Way.Y, 0));
        var at = CityCli.Commands.MarkCommand.Along(Example, p => p.X * .1f, 2, 1, .5f).ToArray();
        Assert.Equal(5, at.Length);
        Assert.True(Vector3.Distance(at[2].Eye, Example.Eye) < 1e-4f && at[2].Car == Example.Car);                  // where it was marked
        Assert.True(Vector3.Distance(at[0].Eye, Example.Eye - way + new Vector3(0, 0, -way.X * .1f)) < 1e-4f);      // a meter back, and as much lower as the ground is there
        Assert.All(at, a => Assert.True(Vector3.Distance(a.Eye - at[0].Eye + new Vector3(0, 0, (at[0].Eye.X - a.Eye.X) * .1f), new Vector3(a.Car.X - at[0].Car.X, a.Car.Y - at[0].Car.Y, 0)) < 1e-4f && a.Car.Z == Example.Car.Z));
        // and a mark says whether what the ray hit was drawn at all
        Assert.Equal("", ZMark.Drawn(null));
        Assert.Equal(", drawn: NOT in this frame, the culling left it out", ZMark.Drawn([]));
        Assert.Equal(", drawn: as gridhotel:3 + lines of gridhotel:3", ZMark.Drawn(["gridhotel:3", "lines of gridhotel:3"]));
    }

    [Fact]
    public void Marks_keep_what_they_saw_and_never_share_a_number()
    {
        using var f = new Folder();
        City.Open();
        Assert.Empty(ZMark.Read());
        Assert.False(File.Exists(ZMark.List));                       // as in a clone: git ignores marks.txt
        Assert.Equal("no marks: press Z in the game to make one", f.Run("mark").Text.Trim());
        Assert.Equal(1, Example.Add().Number);
        // an agent sets the state, and leaves the rest
        f.Write("marks.txt", File.ReadAllText(ZMark.List).Replace("1 open", "1 fixed: two faces in one plane"));
        Assert.Equal(2, (Example with { Shades = new(3584, -2048) }).Add().Number);
        var marks = ZMark.Read();
        Assert.Equal(new System.Numerics.Vector2?[] { null, new(3584, -2048) }, marks.Select(m => m.Shades));          // the first marks didn't say it
        Assert.Equal(new[] { "fixed: two faces in one plane", "open" }, marks.Select(m => m.State));
        Assert.Equal((Example.Size, Example.Mouse, Example.Hour, Example.Car, Example.Under), (marks[1].Size, marks[1].Mouse, marks[1].Hour, marks[1].Car, marks[1].Under));
        var shots = CityCli.Commands.MarkCommand.Shots(marks[1]);
        Assert.Equal(Example.Eye, shots[0].Eye);
        Assert.True(Vector3.Distance(Vector3.Normalize(shots[0].Target - Example.Eye), Example.Way) < 1e-4f);
        Assert.InRange(Vector3.Distance(shots[1].Eye!.Value, Example.Eye), .002f, .004f);
        Assert.Contains("1 fixed: two faces in one plane - konbini", f.Run("mark").Text);
        Assert.Contains("no mark 7", f.Refuses("mark", "7"));
    }

    [Fact]
    public void Marks_say_the_weather_and_which_lightning_glowed()
    {
        using var f = new Folder();
        City.Open();
        var plan = CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt")));
        var (sky, haze, lightning) = (new CloudSkyNow(), new HazeNow(), new Effects.Lightning(Effects.LightningSettings.Parse(File.ReadAllText("lightning.txt"))));
        sky.Begin(new(.43f, 680, new(21.0922f, -8.4369f), .58f), new(1234.5f, 77));
        haze.Set(Haze.At(1.3f));
        haze.Settle((.71f, .6f), plan.Rain);
        void Mark() => (Example with { Weather = MarkWeather.Of(sky, .52f, haze, new(8.36f, 3.34f), lightning) }).Add();
        Mark();
        lightning.Ask(0)!.Put(default, new(0, 0, 700), 0, 911, 7);
        for (int i = 0; i < 6; i++) lightning.Step(0, 0);
        Mark();
        for (int i = 0; i < 240; i++) lightning.Step(0, 0);
        Mark();
        Example.Add();                                                 // as the first ones

        var text = File.ReadAllLines(ZMark.List).Where(l => l.StartsWith("  weather: ")).ToArray();
        Assert.Equal(3, text.Length);
        Assert.Contains(" flash=none last=never ", text[0]);
        Assert.Contains(" flash=0.79,911m,open,button last=0.05 ", text[1]);
        Assert.Matches(" flash=none last=(1.[789]|2)", text[2]);
        var marks = ZMark.Read();
        Assert.Equal(4, marks.Length);
        Assert.Equal(text, marks.Take(3).Select(m => $"  weather: {m.Weather}"));
        Assert.Null(marks[3].Weather);
        var read = marks[1].Weather!;
        Assert.Equal((.43f, .58f, .52f, .71f, .6f, new System.Numerics.Vector2(1234.5f, 77)), (read.Sky.Much, read.Sky.Rain, read.Falls, read.Damp, read.Washed, read.Drifted));
        Assert.Equal(new MarkWeather.Flash(.79f, 911, false, true), read.Flashes.Single());
        // the haze that the rain makes of it, which clouds and land fade into (mark 127)
        Assert.True(read.Shown is { } shown && Math.Abs(shown.Most - haze.Shown.Most) < .001f && Math.Abs(shown.Deep - haze.Shown.Deep) < .1f && shown.Most > read.Haze.Most, text[1]);
    }

    /// <summary>Which kind falls and how hard, in the line of a mark and in a recording. A line from before there was hail reads as rain.</summary>
    [Fact]
    public void Marks_say_whether_it_hails()
    {
        var sky = new CloudSky(.5f, 680, new(11, 4), .8f, true);
        var mark = new MarkWeather(sky, .1f, Haze.Default, .9f, .6f, default, default, [], null, "abc", .7f);
        string line = mark.ToString();
        Assert.Contains(" rain=0.8 kind=hail falls=0.1 hail=0.7 ", line);
        Assert.EndsWith(" rain=0.8 kind=hail", MarkWeather.Text(sky));
        var read = MarkWeather.Parse(line);
        Assert.Equal((true, .8f, .1f, .7f), (read.Sky.Hail, read.Sky.Rain, read.Falls, read.Hail));
        var old = MarkWeather.Parse(line.Replace(" kind=hail", "").Replace(" hail=0.7", ""));
        Assert.Equal((false, .8f, .1f, 0), (old.Sky.Hail, old.Sky.Rain, old.Falls, old.Hail));
    }

    [Fact]
    public void Z_marks_when_it_is_let_go_in_the_window()
    {
        Assert.Equal((true, false), ZMark.Key(down: true, letGo: false, inWindow: true));
        Assert.Equal((false, true), ZMark.Key(down: false, letGo: true, inWindow: true));
        Assert.Equal((false, false), ZMark.Key(down: false, letGo: false, inWindow: true));
        Assert.Equal((true, true), ZMark.Key(down: true, letGo: true, inWindow: true));               // and pressed again in the same frame
        Assert.Equal((false, false), ZMark.Key(down: true, letGo: false, inWindow: false));
        Assert.Equal((false, false), ZMark.Key(down: false, letGo: true, inWindow: false));
    }

    [Fact]
    public void A_ray_finds_the_first_model_that_it_hits()
    {
        using var f = new Folder();
        City.Open();
        var region = City.Build();
        var batches = region.All.SelectMany(l => l.Pieces).Where(p => File.Exists(CityFiles.Model(p.Name))).GroupBy(p => p.Name).Select(g => new Batch(new CelModel(null, CityFiles.Model(g.Key), Folder.Materials),
            g.Select(p => new Vector4((float)p.X, (float)p.Y, (float)p.Z, MathHelper.ToRadians(p.Turn))).ToArray(), true)).ToArray();
        var shot = Spot.Read("Alpha.Side at 40 east", region);
        var eye = shot.Eye!.Value;
        var hit = ZMark.Find(batches, eye, Vector3.Normalize(shot.Target with { Z = 2 } - eye))!;
        Assert.Equal("konbini", hit.Name);
        var there = region.All.SelectMany(l => l.Pieces).Single(p => p.Name == "konbini").ToWorld(Catalog.Footprint("konbini"));
        Assert.InRange(hit.At.X, there.X0 - 1.5, there.X0 + 1.5);                     // its front, not its back
        Assert.Contains("Alpha.Side at 43 east", ZMark.Describe(hit, region));
        Assert.InRange(ZMark.Find(batches, new((float)there.X1 + 5, hit.At.Y, 1), -Vector3.UnitX)!.At.X, there.X1 - 1.5, there.X1 + 1.5);
        Assert.Null(ZMark.Find(batches, eye, Vector3.UnitZ));
        // of two in a row, the closer one, whichever comes first in the list
        foreach (var ahead in new[] { new[] { 20f, 40 }, new[] { 40f, 20 } })
            Assert.Equal(20, ZMark.Find(new[] { new Batch(batches.First(b => b.Model.Name == "konbini").Model, Array.ConvertAll(ahead, x => new Vector4(x, 0, 0, 0)), true) }, new(0, 5, 1), Vector3.UnitX)!.Copy.Place.X);
    }

    [Fact]
    public void Only_pixels_that_change_back_count_as_flicker()
    {
        var size = new Point(100, 100);
        Color[] Frame(byte flicker, byte moving) { var c = new Color[10000]; c[5050] = new(flicker, flicker, flicker); c[5051] = new(moving, moving, moving); return c; }
        var frames = new[] { Frame(0, 0), Frame(200, 80), Frame(0, 160), Frame(0, 240) };
        Assert.Equal(1, CityCli.Commands.MarkCommand.Flickering(frames, size, new(50, 50)).Count);
        Assert.Equal(0, CityCli.Commands.MarkCommand.Flickering(frames, size, new(0, 0)).Count);
    }

    [Fact]
    public void A_mark_can_be_looked_at_again()
    {
        using var f = new Folder();
        City.Open();
        Example.Add();
        var (text, code) = f.Draw("mark", "1");
        Assert.True(code == 0, text);
        Assert.Matches(@"\d+ of \d{4} pixels", text);
        Assert.True(new FileInfo(text.Split('\n')[^1].Trim()).Length > 20000);
    }

    [Fact]
    public void Reflections_have_no_outline_and_everything_else_keeps_its_own()
    {
        int stripes = 0;
        foreach (var path in Directory.GetFiles(Path.Combine(Folder.Real, "Content", "Models", "City"), "*.mesh"))
        {
            var file = new MeshFile(path, Folder.Materials);
            // what Palette draws as a reflection: those on glass, and what is see-through by itself ('blur' in materials.txt, the propeller that turns)
            var glint = Array.ConvertAll(file.Materials, m => m is "glint" or "turning" || m.StartsWith("blur", StringComparison.Ordinal));
            var white = file.Corners.Where((_, i) => glint[file.Of[i]]).Select(c => c.Position).ToHashSet();
            int others = file.Edges.Count(e => !white.Contains(e.A) || !white.Contains(e.B));
            Assert.True(new CelModel(null, path, Folder.Materials).Outlines == others, path);
            stripes += file.Edges.Length - others;
        }
        Assert.True(stripes > 1000, $"{stripes}");
    }

    /// <summary>Two faces of different colors in one plane, with the same lift, flicker wherever they are seen.</summary>
    [Fact]
    public void No_model_has_two_colors_in_one_plane()
    {
        var bad = Directory.GetFiles(Path.Combine(Folder.Real, "Content", "Models", "City"), "*.mesh").AsParallel().Where(p => new CelModel(null, p, Folder.Materials).Overlaps(.0025f)).Select(Path.GetFileNameWithoutExtension).ToArray();
        Assert.True(bad.Length == 0, $"export these again: {string.Join(", ", bad)}");
    }

    /// <summary>Whatever is seen of the plane first, from any side, faces the eye: the game doesn't draw the back of a face, and one sees through it. The two sides of a
    /// twisted blade may cross by less than a centimeter.</summary>
    [Fact]
    public void Nobody_sees_through_the_plane()
    {
        var ways = new[] { new Vector3(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, -1), new(-1, -.5f, .3f) };
        foreach (var name in CityFiles.Plane)
        {
            var model = new CelModel(null, Path.Combine(Folder.Real, "Content", "Models", "City", name + ".mesh"), Folder.Materials);
            var faces = Enumerable.Range(0, model.Triangles).Select(model.Triangle).Select(t => (t.A, U: t.B - t.A, V: t.C - t.A, N: Vector3.Cross(t.B - t.A, t.C - t.A))).ToArray();
            var (middle, size) = ((model.Box.Min + model.Box.Max) / 2, (model.Box.Max - model.Box.Min).Length());
            int hits = 0;
            foreach (var way in ways.Select(Vector3.Normalize))
            {
                var right = Vector3.Normalize(Vector3.Cross(way, MathF.Abs(way.Z) > .9f ? Vector3.UnitX : Vector3.UnitZ));
                var up = Vector3.Cross(right, way);
                for (int i = 0; i < 900; i++)
                {
                    var eye = middle - way * size + right * (((i % 30) + .37f) / 30 - .5f) * size + up * ((i / 30 + .41f) / 30 - .5f) * size;
                    float first = float.MaxValue, front = float.MaxValue;
                    foreach (var f in faces)
                    {
                        float det = Vector3.Dot(way, f.N);
                        if (MathF.Abs(det) < 1e-9f) continue;
                        var from = eye - f.A;
                        var q = Vector3.Cross(from, way);
                        float far = -Vector3.Dot(from, f.N) / det, u = Vector3.Dot(f.V, q) / -det, v = -Vector3.Dot(f.U, q) / -det;
                        if (u < 0 || v < 0 || u + v > 1) continue;
                        first = Math.Min(first, far);
                        if (det < 0) front = Math.Min(front, far);
                    }
                    if (first == float.MaxValue) continue;
                    hits++;
                    Assert.True(front < first + .01f, $"{name}: from {-way} at {eye + way * first} the back of a face");
                }
            }
            Assert.True(hits > 20, $"{name} {hits}");
        }
    }

    static List<Mistake> Look(string plan) { Assert.Empty(PlanCheck.Run(plan, null, out var region)); return CityChecks.Run(region!, City.Car().Values, City.Car().Handling); }

    [Fact]
    public void Check_finds_a_building_that_stands_too_far_from_its_road()
    {
        using var f = new Folder(Folder.Plan.Replace("konbini", "bathhouse"));
        foreach (var file in Directory.GetFiles(Path.Combine(Folder.Real, "buildings"), "bathhouse.*")) f.Write(Path.Combine("buildings", Path.GetFileName(file)), File.ReadAllText(file));
        var text = File.ReadAllText(Path.Combine(f.Root, "buildings", "bathhouse.txt"));
        City.Open();
        Assert.Empty(Look(File.ReadAllText(Path.Combine(f.Root, "city.txt"))));
        f.Write(Path.Combine("buildings", "bathhouse.txt"), System.Text.RegularExpressions.Regex.Replace(text, @"(?m)^front\s+\S+", "front 5"));
        var (says, code) = f.Run("check");
        Assert.Equal(1, code);
        Assert.Contains("city.txt:5: the bathhouse at ", says);
        Assert.Contains("Make 'front' smaller in buildings/bathhouse.txt", says);
    }

    [Fact]
    public void Check_finds_hubs_and_roads_that_no_car_can_reach()
    {
        using var f = new Folder();
        City.Open();
        Assert.Empty(Look(Folder.Plan));
        Assert.Contains(Look(string.Join('\n', Folder.Plan.Split('\n').Where(l => !l.StartsWith("freeway")))), m => m.Line == 6 && m.Message == "no road leads from Alpha to Beta");
        Assert.Contains(Look(Folder.Plan.Replace("road Side street 60,0 -> 60,80", "road Side street 60,0 -> 60,30").Replace("lot on", "# lot on")), m => m.Line == 4 && m.Message.StartsWith("Back in Alpha joins no road"));
    }

    [Fact]
    public void Check_says_from_which_streets_a_landmark_is_seen()
    {
        using var f = new Folder(Folder.Plan.Replace("hub Beta", "landmark shrine on Back at 20 north\nhub Beta"));
        var (says, code) = f.Run("check", "Alpha", "--sees", "shrine");
        Assert.Equal(0, code);
        Assert.StartsWith("Alpha shrine on Back at 20, ", says);
        Assert.Contains("  not ahead on ", says);
        Assert.Contains("--sees needs a hub", f.Refuses("check", "--sees", "shrine"));
    }

    [Fact]
    public void Check_follows_the_lanes_of_traffic()
    {
        using var f = new Folder();
        City.Open();
        PlanCheck.Run(Folder.Plan, null, out var region);
        var (values, handling) = City.Car();
        for (int i = 0; i < 3; i++) region!.Hubs[0].Sections[0].Pieces.Add(new("vending_red", 160 + 2, 50 + 58 + i, 0, 0));
        Assert.Contains(CityChecks.Run(region!, values, handling), m => m.Line == 3 && m.Message.StartsWith("a car on Side hits something at 6") && m.Message.EndsWith("In the way: vending"));
    }

    /// <summary>Something in the way that the plan can't cause by itself.</summary>
    [Fact]
    public void Check_finds_what_blocks_a_street_or_a_freeway()
    {
        using var f = new Folder();
        City.Open();
        PlanCheck.Run(Folder.Plan, null, out var region);
        var (values, handling) = City.Car();
        Assert.Empty(CityChecks.Run(region!, values, handling));
        for (int i = -3; i <= 3; i++) region!.Hubs[0].Sections[0].Pieces.Add(new("vending_red", 160 + i, 50 + 60, 0, 0));
        Assert.Contains(CityChecks.Run(region!, values, handling), m => m.Line == 3 && m.Message.StartsWith("Side in Alpha has no room for a car from 5") && m.Message.EndsWith("in the way: vending"));
        // the town by itself says the same
        Assert.Empty(PlanCheck.Town("Alpha", Folder.Plan, null, out var alone));
        Assert.Empty(CityChecks.Town(alone!, null, []));
        for (int i = -3; i <= 3; i++) alone!.Hubs[0].Sections[0].Pieces.Add(new("vending_red", 160 + i, 50 + 60, 0, 0));
        var (its, all) = (CityChecks.Town(alone!, null, []), CityChecks.Run(region!, values, handling));
        Assert.Contains(its, m => m.Message.StartsWith("Side in Alpha has no room for a car from 5"));
        Assert.Subset(all.ToHashSet(), its.ToHashSet());
        PlanCheck.Run(Folder.Plan, null, out region);
        var (x, y) = region!.Freeways[0].Line.At(300, 6.2);
        region.Land.Sections[0].Pieces.Add(new("vending_red", x, y, 0, 0));
        Assert.Contains(CityChecks.Run(region, values, handling), m => m.Line == 8 && m.Message.StartsWith("a car on Link toward ") && m.Message.Contains("outer lane, hits something at "));
    }

    /// <summary>A tower at the edge of a street, where a car still gets past and no lane leads through it. It had no size, so a car drove into it and nothing said so (mark 96).</summary>
    [Fact]
    public void Check_names_what_stands_on_a_carriageway_beside_the_lanes()
    {
        using var f = new Folder();
        City.Open();
        PlanCheck.Town("Alpha", Folder.Plan, null, out var alone);
        var side = alone!.Plan.Hubs[0].Roads.Single(r => r.Name == "Side");
        var (x, y) = side.At(60, side.Half - .8 + 7.35);
        alone.Hubs[0].Sections[0].Pieces.Add(new("tower_fins_28", x + alone.Plan.Hubs[0].X, y + alone.Plan.Hubs[0].Y, 0, 0));
        var says = CityChecks.Town(alone, null, []).Select(m => m.Message).ToList();
        Assert.Contains(says, m => m.StartsWith("tower on the carriageway of Side at "));
        Assert.DoesNotContain(says, m => m.Contains("no room for a car"));
    }

    [Fact]
    public void Check_says_where_ordered_lots_ended_up_and_what_is_free()
    {
        using var f = new Folder(Folder.Plan.Replace("lot on Side at 40", "lot on Side centered at 40"));
        f.FillModels();
        var all = f.Run("check").Text;
        Assert.Matches(@"line 5: Alpha\.Side east, konbini asked at 40: its lot runs from [\d.]+ to [\d.]+, middle 40\n", all);
        Assert.DoesNotContain("free for", all);
        var one = f.Run("check", "Alpha").Text;
        var lot = System.Text.RegularExpressions.Regex.Match(one, @"from ([\d.]+) to ([\d.]+), middle");
        Assert.Matches($@"\n  Side east: [\d.]+ to {lot.Groups[1].Value} \([^)]+\), {lot.Groups[2].Value} to ", one);
        Assert.DoesNotContain("Gate", one);
        Assert.Contains("Hubs: Alpha, Beta", f.Refuses("check", "Gamma"));
    }

    [Fact]
    public void Fits_names_a_place_for_a_line_before_it_is_written_and_check_accepts_it_there()
    {
        using var f = new Folder();
        // 3 s: it builds the town eleven times, as each answer takes the checks of the whole town
        // the konbini of line 5 stands at 40. Below it the corner is too close for a farm of 22 m, and above it there is room
        var (no, code) = f.Run("check", "Alpha", "--fits", "lot on Side  centered at 40 east = farm");
        Assert.Equal(1, code);
        Assert.True(no.StartsWith("lot on Side centered at 40 east = farm\ndoes not fit at 40:\n  city.txt:5: the farm of line 6 already stands at 40"), no);
        var place = System.Text.RegularExpressions.Regex.Match(no, @"\n  at ([\d.]+), [\d.]+ m away: farm on Side east, its lot runs from ([\d.]+) to ([\d.]+), middle \1\n");
        Assert.True(place.Success, no);
        Assert.Contains("\n  nowhere below, down to the beginning of Side at 0\n", no);
        Assert.Equal(Folder.Plan, File.ReadAllText("city.txt"));

        // there it says so itself, and so does check once the line is written
        string line = $"lot on Side centered at {place.Groups[1].Value} east = farm";
        var (yes, fits) = f.Run("check", "Alpha", "--fits", line);
        Assert.Equal(0, fits);
        Assert.StartsWith($"{line}\nfits: farm on Side east, its lot runs from {place.Groups[2].Value} to {place.Groups[3].Value}", yes);
        f.Write("city.txt", Folder.Plan.Replace("hub Beta", line + "\nhub Beta"));
        Assert.Contains($"line 6: Alpha.Side east, farm asked at {place.Groups[1].Value}: its lot runs from {place.Groups[2].Value} to {place.Groups[3].Value}", f.Run("check", "Alpha", "--town-only").Text);
        Assert.Equal(0, f.Run("check", "Alpha", "--town-only").Code);

        // a landmark, a line in a section, and a line that can't be read
        f.Write("city.txt", Folder.Plan);
        Assert.Matches(@"^landmark shrine on Main at 60 north\ndoes not fit at 60:\n  city.txt:6: the shrine needs the land from 49 to 71 along Main, 25 m deep, and Side runs through it: move one of them\n[^\n]+\n  at [\d.]+, [\d.]+ m away: the shrine stands at [\d.]+ on Main north\n  at ", f.Run("check", "Alpha", "--fits", "landmark shrine on Main at 60 north").Text);
        f.Write("towns/Alpha/west.txt", "road Ura street 0,0 -> 0,80\nlot on Ura at 40 west = ramen");
        Assert.StartsWith("lot on Ura at 40 west = konbini\ndoes not fit at 40:\n  towns/Alpha/west.txt:3: the ramen of line 2 of towns/Alpha/west.txt already stands at 40", f.Run("check", "Alpha/west", "--fits", "lot on Ura at 40 west = konbini").Text);
        Assert.Contains("'konbin' is not one of", f.Run("check", "Alpha", "--fits", "lot on Side at 20 east = konbin").Text);
        Assert.Contains("--fits needs a hub", f.Refuses("check", "--fits", "lot on Side at 20 east = konbini"));
        Assert.Contains("--fits takes a lot or landmark line", f.Refuses("check", "Alpha", "--fits", "road Ura street 0,0 -> 0,80"));
    }

    [Fact]
    public void Check_tells_first_what_it_knows_of_the_town_itself()
    {
        using var f = new Folder();
        f.FillModels();
        (string[] First, string[] Later, string[] Whole) Check()
        {
            var whole = f.Run("check", "Alpha").Text;
            var early = new List<string>();
            Cli.Early = early.Add;
            try { return (f.Run("check", "Alpha").Text is var later ? Assert.Single(early).Split('\n') : [], later.Split('\n'), whole.Split('\n')); }
            finally { Cli.Early = null; }
        }
        var (first, rest, whole) = Check();
        Assert.Matches("^Alpha by itself, after [\\d.]+ s:$", first[0]);
        Assert.Equal("The whole city follows:", first[^1]);
        Assert.Contains(first, l => l.StartsWith("line 5: Alpha.Side east, konbini"));
        Assert.Equal(whole, first[1..^2].Concat(rest));
        var (only, code) = f.Run("check", "Alpha", "--town-only");
        Assert.Equal(0, code);
        Assert.Equal(first[1..^1], only.Split('\n')[..^1]);
        Assert.StartsWith("NOT THE WHOLE CHECK: ", only.Split('\n')[^1]);

        // a mistake stands in both. That of another town only in the second
        f.Write("city.txt", Folder.Plan.Replace("= konbini", "= konbin") + "\nlot on Gate at 40 north = ramn");
        (first, rest, whole) = Check();
        Assert.Equal(whole, rest);
        Assert.Equal("1 mistake", first[^2]);
        Assert.StartsWith("city.txt:5: 'konbin' is not one of", first[1]);
        Assert.Equal("2 mistakes", rest[^1]);
        Assert.Equal(1, f.Run("check", "Alpha", "--town-only").Code);
        Assert.Contains("--town-only needs a hub", f.Refuses("check", "--town-only"));
    }

    [Fact]
    public void A_centered_lot_has_its_middle_at_its_position_and_the_other_way_still_takes_the_lot_that_is_there()
    {
        using var f = new Folder();
        City.Open();
        foreach (int at in new[] { 27, 33, 40, 51 })
        {
            Layout.Section Lot(string how) { Assert.Empty(PlanCheck.Run(Folder.Plan.Replace("Side at 40", $"Side {how}at {at}"), null, out var r)); return r!.Hubs[0].Sections.Single(s => s.Order != null); }
            var lot = Lot("centered ");
            Assert.Equal(at, (lot.Along.From + lot.Along.To) / 2, .11);
            Assert.Equal(50 + at, lot.Pieces.First(p => p.Name == "konbini").Y, .11);
            Assert.InRange(at, Lot("").Along.From, Lot("").Along.To);
        }
        // nothing it can't fit is moved without a word
        var mistake = Assert.Single(PlanCheck.Run(Folder.Plan.Replace("Side at 40", "Side centered at 22"), null, out _));
        Assert.Matches("the closest place for its middle is [\\d.]+", mistake.Message);
        double near = double.Parse(System.Text.RegularExpressions.Regex.Match(mistake.Message, @"middle is ([\d.]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Empty(PlanCheck.Run(Folder.Plan.Replace("Side at 40", FormattableString.Invariant($"Side centered at {near}")), null, out _));
    }

    [Theory]
    [InlineData("wall_mint", 1)]
    [InlineData("wall_mint wall_cream wall_pink", 3)]
    public void Every_color_of_a_type_is_used_and_no_two_neighbors_match(string walls, int count)
    {
        var list = walls.Split(' ');
        var drawn = Enumerable.Range(0, 200).Select(i => new Dice($"lot {i}").Alternate("wall", i, list)).ToArray();
        Assert.Equal(count, drawn.Distinct().Count());
        if (count > 1) Assert.All(drawn.Zip(drawn.Skip(1)), p => Assert.NotEqual(p.First, p.Second));
    }

    const string Bent = "hub Alpha A at 0,0\nroad Main main 0,0 -> 120,0\nhub Beta B at {0}\nroad Gate main 0,0 -> 120,0\nfreeway Link L Alpha.Main east via {1} -> Beta.Gate west";

    [Fact]
    public void A_freeway_that_bends_too_tightly_gets_via_points_that_work()
    {
        foreach (var (hub, via) in new[] { ("900,600", "400,500"), ("900,-400", "300,300") })
        {
            var mistake = Assert.Single(PlanCheck.Run(string.Format(Bent, hub, via), null, out _), m => m.Message.Contains("bends too tightly"));
            var better = System.Text.RegularExpressions.Regex.Match(mistake.Message, @"These work: via ([-\d., ]+?) \(").Groups[1].Value;
            Assert.True(better != "", mistake.Message);
            Assert.Empty(PlanCheck.Run(string.Format(Bent, hub, better), null, out _));
        }
        // 120 m apart and 60 m to the side: too close for a curve, and the sea leaves no room for a loop
        var none = Assert.Single(PlanCheck.Run(string.Format(Bent, "240,60", "180,30") + "\nsea -900,200 -> 1500,1500\nsea -900,-1500 -> 1500,-100", null, out _), m => m.Message.Contains("bends too tightly"));
        Assert.Contains("No via points were found", none.Message);
    }

    [Fact]
    public void Low_ground_that_stops_a_car_is_a_mistake()
    {
        var text = File.ReadAllLines(Path.Combine(Folder.Real, "buildings", "hotspring.txt"));
        string[] Look(IEnumerable<string> lines)
        {
            Catalog.Use(new[] { BuildingType.Parse("hotspring", string.Join('\n', lines)) });
            return LowGround.LooksOpen(new[] { "hotspring" }, n => new CelModel(null, Path.Combine(Folder.Real, "Content", "Models", "City", n + ".mesh"), Folder.Materials)).ToArray();
        }
        Assert.Empty(Look(text));
        Assert.StartsWith("hotspring stops cars on ", Assert.Single(Look(text.Where(l => !l.StartsWith("solid")))));
    }

    [Fact]
    public void The_map_of_a_hub_has_room_for_its_deepest_building()
    {
        using var f = new Folder(Folder.Plan.Replace("konbini", "bathhouse"));
        foreach (var file in Directory.GetFiles(Path.Combine(Folder.Real, "buildings"), "bathhouse.*")) f.Write(Path.Combine("buildings", Path.GetFileName(file)), File.ReadAllText(file));
        City.Open();
        var hub = City.Build().Hubs[0];
        var bath = hub.Pieces.Single(p => p.Name == "bathhouse");
        var land = bath.ToWorld(Catalog.Footprint("bathhouse"));
        Assert.Contains(CityMap.Reach(hub), r => r == land);
    }

    [Fact]
    public void Clocks_on_pictures_show_the_minute()
    {
        Assert.Equal("17:45", Dashboard.Clock(Daylight.Day.Clock("17:45")!.Value));
        Assert.Equal("17:40", Dashboard.Clock(17.75, 10));
        for (int m = 0; m < 1440; m++) Assert.Equal($"{m / 60}:{m % 60:00}", Dashboard.Clock(Daylight.Day.Clock($"{m / 60}:{m % 60:00}")!.Value));
    }

    [Fact]
    public void The_clock_of_the_player_shows_every_fifth_minute()
    {
        foreach (var (now, shown) in new[] { ("14:00", "14:00"), ("14:04", "14:00"), ("14:05", "14:05"), ("14:09", "14:05"), ("14:10", "14:10"), ("23:59", "23:55") })
            Assert.Equal(shown, Dashboard.Clock(Daylight.Day.Clock(now)!.Value, Dashboard.Step));
    }

    // two streets of old town, houses behind, with room for some hundred buildings
    static string Town(string first, string second = "") => $"hub Alpha A at 0,0\nroad Main main 0,0 -> 400,0\nroad Back street 0,60 -> 400,60\narea oldtown -20,-40 -> 420,30{first}\narea houses -20,30 -> 420,100{second}";
    static Dictionary<string, int> Counts(string plan, Func<Piece, bool>? where = null) => RegionBuilder.Build(RegionPlan.Parse(plan)).Hubs[0].Pieces.Where(p => Catalog.IsBuilding(p.Name) && (where?.Invoke(p) ?? true))
        .GroupBy(p => Catalog.Kind(p.Name)).ToDictionary(g => g.Key, g => g.Count());

    [Fact]
    public void An_area_can_say_which_types_stand_there_and_how_often()
    {
        Catalog.Use(new[] { BuildingType.Parse("inn", "width 13\ndepth 9"), BuildingType.Parse("cafe", "width 6\ndepth 6\narea oldtown 2") });
        bool Old(Piece p) => p.Y < 25;
        var usual = Counts(Town(""), Old);
        Assert.False(usual.ContainsKey("inn"));
        Assert.True(usual["cafe"] > 0 && usual["kura"] > 0);
        // machiya has 9 of its own
        var mixed = Counts(Town(" inn=3 kura=0 cafe=0"), Old);
        Assert.Equal(new[] { "inn", "machiya" }, mixed.Keys.Order());
        Assert.InRange(mixed["inn"] / (double)mixed.Values.Sum(), .13, .37);
        Assert.InRange(Counts(Town(" inn=9 kura=0 cafe=0"), Old) is var many ? many["inn"] / (double)many.Values.Sum() : 0, .37, .63);
        // the other area is as it was
        string Houses(string plan) => string.Join('\n', RegionBuilder.Build(RegionPlan.Parse(plan)).Hubs[0].Pieces.Where(p => p.Y > 66 && Catalog.IsBuilding(p.Name)));
        Assert.Equal(Houses(Town("")), Houses(Town(" inn=3 kura=0")));
        Assert.DoesNotContain("apartment", Counts(Town("", " apartment=0")).Keys);
        // a wide type isn't used to fill up short blocks: 1 of 10 stays about that
        Catalog.Use(new[] { BuildingType.Parse("inn", "width 30\ndepth 9") });
        var blocks = Counts("hub Alpha A at 0,0\nroad Main main 0,0 -> 480,0\n" + string.Join("\n", Enumerable.Range(0, 9).Select(i => $"road S{i} street {i * 60},0 -> {i * 60},120")) + "\narea oldtown -20,-40 -> 500,140 inn=1 kura=0");
        Assert.InRange(blocks["inn"] / (double)blocks.Values.Sum(), .03, .12);
        // no lot is left half empty beside a type much wider than the rest
        Catalog.Use(new[] { BuildingType.Parse("hall", "width 45\ndepth 9") });
        var wide = RegionBuilder.Build(RegionPlan.Parse(Town(" hall=1"))).Hubs[0].Sections.Where(s => s.Title.StartsWith("lot "));
        Assert.All(wide, s => Assert.InRange(s.Along.To - s.Along.From - Catalog.Width(s.Pieces.First(p => Catalog.IsBuilding(p.Name)).Name), 0, 6));
    }

    [Theory]
    [InlineData(" inn=2", "'inn' is not one of: zakkyo, ramen,")]
    [InlineData(" kura", "'kura' is not type=number")]
    [InlineData(" kura=-1", "'kura=-1' is not type=number")]
    [InlineData(" kura=1 kura=2", "'kura' is there twice")]
    [InlineData(" kura=0 machiya=0", "this leaves out every type of oldtown: machiya=9 kura=1.2")]
    public void Check_says_what_is_wrong_with_a_mix(string mix, string says)
    {
        Catalog.Use(Array.Empty<BuildingType>());
        PlanCheck.Run(Town(mix), null, out _);
        Assert.Contains(PlanCheck.Run(Town(mix), null, out _), m => m.Line == 4 && m.Message.Contains(says));
    }

    const string Tower = "land 20 24\nwidth 6\ndepth 5\nfront 10\nwall wall_mint\nground pave_sand 2 1 8 6\nput lantern -4 3\nput tree_1_10 5 20 color=blossom\nput railfence 0 23 turn=180";

    [Fact]
    public void A_landmark_of_its_own_stands_on_its_land_on_every_side_of_a_road()
    {
        Catalog.Use(new[] { BuildingType.Parse("tower2", Tower) });
        foreach (var (spot, turn) in new[] { ("Main at 60 north", 0), ("Main at 60 south", 180), ("Side at 60 east", 270), ("Side at 60 west", 90) })
        {
            var mistakes = PlanCheck.Run($"hub Alpha A at 0,0\nroad Main main 0,0 -> 120,0\nroad Side street 0,0 -> 0,120\nlandmark tower2 on {spot}", null, out var region);
            Assert.Empty(mistakes);
            Assert.Empty(CityChecks.Faceless(region!));
            var s = region!.Hubs[0].Sections.Single(s => s.Title == "landmark tower2");
            var tower = s.Pieces.Single(p => p.Name == "tower2");
            Assert.Equal((turn, "wall_mint"), (tower.Turn, tower.Paint[0]));
            // seen from the road: the sand to the right, the lantern to the left, both closer than the tower
            (double X, double Y) Local(double x, double y) => Piece.Rotate(x - tower.X, y - tower.Y, -turn);
            var sand = s.Marks.Single(m => m.Kind == "pave_sand").Area;
            var (sx, sy) = Local((sand.X0 + sand.X1) / 2, (sand.Y0 + sand.Y1) / 2);
            Assert.Equal((5, -6.5), (Math.Round(sx, 3), Math.Round(sy, 3)));
            var (lx, ly) = Local(s.Pieces.Single(p => p.Name == "lantern").X, s.Pieces.Single(p => p.Name == "lantern").Y);
            Assert.Equal((-4, -7), (Math.Round(lx, 3), Math.Round(ly, 3)));
            Assert.Equal("blossom", s.Pieces.Single(p => p.Name == "tree_1_10").Paint[0]);
            // nothing else comes onto its land
            var land = region.Plan.Hubs[0].Landmarks[0] is var m ? m.Road.Band(m.At - 10, m.At + 10, m.Side * (m.Road.Half + m.Road.Walk), m.Side * (m.Road.Half + m.Road.Walk + 24)) : default;
            Assert.DoesNotContain(region.Hubs[0].Sections.Where(o => o != s).SelectMany(o => o.Pieces).Where(p => Catalog.IsBuilding(p.Name)), p => p.ToWorld(Catalog.Footprint(p.Name)).Overlaps(land, .1));
        }
        Assert.Contains(PlanCheck.Run("hub Alpha A at 0,0\nroad Main main 0,0 -> 120,0\nlot on Main at 60 north = tower2", null, out _), m => m.Message.StartsWith("'tower2' is not one of"));
    }

    [Theory]
    [InlineData("land 20 24", "land 5 24", "its land of 5 by 24 m is too small")]
    [InlineData("land 20 24", "", "'put' and 'ground' are for landmarks")]
    [InlineData("front 10", "front 10\nbeside 1", "take out 'area' and 'beside'")]
    [InlineData("lantern -4 3", "lantern -14 3", "the lantern at -14 3 is not on its land, which is -10 to 10 and 0 to 24")]
    [InlineData("8 6", "18 6", "a ground reaches past its land")]
    [InlineData("put lantern", "put statue", "txt:7: 'statue' is not one of: tree_1_7")]
    [InlineData("turn=180", "turn=45", "txt:9: turn is 0, 90, 180 or 270")]
    [InlineData("-4 3", "-4 3 color=red", "txt:7: a lantern has no color")]
    public void A_landmark_file_says_what_is_wrong_with_it(string from, string to, string says) =>
        Assert.Contains(says, Assert.Throws<FormatException>(() => BuildingType.Parse("tower2", Tower.Replace(from, to))).Message);

    /// <summary>Needs Blender and the scripts that build the models.</summary>
    [Fact]
    public void A_landmark_starts_from_a_template_that_works()
    {
        using var f = new Folder(Folder.Plan.Replace("lot on Side at 40 east = konbini", "landmark clock on Side at 40 east"));
        var text = f.Run("new-building", "clock", "--as", "landmark").Text;
        Assert.Contains("landmark clock on <road> at <position>", text);
        Assert.Contains("It has no sign on the map on M: a sign is only where the player can do something. If they can at clock, write a spot in talks/", text);
        var (says, _) = f.Run("check");
        Assert.DoesNotContain("clock", says);                              // no mistake, and its model is there
        Assert.Contains("city.txt has no mistakes", says);
        Assert.Contains("only landmark", f.Refuses("new-building", "gate", "--as", "gate"));
    }

    [Fact]
    public void Show_has_one_type_by_itself_in_every_color_that_the_city_gives_it()
    {
        using var f = new Folder();
        City.Open();
        // what comes up in the streets of the real plan by itself; the second color of an apartment is its balconies'
        Catalog.Use(BuildingType.Load(Path.Combine(Folder.Real, "buildings")));
        var plan = RegionPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "city.txt")), CityFiles.Sections(CityFiles.PlanTexts(Path.Combine(Folder.Real, "city.txt"))));
        plan.Land = CityFiles.Land([("land.txt", File.ReadAllText(Path.Combine(Folder.Real, "land.txt")))]);
        plan.Drawn = Drawn.Parse(File.ReadAllText(Path.Combine(Folder.Real, "drawn.txt")));
        var real = RegionBuilder.Build(plan);
        var towns = CityCli.Commands.ShowCommand.Recolored(plan);
        foreach (var type in Plan.LotTypes.Select(t => t.Name))
        {
            string[] Colors(Region r) => r.Hubs.SelectMany(h => h.Sections).Where(s => s.Order == null && s.Landmark == null || r != real).SelectMany(s => s.Pieces).Where(p => Catalog.IsBuilding(p.Name) && Catalog.Kind(p.Name) == type)
                .SelectMany(p => p.Paint.Take(type == "apartment" ? 1 : 2)).Where(c => c != "").Distinct().ToArray();
            var (alone, looks) = CityCli.Commands.ShowCommand.Alone(type, towns);
            Assert.True(!Colors(real).Except(Colors(alone)).Any(), $"{type}: {string.Join(' ', Colors(real))}, alone: {string.Join(' ', Colors(alone))}");
            Assert.Equal(looks.Length, looks.Distinct().Count());
            // a farm is a lot of several buildings, each of a type of its own
            if (type == "farm") Assert.Equal(["kura", "machiya"], alone.Hubs[0].Pieces.Where(p => Catalog.IsBuilding(p.Name)).Select(p => Catalog.Kind(p.Name)).Order());
            else Assert.All(alone.Hubs[0].Pieces.Where(p => Catalog.IsBuilding(p.Name)), p => Assert.Equal(type, Catalog.Kind(p.Name)));
        }
        var (text, code) = f.Draw("show", "house");
        Assert.True(code == 0, text);
        Assert.True(new FileInfo(text.Split('\n')[^1]).Length > 50000);
        Assert.Equal(Folder.Plan, File.ReadAllText(Path.Combine(f.Root, "city.txt")));
        Assert.Contains("konbini, house", f.Refuses("show", "castle"));
    }

    [Fact]
    public void Compare_lists_what_an_edit_changed_at_spots_that_shot_takes()
    {
        using var f = new Folder();
        f.Write("out/before.txt", Folder.Plan);
        Assert.Equal("no building, road or landmark is different", f.Run("compare", "out/before.txt").Text);

        f.Write("city.txt", Folder.Plan.Replace("= konbini", "= ramen").Replace("road Back street 0,80 -> 120,80", "road Back street 0,80 -> 130,80\nlandmark shrine on Main at 30 south"));
        var lines = f.Run("compare", "out/before.txt").Text.Split('\n');
        Assert.Contains("Alpha.Back: road changed, from street 0,80 -> 120,80 to street 0,80 -> 130,80", lines);
        Assert.Contains(lines, l => l.StartsWith("Alpha.Main at 30 south: shrine"));
        var ramen = Assert.Single(lines, l => l.StartsWith("Alpha.Side") && l.Contains("ramen") && l.Contains("konbini"));
        Assert.Matches(@"^Alpha\.Side at [\d.]+ east: ramen, was konbini$", ramen);
        Assert.Equal("ramen", Named(ramen.Split(':')[0]));
        Assert.DoesNotContain(lines, l => l.StartsWith("Beta") || l.StartsWith("Link"));

        // the whole hub in one line, and one that only stands elsewhere has no changed buildings
        f.Write("city.txt", Folder.Plan.Replace("at 100,50", "at 100,40"));
        Assert.Contains("Alpha: hub moved, from 100,50 to 100,40", f.Run("compare", "out/before.txt").Text);
        Assert.DoesNotContain("Alpha.", f.Run("compare", "out/before.txt").Text);
        f.Write("city.txt", string.Join('\n', Folder.Plan.Split('\n').Take(5)));
        lines = f.Run("compare", "out/before.txt").Text.Split('\n');
        Assert.Single(lines, l => l.StartsWith("Beta: hub removed, with 1 roads"));
        Assert.Single(lines, l => l.StartsWith("Link: freeway removed"));

        // the building that a spot of the list looks at
        static string Named(string spot)
        {
            var region = City.Build();
            var target = Spot.Read(spot, region).Target;
            return Catalog.Kind(region.Hubs[0].Pieces.Where(p => Catalog.IsBuilding(p.Name)).MinBy(p => Math.Abs(p.Y - target.Y) + Math.Abs(p.X - target.X))!.Name);
        }
    }

    [Fact]
    public void Compare_lists_what_an_edit_of_the_land_moved()
    {
        using var f = new Folder();
        var land = River.Replace("\ntown Alpha", "\nlake Ike x 9 -900,600 -800,600 -800,700 -900,700\ntown Alpha");
        f.Write("land.txt", land);
        f.Write("out/land.txt", land);
        string[] Compare(params string[] more) => f.Run(["compare", "city.txt", "--land", "out/land.txt", .. more]).Text.Split('\n');
        Assert.Equal(["no building, road or landmark is different, and no town, river or lake"], Compare());

        // higher ground at one end of the road
        f.Write("land.txt", land.Replace("900,50 32 ", "900,50 26 "));
        var lines = Compare();
        Assert.Contains("Beta: level ground changed, from 32 m high, -80,-80 230,200 slope=170 to 26 m high, -80,-80 230,200 slope=170", lines);
        Assert.Matches(@"^Link: road .*up to 6\.0 m lower at \d+ m, from \d+ to \d+ m", Assert.Single(lines, l => l.StartsWith("Link")));
        Assert.DoesNotContain(lines, l => l.StartsWith("Alpha") || l.StartsWith("Kawa") || l.StartsWith("Ike"));
        Assert.Equal("2 changes. Nothing else changed: no other town, building, road, river or lake", lines[^1]);
        // a part of the city says nothing about the rest but how much changed there
        f.Write("towns/Alpha/west.txt", "road Ura street 0,0 -> 0,80");
        lines = Compare("Alpha/west");
        Assert.DoesNotContain("Nothing else", string.Join(' ', lines));
        Assert.StartsWith("outside of the streets of Alpha/west: 2 changes", lines[^1]);
        File.Delete("towns/Alpha/west.txt");

        // water: its course far from both towns, and a lake
        f.Write("land.txt", land.Replace("-500,-280,14,40", "-500,-380,14,40").Replace("lake Ike x 9 ", "lake Ike x 9.5 "));
        lines = Compare();
        Assert.Matches(@"^Kawa: river moved by up to \d+\.\d m at -\d+,-\d+, from ", Assert.Single(lines, l => l.StartsWith("Kawa")));
        Assert.Contains("Ike: lake 0.5 m higher, at 9.5 m", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("Alpha") || l.StartsWith("Beta"));

        // what is kept is of the land that there is now
        byte[][] Kept() => Directory.GetFiles(Path.Combine(f.Root, "Content", "Land")).Order().Select(File.ReadAllBytes).ToArray();
        var kept = Kept();
        f.Write("out/land.txt", land.Replace("plain 3 30", "plain 4 30"));
        Compare();
        Assert.Equal(kept, Kept());
        Assert.Contains("there is no file", f.Refuses("compare", "city.txt", "--land", "out/nothing.txt"));
        Assert.Contains("--land is an earlier land.txt of the city itself", f.Refuses("compare", "city.txt", "--land", "out/land.txt", "--plan", "city.txt"));
    }

    /// <summary>Alpha with two sections, on the street Side that they share.</summary>
    static Folder InSections()
    {
        var f = new Folder(Folder.Plan.Replace("road Back street 0,80 -> 120,80\n", ""));
        f.Write("towns/Alpha/west.txt", "road Back street 0,80 -> 60,80\nroad Ura street 0,0 -> 0,80\nlot on Back at 30 north = ramen");
        f.Write("towns/Alpha/east.txt", "road Saki street 60,80 -> 120,80\nlot on Saki at 90 north = konbini");
        return f;
    }

    [Fact]
    public void Check_and_compare_look_at_one_section()
    {
        using var f = InSections();
        var all = f.Run("check", "Alpha").Text;
        Assert.Contains("line 3 of towns/Alpha/west.txt: Alpha.Back north, ramen asked at 30", all);
        var west = f.Run("check", "Alpha/west").Text;
        Assert.Contains("Back north", west);
        Assert.DoesNotContain("Saki", west);
        Assert.DoesNotContain("Side east", west);
        Assert.Contains("Alpha has no section 'south'. Its sections: east, west", f.Refuses("check", "Alpha/south"));

        f.Write("out/before/city.txt", File.ReadAllText("city.txt"));
        foreach (var s in new[] { "east", "west" }) f.Write($"out/before/towns/Alpha/{s}.txt", File.ReadAllText($"towns/Alpha/{s}.txt"));
        Assert.Equal("no building, road or landmark is different", f.Run("compare", "out/before").Text);
        f.Write("towns/Alpha/west.txt", File.ReadAllText("towns/Alpha/west.txt").Replace("= ramen", "= konbini"));
        Assert.Matches(@"^Alpha\.Back at [\d.]+ north: konbini, was ramen", f.Run("compare", "out/before", "Alpha/west").Text);
        // and on which streets the others changed
        Assert.Matches(@"^no building, road or landmark is different\noutside of the streets of Alpha/east: \d+ changes?: Alpha\.Back \d+", f.Run("compare", "out/before", "Alpha/east").Text);

        // a street that no area covers gets houses, and both checks say so
        Assert.Matches(@"towns/Alpha/west\.txt:2: Ura has no area at -?\d+ to \d+ west", f.Run("check", "Alpha/west", "--town-only").Text);
        f.Write("towns/Alpha/west.txt", File.ReadAllText("towns/Alpha/west.txt") + "\narea houses -30,-30 -> 59,110 homes=old");
        Assert.DoesNotContain("has no area", f.Run("check", "Alpha/west").Text);

        // each sees its own mistakes, and how many the others have
        f.Write("towns/Alpha/west.txt", "road Back street 0,80 -> 60,80\nlot on Back at 30 north = castle");
        Assert.StartsWith("towns/Alpha/west.txt:2: 'castle' is not one of", f.Run("check", "Alpha/west").Text);
        Assert.Equal("0 mistakes in Alpha/east, 1 outside of it", f.Run("check", "Alpha/east").Text);
    }

    /// <summary>What H and the start of the game do.</summary>
    [Fact]
    public async Task The_game_reads_the_sections_again()
    {
        using var f = InSections();
        City.Open();
        var source = new CitySource(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        Assert.Contains((await source.Ask(0)).Region.Plan.Hubs[0].Roads, r => r.Name == "Ura" && r.Section == "west");
        f.Write("towns/Alpha/west.txt", "road Ura street 0,0 -> 0,60");
        source = new CitySource(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        Assert.Equal(60, (await source.Ask(0)).Region.Plan.Hubs[0].Roads.Find(r => r.Name == "Ura")!.B);
        Assert.Contains(source.Regions[0].Plan.Hubs[0].Roads, r => r.Name == "Ura");
    }

    [Fact]
    public void Another_plan_lies_on_level_land_with_its_own_sections()
    {
        using var f = new Folder();
        f.Write("land.txt", "no land");                          // both would be mistakes, if it read them
        f.Write("drawn.txt", "no streets");
        f.Write("try/city.txt", "hub Magari M at 0,0\nroad Main main 0,0 -> 120,0");
        f.Write("try/towns/Magari/north.txt", "road Kita street 60,0 -> 60,80");
        Assert.StartsWith("try/city.txt has no mistakes", f.Run("check", "--plan", "try/city.txt").Text);
        Assert.Contains("Kita east", f.Run("check", "Magari/north", "--plan", "try/city.txt").Text);
        f.Write("try/towns/Magari/north.txt", "road Kita street 60,0 -> 60,80\nlot on Kita at 40 east = castle");
        Assert.StartsWith("try/towns/Magari/north.txt:2: ", f.Run("check", "--plan", "try/city.txt").Text);
        Assert.Contains("try/towns/Magari/north.txt:2: ", f.Refuses("shot", "Magari from above", "--plan", "try/city.txt"));
        Assert.Contains("there is no file", f.Refuses("map", "--plan", "try/nothing.txt"));
    }

    /// <summary>Two towns at different heights with a road between them, and none of it among the files that are made from the real land.</summary>
    [Fact]
    public void Another_land_is_read_and_nothing_of_it_is_kept()
    {
        using var f = new Folder();
        f.Write("land.txt", "no land");                          // a mistake, if it read this one
        f.Write("try/city.txt", Folder.Plan);
        // Beta lies on its plain here. At 32 m it stands 15 m above it, and check names the bank that the road climbs to it on
        f.Write("try/land.txt", OnHills.Replace("900,50 32", "900,50 17"));
        Assert.Contains("try/city.txt has no mistakes", f.Run("check", "--plan", "try/city.txt", "--land", "try/land.txt").Text);
        Assert.Equal(20, CityFiles.Land(CityFiles.CityTexts())!.Town("Alpha")!.Z);
        Assert.Contains("city.txt has no mistakes", f.Run("check", "--land", "try/land.txt").Text);
        Assert.False(Directory.Exists(Path.Combine(f.Root, "Content", "Land")));
        Assert.Contains("there is no file", f.Refuses("map", "--land", "try/nothing.txt"));
        f.Write("try/high.txt", OnHills);
        Assert.Contains("Link stands on a bank", f.Run("check", "--plan", "try/city.txt", "--land", "try/high.txt").Text);
    }

    /// <summary>The ground is as if the town weren't there, and the water as it is with the town.</summary>
    [Fact]
    public void The_map_shows_the_ground_the_water_and_what_is_made_level()
    {
        using var f = new Folder();
        f.Write("land.txt", River);
        City.Open();
        var region = City.Build();
        byte[][] Kept() => Directory.GetFiles(Path.Combine(f.Root, "Content", "Land")).Order().Select(File.ReadAllBytes).ToArray();
        var kept = Kept();
        var ground = TownGround.Of(region, 0)!;
        Assert.Equal(kept, Kept());                              // nothing of the land without the town
        var bare = new Land(string.Join('\n', River.Split('\n').Where(l => !l.StartsWith("town Alpha"))));
        Assert.Equal(20, region.Plan.Land!.Land.Height(100, 50), .01);
        Assert.Equal(bare.Shaped(100, 50).Z, ground.At(100, 50).Z);
        Assert.NotInRange(ground.At(100, 50).Z, 19.5, 20.5);
        var stream = region.Plan.Land.Land.Streams.Single();
        var (at, level, _) = stream.Points[stream.Points.Length / 2];
        Assert.True(ground.At(at.X, at.Y) is { Wet: true } water && Math.Abs(water.Z - level) < .1);
        var names = ground.Waters(new(-600, -600, 900, 700), (_, _) => true).ToArray();
        Assert.NotEmpty(names);
        Assert.All(names, n => Assert.Matches(@"^Kawa \d+(\.\d)? m$", n.Text));

        var (text, code) = f.Draw("map", "Alpha", "--heights");
        Assert.Equal((Path.Combine(f.Root, "out", "map_Alpha_heights.png"), 0), (text, code));
        var with = File.ReadAllBytes(text);
        f.Write("land.txt", River.Replace("230,200\ntown Beta", "230,200 slope=60\ntown Beta"));
        Assert.NotEqual(with, File.ReadAllBytes(f.Draw("map", "Alpha", "--heights").Text));
    }

    [Fact]
    public void The_map_shows_each_section_in_its_color_with_its_name()
    {
        using var f = InSections();
        byte[] Map() => File.ReadAllBytes(f.Draw("map", "Alpha").Text);
        var before = Map();
        // the same town in the same order each time
        File.Move("towns/Alpha/west.txt", "towns/Alpha/zest.txt");
        var name = Map();
        Assert.NotEqual(before, name);
        f.Write("towns/Alpha/empty.txt", "# takes the second color");
        Assert.NotEqual(name, Map());
    }

    /// <summary>The far land is among the committed files. A plain check left it as it was, and shot --draws made one with the places of the game on it twice, so the next command changed it again.</summary>
    [Fact]
    public void After_a_check_no_other_command_changes_the_files_of_the_land()
    {
        using var f = new Folder();
        f.FillModels();
        f.Write("land.txt", River.Replace("900,50 32", "900,50 17"));
        string[] Kept() => Directory.GetFiles(Path.Combine(f.Root, "Content", "Land")).Order().Select(p => $"{Path.GetFileName(p)} {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(p)))}").ToArray();
        var (text, code) = f.Run("check");
        Assert.True(code == 0, text);
        var kept = Kept();
        Assert.Contains(kept, k => k.StartsWith("whole.bin"));
        foreach (string[] command in new[] { new[] { "shot", "Alpha.Side at 40 east", "--draws" }, ["drive", "Link at 300 toward Beta", "--from", "Link at 250 toward Beta", "--for", "2"], ["check", "Alpha"] })
        {
            f.Draw(command);
            Assert.True(kept.SequenceEqual(Kept()), string.Join(' ', command));
        }
        // nor another land that is made beside this one, as some tests do on the real files
        _ = new Landscape(new Land(River.Replace("plain 3 30", "plain 4 30")));
        Assert.Equal(kept, Kept());
    }

    [Fact]
    public void Compare_takes_pictures_of_both_plans()
    {
        using var f = new Folder();
        f.Write("land.txt", River);
        string[] Kept() => Directory.GetFiles(Path.Combine(f.Root, "Content", "Land")).Order().Select(p => $"{Path.GetFileName(p)} {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(p)))}").ToArray();
        // the other street makes the town another size, and what is kept of the land follows from that
        f.Write("out/before.txt", Folder.Plan.Replace("60,0 -> 60,80", "60,0 -> 60,70").Replace("0,80 -> 120,80", "0,70 -> 120,70"));
        f.Write("city.txt", Folder.Plan.Replace("= konbini", "= ramen"));
        f.Draw("shot", "Alpha.Side at 40 east");
        var kept = Kept();
        var (text, code) = f.Draw("compare", "out/before.txt", "Alpha.Side at 40 east");
        Assert.True(code == 0, text);
        Assert.Contains("ramen, was konbini", text);
        Assert.Contains(kept, k => k.StartsWith("whole.bin"));
        Assert.Equal(kept, Kept());
        File.Delete("land.txt");
        text = f.Draw("compare", "out/before.txt", "Alpha.Side at 40 east").Text;
        // its left half is the earlier plan
        var picture = File.ReadAllBytes(text.Split('\n')[^1]);
        f.Write("out/before.txt", File.ReadAllText("city.txt"));
        Assert.NotEqual(picture, File.ReadAllBytes(f.Draw("compare", "out/before.txt", "Alpha.Side at 40 east").Text.Split('\n')[^1]));
        Assert.Contains("there is no file", f.Refuses("compare", "out/nothing.txt"));
        f.Write("city.txt", Folder.Plan + "\nhub Gamma G at 100,900\nroad Gate main 0,0 -> 120,0");
        Assert.Contains("in out/before.txt, ", f.Refuses("compare", "out/before.txt", "Gamma.Gate at 30 east"));
    }

    [Fact]
    public void The_ring_fills_up_steadily_while_a_played_game_loads()
    {
        using var f = new Folder("hub Alpha A at 100,50\nroad Main main 0,0 -> 120,0\n");
        City.Open();
        Blender.Export(City.ToExport(City.Build()));
        var (text, code) = f.Draw("loading");
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        var shown = lines[0].Split(' ').Select(float.Parse).ToArray();
        Assert.Equal(0, shown[0]);
        Assert.Equal(1, shown[^1]);
        Assert.All(shown.Zip(shown.Skip(1)), s => Assert.InRange(s.Second - s.First, 0, .07f));           // never back, and no jump
        Assert.Equal(lines[1].Split(" of ")[1], lines[1].Split(" of ")[0]);                               // a new part changes CityGame.All too
    }

    [Fact]
    public void A_drive_makes_pictures_and_a_later_one_goes_on_from_its_end()
    {
        using var f = new Folder("hub Alpha A at 100,50\nroad Main main 0,0 -> 120,0\nroad Side street 0,0 -> 0,60\nroad Back street 0,60 -> 120,60\nroad East street 120,0 -> 120,60\n");
        Assert.Contains("there is no place 'Gamma'", f.Refuses("drive", "Gamma"));
        Assert.Contains("write <seconds> [steer", f.Refuses("drive", "--hand", "fast"));
        Assert.Contains("there is no drive 'last'", f.Refuses("drive", "Alpha", "--after", "last"));
        var windy = File.ReadAllText(Path.Combine(f.Root, "clouds.txt"));
        f.Write("clouds.txt", windy.Replace("\nground ", "\nground 0 20-90 # "));       // as in a recording from before there was wind
        var (first, code) = f.Draw("drive", "--hand", "2 speed 20, 1 steer .2 throttle .3", "--from", "Alpha.Main at 20 east", "--every", "1", "--car", "van");
        Assert.True(code == 0 && f.Has("out", "drives", "1", "sheet.png") && f.Has("out", "drives", "1", "0003.0s.png"), first);
        Assert.Equal(3, first.Split('\n').Count(l => l.Contains(".png  0:0")));
        string Recorded(string drive) => File.ReadAllText(Directory.GetFiles(Path.Combine(f.Root, "out", "drives", drive), "*.txt").Single());
        Assert.DoesNotContain(" ! wind blows=", Recorded("1"));
        f.Write("clouds.txt", windy);
        var (second, _) = f.Draw("drive", "Alpha.East at 40", "--after", "last", "--hour", "17:45");
        Assert.Contains("arrived, now at Alpha.East at", second);
        Assert.Contains("this stretch: 0:03 to", second);
        Assert.Matches(@"most draws: [1-9]\d* at 0:\d\d, Alpha\..*\nmost triangles: \d+\.\d M at 0:\d\d, Alpha\.", second);
        Assert.DoesNotContain("OVER THE BUDGET", second);
        Assert.Matches(@"something new came into view at least every \d+ s|nothing new came into view for 20 s or more, (once|\d+ times)", second);
        Assert.Contains("no hits", second);                                  // the van is wide, and cars stand at both curbs of that street
        Assert.Contains("\n361 ! wind blows=", Recorded("2"));               // from its own first step on
        Assert.DoesNotContain("NOT of this drive", first + second);           // the game drives exactly what was driven without it
    }

    [Fact]
    public void Quick_drives_take_several_routes_and_say_which_one_fails()
    {
        // a street that ends too soon to turn around in
        using var f = new Folder(Folder.Plan.Replace("hub Beta", "road Tip street 100,80 -> 100,98\nhub Beta"));
        f.FillModels();
        Assert.Contains("write a town", f.Refuses("drive", "--quick", "Gamma"));
        var (text, code) = f.Draw("drive", "--quick", "Alpha", "Alpha.Tip at 88 north -> Alpha.Main at 60", "--draws", "--kinds", "2");
        Assert.True(code == 1, text);
        const string counted = @"no hits\nmost draws: about [1-9]\d* at .*\nmost triangles: about \d+\.\d M at .*";
        Assert.Matches(@"^in by Link, drive 1: arrived, after \d:\d\d\nthe way: Link \d+ m(, \w+ \d+ m)+\n" + counted + @"\nAlpha\.Tip at 88 north -> Alpha\.Main at 60, drive 2: NOT arrived: no road leads there .*\n" + counted + @"\n.+: (?<all>\d+) draws and .*\n(.*\n)+  \d+ other kinds .*\n(.*\n)+  all rows +\k<all> = .*--kinds all lists every kind$", text);
        // the worst place of all routes, and two kinds of it
        Assert.Equal(2, text.Split('\n').SkipWhile(l => !l.StartsWith("  kind ")).Skip(1).TakeWhile(l => !l.Contains(" other kinds")).Count());
        Assert.Empty(Directory.GetFiles(Path.Combine(f.Root, "out"), "*.png", SearchOption.AllDirectories));
    }

    [Fact]
    public void A_played_session_is_reported_and_drives_again_exactly()
    {
        using var f = new Folder("hub Alpha A at 100,50\nroad Main main 0,0 -> 120,0\n");
        City.Open();
        Blender.Export(City.ToExport(City.Build()));
        Assert.Contains("play the game", f.Refuses("session"));
        var (path, played) = f.Draw("play");
        Assert.True(played == 0, path);
        Assert.Empty(Directory.GetFiles(Path.Combine(f.Root, "out"), "map*.png"));             // they take longer than all the rest of a start
        var (report, code) = f.Run("session");
        Assert.Equal(0, code);
        Assert.StartsWith(path, report);
        Assert.Contains("placed by=start", report);
        Assert.Contains("placed by=map", report);
        Assert.Contains(": H at=", report);
        Assert.Contains("(handling.txt, cars/kei.txt)", report);
        Assert.Contains("ended by leaving", report);
        Assert.Matches(@"driven: cars/kei\.txt from step 1, then cars/van\.txt from step 1\d{3}\n", report);
        Assert.Contains("placed by=car", report);
        Assert.Matches(@"hit car=cars/van\.txt speed=1\.5 .* harmless=yes limit=2", report);
        Assert.Matches(@"hit car=cars/van\.txt speed=9\.0 .* harmless=no limit=2", report);
        var shown = System.Text.RegularExpressions.Regex.Match(report, @"bent car=cars/van\.txt hits=1 after=(\d+) waited=\d+ prepared=\d+ bending=\d+ model=\d+[^\n]*");
        Assert.True(shown.Success, report);
        Assert.Equal(int.Parse(shown.Groups[1].Value) > 100, shown.Value.Contains("LATE"));

        var (replay, same) = f.Run("session", "--replay");
        Assert.Contains("the replay is exact", replay);
        Assert.Equal(0, same);
        Assert.Equal(21, f.Run("session", "--around", "700").Text.Split('\n').Count(l => !l.Contains(" ! slow ")));

        // a recording from before the last two values were written
        var lines = File.ReadAllLines(path);
        f.Write("old.txt", string.Join('\n', lines.Select(l => l.Split(" stands=")[0])) + "\n");
        Assert.Contains("the replay is exact", f.Run("session", "old.txt", "--replay").Text);

        // another input at one step, as if the physics had changed there
        int at = Array.FindIndex(lines, l => l.StartsWith("700 "));
        lines[at] = lines[at].Replace("input=1,0,0", "input=0,0,0");
        f.Write("changed.txt", string.Join('\n', lines) + "\n");
        (replay, same) = f.Run("session", "changed.txt", "--replay");
        Assert.Contains("differs from step 700 on", replay);
        Assert.Equal(1, same);
    }
}
