using Xunit;

namespace CityCli.Tests;

/// <summary>The gas in a played game, with the real key.</summary>
public class FuelGameTests
{
    [Fact]
    public void Each_car_keeps_its_own_gas_and_F_fills_an_empty_tank()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 120,0");
        f.FillModels();
        var told = f.Draw("fuel");
        Assert.True(told.Code == 0, told.Text);
        Assert.Equal("""
            full: 27.0 of 27 l, shows 1.00
            half: 13.5 of 27 l, shows 0.50
            another_car: 90.0 of 90 l, shows 1.00
            back_in_the_first: 13.5 of 27 l, shows 0.50
            low: 2.7 of 27 l, shows 0.10 lamp
            pedal: 0.0 m/s, 0 rpm
            dry: 0.0 of 27 l, shows 0.00 lamp message
            dry_at_night: 0.0 of 27 l, shows 0.00 lamp message
            condition: 100
            F_at_night: 27.0 of 27 l, shows 1.00
            pedal: drives True
            H_with_a_smaller_tank: 10.0 of 10 l, shows 1.00
            recorded: 12
            """, told.Text, ignoreLineEndingDifferences: true);
    }
}
