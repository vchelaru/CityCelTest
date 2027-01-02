namespace CityGen;

/// <summary>What a level crossing shows. Lit: which of its two lamps, 1 for the left one as its driver sees it, 2 for the right one, 0 when both are off. Down: how far its barriers are, 0 to 1. Left: the same of those on the left of each driver, which come down first, so that whoever is on the rails still gets out.</summary>
public readonly record struct Warning(int Lit, double Down, double Left)
{
    const double Blinks = 35, Falls = 5, Later = 4, Falling = 6, Rises = 1, Rising = 4, Beat = .5;       // s: lamps before the train, barriers after the lamps, the right ones after the left; and after the train
    /// <summary>s: from so long before a train comes until so long after it has left, it shows something.</summary>
    public const double Before = Blinks, After = Rises + Rising;
    /// <summary>s: from so long before a train comes its barriers are down.</summary>
    public const double Closed = Blinks - Falls - Later - Falling;

    /// <summary>At t, for a train that is on the crossing from the one time to the other.</summary>
    internal static Warning Of(double t, double from, double to)
    {
        double since = t - (from - Blinks);
        if (since < 0 || t > to + Rises + Rising) return default;
        if (t > to + Rises) return 1 - (t - to - Rises) / Rising is var up ? new(0, up, up) : default;
        return new((int)(since / Beat) % 2 + 1, Math.Clamp((since - Falls - Later) / Falling, 0, 1), Math.Clamp((since - Falls) / Falling, 0, 1));
    }
}

/// <summary>
/// When the train of a railway is where. All of it follows from the seconds of the drive, so a recorded drive meets the same train. It comes from one end of the rails, stands at the
/// station if there is one, and leaves at the other end. At 0 it stands at the station.
/// </summary>
public sealed class Timetable : IWarns
{
    /// <summary>Its cars, m from the middle of one to the next, and half of one.</summary>
    public const int Cars = 3;
    public const double Apart = 14.5, Half = 7;
    /// <summary>From the nose of the first car to the end of the last.</summary>
    public const double Long = (Cars - 1) * Apart + 2 * Half;
    const double Fast = 14, Rate = 1, Stands = 20, Gap = 60;          // m/s, m/s², and s: at the station, and without a train
    readonly Railway _line;
    readonly double _stop, _stay, _comes, _goes, _period;
    readonly int _way;
    readonly (double From, double To)[] _shut;

    public Timetable(Railway line)
    {
        _line = line;
        (_stop, _way) = line.Stop ?? ((line.Line.A + line.Line.B) / 2, 1);
        _stay = line.Stop == null ? 0 : Stands;
        // of its first car, from where it stops: when that one is on the rails, and when the last one no more
        double first = _way > 0 ? line.Line.A : line.Line.B, last = _way > 0 ? line.Line.B : line.Line.A;
        (_comes, _goes) = (At((first - _stop) * _way + Half), At((last - _stop) * _way - Half + (Cars - 1) * Apart));
        _period = _goes - _comes + Gap;
        _shut = line.Crossings.Select(c => (c.V - _stop) * _way is var x ? (At(x - c.Along - Half), At(x + c.Along + Half + (Cars - 1) * Apart)) : default).ToArray();
    }

    /// <summary>Seconds from one train to the next.</summary>
    public double Period => _period;

    /// <summary>Counted from when it arrives at the station, for the train that comes, is there, or has just left.</summary>
    double Now(double seconds)
    {
        double t = (seconds + (_stay > 0 ? 0 : _period / 2)) % _period;
        return t > _goes + Gap / 2 ? t - _period : t;
    }

    /// <summary>When its first car is so many meters behind where it stops, or before it.</summary>
    double At(double far)
    {
        double way = Math.Abs(far), full = Fast * Fast / Rate / 2;
        double takes = _stay == 0 ? way / Fast : way < full ? Math.Sqrt(2 * way / Rate) : Fast / Rate + (way - full) / Fast;
        return far < 0 ? -takes : _stay + takes;
    }

    /// <summary>How far its first car is from where it stops, and how fast it is.</summary>
    (double Far, double Speed) Moves(double t)
    {
        double time = t < 0 ? -t : Math.Max(t - _stay, 0), begins = _stay == 0 ? 0 : Fast / Rate;
        var (far, speed) = time < begins ? (Rate * time * time / 2, Rate * time) : (begins * Fast / 2 + (time - begins) * Fast, Fast);
        return (t < 0 ? -far : far, speed);
    }

    /// <summary>Where a car of the train is, in the plan's coordinates, on its two axles: they stand in the bend, and it is straight. The way it drives, and its speed. Null when it isn't there.</summary>
    public (double X, double Y, double WayX, double WayY, double Speed)? Car(int number, double seconds)
    {
        const double axle = 4.4;
        double t = Now(seconds);
        if (t < _comes || t > _goes) return null;
        var (far, speed) = Moves(t);
        double v = _stop + _way * (far - number * Apart);
        if (v < _line.Line.A + Half - .01 || v > _line.Line.B - Half + .01) return null;
        var (ax, ay) = _line.Line.At(v + _way * axle, 0);
        var (bx, by) = _line.Line.At(v - _way * axle, 0);
        double length = Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
        return ((ax + bx) / 2, (ay + by) / 2, (ax - bx) / length, (ay - by) / length, speed);
    }

    /// <summary>One of the railway's crossings, by its number.</summary>
    public Warning At(int crossing, double seconds)
    {
        var (from, to) = _shut[crossing];
        return Warning.Of(Now(seconds), from, to);
    }
}
