namespace Online;

/// <summary>How often something may happen: so many times a second, and up to most at once after a quiet time.</summary>
public struct Rate(double perSecond, double most)
{
    double _has = most, _at = double.NegativeInfinity;

    /// <summary>Whether it may now. If so, that counts.</summary>
    public bool May(double now, double counts = 1)
    {
        _has = Math.Min(_has + Math.Max(now - _at, 0) * perSecond, most);
        _at = now;
        if (_has < counts) return false;
        _has -= counts;
        return true;
    }
}

/// <summary>What one player may say, for each kind. Whoever sends keeps to it. The host leaves out what is over it, with some room because packets come in bunches, and the others with more, so that only the host ever cuts and all have the same.</summary>
sealed class Limits
{
    readonly Rate[] _rates;
    int _hits;                                          // since the car was whole

    /// <summary>more: times what an honest player says.</summary>
    public Limits(double more)
    {
        Rate Of(double perSecond, double most) => new(perSecond * more, most * more);
        _rates = new Rate[(int)Kind.Goes + 1];
        _rates[(int)Kind.Car] = Of(1, 4);
        _rates[(int)Kind.Hit] = Of(10, 100);
        _rates[(int)Kind.Paint] = _rates[(int)Kind.Load] = Of(1, 4);
        _rates[(int)Kind.Shove] = Of(10, 20);
        _rates[(int)Kind.Sky] = Of(4, 8);
        _rates[(int)Kind.Strike] = Of(3, 6);
        _rates[(int)Kind.Files] = Of(1, 4);
        _rates[(int)Kind.Dent] = Of(10, 60);
        _rates[(int)Kind.Mends] = Of(20, 100);
        _rates[(int)Kind.Blaze] = Of(1, 3);
        _rates[(int)Kind.Event] = Of(8, 16);
        _rates[(int)Kind.Knock] = Of(10, 20);
        _rates[0] = Of(20, 40);                         // all that are Passed, together
        _rates[(int)Kind.Comes] = _rates[(int)Kind.Goes] = Of(1, 8);
    }

    /// <summary>old: from before somebody came, so all of it arrives at once.</summary>
    public bool May(Kind kind, double now, bool old = false)
    {
        if (kind >= Kind.Passed) return (int)kind < 128 && _rates[0].May(now);
        if (kind == 0 || (int)kind >= _rates.Length) return false;
        if (kind == Kind.Hit && _hits >= Party.MostHits) return false;
        if (!(old && kind is Kind.Hit or Kind.Dent or Kind.Mends or Kind.Blaze) && !_rates[(int)kind].May(now)) return false;
        if (kind == Kind.Car) _hits = 0;
        if (kind == Kind.Hit) _hits++;
        return true;
    }
}
