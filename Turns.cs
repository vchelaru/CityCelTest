using System.Diagnostics;
using System.Globalization;

namespace CityCelTest;

/// <summary>
/// --turns: two ways of doing the same thing, one after the other in blocks of a few frames at the same place, so that whatever else the computer does hits both alike.
/// Way says which one is on; whoever has two ways reads it. Prints for each place the middle of the differences, for the first and the second half of the rounds: when the two agree, the number holds.
/// --places a,b (of budget.txt or CityRuns.Standing), --rounds n, --wait for the graphics card after each frame.
/// </summary>
public sealed class Turns(string[] places, int rounds, bool wait, bool own)
{
    /// <summary>0: the way of the game. 1: the other one, for a measurement.</summary>
    internal static int Way;
    const int Block = 12, Skipped = 2;
    int _n = -1;
    long _began;
    double _main, _frame;
    readonly List<(double Main, double Frame)>[] _blocks = [new(), new()];

    public bool Next(CityGame game)
    {
        _n++;
        int one = 2 * Block * rounds, place = _n / one;
        if (_n % one == 0)
        {
            if (_n > 0) Tell(places[place - 1]);
            if (place == places.Length) return false;
            var (at, heading) = CityRuns.Standing(places[place], game.Region);
            game.Put(at, heading);
            game.Wait(2);
            game.Settle();
        }
        Way = _n / Block % 2;
        if (own) OwnDraws.On = Way == 0;               // --own-draws: against MonoGame's draws
        game.Drive(default, 1 / 60f);
        return true;
    }

    public void AfterDraw(long start)
    {
        long drawn = Stopwatch.GetTimestamp();
        if (wait) FrameTimer.Finish();
        long now = Stopwatch.GetTimestamp();
        int i = _n % Block;
        if (i == Skipped) (_main, _frame) = (0, 0);
        if (i >= Skipped) (_main, _frame) = (_main + Stopwatch.GetElapsedTime(start, drawn).TotalMilliseconds, _frame + Stopwatch.GetElapsedTime(_began, now).TotalMilliseconds);
        _began = now;
        if (i == Block - 1) _blocks[Way].Add((_main / (Block - Skipped), _frame / (Block - Skipped)));
        if (i == Block - 1) Way = 0;
    }

    void Tell(string place)
    {
        static double Middle(IEnumerable<double> all) => all.Order().ToArray() is { Length: > 0 } s ? s[s.Length / 2] : 0;
        int n = Math.Min(_blocks[0].Count, _blocks[1].Count);
        string Half(int from, int to) => FormattableString.Invariant($"main thread {Middle(Enumerable.Range(from, to - from).Select(k => _blocks[1][k].Main - _blocks[0][k].Main)):+0.00;-0.00} ms, frame {Middle(Enumerable.Range(from, to - from).Select(k => _blocks[1][k].Frame - _blocks[0][k].Frame)):+0.00;-0.00} ms");
        Console.WriteLine(FormattableString.Invariant($"{place}{(wait ? ", waiting for the card" : "")}: way 0 main thread {Middle(_blocks[0].Select(b => b.Main)):0.00} ms, frame {Middle(_blocks[0].Select(b => b.Frame)):0.00}; way 1 {Middle(_blocks[1].Select(b => b.Main)):0.00} and {Middle(_blocks[1].Select(b => b.Frame)):0.00}"));
        Console.WriteLine($"  way 1 takes longer by: first half {Half(0, n / 2)}; second half {Half(n / 2, n)}");
        foreach (var b in _blocks) b.Clear();
    }
}
