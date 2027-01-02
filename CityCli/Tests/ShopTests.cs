using Xunit;

namespace CityCli.Tests;

/// <summary>The gas station and the repair shop in the game, and the paint shop with a damaged car, with the real keys.</summary>
public class ShopTests
{
    /// <summary>
    /// The user: "I should be able to press Z and take screenshots and mark up UI, including when in shops like repair or gas." Z is read before any window takes the keys:
    /// the mark names what was open, and its picture is the window with it. While a box has the keys, z is a letter, and it is one thing or the other:
    /// the run sends the letter with every press of the key, as the window does.
    /// </summary>
    [Fact]
    public void Z_marks_in_a_shop_in_the_window_of_Esc_and_on_the_map_and_is_a_letter_in_a_box()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")]);
        f.Write("talks/shops.txt", "spot shop\nplace Alpha.Side at 25\nradius 5\naction Go in\nname Yuki's\nopens repair_shop");
        var told = f.Draw("mark-panel", Environment.GetEnvironmentVariable("MARK_PANEL_PICTURES") ?? "");
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Where(l => !l.StartsWith("recorded: ")).Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        // where no street is drawn, the mark is under nothing but the panel. Its picture is the window of the frame before, and the words about the mark are not in it
        void Marked(string step, string says, int most)
        {
            Assert.StartsWith(says + ", picture as the window before in ", said[step]);
            var shares = System.Text.RegularExpressions.Regex.Matches(said[step].Split("picture ")[1], @"\d+").Select(m => int.Parse(m.Value)).ToArray();
            Assert.True(shares[0] >= 97 && shares[1] <= most, said[step]);
        }
        Assert.Equal("open", said["shop"]);
        Marked("repair", "mark 1, panel repair_shop, over Main_Root/ContainerRuntime'Yuki's', under the panel repair_shop", 5);
        Assert.Equal("the shop is open", said["after it"]);
        Assert.Equal("typed 'z', 0 marks, Enter: OK     Esc: cancel", said["z in the box of the note"]);
        Assert.Equal(("it is closed, the shop is open", "it is closed"), (said["Esc in the box"], said["Esc in the shop"]));
        Marked("pause", "mark 2, panel pause_Main, over ContainerRuntime'Resume', under pole_a", 80);
        Marked("map", "mark 3, panel map, over nothing, under the panel map", 5);
        // the user: "Why is my name "Victorzz"?" The box of the name kept the keys after its question was answered, where nothing of it is on the screen, and every Z made a mark and was a letter of the name too
        Assert.Equal("Victorz, 0 marks, the keys has name", said["z in the box of the name"]);
        Assert.Equal("Victor, answered, it is closed, the keys has no box", said["Enter in it"]);
        Assert.Equal("Victor, 1 marks, box none", said["z on the street after it"]);
        Assert.Equal("Victor, 3 marks, panel pause_Main, the keys has no box", said["z twice in the window of Esc after it"]);
        Assert.Equal(["box focus box=name page=Named shown=1 on=1", "box text box=name page=Named shown=1 focused=1 letters=7 old=Victor new=Victorz", "box text box=name page=Named shown=1 focused=1 letters=6 old=Victorz new=Victor", "box focus box=name page=Named shown=1 on=0"],
            told.Text.Split('\n').Where(l => l.StartsWith("recorded: ")).Select(l => l["recorded: ".Length..]));
    }

    [Fact]
    public void Gas_and_a_repair_are_paid_for_and_a_damaged_car_is_not_painted()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")]);
        f.Write("talks/shops.txt", string.Join("\n", new[] { ("paint_shop", 40), ("repair_shop", 25), ("gas_station", 10) }.Select((s, i) => $"spot shop{i}\nplace Alpha.Side at {s.Item2}\nradius 5\naction Go in\nname Yuki's\nopens {s.Item1}")));
        var told = f.Draw("shops");
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        void Has(string step, params string[] parts) => Assert.All(parts, p => Assert.True(said[step].Contains(p), $"{step} without '{p}': {said[step]}"));

        // 19 liters for 111 yen each, and what the engine used on the way. A new customer sees the price and nothing beside it
        Has("gas", "Gas 8.0 of 27 L", "Fill the tank ¥2,110", "Money after ¥999,99", "Enter Buy", "bar +19.0 L; Per liter ¥111;", "money 999999999");
        Has("gas_bought", "The tank is full", "Enter nothing", "bar ; ;", "money 999997889", "gas 27.0");
        string money = said["gas_bought"].Split("money ")[1].Split(',')[0];
        Has("gas_again", $"money {money},");
        Has("gas_left", "outside", $"money {money},");

        // the station has sold 19 of the 40 liters of a tank by now, so a liter is 1 % off, and the same 19 liters cost less.
        // Without money: the price and why not, as in the repair shop, and Enter does nothing
        foreach (string step in new[] { "gas_none", "gas_none_paid" }) Has(step, "Fill the tank ¥2,071", "You don't have enough money", "Enter nothing", "bar +19.0 L; Per liter 1 % off ¥111 ¥109;", "money 0,", "gas 8.0");
        Has("repair_none", "Repair everything ¥1,330", "You don't have enough money", "Enter nothing", "bar +38 %; ;", "money 0,");
        // a part for what there is, and then the price of the rest
        Has("gas_drop", "Fill 0.9 L ¥100", "Not enough for a full tank ¥0", "Enter Buy", "bar +0.9 L;");
        Has("gas_drop_paid", "Fill the tank ¥1,972", "You don't have enough money", "Enter nothing", "money 0,", "gas 8.9");
        Has("gas_part", "Fill 15.6 L ¥1,700", "Not enough for a full tank ¥0", "Enter Buy");
        Has("gas_part_paid", "Fill the tank ¥368", "You don't have enough money", "Enter nothing", "money 0,", "gas 23.6");
        Has("gas_all", "Fill the tank ¥2,052", "Money after ¥2,948", "Enter Buy");
        Has("gas_all_paid", "The tank is full", "Enter nothing", "gas 27.0");
        foreach (string step in new[] { "gas_full", "gas_full_paid" }) Has(step, "The tank is full", "Enter nothing", "bar ; ;", "money 0,");
        // after 10 tanks: 3 % less for each of the first 5 and 1 % for each of the next 5
        Has("gas_regular", "Fill the tank ¥1,729", "Money after ¥3,271", "bar +19.0 L; Per liter 18 % off ¥111 ¥91; usual red, 0 over it;");
        Has("gas_regular_paid", "The tank is full", "money 3271,", "gas 27.0");
        // the bar is one shape: the white part and the part that paying adds meet in a straight edge, 2 apart, and only the ends of the bar are round.
        // With 2 %, half and 98 % of the tank missing, with a full tank, and with a fill that ends in the middle of the bar
        Has("gas_bar_2", "bar +0.5 L;", "shape of 418: white 0-410 round 3|0 part 412-418 round 0|3");
        Has("gas_bar_50", "bar +13.5 L;", "shape of 418: white 0-209 round 3|0 part 211-418 round 0|3");
        Has("gas_bar_98", "bar +26.5 L;", "shape of 418: white 0-8 round 3|0 part 10-418 round 0|3");
        Assert.EndsWith("shape of 418: white 0-418 round 3|3", said["gas_regular_paid"].Split("; at ")[0]);
        // the window is as high as its lines: 26 less without the price of one, as in the repair shop, and 26 less again without the money after, as with a full tank
        Has("gas_regular", "; high 284;");
        Has("gas_none", "; high 284;");
        Has("gas_regular_paid", "; high 232;");
        Assert.Matches(@"shape of 418: white 0-124 round 3\|0 part 126-\d+ round 0\|0;", said["gas_drop"]);
        // no shape on the screen has a seam on a seam of the shape under it, which shows as dashes on DirectX (issue 122): the white part and the line around
        // the hatched part lie 4 inside a backing with corner 8, so their corners are not 4
        Assert.All(said, step => Assert.True(step.Value.EndsWith(", seams none"), $"{step.Key}: {step.Value}"));

        Has("repair_whole", "Damage 0 %", "Nothing to repair", "Enter nothing", "; high 232;");
        Has("repair_whole_paid", $"money {money},");
        // 35 yen for a percent. A new customer sees the price and nothing beside it, and the bar says what the repair gives back
        Has("repair", "Damage 38 %", "Repair everything ¥1,330", "Money after", "Enter Repair", "bar +38 %; ; high 258;", "shape of 418: white 0-259 round 3|0 part 261-418 round 0|3");
        // the total and nothing about how it is worked out
        Assert.All(said.Values, line => Assert.DoesNotContain("A percent", line));
        // too damaged to be painted, and nothing is paid
        Has("paint_refused", ">[Milk tea ¥5,000]", "Damage 38 %, limit 20 %", "Enter nothing");
        Has("paint_refused_again", "Milk tea ¥5,000", $"money {money},", "damage 38");
        string left = (long.Parse(money) - 1330).ToString();
        Has("repaired", "Nothing to repair", $"money {left},", "damage 0");
        Has("repair_left", "outside", "damage 0");
        Has("painted", ">[Milk tea Owned]", $"money {long.Parse(left) - 5000},");
        // the paint shop's plate still shows the money with the 5,000 that were just paid
        Assert.StartsWith(long.Parse(left).ToString("¥#,0", System.Globalization.CultureInfo.InvariantCulture) + ";", said["painted"]);
        // after 3 full repairs at this shop: 3 % less for each, so a percent costs 32 of its 35 yen. The percent off and the usual total stand before the total
        Has("repair_regular", "Damage 38 %", "Repair everything 9 % off ¥1,330 ¥1,216;", "Money after", "bar +38 %; ; usual red, 0 over it;");
        Has("repair_regular_paid", "Nothing to repair", $"money {long.Parse(left) - 5000 - 1216},", "damage 0");
    }

    /// <summary>The shops of Watase, where Story Mode begins, as talks/places.txt has them: their spots with all their lines, moved to a made-up town. Each shows its hint in its circle, and Enter opens its window.</summary>
    [Fact]
    public void The_spots_of_the_shops_of_Watase_open_their_windows_with_Enter()
    {
        var spots = File.ReadAllText(Path.Combine(CityCelTest.CityFiles.Root, "talks", "places.txt")).ReplaceLineEndings("\n").Split("\n\n");
        string Moved(string name, int at) => System.Text.RegularExpressions.Regex.Replace(spots.Single(b => b.Contains($"\nspot {name}\n")), @"(?m)^  place .+$", $"  place Alpha.Side at {at}");
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("freeway")]);
        f.Write("talks/shops.txt", string.Join("\n\n", Moved("paint_shop_watase", 40), Moved("repair_shop_watase", 25), Moved("gas_station_watase", 10)));
        var told = f.Draw("shops");
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        Assert.Contains("[Enter] Buy gas", said["gas_circle"]);
        Assert.Contains("Fill the tank", said["gas"]);
        Assert.Contains("[Enter] Repair", said["repair_circle"]);
        Assert.Contains("Nothing to repair", said["repair_whole"]);
        Assert.Contains("[Enter] Paint", said["paint_circle"]);
        Assert.Contains(">[Milk tea ¥5,000]", said["paint_refused"]);
    }

    /// <summary>The row "repair" of a quest, as the mechanic in Watase who repairs for free once.</summary>
    [Fact]
    public void A_quest_opens_the_repair_shop_where_one_repair_is_free()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")] + "place garage on Side at 25 west\n");
        f.Write("talks/shops.txt", "spot shop\nplace Alpha.Side at 25\nradius 5\naction Repair\nname Yuki's\nopens repair_shop");
        f.Write("quests/mend.csv", "point,place,action,who,details\nshop,garage,start,,Mend\n,,car,,\n,,say,Mechanic,This one is on me.\n,,repair,,free\n,,say,Mechanic,Drive safely.\n,,end,,\n");
        var told = f.Draw("quest-repair", "mend");
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        void Has(string step, params string[] parts) => Assert.All(parts, p => Assert.True(said[step].Contains(p), $"{step} without '{p}': {said[step]}"));
        long Money(string step) => long.Parse(said[step].Split("money ")[1].Split(',')[0]);

        // the screen says that it costs nothing, and nothing is taken
        Has("in the quest", "Damage 38 %", "Repair everything Free", "Enter Repair", "row 3");
        Assert.DoesNotContain("Money after", said["in the quest"]);
        Has("repaired", "Nothing to repair", $"money {Money("in the quest")},", "damage 0", "row 3");
        // once: the next one in the same visit has its price
        Has("repaired again", "Nothing to repair", "damage 0");
        Assert.True(Money("repaired again") < Money("repaired"), said["repaired again"]);
        // Esc is for the shop, and the quest goes on
        Has("the shop is left", "outside", "Drive safely.", "row 4");
        // a quest that is left closes the shop, and the shop's own spot charges
        Has("in the quest again", "Repair everything Free");
        Has("the quest is left", "outside", "damage 38", "no quest");
        // the shop has repaired 38 % twice by now, once for free: both count, so a percent costs 34 of its 35 yen
        Has("the spot's shop", "Damage 38 %", "Repair everything 2 % off ¥1,330 ¥1,292;", "Money after");
        Assert.All(said.Values, line => Assert.DoesNotContain("This repair is free", line));

        // the sheet of the quest shows the shop and goes on
        var sheet = f.Draw("talk", "mend", "--dir", Path.Combine(f.Root, "out", "mend"));
        Assert.True(sheet.Code == 0, sheet.Text);
        Assert.Matches(@"shop, row 5: the repair shop: .*\n.*shop, row 6: Mechanic: Drive safely\.", sheet.Text);

        // with a damaged car it presses Enter as the player does, and shows the shop again with the car repaired
        f.Write("quests/wreck.csv", "point,place,action,who,details\nshop,garage,start,,Wreck\n,,open,,damage over 20\n,,repair,,free\n,,say,Mechanic,As good as new.\n,,end,,\n");
        sheet = f.Draw("talk", "wreck", "--dir", Path.Combine(f.Root, "out", "wreck"));
        Assert.True(sheet.Code == 0 && System.Text.RegularExpressions.Regex.IsMatch(sheet.Text, @"shop, row 4: the repair shop: .*Repair everything Free.*\n.*shop, row 4: the repair shop, after Enter: .*Damage 0 %; Nothing to repair.*\n.*shop, row 5: Mechanic: As good as new\."), sheet.Text);
    }

    [Fact]
    public void A_quest_can_only_give_a_repair_away()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")] + "place garage on Side at 25 west\n");
        f.Write("quests/mend.csv", "point,place,action,who,details\nshop,garage,start,,Mend\n,,repair,,cheap\n,,end,,\n");
        var told = f.Run("talk");
        Assert.Equal(1, told.Code);
        Assert.Contains("quests/mend.csv, row 3: 'cheap' is no repair: write free", told.Text);
    }
}
