using System.Text.RegularExpressions;
using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class FirstDrawTests
{
    /// <summary>One that is missing stops the picture when it is first needed in a drive.</summary>
    [Fact]
    public void Every_technique_is_drawn_once_while_the_city_loads()
    {
        var all = Regex.Matches(File.ReadAllText(Path.Combine(Folder.Real, "Content", "Cel.fx")), @"^technique (\w+)", RegexOptions.Multiline).Select(m => m.Groups[1].Value);
        Assert.Equal(all.Order(), FirstDraws.Techniques.Concat(FirstDraws.Not).Order());
    }
}
