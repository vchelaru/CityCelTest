using System.Diagnostics;
using System.Globalization;

namespace CityCelTest;

/// <summary>
/// --turns: two ways of doing the same thing, one after the other in blocks of a few frames at the same place, so that whatever else the computer does hits both alike.
/// Way says which one is on; whoever has two ways reads it. Prints for each place the middle of the differences, for the first and the second half of the rounds: when the two agree, the number holds.
/// --own-draws: OwnDraws against MonoGame's draws. --no-msaa: the scene without MSAA against four samples, --msaa 2: with two against four.
/// --places a,b (of budget.txt or CityRuns.Standing), --rounds n, --wait for the graphics card after each frame.
/// </summary>
public sealed class Turns(string[] places, int rounds, bool wait, bool own, int? samples)
{
    /// <summary>0: the way of the game. 1: the other one, for a measurement.</summary>
    internal static int Way;
    const int Block = 12, Skipped = 2;
    int _n = -1;
    long _began;
    double _main, _frame;
    readonly List<(double Main, double Frame)>[] _blocks = [new(), new()];
    readonly List<double>[] _frames = [new(), new()];         // every frame of a way, for its worst ones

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
        if (samples is { } other) game.Renderer.OtherSamples = Way == 0 ? other : 4;          // --no-msaa, --msaa 2: against four samples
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
        if (i >= Skipped) _frames[Way].Add(Stopwatch.GetElapsedTime(_began, now).TotalMilliseconds);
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
        // a gain in the middle can hide longer stops. The way that comes back meets what turned up during the other's block all at once, so two pages in turns (bench.mjs) are fairer for this
        string Worst(List<double> f) { f.Sort(); return f.Count == 0 ? "-" : FormattableString.Invariant($"worst 1 % {f[Math.Min(f.Count - 1, f.Count * 99 / 100)]:0.0} ms, longest {f[^1]:0.0}"); }
        Console.WriteLine($"  frames of way 0: {Worst(_frames[0])}; of way 1: {Worst(_frames[1])}");
        foreach (var b in _blocks) b.Clear();
        foreach (var f in _frames) f.Clear();
    }
}
