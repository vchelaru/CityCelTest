using Xunit;

namespace CityCli.Tests;

public class DustLineTests
{
    [Fact]
    public void Dust_veils_lines_behind_it_as_much_as_walls_and_lines_before_it_not_at_all()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        var (text, code) = f.Draw("dust");
        Assert.True(code == 0, text);
        var veils = Array.ConvertAll(text.Split(' '), int.Parse);
        Assert.True(veils is [var lines, var walls, var car] && lines > 40 && Math.Abs(lines - walls) < 12 && car < 5, text);             // 65 57 0. With the dust drawn before the lines: 25 50 1. With lines that write no depth: 58 57 74
    }
}
