namespace CityGen;

/// <summary>When the level crossings of a town's railway are shut, by their number, at the seconds of the drive.</summary>
public interface IWarns
{
    Warning At(int crossing, double seconds);
}

/// <summary>The level crossings of a railway over the land, for its trains: any number of them, both ways. Those of a town that it runs through, or those of the roads over the land.</summary>
public sealed class RailCrossings : IWarns
{
    readonly double _period;
    readonly (double From, double Until)[][] _taken;                // of each crossing, in one period

    RailCrossings(double period, (double From, double Until)[][] taken) => (_period, _taken) = (period, taken);

    /// <summary>town: one of line.Towns. x, y: where that town stands.</summary>
    internal static RailCrossings Of(RailLine line, RailTimes times, (int Hub, double From, double To, int Way) town, Railway rails, double x, double y) => new(times.Period, rails.Crossings.Select(c =>
    {
        var (atX, atY) = rails.Line.At(c.V, 0);
        double at = line.Line.Near(atX + x, atY + y, town.Way > 0 ? town.From + c.V - rails.Line.A : town.To - c.V + rails.Line.A);
        return Shut(times, at - c.Along, at + c.Along);
    }).ToArray());

    internal static RailCrossings Of(RailLine line) =>
        new(line.Times?.Period ?? 1, line.Crossings.Select(c => line.Times is { } times ? Shut(times, c.Meet.S - c.Along, c.Meet.S + c.Along) : []).ToArray());

    /// <summary>When a train is between two places of the line.</summary>
    static (double From, double Until)[] Shut(RailTimes times, double a, double b)
    {
        var joined = new List<(double From, double Until)>();
        // it stays shut from one train to another that follows it closely
        foreach (var (from, until) in times.Taken(a, b))
            if (joined.Count > 0 && from - Warning.Before < joined[^1].Until + Warning.After) joined[^1] = (joined[^1].From, until); else joined.Add((from, until));
        if (joined.Count > 1 && joined[0].From + times.Period - Warning.Before < joined[^1].Until + Warning.After) { joined[^1] = (joined[^1].From, joined[0].Until + times.Period); joined.RemoveAt(0); }
        return joined.ToArray();
    }

    public Warning At(int crossing, double seconds)
    {
        double t = seconds - Math.Floor(seconds / _period) * _period;
        foreach (var (from, until) in _taken[crossing])
            for (int turn = -1; turn <= 1; turn++)
                if (Warning.Of(t + turn * _period, from, until) is var now && now != default) return now;
        return default;
    }
}
