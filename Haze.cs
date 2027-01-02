using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>How thick the light atmosphere is, see FarAir. Begins: meters from the eye, nothing closer changes. Deep: after so many meters more, 63% of Most is reached.
/// Most: the share of the sky's color very far away, up to 1.</summary>
public readonly record struct Haze(float Begins, float Deep, float Most)
{
    public static readonly Haze Default = new(0, 550, .45f);
    internal static readonly Haze None = new(1000, 4000, 0), Thick = new(0, 300, .95f);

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

    /// <summary>Where a glide goes, or else what is there now.</summary>
    public Haze To => _to;

    /// <summary>From what shows now, also in the middle of another glide.</summary>
    public void Glide(Haze haze, float seconds) => (_from, _to, _passed, _seconds) = (Now, haze, 0, seconds);

    float _damp, _washed, _thin = 1;
    RainPlan _rain = new();

    /// <summary>In a tunnel the haze of the rain begins where the roof ends, so many meters ahead.</summary>
    public float Covered;

    /// <summary>The share of Now that the picture shows where a second, far haze does the rest, see CloudPlan.Distance. The haze of the rain stays whole.</summary>
    public float Near = 1;

    /// <summary>What the picture shows: Now, thicker while it rains, and clearer for a while after it. Now itself never changes with the rain.</summary>
    public Haze Shown
    {
        get
        {
            var clear = Haze.Between(Now with { Most = Now.Most * Near }, Haze.None, _rain.Clears * _washed * (1 - _damp));
            if (_damp == 0) return clear;
            // no rain makes it thinner than it is without
            var wet = Haze.Between(clear, _rain.Haze, Wet * _thin);
            float begins = MathHelper.Lerp(clear.Begins, _rain.Haze.Begins, OnClouds);      // close by first, or light rain would have none where the drops end
            return new(Math.Min(clear.Begins, begins) + Covered * Wet, Math.Min(clear.Deep, wet.Deep), Math.Max(clear.Most, wet.Most));
        }
    }

    /// <summary>How much of the haze of a downpour there is, 0 to 1.</summary>
    public float Wet => _damp;

    /// <summary>The share of it on the clouds: nearly all of what lies on the land early in the rain, as where it begins.</summary>
    public float OnClouds => 1 - MathF.Pow(1 - Wet * _thin, 4);

    /// <summary>How much of the open sky at the horizon the haze hides while it rains: what it hides of the farthest land, as soon as the rain shows. 0: it is dry, and the horizon has the color of the haze by itself.</summary>
    public float OnSky => MathHelper.SmoothStep(0, 1, Math.Min(Wet / .25f, 1)) * Shown.Most * (1 + FarAir.Low(Shown).X);

    /// <summary>As after a long time with this much rain, 0 to 1. thin: the share of the rain's haze that what falls has.</summary>
    public void Settle(float rain, RainPlan plan, float thin = 1) => (_damp, _washed, _rain, _thin) = (plan.Shows(rain), rain, plan, thin);

    /// <summary>How much of the rain's haze there is, and of the clear air after it, 0 to 1.</summary>
    public (float Damp, float Washed) Air => (_damp, _washed);
    /// <summary>As much of both as Air said then.</summary>
    public void Settle((float Damp, float Washed) air, RainPlan plan, float thin = 1) => (_damp, _washed, _rain, _thin) = (air.Damp, air.Washed, plan, thin);

    /// <summary>Every step of the car. rain: how hard it falls, 0 to 1.</summary>
    public void Weather(float seconds, float rain, RainPlan plan, float thin = 1)
    {
        _rain = plan;
        float by = seconds / plan.Comes;
        // what shows glides. The rain itself would bring a tenth of the haze in the first step, as a light rain already shows much of it
        float shows = plan.Shows(rain);
        _thin = _damp == 0 ? thin : thin > _thin ? Math.Min(_thin + by, thin) : Math.Max(_thin - by, thin);
        _damp = shows > _damp ? Math.Min(_damp + by, shows) : Math.Max(_damp - by, shows);
        _washed = rain > 0 ? Math.Max(_washed, Math.Min(_washed + by, rain)) : Math.Max(_washed - seconds / plan.Stays, 0);
    }

    /// <summary>Every frame while the game runs.</summary>
    public void Step(float seconds)
    {
        if (Now == _to) return;
        _passed += seconds;
        Now = _passed >= _seconds ? _to : Haze.Between(_from, _to, MathHelper.SmoothStep(0, 1, _passed / _seconds));
    }
}
