using System.Numerics;
using CityCelTest;
using Effects;
using Xunit;

namespace CityCli.Tests;

public class LightningPlaceTests
{
    static readonly LightningSettings Settings = LightningSettings.Parse(File.ReadAllText(Path.Combine(Folder.Real, "lightning.txt")));
    static readonly CloudPlan Plan = CloudPlan.Parse(File.ReadAllText(Path.Combine(Folder.Real, "clouds.txt")));

    /// <summary>With the clouds of a storm and with none, seen from the car and by a camera that flies close to it. That of the button is ahead.</summary>
    [Theory, InlineData(1), InlineData(0)]
    public void It_comes_from_the_height_of_the_clouds_and_never_hits_close_to_the_car(float cloudy)
    {
        var sky = Plan.Sky with { Much = cloudy };
        var field = new CloudField(Plan).Clouds;
        Vector2 car = new(-4566, -1276);
        for (int i = 0; i < 300; i++)
        {
            var eye = i % 2 == 0 ? car : car + new Vector2(700, 300);
            var all = new Lightning(Settings, i);
            Strike? s = all.Ask(0);
            if (i % 3 > 0) while ((s = all.Step(1, 1)) == null) { }
            Bolts.Put(s!, Settings, field, sky, new(i * 50, 0), null, null, eye, 1, car);
            Assert.True(Vector2.Distance(s!.Where, car) > Settings.Near - 1 || s.Inside, $"{Vector2.Distance(s.Where, car)} m from the car");
            Assert.InRange(s.Meters, Settings.Near - 1, Settings.Far + 2200);
            Assert.InRange(s.Heart.Z, sky.Foot - 10, sky.Foot + 800);
            if (s.Bolt.Length > 0) Assert.InRange(s.Bolt[0].Points[^1].Z, -10, 0);
            if (s.Asked && eye == car && s.Where - eye is var to) Assert.InRange(MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - 1, MathF.Tau), -.6f, .7f);
        }
    }
}

[Collection("pictures")]
public class LightningKeyTests
{
    /// <summary>K opens the panel, and a click on Lightning makes one strike ahead at once and changes nothing else. Hammered for 4 seconds, it never flashes more than 3 times in one.</summary>
    [Fact]
    public void The_key_K_leads_to_the_button_of_the_lightning()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("lightning-key");
        Assert.True(code == 0, text);
        var said = text.Split('\n').Select(l => l.Trim().Split(": ", 2)).ToDictionary(l => l[0], l => l[1]);
        static double Number(string s) => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal("True 0", said["open"]);
        Assert.True(said["click"].Split(' ') is ["1", "True", var meters, "True"] && Number(meters) is > 390 and < 2500, said["click"]);
        // a mark in its light says so, and the recording has it and what the slider was moved to
        Assert.Matches(@"^cloudy=0\.6 .* flash=[\d.]+,\d+m,open,button last=0", said["marked"]);
        Assert.Matches(@"^sky cloudy=0 .*; haze most=.*; sky cloudy=0\.6 .*; strike by=button in=open meters=\d+ ", said["recorded"]);
        Assert.Equal(said["marked"].Split(" drifted=")[0], said["again"].Split(" drifted=")[0]);
        // it hails a little, up to the .5 that it was set to, which slow frames reach before the mark: both say so, and a mark has as much of it again
        Assert.Matches(@" kind=hail falls=0 hail=0\.([0-4]\d*|5) ", said["marked"]);
        Assert.Matches(@", surfaces: \w+ of .+ \+0 mm lift \d+ mm", said["under"]);                // read back from the graphics card
        Assert.Contains(" kind=hail", said["recorded"]);
        var flashes = Array.ConvertAll(said["hammered"].Split(' '), Number);
        Assert.True(flashes.Length > 6, said["hammered"]);
        Assert.All(flashes.Zip(flashes.Skip(3)), p => Assert.True(p.Second - p.First > 1, said["hammered"]));
    }
}
