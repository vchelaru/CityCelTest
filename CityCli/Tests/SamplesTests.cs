using CityCelTest;
using Xunit;

public class SamplesTests
{
    [Fact]
    public void Two_samples_of_MSAA_at_2x_four_below_and_a_switch_decides_otherwise()
    {
        Assert.Equal([2, 4, 4, 4, 4], Sharpness.Steps.Select(s => Sharpness.Samples(s)));
        Assert.Equal([4, 0, 2, 0], new[] { Sharpness.Samples(2, 4), Sharpness.Samples(2, 0), Sharpness.Samples(.5f, 2), Sharpness.Samples(.5f, 0) });
    }
}
