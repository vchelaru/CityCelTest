namespace Online;

/// <summary>
/// Shows the car of another player, whose poses come unevenly and not all of them: a little late, between two that are there. When the next one is missing, the car goes on as it did
/// for a moment and then stands. It never jumps, unless it was put somewhere.
/// </summary>
public sealed class Smooth
{
    /// <summary>Seconds behind the fastest packets, and how long a car goes on without any.</summary>
    public const double Late = .1, Goes = .25;
    /// <summary>The same as Goes, for one whose news come less often.</summary>
    public double GoesOn = Goes;
    const double Fades = .1;                                            // s in which a wrong guess is made up for
    const int Most = 32;

    readonly List<(double At, Pose Pose)> _poses = new(Most);           // by the clock of whoever sent them
    readonly double[] _took = new double[64];                           // of the last packets: from that clock to the one here
    int _count;
    uint _stamp;
    double _behind, _now = double.NaN, _lead;                           // _lead: as Lead, but it takes its time
    bool _appears;                                                      // where nobody saw it before, so nobody sees it jump
    (double X, double Y, float Height, float Heading) _off;             // from the poses to what is shown

    /// <summary>Seconds that its packets take to come here.</summary>
    public double Delay;
    /// <summary>1: shown where it should be by now, guessed from the last pose. 0: Late, and exactly where it was.</summary>
    public double Lead;
    const double Close = 60, Faster = .1;                               // m, inside of which Lead is 1; and by how much of the time what is shown may go faster or slower: nobody sees it

    /// <summary>Sets Lead. far: m from the car here, which drives with that speed. It takes a while from 0 to 1, and is done before the two can meet.</summary>
    public void Meets(double far, double speed) => Lead = far < Close + (speed + Newest.Velocity.Length()) * (Late + Delay) / Faster ? 1 : 0;

    /// <summary>What is shown now, by the clock of whoever sent it.</summary>
    double Shown => _now - _behind;
    public bool Any => _poses.Count > 0;
    /// <summary>The last pose that has come, which nobody sees yet.</summary>
    public Pose Newest => _poses[^1].Pose;
    /// <summary>Whether what happened there at this moment is seen here now.</summary>
    public bool Sees(uint stamp) => !Any || _poses[^1].At + (int)(stamp - _stamp) / 1000.0 <= Shown;

    /// <summary>
    /// What the clock there shows now, in seconds, by the fastest of the last packets: one that comes late after a hiccup changes nothing, and neither does a long frame on either
    /// computer. It is behind by what the fastest packet took, some hundredths of a second. Null without any packet.
    /// </summary>
    public double? There(double now)
    {
        if (!Any) return null;
        double least = double.MaxValue;
        for (int i = 0; i < Math.Min(_count, _took.Length); i++) least = Math.Min(least, _took[i]);
        return now - least;
    }

    /// <summary>stamp: when it was, in milliseconds of the clock there.</summary>
    public void Take(uint stamp, in Pose pose, double now)
    {
        double at = stamp / 1000.0;
        if (Any)
        {
            int since = (int)(stamp - _stamp);
            if (since is <= 0 and > -10000) return;                     // came twice, or too late
            if (since is > 0 and < 10000) at = _poses[^1].At + since / 1000.0;
            else { _poses.Clear(); _count = 0; }
        }
        bool first = !Any;
        _took[_count++ % _took.Length] = now - at;
        bool guessed = !first && Shown > _poses[^1].At, put = !first && pose.Put != Newest.Put;
        var before = guessed ? Raw(Shown) : default;
        if (_poses.Count == Most) _poses.RemoveAt(0);
        _poses.Add((at, pose));
        _stamp = stamp;
        if (first) (_behind, _now, _off, _appears) = (now - at + Late, now, default, true);
        else if (put) (_off, _appears) = (default, true);
        else if (guessed)
        {
            var after = Raw(Shown);
            _off = (_off.X + before.X - after.X, _off.Y + before.Y - after.Y, _off.Height + before.Height - after.Height, _off.Heading + MathF.IEEERemainder(before.Heading - after.Heading, MathF.Tau));
        }
    }

    /// <summary>To draw now. Only when there is any.</summary>
    public Pose Show(double now)
    {
        double passed = Math.Max(now - _now, 0), faster = Faster * passed;
        _lead = _appears ? Lead : _lead + Math.Clamp(Lead - _lead, -faster / (Late + Delay), faster / (Late + Delay));
        double should = _took.AsSpan(0, Math.Min(_count, _took.Length)) is var took && took.Length > 0 ? Least(took) + Late * (1 - _lead) - Delay * _lead : _behind, wrong = should - _behind;
        _now = now;
        _behind += _appears || Math.Abs(wrong) > .3 ? wrong : Math.Clamp(wrong, -faster, faster);                  // more: its clock is another one
        _appears = false;
        float left = MathF.Exp(-(float)(passed / Fades));
        _off = (_off.X * left, _off.Y * left, _off.Height * left, _off.Heading * left);
        var p = Raw(Shown);
        return p with { X = p.X + _off.X, Y = p.Y + _off.Y, Height = p.Height + _off.Height, Heading = p.Heading + _off.Heading };
    }

    static double Least(ReadOnlySpan<double> all)
    {
        double least = all[0];
        foreach (double v in all) least = Math.Min(least, v);
        return least;
    }

    Pose Raw(double at)
    {
        int i = _poses.Count - 1;
        while (i >= 0 && _poses[i].At > at) i--;
        if (i < 0) return _poses[0].Pose;
        var (from, a) = _poses[i];
        if (i == _poses.Count - 1) return a.Later((float)Math.Min(at - from, GoesOn));
        var (to, b) = _poses[i + 1];
        return a.Put != b.Put ? a : Pose.Between(a, b, (float)(to - from), (float)((at - from) / (to - from)));
    }
}
