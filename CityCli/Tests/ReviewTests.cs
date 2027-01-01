using System.Buffers.Binary;
using Xunit;

namespace CityCli.Tests;

/// <summary>What review puts together. What the parts say is tested with their own commands.</summary>
public class ReviewTests
{
    [Fact]
    public void Quick_says_what_check_and_compare_say_with_the_worst_on_top()
    {
        // two of a kind side by side
        using var f = new Folder(Folder.Plan.Replace("road Gate main 0,0 -> 120,0", "road Gate main 0,0 -> 120,0\nlot on Gate centered at 60 north = kura\nlot on Gate centered at 66 north = kura"));
        f.FillModels();
        f.Write("out/before.txt", File.ReadAllText("city.txt").Replace("= konbini", "= ramen"));
        var check = f.Run("check", "Beta").Text;
        var (text, code) = f.Run("review", "Beta", "--quick", "--all", "--before", "out/before.txt");
        Assert.Equal(0, code);
        Assert.StartsWith("wrong in Beta, the worst first:\n  city.txt:", text);
        Assert.Matches(@"\n  city\.txt:7: Beta\.Gate: houses beside one of the same kind, at .*66 north", text);
        Assert.EndsWith($"\n---- check\n{check}\n---- compared with out/before.txt\n{f.Run("compare", "out/before.txt").Text}", text);
        // the lists only on request
        var brief = f.Run("review", "Beta", "--quick").Text;
        Assert.StartsWith("nothing wrong was found in Beta\n---- check\ndraws, estimated", brief);
        Assert.DoesNotContain("its lot runs", brief);
        Assert.Matches(@"\n\d lines? about houses that repeat, with --all$", brief);
        Assert.Contains("there is no file", f.Refuses("review", "Beta", "--before", "out/nothing.txt"));

        // a mistake comes first, and then check has no more to say
        f.Write("city.txt", File.ReadAllText("city.txt").Replace("centered at 66 north = kura", "centered at 66 north = kur"));
        (text, code) = f.Run("review", "Beta", "--quick");
        Assert.Equal(1, code);
        Assert.StartsWith("wrong in Beta, the worst first:\n  city.txt:9: 'kur' is not one of", text);
        Assert.DoesNotContain("----", text);
    }

    [Fact]
    public void Drives_in_by_each_road_and_takes_a_picture_from_each_end_of_every_street()
    {
        using var f = new Folder();
        f.FillModels();
        var (text, code) = f.Draw("review", "Alpha");
        Assert.True(code == 0, text);
        Assert.Matches(@"\nin by Link, drive 1: arrived, after \d:\d\d, no hits, at most about \d+ draws and \d\.\d M triangles\n", text);
        Assert.Contains("---- boring streets\n", text);
        Assert.True(Directory.Exists(Path.Combine(f.Root, "out", "drives", "1")));
        // three streets, of which Main is the main road. A picture is 640 by 360, with 4 between two
        Assert.Equal((4 * 644 - 4, 2 * 364 - 4), Size("Alpha_day.png"));
        Assert.Equal((640, 360), Size("Alpha_night.png"));
        Assert.Contains(Path.Combine("out", "review", "Alpha_night.png"), text);

        (int, int) Size(string sheet) => File.ReadAllBytes(Path.Combine(f.Root, "out", "review", sheet)) is var all ? (BinaryPrimitives.ReadInt32BigEndian(all.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(all.AsSpan(20))) : default;
    }
}
