using System.Diagnostics;

namespace CityCelTest;

/// <summary>When the parts of a command ran, in seconds since the program started, for who makes it faster. Only with CITYCLI_TIMES=1, and on stderr, so that what a command says stays the same. Parts run side by side.</summary>
public static class Took
{
    static readonly List<(double From, double To, string What)>? _all = Environment.GetEnvironmentVariable("CITYCLI_TIMES") == "1" ? new() : null;
    static readonly DateTime _start = Process.GetCurrentProcess().StartTime;

    public static T Of<T>(string what, Func<T> make)
    {
        if (_all == null) return make();
        double from = (DateTime.Now - _start).TotalSeconds;
        try { return make(); }
        finally { lock (_all) _all.Add((from, (DateTime.Now - _start).TotalSeconds, what)); }
    }
    public static void Of(string what, Action make) => Of(what, () => { make(); return 0; });

    public static void Tell()
    {
        if (_all == null) return;
        lock (_all) foreach (var (from, to, what) in _all.OrderBy(a => a.From)) Console.Error.WriteLine(FormattableString.Invariant($"{from,6:0.00} to {to,6:0.00}  {to - from,5:0.00} s  {what}"));
        Console.Error.WriteLine(FormattableString.Invariant($"processor time {Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds:0.0} s"));
    }
}
