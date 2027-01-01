namespace CityCelTest;

/// <summary>How long the frames take while someone plays, for the recording: a line for each ten seconds, also when none sticks out. The mean and the worst count. A median hides frames that pile up.</summary>
public sealed class FrameTimes
{
    const double Each = 10_000;
    readonly double[] _ms = new double[4096];
    double _sum, _present, _card;
    int _n;

    /// <summary>After a frame that took so long, in ms. present: of that until the screen took it, card: until the card had few enough left to draw. Gives the line when it is time for one.
    /// sharpness: as chosen. wide, high: the window. drawnWide, drawnHigh: the picture that the scene, the mirror and the dials were really drawn into, which the window shows at its own size.</summary>
    public string? Add(double ms, double present, double card, float sharpness, int wide, int high, int drawnWide, int drawnHigh)
    {
        _sum += _ms[_n++] = ms;
        (_present, _card) = (_present + present, _card + card);
        if (_sum < Each && _n < _ms.Length) return null;
        Array.Sort(_ms, 0, _n);
        var line = FormattableString.Invariant($"frames mean={_sum / _n:0.0} worst1%={_ms[_n - 1 - _n / 100]:0.0} longest={_ms[_n - 1]:0.0} main={(_sum - _present - _card) / _n:0.0} present={_present / _n:0.0} card={_card / _n:0.0} sharpness={sharpness} window={wide}x{high} picture={drawnWide}x{drawnHigh}");
        (_n, _sum, _present, _card) = (0, 0, 0, 0);
        return line;
    }
}
