using System.Numerics;
using CarPhysics;

namespace Traffic;

/// <summary>people.txt.</summary>
public sealed class PeopleSettings
{
    public float People, Seed, ComeAt, GoAt, Talkers, Afraid, Upset;

    public static PeopleSettings Parse(string text) => TextFile.Parse<PeopleSettings>(text, "people");
}

/// <summary>Who there is, as art/cast.py and art/moves.py make them. Walk: pictures of two steps. Speed: m/s, so that their feet stay where they are on the ground. Beat: how many pictures long each half of what they do after a fright is.</summary>
public sealed record PersonKind(string Name, int Walk, float Speed, int Beat)
{
    public static readonly PersonKind[] All =
    [
        new("hana", 8, 1.07f, 2), new("genzo", 8, .84f, 2), new("mika", 6, 2.36f, 2), new("tetsu", 8, 1.41f, 3),
        new("sato", 8, 2.02f, 2), new("tome", 8, .41f, 2), new("riku", 6, 1.44f, 3), new("nao", 8, 1.21f, 3),
    ];

    public const int PerSecond = 12, Leaps = 6;
    // ---- the numbers of the pictures, as their file has them
    public int Stand => Walk;
    public int Talk => Walk + 1;
    public int Leap => Walk + 3;
    public int After => Leap + Leaps;
    public string[] Pictures => [.. Enumerable.Range(0, Walk).Select(i => $"walk_{i}"), "stand_0", "talk_0", "talk_1", .. Enumerable.Range(0, Leaps).Select(i => $"leap_{i}"), "after_0", "after_1"];
}

public enum Does { Away, Walks, Waits, Talks, Leaps, Minds }

/// <summary>Somebody on a sidewalk, for whoever wants to follow them. People moves them.</summary>
public sealed class Person(int number, PersonKind kind)
{
    public readonly int Number = number;
    public readonly PersonKind Kind = kind;
    public Does Does { get; internal set; }
    /// <summary>Where their feet are, from 0,0, and the way that they look.</summary>
    public double X { get; internal set; }
    public double Y { get; internal set; }
    public float Z { get; internal set; }
    public float Heading { get; internal set; }
    /// <summary>Which of the pictures of their kind.</summary>
    public int Picture { get; internal set; }
    /// <summary>How often a car made them leap.</summary>
    public int Frights { get; internal set; }

    internal Walkway? Way;
    internal bool Back;                      // from B to A
    internal float S, Ground;
    internal float Aside, AsideTo;           // 0 on their line, 1 on the other one
    internal long Until, Since;              // steps
    internal Person? With;
    // ---- a leap: from where to where, and how high
    internal double FromX, FromY, ToX, ToY;
    internal float Takes, High;
}
