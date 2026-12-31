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
            Strike? s = all.Ask();
            if (i % 3 > 0) while ((s = all.Step(1)) == null) { }
            Bolts.Put(s!, Settings, field, sky, new(i * 50, 0), null, null, eye, 1, car);
            Assert.True(Vector2.Distance(s!.Where, car) > Settings.Near - 1 || s.Inside, $"{Vector2.Distance(s.Where, car)} m from the car");
            Assert.InRange(s.Meters, Settings.Near - 1, Settings.Far + 2200);
            Assert.InRange(s.Heart.Z, sky.Foot - 10, sky.Foot + 800);
            if (s.Bolt.Length > 0) Assert.InRange(s.Bolt[0].Points[^1].Z, -10, 0);
            if (s.Asked && eye == car && s.Where - eye is var to) Assert.InRange(MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - 1, MathF.Tau), -.6f, .7f);
        }
    }
}
