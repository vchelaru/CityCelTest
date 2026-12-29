using Xunit;

/// <summary>The Japanese font as a browser gets it.</summary>
public class FontTests
{
    static readonly byte[] Whole = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "NotoSansJP-Bold.otf"));

    [Fact]
    public void The_cut_font_draws_every_letter_of_the_talks_as_before()
    {
        var texts = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "talks")).Select(File.ReadAllText).Append("鬱").ToArray();
        var cut = FontCut.Cut(Whole, FontCut.Used(texts));
        var (all, kept) = (FontCut.Letters(Whole), FontCut.Letters(cut));
        // the kana and signs are there even when no talk has them yet
        foreach (var letter in string.Concat(texts).Concat("Añé…あんアン、。「」ー！？").Where(c => c > ' ').Distinct())
        {
            Assert.True(kept.ContainsKey(letter), $"{letter} is missing");
            Assert.Equal(FontCut.Outline(Whole, all[letter]), FontCut.Outline(cut, kept[letter]));
        }
        Assert.False(kept.ContainsKey('龍'));
        Assert.Empty(FontCut.Outline(cut, all['龍']));
        Assert.True(cut.Count(b => b != 0) < 400_000, "what a browser downloads");
    }

    [Fact]
    public void A_letter_that_the_font_does_not_have_is_named() =>
        Assert.Equal("the Japanese font has no 한 (U+D55C)", Assert.Throws<FormatException>(() => FontCut.Cut(Whole, FontCut.Used(["天神 한"]))).Message);
}
