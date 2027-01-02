using CityCelTest;
using Xunit;

/// <summary>What the gas station and the repair shop charge.</summary>
public class ShopPriceTests
{
    static readonly string[] Cars = ["cars/kei.txt", "cars/super.txt"];
    static readonly ShopPrices Prices = ShopPrices.Parse("delivery 1000 10\ntip 20 2.5 30\ngas 170\ntank 40\nrepair kei 800  # yen\nrepair super 9000\nmod ram_bar 5000");

    [Fact]
    public void A_repair_costs_more_with_more_damage_and_for_a_better_car() =>
        Assert.Equal((0, 8000, 29600, 90000), (Prices.Repair(Cars[0], 0, 0), Prices.Repair(Cars[0], 10, 0), Prices.Repair(Cars[0], 37, 0), Prices.Repair(Cars[1], 10, 0)));

    [Fact]
    public void A_repair_that_somebody_else_pays_costs_nothing_and_a_whole_car_has_none() =>
        Assert.Equal(((0, true), (29600, false), (0, false)), (Prices.Repair(Cars[0], 37, 0, free: true), Prices.Repair(Cars[0], 37, 0, free: false), Prices.Repair(Cars[0], 0, 0, free: true)));

    [Fact]
    public void Gas_fills_the_tank_or_as_much_as_the_money_buys()
    {
        Assert.Equal((10.5, 1785), Prices.Fill(10.5, 5000, 0));
        Assert.Equal((10, 1700), Prices.Fill(30, 1700, 0));
        Assert.Equal((100 / 170.0, 100), Prices.Fill(30, 100, 0));
        Assert.Equal((0, 0), Prices.Fill(0, 1700, 0));
    }

    /// <summary>A price of 0 reads as a full tank in the shop.</summary>
    [Fact]
    public void Without_money_gas_still_has_its_price_unless_the_tank_is_full() =>
        Assert.Equal(((19, 3230), (0, 0)), (Prices.Fill(19, 0, 0), Prices.Fill(0, 0, 0)));

    /// <summary>3 % less for each of the first 5 tanks bought there, 1 % for each after those, and a part of a tank counts as that part.</summary>
    [Theory]
    [InlineData(0, 1000, 0), InlineData(1 / 3.0, 990, 1), InlineData(1, 970, 3), InlineData(5, 859, 14), InlineData(10, 817, 18), InlineData(30, 668, 33), InlineData(100, 331, 67)]
    public void Gas_costs_less_at_a_station_with_every_tank_bought_there(double tanks, long yen, int off)
    {
        var prices = ShopPrices.Parse("delivery 1000 10\ntip 20 2.5 30\ngas 1000\ntank 40\nmod ram_bar 5000");
        Assert.Equal((yen, off), (prices.GasAt(tanks * 40), prices.GasOff(tanks * 40)));
    }

    /// <summary>The same numbers as for gas: a full repair, 100 percent of damage, counts as a tank does, and a part of one as that part.</summary>
    [Theory]
    [InlineData(0, 1000, 0), InlineData(1 / 3.0, 990, 1), InlineData(1, 970, 3), InlineData(5, 859, 14), InlineData(10, 817, 18), InlineData(30, 668, 33), InlineData(100, 331, 67)]
    public void A_repair_costs_less_at_a_shop_with_every_full_repair_there_as_gas_does_with_every_tank(double repairs, long yen, int off)
    {
        var prices = ShopPrices.Parse("delivery 1000 10\ntip 20 2.5 30\ngas 1000\ntank 40\nrepair kei 1000\nmod ram_bar 5000");
        Assert.Equal((yen, off), (prices.RepairAt(Cars[0], repairs * 100), prices.RepairOff(repairs * 100)));
        Assert.Equal((prices.GasAt(repairs * 40), prices.GasOff(repairs * 40)), (prices.RepairAt(Cars[0], repairs * 100), prices.RepairOff(repairs * 100)));
    }

    /// <summary>50 percent of damage are half a repair, whatever the car is, and the repair that reaches it still costs what a percent did before.</summary>
    [Fact]
    public void A_repair_costs_what_a_percent_does_at_its_start_and_each_shop_counts_for_itself()
    {
        var repaired = new Bought("repair");
        Assert.Equal(40000, Prices.Repair(Cars[0], 50, repaired.At("here")));
        repaired.Buy("here", 50);
        // half a repair: 800 x 0.97^0.5 = 787.9, in whole yen 788, and the super's 9000 come to 8864
        Assert.Equal((39400, 40000, 443200, (39400, false), 2), (Prices.Repair(Cars[0], 50, repaired.At("here")), Prices.Repair(Cars[0], 50, repaired.At("there")), Prices.Repair(Cars[1], 50, repaired.At("here")),
            Prices.Repair(Cars[0], 50, repaired.At("here"), free: false), Prices.RepairOff(repaired.At("here"))));
        repaired.Buy("there", 5);
        Assert.Equal((50, 5), (repaired.At("here"), repaired.At("there")));
    }

