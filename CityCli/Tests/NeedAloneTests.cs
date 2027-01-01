using CityCelTest;
using CityGen;
using Xunit;

namespace CityCli.Tests;

public class NeedAloneTests
{
    /// <summary>
    /// Where one thread does everything, as in a browser, other work stands in a line (Beside). Need waits for the ground under the car and gave that line all the time
    /// until it was empty: with a piece of work in it that can't end in this frame, Need never came back and the page stood (issue 74).
    /// </summary>
    [Fact]
    public async Task The_wait_for_the_ground_ends_while_other_work_of_the_one_thread_can_not()
    {
        CityFiles.FindRoot();
        // no road between the towns: its gantries have no models
        var region = RegionBuilder.Build(RegionPlan.Parse(string.Join('\n', File.ReadAllLines(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")).Where(l => !l.StartsWith("freeway ")))));
        var palette = new Palette(Path.Combine(Folder.Real, "materials.txt"));
        bool ends = false;
        var needs = Task.Factory.StartNew(() =>
        {
            Beside.BeAlone();
            Beside.Do(Later());                                          // as the roads of the traffic, while what they are made of isn't there
            using var around = new Surroundings(new CitySource(region), palette, true, null, null, _ => { });
            around.Need(new(0, 0, 0), new(0, 0, 0), false);
            bool there = around.Now?.Has(new(0, 0), Surroundings.Solid) == true;
            ends = true;
            return there;
        }, TaskCreationOptions.LongRunning);
        try
        {
            Assert.Same(needs, await Task.WhenAny(needs, Task.Delay(10000)));
            Assert.True(await needs);
        }
        finally { ends = true; }

        IEnumerable<string?> Later() { while (!ends) yield return null; yield return "done"; }
    }
}
