namespace CityCelTest;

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

    /// <summary>After a frame that took so long, in ms. present: of that until the screen took it, card: until the card had few enough left to draw. Gives the line when it is time for one.
    /// sharpness: as chosen. wide, high: the window. drawnWide, drawnHigh: the picture that the scene and the dials were really drawn into, which the window shows at its own size.
    /// screen: ms that the screen shows one picture for, see ScreenFacts.cs. focus: whether the window had it, because MonoGame sleeps in every frame of one without (InactiveSleepTime).</summary>
    public string? Add(double ms, double present, double card, float sharpness, int wide, int high, int drawnWide, int drawnHigh, double screen = 1000 / 60.0, bool focus = true)
    {
        _sum += _ms[_n++] = ms;
        (_present, _card) = (_present + present, _card + card);
        if (!double.IsNaN(_before)) _uneven += Math.Abs(ms - _before);          // the first of a game has none before it
        _before = ms;
        if (!focus) _unfocused++;
        _held[(int)Math.Min(ms / screen + .5, _held.Length - 1)]++;
        if (_sum < Each && _n < _ms.Length) return null;
        Array.Sort(_ms, 0, _n);
        var held = _held.Select((count, i) => (count, i)).Where(h => h.count > 0).Select(h => $"{h.i}{(h.i == _held.Length - 1 ? "+" : "")}:{h.count}");
        var line = FormattableString.Invariant($"frames mean={_sum / _n:0.0} worst1%={_ms[_n - 1 - _n / 100]:0.0} longest={_ms[_n - 1]:0.0} main={(_sum - _present - _card) / _n:0.0} present={_present / _n:0.0} card={_card / _n:0.0} screen={screen:0.0} late={_held.Skip(2).Sum()} uneven={_uneven / _n:0.0} held={string.Join(',', held)} unfocused={_unfocused} sharpness={sharpness} window={wide}x{high} picture={drawnWide}x{drawnHigh}");
        (_n, _unfocused, _sum, _present, _card, _uneven) = (0, 0, 0, 0, 0, 0);
        Array.Clear(_held);
        return line;
    }
}
