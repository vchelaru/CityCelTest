using Xunit;
using System.Diagnostics;
using CityGen;

/// <summary>A thread that does all work itself, as the one in a browser: a wait on it must end or say why it can't, because nothing else happens while it waits.</summary>
public class BesideTests
{
    [Fact]
    public async Task A_wait_for_what_nobody_will_bring_says_so_instead_of_standing()
    {
        var never = new TaskCompletionSource<string>();
        var waits = Alone.Run(() => Record.Exception(() => Beside.Wait(never.Task)));
        Assert.Same(waits, await Task.WhenAny(waits, Task.Delay(5000)));                 // without the check it stood for ever
        Assert.Contains("String", Assert.IsType<InvalidOperationException>(await waits).Message);
        var idle = await Alone.Run(() => Record.Exception(() => Beside.Idle("the roads")));
        Assert.Contains("the roads", Assert.IsType<InvalidOperationException>(idle).Message);
        await Task.Run(() => Beside.Idle("another thread"));                              // where there are other threads it waits a moment for them
    }

    [Fact]
    public async Task A_wait_for_its_own_work_ends_and_a_long_one_is_told_once()
    {
        var told = new List<string>();
        var (made, lines) = await Alone.Run(() =>
        {
            Beside.Tells = told.Add;                                                       // only this thread is alone, so only its waits are told
            try
            {
                var quick = Beside.Do(Steps(0));
                Assert.Equal("done", Beside.Wait(quick));
                Assert.Empty(told);
                long began = Stopwatch.GetTimestamp() - (long)((Beside.Long + 1) * Stopwatch.Frequency);
                bool once = false;
                Beside.Do(Steps(0));
                for (int i = 0; i < 3; i++) Beside.Waits("the ground", began, ref once);
                return (Beside.Wait(Beside.Do(Steps(5))), told.ToArray());
            }
            finally { Beside.Tells = null; }
        });
        Assert.Equal("done", made);
        Assert.Equal("wait for=the_ground seconds=3 at=String line=1", Assert.Single(lines));

        static IEnumerable<string?> Steps(int n) { for (int i = 0; i < n; i++) yield return null; yield return "done"; }
    }
}
