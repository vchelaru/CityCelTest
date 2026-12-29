using System.Numerics;
using CarPhysics;

namespace Traffic;

/// <summary>The blinkers: which way a car is about to go, from its route.</summary>
public sealed partial class Cars
{
    const float Early = 30, Before = 3, Queue = 60;       // m before it, or as many seconds, and m when it stands in the queue there
    const float Leaving = 2;                              // seconds that a parked car blinks before it pulls out

    void Signal(TrafficCar c)
    {
        var (side, what) = Goes(c);
        if (side != 0 && side != c.Signal) c.SignalSince = _step;
        (c.Signal, c.SignalFor) = (side, what);
    }

    /// <summary>Is its lamp lit now? Each has its own beat, about 1.5 times a second, that begins with the light on.</summary>
    public bool Lit(TrafficCar c)
    {
        int beat = (int)(.62f / Step) + c.Number * 7 % 11;      // steps
        return c.Signal != 0 && (_step - c.SignalSince) % beat < beat * .55f;
    }

    (int Side, Link? For) Goes(TrafficCar c)
    {
        if (c.Doing == Doing.Parked) return _step >= c.Until - (long)(Leaving / Step) && c.Goal is { } space ? (Sideways(space.Out), space.Out) : default;
        if (c.Doing != Doing.Driving) return default;
        var on = c.Route[c.At];
        if (on.Aside.Side != 0)
        {
            if (c.Swings.Count > 0 || c.S < on.Aside.Back) return (on.Aside.Side, on);
            if (c.S < on.Aside.End) return (-on.Aside.Side, on);
        }
        // a parked car sets off from the end of the way into its space
        else if (on.Kind == LinkKind.In && c.S >= on.Length && c.At + 1 < c.Route.Count) return (Way(c.Route[c.At + 1]), c.Route[c.At + 1]);
        else if (Way(on) is var now && now != 0) return (now, on);
        // its rear wheels are still in the last one
        if (c.At > 0 && c.S < -c.Kind.Rear && Way(c.Route[c.At - 1]) is var last && last != 0) return (last, c.Route[c.At - 1]);
        float to = on.Length - c.S - c.Kind.Nose, reach = Math.Max(Early, c.Speed * Before);
        for (int i = c.At + 1; i < c.Route.Count && to < Queue; to += c.Route[i++].Length)
        {
            var l = c.Route[i];
            if (Way(l) is var side && side != 0) return to < reach || c.Speed < 1 || l == c.SignalFor ? (side, l) : default;
            if (l is { Kind: LinkKind.Turn, Crossing.Plain: false }) break;         // whoever sees it would think of this crossing
        }
        return default;
    }

    /// <summary>1 when cars on this link go to the left, -1 to the right, 0 when they follow the road.</summary>
    static int Way(Link l) => l.Kind switch
    {
        LinkKind.Turn => l.Crossing!.Plain ? 0 : l.Side,
        LinkKind.Lane => 0,
        _ => Sideways(l),
    };

    /// <summary>To which side of its beginning it ends.</summary>
    static int Sideways(Link l)
    {
        var way = l.Way(0);
        var d = l.At(l.Length) - l.At(0);
        return Math.Sign(way.X * d.Y - way.Y * d.X);
    }
}
