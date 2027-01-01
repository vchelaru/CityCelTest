using System.Diagnostics;

namespace CityGen;

/// <summary>
/// Long work beside the game. It is written as short steps that give null, and the last one gives the result. Another thread does all of them.
/// In a browser there is only one thread: there they wait in a line, and the game does some of them in every frame.
/// </summary>
public static class Beside
{
    [ThreadStatic] static Queue<Func<bool>>? _line;                  // true: that was the last step
    static Queue<Func<bool>>? Line => _line ??= OperatingSystem.IsBrowser() ? new() : null;

    /// <summary>Whether this thread does the steps itself.</summary>
    public static bool Alone => Line != null;
    /// <summary>For tests: from now on this thread works as the one in a browser.</summary>
    public static void BeAlone() => _line = new();

    public static Task<T> Do<T>(IEnumerable<T?> steps) where T : class
    {
        if (Line is not { } line) return Task.Run(() => Told(typeof(T).Name, () => steps.Last()!));
        var done = new TaskCompletionSource<T>();
        var at = steps.GetEnumerator();
        line.Enqueue(() =>
        {
            try
            {
                Doing = typeof(T).Name;
                at.MoveNext();
                if (at.Current is not { } result) return false;
                done.SetResult(result);
            }
            catch (Exception e) { done.SetException(e); }
            return true;
        });
        return done.Task;
    }

    sealed class Work(string what) { public readonly string What = what; public long Ended = long.MaxValue; public double Ms; }
    static readonly List<Work> _works = [];
    const int Kept = 10;                                             // seconds

    /// <summary>Does work of another thread, and remembers it for Since.</summary>
    public static T Told<T>(string what, Func<T> work)
    {
        var one = new Work(what);
        lock (_works)
        {
            long old = Stopwatch.GetTimestamp() - Kept * Stopwatch.Frequency;
            _works.RemoveAll(w => w.Ended < old);
            _works.Add(one);
        }
        try { return work(); }
        finally { Volatile.Write(ref one.Ended, Stopwatch.GetTimestamp()); }
    }

    /// <summary>What a thread that does everything itself is at now: a long step is remembered with it.</summary>
    [ThreadStatic] public static string? Doing;

    /// <summary>While somebody wants to know where a wait goes, see JumpWatch: the milliseconds of all steps of such a thread, by what they made.</summary>
    [ThreadStatic] public static Dictionary<string, double>? Sums;

    /// <summary>A step of such a thread that began then is over. The long ones are remembered for Since.</summary>
    public static void Took(string? what, long began)
    {
        double ms = Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        if (Sums is { } sums) sums[what ?? "?"] = sums.GetValueOrDefault(what ?? "?") + ms;
        if (ms < 5) return;
        lock (_works)
        {
            long now = Stopwatch.GetTimestamp();
            _works.RemoveAll(w => w.Ended < now - Kept * Stopwatch.Frequency);
            _works.Add(new(what ?? "?") { Ended = now, Ms = ms });
        }
    }

    /// <summary>What other threads worked on at some time since then, a time of Stopwatch at most ten seconds ago: the names of what they make, as "BentLook,Region*2", or "-". Of a thread that does everything itself its long steps, as "Ground:40".</summary>
    public static string Since(long then)
    {
        lock (_works)
            return string.Join(',', _works.Where(w => Volatile.Read(ref w.Ended) >= then).GroupBy(w => w.What).Select(g => g.Sum(w => w.Ms) is > 0 and var ms ? $"{g.Key}:{ms:0}" : g.Count() > 1 ? $"{g.Key}*{g.Count()}" : g.Key).DefaultIfEmpty("-"));
    }

    /// <summary>How many pieces of work stand in the line of such a thread: so many steps give each of them one turn.</summary>
    public static int Waiting => Line?.Count ?? 0;

    /// <summary>Does one step, if this thread has any to do. All work goes on in turns, since one may wait for another.</summary>
    public static bool Step()
    {
        if (Line is not { Count: > 0 } line) return false;
        var step = line.Dequeue();
        long began = Stopwatch.GetTimestamp();
        Doing = null;
        if (!step()) line.Enqueue(step);
        Took(Doing, began);
        return true;
    }

    /// <summary>Makes n things that don't depend on each other, on all processors where there are several.</summary>
    public static T[] Each<T>(int n, Func<int, T> make)
    {
        var made = new T[n];
        if (Alone) for (int i = 0; i < n; i++) made[i] = make(i);
        else Parallel.For(0, n, i => made[i] = make(i));
        return made;
    }

    /// <summary>Hears of a wait of such a thread that has gone on for Long seconds: nothing else happens meanwhile, in a browser not even a frame, and Firefox offers to end a script after ten.</summary>
    public static Action<string>? Tells;
    /// <summary>Seconds of one wait before it is told.</summary>
    public const double Long = 3;

    /// <summary>For a wait of this thread that began then, in every turn of it: tells once when it has become long. told: whether it has.</summary>
    public static void Waits(string what, long began, ref bool told)
    {
        if (told || Tells == null || !Alone || Stopwatch.GetElapsedTime(began).TotalSeconds < Long) return;
        told = true;
        Tells($"wait for={what.Replace(' ', '_')} seconds={Long:0} at={Doing ?? "?"} line={Line!.Count}");
    }

    /// <summary>
    /// Nothing to do in this turn of a wait for what only another thread can bring. A thread that does everything itself has nobody who would bring it,
    /// and would wait for ever: in a browser the page would stand. It says so instead.
    /// </summary>
    public static void Idle(string what)
    {
        if (Alone) throw new InvalidOperationException($"The wait for {what} can't end: this thread does all the work itself and has none left.");
        Thread.Sleep(1);
    }

    public static T Wait<T>(Task<T> task)
    {
        long began = Stopwatch.GetTimestamp();
        bool told = false;
        while (!task.IsCompleted && Step()) Waits(typeof(T).Name, began, ref told);
        if (Alone) Took("wait for " + typeof(T).Name, began);
        if (Alone && !task.IsCompleted) Idle(typeof(T).Name);
        return task.GetAwaiter().GetResult();
    }
}
