using Xunit;

namespace CityCli.Tests;

public class CircleLineTests
{
    [Fact]
    public void The_rim_of_a_circle_covers_lines_behind_it_as_much_as_walls_and_lines_before_it_not_at_all()
    {
        using var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")]);
        f.Write("talks/test.txt", """
            spot ring
              place 160,60
              radius 8
              starts hello
            talk hello
              Ann: Hello.
            """);
        var (text, code) = f.Draw("circle");
        Assert.True(code == 0, text);
        var veils = Array.ConvertAll(text.Split(' '), int.Parse);
        Assert.True(veils is [var lines, var walls, var car] && lines > 25 && Math.Abs(lines - walls) < 12 && car < 5, text);             // 41 36 1. With the rim drawn before the lines: 4 27 0. With lines that write no depth: 35 36 35
    }
}
