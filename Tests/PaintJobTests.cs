using CityCelTest;
using Xunit;

/// <summary>What the paint shop does with the player's money.</summary>
public class PaintJobTests
{
    const string Text = """
        money 100000
        look Milk tea: cream wood 80000   # a comment
        look Cherry: pink cream 30000
        car kei: Plain red
        """;
    static readonly HashSet<string> Colors = ["cream", "wood", "pink"];
    static readonly PaintPlan Plan = PaintPlan.Parse(Text, Colors);
    static PaintLook Tea => Plan.Looks[0];
    static PaintLook Cherry => Plan.Looks[1];

    [Fact]
    public void A_look_is_paid_once_and_coming_back_to_it_is_free()
    {
        var jobs = new PaintJobs(Plan.Money);
        Assert.True(jobs.Paint("kei", Tea));
        Assert.Equal((20000, Tea, 0), (jobs.Money, jobs.On("kei"), jobs.Costs("kei", Tea)));
        Assert.True(jobs.Paint("kei", null));
        Assert.Null(jobs.On("kei"));
        Assert.True(jobs.Paint("kei", Tea));
        Assert.Equal((20000, Tea), (jobs.Money, jobs.On("kei")));
    }

    [Fact]
    public void With_too_little_money_nothing_changes()
    {
        var jobs = new PaintJobs(Plan.Money);
        jobs.Paint("kei", Tea);
        Assert.False(jobs.Paint("kei", Cherry));
        Assert.Equal((20000, Tea, false), (jobs.Money, jobs.On("kei"), jobs.Owns("kei", Cherry)));
    }

    [Fact]
    public void A_look_is_bought_for_one_car()
    {
        var jobs = new PaintJobs(Plan.Money);
        jobs.Paint("kei", Cherry);
        Assert.Null(jobs.On("van"));
        Assert.Equal(30000, jobs.Costs("van", Cherry));
    }

    /// <summary>As another player says it.</summary>
    [Fact]
    public void A_look_is_found_by_its_name_or_is_none()
    {
        Assert.Same(Cherry, Plan.Named("Cherry"));
        foreach (string? unknown in new[] { null, "", "cherry", "Mint ice", "\ufffd\0[" }) Assert.Null(Plan.Named(unknown));
    }

    [Theory]
    [InlineData("look Cherry: pink gold 5", "line 1: 'gold' is not among")]
    [InlineData("money 5\nlook Cherry: pink 5", "line 2: write look")]
    [InlineData("car kei: Plain red", "has no money")]
    public void A_mistake_in_the_file_is_named(string text, string says) => Assert.Contains(says, Assert.Throws<FormatException>(() => PaintPlan.Parse(text, Colors)).Message);

    [Fact]
    public void The_file_of_the_game_has_no_mistake()
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var names = File.ReadLines(Path.Combine(root, "materials.txt")).Select(l => l.Split(' ')[0]).Where(w => w is not ("" or "#")).Take(CityFiles.Paintable).ToHashSet();
        Assert.All(PaintPlan.Parse(File.ReadAllText(Path.Combine(root, "paint.txt")), names).Cars.Keys, car => Assert.True(File.Exists(Path.Combine(root, car)), car));
    }
}
