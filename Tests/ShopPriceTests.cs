using CityCelTest;
using Xunit;

/// <summary>What the gas station and the repair shop charge.</summary>
public class ShopPriceTests
{
    static readonly string[] Cars = ["cars/kei.txt", "cars/super.txt"];
    static readonly ShopPrices Prices = ShopPrices.Parse("gas 170\nrepair kei 800  # yen\nrepair super 9000\nmod ram_bar 5000");

    [Fact]
    public void A_repair_costs_more_with_more_damage_and_for_a_better_car() =>
        Assert.Equal((0, 8000, 29600, 90000), (Prices.Repair(Cars[0], 0), Prices.Repair(Cars[0], 10), Prices.Repair(Cars[0], 37), Prices.Repair(Cars[1], 10)));

    [Fact]
    public void A_repair_that_somebody_else_pays_costs_nothing_and_a_whole_car_has_none() =>
        Assert.Equal(((0, true), (29600, false), (0, false)), (Prices.Repair(Cars[0], 37, free: true), Prices.Repair(Cars[0], 37, free: false), Prices.Repair(Cars[0], 0, free: true)));

    [Fact]
    public void Gas_fills_the_tank_or_as_much_as_the_money_buys()
    {
        Assert.Equal((10.5, 1785), Prices.Fill(10.5, 5000));
        Assert.Equal((10, 1700), Prices.Fill(30, 1700));
        Assert.Equal((100 / 170.0, 100), Prices.Fill(30, 100));
        Assert.Equal((0, 0), Prices.Fill(0, 1700));
    }

    /// <summary>A price of 0 reads as a full tank in the shop.</summary>
    [Fact]
    public void Without_money_gas_still_has_its_price_unless_the_tank_is_full() =>
        Assert.Equal(((19, 3230), (0, 0)), (Prices.Fill(19, 0), Prices.Fill(0, 0)));

    [Theory]
    [InlineData("gas -5", "line 1: a price")]
    [InlineData("gas 170\nrepair kei", "line 2: write gas")]
    [InlineData("repair kei 800", "no price of gas")]
    [InlineData("gas 170\nmod wings 5", "line 2: ")]
    [InlineData("gas 170", "ram_bar")]
    public void A_mistake_in_the_file_is_named(string text, string says) => Assert.Contains(says, Assert.Throws<FormatException>(() => ShopPrices.Parse(text)).Message);

    [Fact]
    public void The_file_of_the_game_has_a_price_for_every_car()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        Assert.Superset(CityFiles.Cars(root).ToHashSet(), ShopPrices.Parse(File.ReadAllText(Path.Combine(root, "shops.txt"))).Repairs.Keys.ToHashSet());
    }
}
