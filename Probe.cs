using System.Diagnostics;
namespace CityCelTest;
/// <summary>TEMPORARY: how long the steps of the loading take.</summary>
static class Probe
{
    public static string At = "";
    static readonly List<(string What, double Ms)> All = new();
    public static void Did(string what, long since) { double ms = Stopwatch.GetElapsedTime(since).TotalMilliseconds; if (ms > .5) All.Add((what, ms)); }
    public static void Tell(string of)
    {
        Console.WriteLine($"PROBE {of}");
        foreach (var g in All.GroupBy(a => a.What).OrderByDescending(g => g.Max(a => a.Ms)).Take(40))
            Console.WriteLine(FormattableString.Invariant($"  {g.Max(a => a.Ms),8:F1} worst, {g.Sum(a => a.Ms),8:F1} all, {g.Count(a => a.Ms > 4),4} over 4 of {g.Count(),5}: {g.Key}"));
        All.Clear();
    }
}
