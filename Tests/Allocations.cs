/// <summary>The bytes that something allocates on this thread, as the least of some measurements: now and then one of them has a few kilobytes more, while other tests run.</summary>
static class Allocations
{
    public static long Of(Action what)
    {
        long was = GC.GetAllocatedBytesForCurrentThread();
        what();
        return GC.GetAllocatedBytesForCurrentThread() - was;
    }

    /// <param name="before">Before every measurement, and not counted.</param>
    public static long Least(Action what, Action? before = null) => Least(() =>
    {
        before?.Invoke();
        return Of(what);
    });

    /// <summary>For what counts its bytes itself.</summary>
    public static long Least(Func<long> measurement, int of = 3) => Enumerable.Range(0, of).Min(_ => measurement());
}
