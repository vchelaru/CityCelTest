using System.Diagnostics;

namespace Online;

/// <summary>Tells the others that this computer is there even while nobody calls Step, as when H loads the city again.</summary>
public abstract partial class Party
{
    const int Each = 500;                                               // ms from one sign of life to the next
    /// <summary>s without a Step after which a program hangs for good: much longer than any computer loads the city.</summary>
    const double Hangs = 60;
    readonly ManualResetEventSlim _ends = new();
    Thread? _lives;                                                     // of its own: loading keeps all threads of the pool busy
    long _stepped;                                                      // when, by the real clock

    void Steps() => Volatile.Write(ref _stepped, Stopwatch.GetTimestamp());

    /// <summary>From now on. hangs: seconds without a Step until it ends.</summary>
    public void KeepAlive(double hangs = Hangs)
    {
        Steps();
        _lives = new Thread(() => { while (!_ends.Wait(Each)) if (Stopwatch.GetElapsedTime(Volatile.Read(ref _stepped)).TotalSeconds < hangs) SayAlive(); }) { IsBackground = true, Name = "party" };
        _lives.Start();
    }

    /// <summary>Called by that thread while Step may run, so it only reads what never changes or is one number, and nobody waits for it.</summary>
    private protected abstract void SayAlive();

    void EndAlive()
    {
        _ends.Set();
        _lives?.Join();
    }
}
