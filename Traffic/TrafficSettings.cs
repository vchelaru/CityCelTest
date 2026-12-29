using CarPhysics;

namespace Traffic;

/// <summary>traffic.txt.</summary>
public sealed class TrafficSettings
{
    public float Cars, Seed;
    public float ComeAt, GoAt;
    public float Speed, FarTrips, StayLeast, StayMost, WayAround;

    public static TrafficSettings Parse(string text) => TextFile.Parse<TrafficSettings>(text, "traffic");
}

/// <summary>Random numbers that come out the same for the same seed.</summary>
struct Luck(ulong seed)
{
    ulong _state = seed * 0x9E3779B97F4A7C15 + 1;
    ulong Next()
    {
        ulong z = _state += 0x9E3779B97F4A7C15;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }
    public int Below(int n) => (int)(Next() % (ulong)n);
    public float Share() => (Next() >> 40) / (float)(1 << 24);
    public float Between(float a, float b) => a + (b - a) * Share();
}
