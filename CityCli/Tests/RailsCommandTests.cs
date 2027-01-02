using CityGen;
using Xunit;

namespace CityCli.Tests;

/// <summary>"citycli rails", on the rail world of Tests/rail_world.txt, against what the built line says at the places that the answer names.</summary>
public class RailsCommandTests
{
    static readonly string Towns = Real("rail_world.txt") is var t ? t[..t.IndexOf("rails Kanjo")] : "";
    static string Real(string file) => File.ReadAllText(Path.Combine(Folder.Real, "Tests", file));

    static (string Text, int Code, Folder F) Ask(string rails, params string[] more)
    {
        var f = new Folder("no plan at all");
        f.Write("rail.txt", Towns + rails + "\n");
        f.Write("rail_land.txt", Real("rail_world_land.txt"));
        var (text, code) = f.Run(["rails", .. more, "--plan", Path.Combine(f.Root, "rail.txt"), "--land", Path.Combine(f.Root, "rail_land.txt")]);
        return (text, code, f);
    }

    [Fact]
    public void A_loop_is_told_in_one_short_answer()
    {
        var (text, code, f) = Ask("rails Kanjo 環状線 both trains=local,freight Asa -> double=500 Hiru -> Yoru -> double=600 Asa", "Kanjo");
        using var _ = f;
        Assert.Equal(1, code);                                           // trains wait on a grade
        Assert.InRange(text.Length, 800, 2600);
        foreach (string part in new[] { "a loop of", "Asa 0 to", "Steepest grade: 25 per mille", "Tightest bend: 160 m", "Bridges: ", "Tunnels: ", "Toge on a bridge over it", "1 local (3 cars, 44 m) along it, 1 freight (9 cars, 181 m) against it",
            "Two tracks: 500 m", "Two tracks: 600 m", "where trains pass: local, freight", "Asa.Tate at ", "Hiru.Mage at ", "per mille where trains wait" }) Assert.Contains(part, text);
        Assert.DoesNotContain("bend of", text);                          // none is under 160 m
    }

    /// <summary>A tighter bend and a steeper grade than the standard may be asked for, and are told.</summary>
    [Fact]
    public void What_is_under_the_standard_is_told_and_nothing_else()
    {
        var (text, code, f) = Ask("rails Hama 浜線 passenger trains=local Hiru -> 2600,700");
        using (f) Assert.True(code == 0 && text.EndsWith("Under the standard: nothing"), text);
        (text, code, f) = Ask("rails Hama 浜線 both radius=100 Asa -> 480,-60 -> 520,-400");
        using (f)
        {
            Assert.Equal(1, code);
            Assert.Contains("Trains: none", text);
            Assert.Matches(@"  bend of 1\d\d m at .*: 160 m or more", text);
        }
        // at the standard's radius there is no such way
        Assert.Contains("with bends of 160 m or more", Assert.Throws<CliError>(() => Ask("rails Hama 浜線 both Asa -> 480,-60 -> 520,-400")).Message);
        (text, code, f) = Ask("rails Hama 浜線 both grade=40 Hiru -> Asa");
        using (f) Assert.Matches(@"  grade of (2[6-9]|3\d|40) per mille at .*: 25 at most for freight", text);
    }

    /// <summary>The meters of the answer are places for a picture: on the line, and looking along it or back.</summary>
    [Fact]
    public void A_picture_can_be_taken_anywhere_along_it()
    {
        var region = PlanCheck.Run(Towns + "rails Hama 浜線 both Hiru -> 2600,700\n", null, out var made, land: new Landscape(new Land(Real("rail_world_land.txt")))) is { Count: 0 } ? made! : throw new InvalidOperationException();
        var line = region.Rails.Single();
        var (x, y, z) = line.At(400, 1);
        var (on, back) = (Spot.Read("Hama at 400", region), Spot.Read("Hama at 400 back", region));
        foreach (var shot in new[] { on, back }) Assert.True(Math.Abs(shot.Eye!.Value.X - x) + Math.Abs(shot.Eye!.Value.Y - y) < 10 && shot.Eye!.Value.Z - z is > 2 and < 5);
        var (ahead, behind) = (on.Target - on.Eye!.Value, back.Target - back.Eye!.Value);
        Assert.True(ahead.X * line.Line.Way(400).X + ahead.Y * line.Line.Way(400).Y > 30 && ahead.X * behind.X + ahead.Y * behind.Y < 0);
        Assert.Contains("m long", Assert.Throws<CliError>(() => Spot.Read("Hama at 99999", region)).Message);
    }

    [Fact]
    public void A_wrong_name_gets_the_right_ones()
    {
        using var f = new Folder("no plan at all");
        f.Write("rail.txt", Towns + "rails Hama 浜線 both Hiru -> 2600,700\n");
        f.Write("none.txt", Towns);
        Assert.Contains("Railways: Hama", f.Refuses("rails", "Kanjo", "--plan", Path.Combine(f.Root, "rail.txt")));
        Assert.Contains("has no railway over the land", f.Refuses("rails", "--plan", Path.Combine(f.Root, "none.txt")));
    }
}
