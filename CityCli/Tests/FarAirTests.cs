using CityCelTest;
using Daylight;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class FarAirTests
{
    /// <summary>The clock runs all the time: no hour may bring another color at once.</summary>
    [Fact]
    public void Its_color_changes_slowly_all_day()
    {
        var day = Day.Parse(File.ReadAllText(Path.Combine(Folder.Real, "daylight.txt")));
        Vector3 At(double hour) { day.Set(hour % 24); return FarAir.Color(day.Look, hour % 24); }
        for (double hour = 0; hour < 24; hour += 1 / 60.0) Assert.True(Vector3.Distance(At(hour), At(hour + 1 / 60.0)) < .04f, $"{hour:F2}");
    }
}

[Collection("pictures")]
public class FarAirPictureTests
{
    [Fact]
    public void Far_things_turn_toward_the_horizon_and_neither_what_is_close_nor_the_lights_of_a_city_change()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("far-air");
        Assert.True(code == 0, text);
        var n = text.Split(' ').Select(int.Parse).ToArray();
        Assert.True(n[0] == 0, text);
        Assert.True(n[1] > 5000 && n[2] == 0, text);
        Assert.True(n[3] > 20 && n[4] * 20 < n[3], text);
    }
}
