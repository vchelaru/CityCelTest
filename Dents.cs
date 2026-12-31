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
    readonly Dictionary<int, (int Came, List<byte[]> Hits)> _all = [];

    /// <summary>came: the how manieth time that the car is in the world. False: it has as many as anybody keeps.</summary>
    public bool Keep(int number, int came, byte[] hit)
    {
        if (!_all.TryGetValue(number, out var car) || car.Came != came) _all[number] = car = (came, []);
        if (car.Hits.Count >= Most) return false;
        car.Hits.Add(hit);
        return true;
    }

    /// <summary>Told about a car whose hits are forgotten.</summary>
    public Action<int, int>? Forgot;

    /// <summary>That hit was none. False: nobody knew of it.</summary>
    public bool Remove(int number, int came, ReadOnlySpan<byte> hit)
    {
        if (!_all.TryGetValue(number, out var car) || car.Came != came) return false;
        for (int i = car.Hits.Count - 1; i >= 0; i--) if (hit.SequenceEqual(car.Hits[i])) { car.Hits.RemoveAt(i); return true; }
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

    /// <summary>Forgets what was before that time.</summary>
    public void Now(int number, int came)
    {
        if (_all.TryGetValue(number, out var car) && car.Came != came) Forget(number, car.Came);
    }

    public void Clear() { foreach (var (number, car) in _all.ToArray()) Forget(number, car.Came); }
}
