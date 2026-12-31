using CityCelTest;
using CityGen;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

public class FarTownTests
{
    /// <summary>A town that is there beside those that aren't: each building of all of them has its box, where its model stands, and the models end where the boxes begin.</summary>
    [Fact]
    public void Every_building_of_the_land_has_a_box()
    {
        CityFiles.FindRoot();
        var source = new CitySource(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        using var around = new Surroundings(source, new Palette(CityFiles.Materials), true, null, null, _ => { });
        var hub = source.Ask(0).Result.Region.Hubs.Find(h => h.Pieces.Any(p => FarTowns.Has(p.Name)))!;
        var at = new Flat((float)(hub.Bounds.X0 + hub.Bounds.X1) / 2, (float)(hub.Bounds.Y0 + hub.Bounds.Y1) / 2);
        around.Need(new(at, 0), new(at, 0), false);
        var now = around.Now!;
        foreach (var h in source.Ask(0).Result.Region.Hubs)
            Assert.Equal(h.Pieces.Count(p => FarTowns.Has(p.Name)), now.FarTowns.Where(t => t.Hub == h).Sum(t => t.Boxes.Length));
        Assert.Contains(now.FarTowns, t => !now.Towns.Contains(t.Hub));
        // on all processors, as at the start, or one after the other
        var (region, palette) = (source.Ask(0).Result.Region, new Palette(CityFiles.Materials));
        FarTown.Box[][] Boxes(bool atOnce) => FarTowns.Of(region, palette, default, (_, p) => new((float)p.X, (float)p.Y, 0, 0), atOnce).OfType<FarTown>().Select(t => t.Boxes).ToArray();
        Assert.Equal(Boxes(false), Boxes(true));
        var boxes = now.FarTowns.Single(t => t.Hub == hub);
        var middles = boxes.Boxes.Select(b => (X: b.Model.X + boxes.From.X, Y: b.Model.Y + boxes.From.Y, b.Model.Z, b.Model.W)).ToArray();
        int models = 0;
        foreach (var b in now.Batches.Where(b => FarTowns.Has(Path.GetFileNameWithoutExtension(b.Model.Name))))
        {
            Assert.Equal(FarTowns.From, b.Until);
            foreach (var middle in b.Centers)
            {
                if (Math.Abs(middle.X + b.From.X - at.X) > 300 || Math.Abs(middle.Y + b.From.Y - at.Y) > 300) continue;
                models++;
                Assert.Contains(middles, m => Math.Abs(m.X - middle.X - b.From.X) < .5 && Math.Abs(m.Y - middle.Y - b.From.Y) < .5 && Math.Abs(m.Z - middle.Z) < .5 && Math.Abs(m.W - b.Radius) < .01);
            }
        }
        Assert.True(models > 20, $"{models} models");
    }
}

[Collection("pictures")]
public class FarTownPictureTests
{
    [Fact]
    public void A_building_turns_into_its_box_in_small_steps()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")], here: false);
        var (text, code) = f.Draw("far-town");
        Assert.True(code == 0, text);
        foreach (var (i, l) in text.Split('\n').Select(l => l.Split(' ').Select(int.Parse).ToArray()).Index())
        {
            Assert.True(l[0] == 0 && l[1] > 5, text);                    // before: the model without its box
            Assert.True(l[2] == 0 && l[3] > 5, text);                    // after: the box without its model
            // a tower at night changed 64 of its 102 pixels at once, by its lit windows and its outline
            Assert.True(l[7] <= Math.Max(l[1] * .35, 3), text);
            Assert.True(l[8] < 75, text);                                // up to 60. On an RTX card the boxes were missing, and with only that mended up to 299
            // the box covers what the model does. By day: at night a lit house changes the whole picture
            if (i % 2 == 0) Assert.True(l[6] > l[4] * .8 && l[6] > l[5] * .8, text);
        }
    }
}
