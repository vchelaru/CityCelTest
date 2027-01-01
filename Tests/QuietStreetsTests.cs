using CityCelTest;
using Traffic;
using Xunit;

/// <summary>The streets that an event empties for its start, in the town of tiny_town.txt.</summary>
public sealed class QuietStreetsTests
{
    static int Here(TrafficRun run) => run.Cars.All.Count(c => c.Doing != Doing.Away);

    [Fact]
    public void While_the_streets_are_quiet_no_car_is_in_the_world_and_afterwards_they_come_back_far_from_the_player()
    {
        var run = TinyTown.Run(30);
        run.Run(20);
        Assert.True(Here(run) > 10, $"{Here(run)} cars before");
        run.Cars.Quiet = true;
        Assert.Equal(0, Here(run));
        run.Run(10);
        Assert.Equal(0, Here(run));
        // none is put back near the player at once, as the end of a quest's empty streets does: each comes where cars come while somebody drives
        var settings = TinyTown.Settings(30, 1);
        run.Cars.Quiet = false;
        Assert.Equal(0, Here(run));
        var came = new HashSet<int>();
        run.Run(60, _ =>
        {
            foreach (var c in run.Cars.All)
                if (c.Doing != Doing.Away && came.Add(c.Number))
                    Assert.True(Math.Sqrt((c.X - 65) * (c.X - 65) + (c.Y - 50) * (c.Y - 50)) > settings.ComeAt - 5, $"car {c.Number} came {Math.Sqrt((c.X - 65) * (c.X - 65) + (c.Y - 50) * (c.Y - 50)):F0} m from the player");
        });
        Assert.True(came.Count > 3, $"{came.Count} cars came back");
    }
}
