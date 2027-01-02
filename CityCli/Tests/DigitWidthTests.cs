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

    // the clock as the dashboard makes and places it, in the window of the tests and in the user's: only the pixels say where a letter lands
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(3840, 2089)]
    public void Each_letter_of_the_clock_and_the_money_stays_at_its_pixels_while_they_count(int wide, int high)
    {
        using var f = new Folder("hub Alpha A町 at 100,50\nroad Main main 0,0 -> 400,0\nroad Side street 60,0 -> 60,80\nroad Back street 0,80 -> 400,80\nroad East street 340,0 -> 340,80", here: false);
        string?[] order = ["clock-digits", wide.ToString(), high.ToString(), Environment.GetEnvironmentVariable("CLOCK_PICTURES")];
        string text = wide == 1280 ? f.Draw([.. order.OfType<string>()]).Text : f.DrawAnew([.. order.OfType<string>()]).Trim();          // the game that the tests share has one size
        // "runs 9:45 = 61,123 48,456 ...": the time, then for each letter how far left of the plate's right edge its ink begins, and a number for its pixels.
        // "money ¥98,770 +¥2,463 = ... | ...": the same for the lines of the money plate, in the frames of a gain and of a cost
        var seen = text.Split('\n').Select(l => l.Split(" = ")).Select(p => (Kind: p[0].Split(' ')[0] == "money" ? "money" : "clock", Texts: p[0].Split(' ')[^(p[0].StartsWith("money") ? p[0].Split(' ').Length - 1 : 1)..], Rows: p[1].Split(" | "))).ToArray();
        Assert.All(ClockRun.Times, t => Assert.Contains(seen, s => s.Texts[0] == t));
        Assert.True(seen.Count(s => s.Kind == "clock") > ClockRun.Times.Length + 3, $"the clock ran on the key\n{text}");
        Assert.True(seen.Count(s => s.Kind == "money" && s.Texts.Length == 2 && s.Texts[1][0] == '+') > 3 && seen.Count(s => s.Kind == "money" && s.Texts.Length == 2 && s.Texts[1][0] == '−') > 3, $"a gain and a cost were counted\n{text}");
        // a text of as many letters has each of them at the same pixels. With a letter more or less (9:55 to 10:00, ¥99,999 to ¥100,000) the others may land
        // a pixel beside for each: Gum measures a text with the font of its size and draws it with a larger one, made for the window, whose steps are
        // a little shorter or longer, and it counts the letters' places from the text's left end
        var places = new Dictionary<(string Kind, int Row, int Long, int FromRight, char Letter), (string Ink, string In)>();
        var near = new Dictionary<(string Kind, int Row, int FromRight, char Letter), (int At, string In)>();
        foreach (var (of, texts, rows) in seen)
        {
            if (rows.Length < texts.Length) continue;          // the plate is still opening over its second line
            for (int row = 0; row < texts.Length; row++)
            {
                string says = texts[row];
                var letters = rows[row].Split(' ');
                string kind = of + (row > 0 ? says[..1] : "");          // a gain is green and a cost red, whose ink isn't the same
                Assert.True(letters.Length == says.Length, $"a piece of ink for each letter of {says}\n{text}");
                for (int i = 1; i <= says.Length; i++)
                {
                    if (!places.TryGetValue((kind, row, says.Length, i, says[^i]), out var first)) places[(kind, row, says.Length, i, says[^i])] = first = (letters[^i], says);
                    Assert.True(first.Ink == letters[^i], $"the {says[^i]} that is letter {i} from the right is at {first.Ink} in {first.In} and at {letters[^i]} in {says}\n{text}");
                    int at = int.Parse(letters[^i].Split(',')[0]);
                    if (!near.TryGetValue((kind, row, i, says[^i]), out var other)) near[(kind, row, i, says[^i])] = other = (at, says);
                    Assert.True(Math.Abs(other.At - at) <= high / 720 * Math.Abs(other.In.Length - says.Length), $"the {says[^i]} that is letter {i} from the right begins at {other.At} in {other.In} and at {at} in {says}\n{text}");
                }
            }
        }
    }
}