    [Fact]
    public void What_was_repaired_at_each_shop_is_there_the_next_time_beside_the_gas()
    {
        string folder = Directory.CreateTempSubdirectory("repair").FullName, file = Path.Combine(folder, "settings.txt");
        try
        {
            var repaired = new Bought("repair", file);
            repaired.Buy("repair_shop", 38);
            repaired.Buy("repair_shop_watase", 100);
            repaired.Buy("repair_shop", 12.5);
            new Bought("gas", file).Buy("repair_shop", 7);                  // its own line, even for a spot of the same name
            var again = new Bought("repair", file);
            Assert.Equal((50.5, 100, 0, 7), (again.At("repair_shop"), again.At("repair_shop_watase"), again.At("other"), new Bought("gas", file).At("repair_shop")));
            // Story Mode has its own, as it has its own money
            Assert.Equal(0, new Bought("repair", file, "story_").At("repair_shop"));
            new Bought("repair", file, "story_").Buy("repair_shop", 3);
            Assert.Equal((3, 50.5), (new Bought("repair", file, "story_").At("repair_shop"), new Bought("repair", file).At("repair_shop")));
        }
        finally { Directory.Delete(folder, true); }
    }

    /// <summary>20 liters are half a tank, whatever the car holds, and the fill that reaches it still costs what a liter did before.</summary>
    [Fact]
    public void A_fill_costs_what_a_liter_does_at_its_start_and_each_station_counts_for_itself()
    {
        var bought = new Bought("gas");
        Assert.Equal((20, 3400), Prices.Fill(20, 5000, bought.At("here")));
        bought.Buy("here", 20);
        // half a tank: 170 x 0.97^0.5 = 167.4, in whole yen 167
        Assert.Equal(((20, 3340), (20, 3400), (167L, 2)), (Prices.Fill(20, 5000, bought.At("here")), Prices.Fill(20, 5000, bought.At("there")), (Prices.GasAt(20), Prices.GasOff(20))));
        bought.Buy("there", 5);
        Assert.Equal((20, 5), (bought.At("here"), bought.At("there")));
        // with too little money: as many liters as it buys at the lower price
        Assert.Equal((100 / 167.0, 100), Prices.Fill(20, 100, bought.At("here")));
    }

    [Fact]
    public void What_was_bought_at_each_station_is_there_the_next_time()
    {
        string folder = Directory.CreateTempSubdirectory("gas").FullName, file = Path.Combine(folder, "settings.txt");
        try
        {
            var bought = new Bought("gas", file);
            bought.Buy("gas_station", 19.25);
            bought.Buy("gas_station_watase", 40);
            bought.Buy("gas_station", 1 / 3.0);
            var again = new Bought("gas", file);
            Assert.Equal((19.25 + 1 / 3.0, 40, 0), (again.At("gas_station"), again.At("gas_station_watase"), again.At("other")));
            // Story Mode has its own, as it has its own money
            Assert.Equal(0, new Bought("gas", file, "story_").At("gas_station"));
            new Bought("gas", file, "story_").Buy("gas_station", 7);
            Assert.Equal((7, 19.25 + 1 / 3.0), (new Bought("gas", file, "story_").At("gas_station"), new Bought("gas", file).At("gas_station")));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Theory]
    [InlineData("gas -5", "line 1: a price")]
    [InlineData("gas 170\nrepair kei", "line 2: write gas")]
    [InlineData("repair kei 800", "no price of gas")]
    [InlineData("gas 170\nmod wings 5", "line 2: ")]
    [InlineData("gas 170\ntank 40", "ram_bar")]
    [InlineData("gas 170\nmod ram_bar 5", "no liters of a tank")]
    [InlineData("gas 170\ntank 0", "line 2: a tank")]
    [InlineData("gas 170\ntank 40\nmod ram_bar 5", "no pay of a delivery")]
    [InlineData("delivery 1000 ten", "line 1: what a further minute adds")]
    public void A_mistake_in_the_file_is_named(string text, string says) => Assert.Contains(says, Assert.Throws<FormatException>(() => ShopPrices.Parse(text)).Message);

    [Fact]
    public void The_file_of_the_game_has_a_price_for_every_car()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        Assert.Superset(CityFiles.Cars(root).ToHashSet(), ShopPrices.Parse(File.ReadAllText(Path.Combine(root, "shops.txt"))).Repairs.Keys.ToHashSet());
    }
}
