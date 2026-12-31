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
        if (Line is not { } line) return Task.Run(() => steps.Last()!);
        var done = new TaskCompletionSource<T>();
        var at = steps.GetEnumerator();
        line.Enqueue(() =>
        {
            try
            {
                at.MoveNext();
                if (at.Current is not { } result) return false;
                done.SetResult(result);
            }
            catch (Exception e) { done.SetException(e); }
            return true;
        });
        return done.Task;
    }

    /// <summary>Does one step, if this thread has any to do. All work goes on in turns, since one may wait for another.</summary>
    public static bool Step()
    {
        if (Line is not { Count: > 0 } line) return false;
        var step = line.Dequeue();
        if (!step()) line.Enqueue(step);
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

    public static T Wait<T>(Task<T> task)
    {
        while (!task.IsCompleted && Step()) { }
        return task.GetAwaiter().GetResult();
    }
}
