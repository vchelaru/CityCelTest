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
        Assert.Contains($"\n---- check\n{check}\n---- compared with out/before.txt\n{f.Run("compare", "out/before.txt").Text}\n---- boring streets\n", text);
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

    /// <summary>A town of four long empty streets: two of the sections, and two that they share.</summary>
    [Fact]
    public void One_section_is_reviewed_with_the_shared_streets_it_has_ordered_something_on()
    {
        using var f = new Folder("""
            hub Alpha A町 at 100,50
            road Main main 0,0 -> 120,0
            road Side street 120,0 -> 120,400
            road Back street 0,400 -> 120,400
            """);
        f.Write("towns/Alpha/west.txt", "road Ura street 0,0 -> 0,400\narea park -30,-30 -> 30,430 built=0 trees=0");
        f.Write("towns/Alpha/east.txt", "road Saki street 60,0 -> 60,400\nlot on Side at 40 east = konbini");
        f.FillModels();
        Assert.Contains("Alpha has no section 'south'", f.Refuses("review", "Alpha/south"));
        string Quick(string what) => f.Run("review", what, "--quick").Text;
        var (town, west, east) = (Quick("Alpha"), Quick("Alpha/west"), Quick("Alpha/east"));
        Assert.Contains("towns/Alpha/west.txt:1: Ura is boring for", town);
        Assert.StartsWith("wrong in Alpha/west, the worst first:", west);
        Assert.Contains("Ura is boring for", west);
        Assert.DoesNotContain("Side is boring", west);
        Assert.DoesNotContain("Saki is boring", west);
        Assert.DoesNotContain("\nSaki from", west);
        Assert.Contains("Side is boring for", east);               // of city.txt, with a lot of this section
        Assert.DoesNotContain("Ura is boring", east);
        Assert.DoesNotContain("\nUra from", east);
        Assert.Contains("the roads into the town: \"drive --quick Alpha\" does", east);

        // a list that is short now leaves no longer one behind
        f.Write("out/review/Alpha_west_wrong.txt", "old");
        Quick("Alpha/west");
        Assert.False(f.Has("out", "review", "Alpha_west_wrong.txt"));

        // pictures only of its streets: Saki and Side, from both ends
        var (text, code) = f.Draw("review", "Alpha/east");
        Assert.True(code == 0, text);
        Assert.Equal((4 * 644 - 4, 364 - 4), Size(f, "Alpha_east_day.png"));
        Assert.DoesNotContain("---- driven in", text);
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
        Assert.Equal((4 * 644 - 4, 2 * 364 - 4), Size(f, "Alpha_day.png"));
        Assert.Equal((640, 360), Size(f, "Alpha_night.png"));
        Assert.Contains(Path.Combine("out", "review", "Alpha_night.png"), text);
    }

    static (int, int) Size(Folder f, string sheet) => File.ReadAllBytes(Path.Combine(f.Root, "out", "review", sheet)) is var all ? (BinaryPrimitives.ReadInt32BigEndian(all.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(all.AsSpan(20))) : default;
}
