namespace CityCelTest;

/// <summary>What the garbage collector has done: since the start of the game, or in a frame. Gen0, Gen1, Gen2: how often it ran for each generation, and a run for an older one counts for the
/// younger ones too. Bytes: allocated by all threads, Main: by the thread that draws.</summary>
public readonly record struct Garbage(int Gen0, int Gen1, int Gen2, long Bytes, long Main)
{
    /// <summary>Since the start of the game. On the thread that draws. Five counters that .NET keeps anyway, in the browser too.</summary>
    public static Garbage Read() => new(GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), GC.GetTotalAllocatedBytes(false), GC.GetAllocatedBytesForCurrentThread());
    public static Garbage operator +(Garbage a, Garbage b) => new(a.Gen0 + b.Gen0, a.Gen1 + b.Gen1, a.Gen2 + b.Gen2, a.Bytes + b.Bytes, a.Main + b.Main);
    public static Garbage operator -(Garbage a, Garbage b) => new(a.Gen0 - b.Gen0, a.Gen1 - b.Gen1, a.Gen2 - b.Gen2, a.Bytes - b.Bytes, a.Main - b.Main);
    /// <summary>The runs, as 3/1/0.</summary>
    public string Runs => $"{Gen0}/{Gen1}/{Gen2}";
}

/// <summary>How long the frames take while someone plays, for the recording: a line for each ten seconds, also when none sticks out. The mean and the worst count. A median hides frames that pile up.
/// A pop that no frame is long enough to show is in late, held and uneven: they count against the time that the screen shows one picture for.</summary>
public sealed class FrameTimes
{
    const double Each = 10_000;
    readonly double[] _ms = new double[4096];
    /// <summary>How many frames took so many pictures of the screen, rounded. The last: that many or more.</summary>
    readonly int[] _held = new int[5];
    double _sum, _present, _card, _uneven, _before = double.NaN;
    int _n, _unfocused;
    Garbage _garbage;

    /// <summary>After a frame that took so long, in ms. present: of that until the screen took it, card: until the card had few enough left to draw. Gives the line when it is time for one.
    /// sharpness: as chosen. wide, high: the window. drawnWide, drawnHigh: the picture that the scene, the mirror and the dials were really drawn into, which the window shows at its own size.
    /// screen: ms that the screen shows one picture for, see ScreenFacts.cs. focus: whether the window had it, because MonoGame sleeps in every frame of one without (InactiveSleepTime).
    /// garbage: what the garbage collector did in this frame.</summary>
    public string? Add(double ms, double present, double card, float sharpness, int wide, int high, int drawnWide, int drawnHigh, double screen = 1000 / 60.0, bool focus = true, Garbage garbage = default)
    {
        _sum += _ms[_n++] = ms;
        (_present, _card) = (_present + present, _card + card);
        if (!double.IsNaN(_before)) _uneven += Math.Abs(ms - _before);          // the first of a game has none before it
        _before = ms;
        if (!focus) _unfocused++;
        _garbage += garbage;
        _held[(int)Math.Min(ms / screen + .5, _held.Length - 1)]++;
        if (_sum < Each && _n < _ms.Length) return null;
        Array.Sort(_ms, 0, _n);
        var held = _held.Select((count, i) => (count, i)).Where(h => h.count > 0).Select(h => $"{h.i}{(h.i == _held.Length - 1 ? "+" : "")}:{h.count}");
        var line = FormattableString.Invariant($"frames mean={_sum / _n:0.0} worst1%={_ms[_n - 1 - _n / 100]:0.0} longest={_ms[_n - 1]:0.0} main={(_sum - _present - _card) / _n:0.0} present={_present / _n:0.0} card={_card / _n:0.0} screen={screen:0.0} late={_held.Skip(2).Sum()} uneven={_uneven / _n:0.0} held={string.Join(',', held)} unfocused={_unfocused} gc={_garbage.Runs} garbage={_garbage.Bytes / 1e6:0.0} garbagemain={_garbage.Main / 1e6:0.0} sharpness={sharpness} window={wide}x{high} picture={drawnWide}x{drawnHigh}");
        (_n, _unfocused, _sum, _present, _card, _uneven, _garbage) = (0, 0, 0, 0, 0, 0, default);
        Array.Clear(_held);
        return line;
    }
}
