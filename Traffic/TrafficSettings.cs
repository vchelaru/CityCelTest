using CarPhysics;

namespace Traffic;

/// <summary>traffic.txt.</summary>
public sealed class TrafficSettings
{
    public float Cars, Seed;
    // recordings from before there was a limit have none of these, and 0 is none
    [Optional] public float TownEach, FreewayEach, RoadEach;
    // nor any of these
    [Optional] public float DeliveryTrucks, WreckedAt;
    public float ComeAt, GoAt;
    public float Speed, FarTrips, StayLeast, StayMost, WayAround;

    public static TrafficSettings Parse(string text) => TextFile.Parse<TrafficSettings>(text, "traffic");
}

/// <summary>Random numbers that come out the same for the same seed.</summary>
struct Luck(ulong seed)
{
    // mixed first: from the plain seed, the next one would give the same numbers one place later
    ulong _state = Mix(seed + 0x9E3779B97F4A7C15);
    ulong Next() => Mix(_state += 0x9E3779B97F4A7C15);
    static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }
    public int Below(int n) => (int)(Next() % (ulong)n);
    public float Share() => (Next() >> 40) / (float)(1 << 24);
    public float Between(float a, float b) => a + (b - a) * Share();
}
