using CarPhysics;
using Online;

namespace CityCelTest;

/// <summary>
/// The hits on the cars of the traffic since each of them came into the world, as Bump says them, so that players who come later, or come back, see the same dents. They are kept while
/// nobody else plays too: somebody may come. No graphics.
/// </summary>
sealed class Dents
{
    const int Most = 60;                                 // of one car
    sealed class Bent(int came)
    {
        public readonly int Came = came;
        public readonly List<byte[]> Hits = [];
        public readonly List<long> Orders = [];          // of the first of them, see Told. Those behind were seen here, and the host hasn't sent them to all yet
    }
    readonly Dictionary<int, Bent> _all = [];

    /// <summary>came: the how manieth time that the car is in the world. False: it has as many as anybody keeps.</summary>
    public bool Keep(int number, int came, byte[] hit)
    {
        if (!Ask(number, came, hit)) return false;
        Settle(_all[number]);
        return true;
    }

    /// <summary>One that was seen here is shown, before it has its place among those that others saw.</summary>
    public bool Ask(int number, int came, byte[] hit)
    {
        var car = At(number, came);
        if (car.Hits.Count >= Most) return false;
        car.Hits.Add(hit);
        return true;
    }

    /// <summary>One that all are told. order: in which the host sent them. All keep them in that, because the same hits in another order give another car. own: it was seen here.
    /// Last: it is a new one after all others. Other: they are others now, or in another order.</summary>
    public (bool Last, bool Other) Told(int number, int came, byte[] hit, bool own, long order)
    {
        var car = At(number, came);
        int place = car.Orders.Count, asked = own ? car.Hits.FindIndex(place, h => h.AsSpan().SequenceEqual(hit)) : -1;
        while (place > 0 && car.Orders[place - 1] > order) place--;
        if (asked >= 0) car.Hits.RemoveAt(asked);
        car.Hits.Insert(place, hit);
        car.Orders.Insert(place, order);
        if (asked >= 0) return (false, asked > place);
        bool last = place == car.Hits.Count - 1;
        if (car.Hits.Count <= Most) return (last, !last);
        car.Hits.RemoveAt(Most);
        if (car.Orders.Count > Most) car.Orders.RemoveAt(Most);
        return (false, !last);
    }

    Bent At(int number, int came) => _all.TryGetValue(number, out var car) && car.Came == came ? car : _all[number] = new(came);

    static void Settle(Bent car) { while (car.Orders.Count < car.Hits.Count) car.Orders.Add(car.Orders.LastOrDefault()); }

    /// <summary>All that there are come before those of a new game with others, whose orders begin again.</summary>
    public void Begin()
    {
        foreach (var car in _all.Values) { car.Orders.Clear(); Settle(car); }
    }

    /// <summary>Told about a car whose hits are forgotten.</summary>
    public Action<int, int>? Forgot;

    /// <summary>That hit was none. False: nobody knew of it.</summary>
    public bool Remove(int number, int came, ReadOnlySpan<byte> hit)
    {
        if (!_all.TryGetValue(number, out var car) || car.Came != came) return false;
        for (int i = car.Hits.Count - 1; i >= 0; i--) if (hit.SequenceEqual(car.Hits[i])) { if (i < car.Orders.Count) car.Orders.RemoveAt(i); car.Hits.RemoveAt(i); return true; }
        return false;
    }

    public void Forget(int number, int came)
    {
        if (!_all.TryGetValue(number, out var car) || car.Came != came) return;
        _all.Remove(number);
        Forgot?.Invoke(number, came);
    }

    public IReadOnlyList<byte[]> Of(int number, int came) => _all.TryGetValue(number, out var car) && car.Came == came ? car.Hits : [];

    public static Blow Blow(in Bump b) => new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides);

    /// <summary>Those that all were told.</summary>
    public IEnumerable<byte[]> Known(int number, int came) => Of(number, came).Take(_all.TryGetValue(number, out var car) ? car.Orders.Count : 0);

    /// <summary>Forgets what was before that time.</summary>
    public void Now(int number, int came)
    {
        if (_all.TryGetValue(number, out var car) && car.Came != came) Forget(number, car.Came);
    }

    public void Clear() { foreach (var (number, car) in _all.ToArray()) Forget(number, car.Came); }
}
