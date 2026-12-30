using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>How thick the light atmosphere is, see FarAir. Begins: meters from the eye, nothing closer changes. Deep: after so many meters more, 63% of Most is reached.
/// Most: the share of the sky's color very far away, up to 1.</summary>
public readonly record struct Haze(float Begins, float Deep, float Most)
{
    public static readonly Haze Default = new(200, 2000, .42f);
    static readonly Haze None = new(1000, 4000, 0), Thick = new(0, 300, .95f);

    /// <summary>One number for all three: 0 is none, 1 the default, 2 clearly too much.</summary>
    public static Haze At(float level) => level <= 1 ? Between(None, Default, level) : Between(Default, Thick, level - 1);

    /// <summary>The level with as much of it very far away.</summary>
    public float Level => Most <= Default.Most ? Most / Default.Most : 1 + (Most - Default.Most) / (Thick.Most - Default.Most);

    public static Haze Between(Haze a, Haze b, float share) =>
        new(MathHelper.Lerp(a.Begins, b.Begins, share), a.Deep * MathF.Pow(b.Deep / a.Deep, share), MathHelper.Lerp(a.Most, b.Most, share));
}

/// <summary>The haze that the running game shows, for anything that wants another: at once, or gliding there.</summary>
public sealed class HazeNow
{
    Haze _from, _to = Haze.Default;
    float _passed, _seconds;

    public Haze Now { get; private set; } = Haze.Default;

    public void Set(Haze haze) => (Now, _to, _seconds) = (haze, haze, 0);

    /// <summary>From what shows now, also in the middle of another glide.</summary>
    public void Glide(Haze haze, float seconds) => (_from, _to, _passed, _seconds) = (Now, haze, 0, seconds);

    /// <summary>Every frame while the game runs.</summary>
    public void Step(float seconds)
    {
        if (Now == _to) return;
        _passed += seconds;
        Now = _passed >= _seconds ? _to : Haze.Between(_from, _to, MathHelper.SmoothStep(0, 1, _passed / _seconds));
    }
}
