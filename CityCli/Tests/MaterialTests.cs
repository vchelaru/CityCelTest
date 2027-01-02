using System.Text.RegularExpressions;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

/// <summary>materials.txt is the only place with colors of materials.</summary>
[Collection("pictures")]
public class MaterialTests
{
    [Fact]
    public void Every_model_is_made_of_materials_in_the_file()
    {
        var odd = Directory.GetFiles(Path.Combine(Folder.Real, "Content", "Models"), "*.mesh", SearchOption.AllDirectories).SelectMany(f =>
        {
            try { return new MeshFile(f, Folder.Materials).Materials.Where(m => m[0] == '#').Select(m => $"{Path.GetFileName(f)} has a color of its own: {m}"); }
            catch (InvalidDataException e) { return [$"{Path.GetFileName(f)}: {e.Message}"]; }
        });
        Assert.Empty(odd);
    }

    [Theory]
    [InlineData("light_red_24", "sig_red")]
    [InlineData("light_red_36", "sig_red")]
    [InlineData("light_yellow_24", "sig_yellow", "sig_red")]            // those on foot have red by then
    [InlineData("light_yellow_36", "sig_yellow", "sig_red")]
    [InlineData("light_blue_24", "sig_blue")]
    [InlineData("light_blue_36", "sig_blue")]
    public void Of_a_traffic_light_only_the_lamp_that_is_on_shines_at_night(string model, params string[] lamps)
    {
        CityFiles.FindRoot();
        var file = new MeshFile(CityFiles.Model(model), Folder.Materials);
        NightPaint.Tag(model, file);
        Assert.Equal(lamps, file.Corners.Select((c, i) => (c.Shade.A, Material: file.Materials[file.Of[i]])).Where(c => c.A == NightPaint.Sign).Select(c => c.Material).Distinct());
    }

    /// <summary>In the sun a lamp that is off looked like one that is on, and a red light seemed to show both colors.</summary>
    [Theory]
    [InlineData("light_red_24", "sig_red")]
    [InlineData("light_red_36", "sig_red")]
    [InlineData("light_yellow_24", "sig_yellow", "sig_red")]            // those on foot have red by then
    [InlineData("light_yellow_36", "sig_yellow", "sig_red")]
    [InlineData("light_blue_24", "sig_blue")]
    [InlineData("light_blue_36", "sig_blue")]
    [InlineData("railsignal")]
    public void Every_lamp_that_is_off_has_a_dark_paint(string model, params string[] lamps)
    {
        CityFiles.FindRoot();
        var used = new MeshFile(CityFiles.Model(model), Folder.Materials).Materials.Distinct().ToArray();
        Assert.All(lamps, lamp => Assert.Contains(lamp, used));
        var off = used.Except([.. lamps, "pole", "black", "yellow", "gray"]).ToArray();           // the rest is what holds the lamps
        Assert.NotEmpty(off);
        Assert.All(off, m => Assert.True(Folder.Materials[m].Light is var c && Math.Max(c.R, Math.Max(c.G, c.B)) < 128, $"{m} is bright"));
    }

    /// <summary>People have colors of their own, and so have the sets for pictures in Blender. In kit.py: ink, the sky and its reflection, which no model in the game has.</summary>
    [Fact]
    public void No_script_writes_a_color_of_its_own()
    {
        var odd = new[] { "art", "buildings" }.SelectMany(d => Directory.GetFiles(Path.Combine(Folder.Real, d), "*.py", SearchOption.AllDirectories))
            .Where(f => Path.GetFileName(f) is not ("people.py" or "sets.py" or "portrait_sheet.py"))
            .SelectMany(f => File.ReadLines(f).Where(l => Regex.IsMatch(l, "[\"']#[0-9A-Fa-f]{6}") && !(f.EndsWith("kit.py") && Regex.IsMatch(l, "^(INK|SKY)|#A4E4EC"))).Select(l => $"{Path.GetFileName(f)}: {l.Trim()}"));
        Assert.Empty(odd);
    }

    [Theory]
    [InlineData("red #FF0000 #00FF00", "materials.txt, line 1: write a name and one or three colors as #RRGGBB")]
    [InlineData("red #FF0000\nred #FF0000", "materials.txt, line 2: 'red' is there twice")]
    public void A_mistake_in_the_file_is_named(string text, string message) => Assert.Equal(message, Assert.Throws<FormatException>(() => Of(text)).Message);

    [Fact]
    public void A_missing_material_and_a_paint_after_the_first_72_are_named()
    {
        var palette = Of(string.Join('\n', Enumerable.Range(0, 73).Select(i => $"m{i} #FF0000   # one")));
        Assert.Equal("materials.txt has no material 'gold'", Assert.Throws<InvalidDataException>(() => palette["gold"]).Message);
        Assert.Equal(71, palette.Number("m71"));
        Assert.Contains("only the first 72", Assert.Throws<InvalidDataException>(() => palette.Number("m72")).Message);
        Assert.Equal(216, palette.Paints.Length);
    }

    static Palette Of(string text)
    {
        var file = Path.GetTempFileName();
        File.WriteAllText(file, text);
        try { return new(file); }
        finally { File.Delete(file); }
    }

    /// <summary>The key H, as on the keyboard. Tail lamps become magenta, and walls, leaves and what is white green, as nothing is before.</summary>
    [Fact]
    public void H_changes_a_material_everywhere()
    {
        using var f = new Folder(File.ReadAllText(Path.Combine(Folder.Real, "Tests", "tiny_town.txt")), here: false);
        var (text, code) = f.Draw("materials");
        Assert.True(code == 0, text);
        var lines = text.Split('\n').Select(l => l.Split(' ').Select(int.Parse).ToArray()).ToArray();
        Assert.All(lines[0], n => Assert.True(n == 0, text));
        Assert.All(lines[1], n => Assert.True(n > 100, text));          // bent, whole, traffic, town, far
    }
}
