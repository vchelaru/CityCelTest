using Xunit;

namespace CityCli.Tests;

[Collection("pictures")]
public class DigitWidthTests
{
    // only Gum with its fonts says how wide a text gets
    [Fact]
    public void A_number_is_as_wide_whatever_its_digits_are_in_every_size_of_the_interface()
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0\nroad Side street 60,0 -> 60,80\nroad Back street 0,80 -> 400,80\nroad East street 340,0 -> 340,80", here: false);
        var (text, code) = f.Draw("digits");
        Assert.True(code == 0, text);
        var lines = text.Split('\n');
        Assert.Equal(7, lines.Length);
        foreach (var line in lines)
        {
            var parts = line.Split(" | ");
            Assert.True(parts[0].Split(' ')[2..].Distinct().Count() == 1, $"a clock that ends in each digit, {line}");        // held at its right or middle, it jumped with the last digit
            Assert.True(parts[1].Split(' ')[1..].Distinct().Count() == 1, $"four of each digit, {line}");                      // 1111 was narrower than 8888
            Assert.True(parts[2].Split(' ') is [_, var ours, var gums] && ours == gums, $"words keep their width, {line}");
        }
    }
}
