namespace CityGen;

/// <summary>
/// Choices for one thing, drawn from its own fixed ID. Nothing is shared, so changing one part of the plan never rerolls another.
/// </summary>
public readonly struct Dice(string id)
{
    readonly string _id = id;

    ulong Roll(string what)
    {
        ulong h = 14695981039346656037;
        foreach (char c in _id) h = (h ^ c) * 1099511628211;
        h = (h ^ '|') * 1099511628211;
        foreach (char c in what) h = (h ^ c) * 1099511628211;
        h = (h ^ h >> 30) * 0xBF58476D1CE4E5B9;
        h = (h ^ h >> 27) * 0x94D049BB133111EB;
        return h ^ h >> 31;
    }

    public double Unit(string what) => (Roll(what) >> 11) / (double)(1UL << 53);
    public bool Chance(string what, double p) => Unit(what) < p;
    public int Below(string what, int n) => (int)(Roll(what) % (ulong)n);
    public T Of<T>(string what, params T[] list) => list[Below(what, list.Length)];

    /// <summary>Even neighbors draw from the even entries and odd ones from the odd, so two in a row never match. With a single entry all are the same.</summary>
    public T Alternate<T>(string what, int index, params T[] list)
    {
        int odd = index & 1, choices = (list.Length + 1 - odd) / 2;
        return choices == 0 ? list[0] : list[Below(what, choices) * 2 + odd];
    }
}
