namespace CityCelTest;

/// <summary>The weather at one moment. Much: how cloudy, 0 to 1. Wind: of the clouds, in m/s. Rain: 0 none, 1 a downpour. Lightning: the share of lightning.txt's flashes. Hail: what falls is hail. Turn: degrees that the wind is turned from the way of clouds.txt, to the left.</summary>
public readonly record struct WeatherNow(float Much, float Wind, float Rain, float Lightning = 0, bool Hail = false, float Turn = 0)
{
    public static WeatherNow Between(in WeatherNow a, in WeatherNow b, float share) =>
        new(float.Lerp(a.Much, b.Much, share), float.Lerp(a.Wind, b.Wind, share), float.Lerp(a.Rain, b.Rain, share), float.Lerp(a.Lightning, b.Lightning, share), b.Hail, float.Lerp(a.Turn, b.Turn, share));
}

/// <summary>The states of the free weather, in the order of their steps: up to Overcast one after the other, from there to LightRain or to Wind, and a storm only through Wind.</summary>
public enum WeatherState { Clear, Fair, Cloudy, Overcast, Wind, LightRain, Rain, Storm }

/// <summary>What a day of the month's deck is.</summary>
public enum WeatherKind { Fine, Cloudy, Grey, LightRain, Rain, Storm }

/// <summary>
/// One day of the plan. Strength: 0 mild, 1 normal, 2 strong, of a day with rain. Hail: its storm has a burst of it. From: the hour at which the clouds begin to build.
/// Peak, Ends: the hours of the peak, or of the rain on a wet day. Clear: the hour by which the sky is open again. Turn: as WeatherNow.Turn, at noon. A fine day has no hours.
/// </summary>
public readonly record struct WeatherDay(WeatherKind Kind, int Strength, bool Hail, float From, float Peak, float Ends, float Clear, float Turn)
{
    public bool Wet => Kind >= WeatherKind.LightRain;
}

/// <summary>How much of the clouds' wind blows at the ground, as the line "ground" of clouds.txt says: Share of it while the clouds are no faster than From, growing to all of it at To.</summary>
public readonly record struct GroundWind(float Share, float From, float To)
{
    /// <summary>The share under clouds that fast.</summary>
    public float Of(float speed) => float.Lerp(Share, 1, Math.Clamp((speed - From) / (To - From), 0, 1));

    /// <summary>The wind at the ground under clouds that fast, in m/s.</summary>
    public float Under(float speed) => speed * Of(speed);

    /// <summary>How fast the clouds are over such a wind at the ground, in m/s.</summary>
    public float Over(float ground)
    {
        if (ground >= To) return ground;
        float low = 0, high = To;
        for (int i = 0; i < 40; i++)
        {
            float middle = (low + high) / 2;
            if (middle * Of(middle) < ground) low = middle; else high = middle;
        }
        return high;
    }
}

/// <summary>
/// The weather that changes by itself: what it is on a day and at an hour follows from a seed alone, without memory, so every computer and every run has the same.
/// A month is 30 days and one shuffled deck: 20 fine days, 5 cloudy, 1 grey, 2 with light rain, 1 with rain and 1 storm. No graphics.
/// </summary>
public sealed class WeatherPlan
{
    public const int Month = 30;
    /// <summary>How many of each kind a month has, in the order of WeatherKind.</summary>
    public static readonly int[] Deck = [20, 5, 1, 2, 1, 1];
    /// <summary>What free weather never exceeds: the wind at the ground in m/s, and the rain.</summary>
    public const float MostWind = 14, MostRain = .6f;
    /// <summary>One storm of so many has hail: one month in each such row of months.</summary>
    public const int HailEvery = 4;
    /// <summary>How thick hail is beside the rain of its storm, so that only small grains fall. And lightning strikes no closer than so many meters.</summary>
    public const float HailOfRain = .65f, FlashesFrom = 1500;
    /// <summary>The wind is turned by up to so many degrees from that of clouds.txt, another way every day.</summary>
    public const float Turns = 60;

    const float Hour = 1, StateTakes = .5f;                                 // hours that the first hour of a day and a change of a wet state take
    const float TurnsFrom = 19, TurnsUntil = 5;                             // the hours of the night in which the wind turns to the next day's
    static readonly float[] StormWind = [8, 11, MostWind];                  // at the ground at the storm's peak, by strength; never more than its line in clouds.txt
    static readonly float[] StormRain = [.35f, .475f, MostRain], RainOfRain = [.3f, .4f, .5f], RainOfLight = [.15f, .2f, .25f];

    readonly WeatherNow[] _states;
    readonly WeatherNow[][] _storm = new WeatherNow[3][];                         // the wet states and the wind of a storm's day, by strength
    readonly byte[][] _months = [new byte[Month], new byte[Month]];         // the two months looked at last
    readonly (int Seed, int Month)[] _of = [(0, -1), (0, -1)];
    int _last;

    public GroundWind Ground { get; }

    /// <summary>states: one for each WeatherState, as the lines "weather" of clouds.txt say.</summary>
    public WeatherPlan(WeatherNow[] states, GroundWind ground)
    {
        if (states.Length != 8) throw new ArgumentException("a state is missing");
        (_states, Ground) = ((WeatherNow[])states.Clone(), ground);
        var storm = states[(int)WeatherState.Storm];
        float still = states[(int)WeatherState.Overcast].Wind, most = Math.Min(ground.Under(storm.Wind), MostWind);
        for (int s = 0; s < 3; s++)
        {
            float top = Math.Max(ground.Over(Math.Min(StormWind[s], most)), still), rain = Math.Min(StormRain[s], storm.Rain);
            var all = (WeatherNow[])states.Clone();
            all[(int)WeatherState.Storm] = storm with { Wind = top, Rain = rain, Lightning = storm.Lightning * s / 2 };
            all[(int)WeatherState.Wind] = all[(int)WeatherState.Wind] with { Wind = float.Lerp(still, top, .7f) };
            all[(int)WeatherState.Rain] = all[(int)WeatherState.Rain] with { Wind = float.Lerp(still, top, .4f), Rain = rain - .1f };
            all[(int)WeatherState.LightRain] = all[(int)WeatherState.LightRain] with { Wind = still, Rain = (rain - .1f) / 2 };
            _storm[s] = all;
        }
    }

    // ------------------------------------------------------------ the dice
    /// <summary>A number that is always the same for these three, and that looks like chance.</summary>
    static uint Dice(int seed, int a, int b)
    {
        ulong z = ((ulong)(uint)seed << 32 | (uint)a) + 0x9E3779B97F4A7C15UL * ((ulong)(uint)b + 1);
        z = (z ^ z >> 30) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ z >> 27) * 0x94D049BB133111EBUL;
        return (uint)((z ^ z >> 31) >> 32);
    }

    static float Share(uint dice) => (dice >> 8) * (1f / 16777216);

    // ------------------------------------------------------------ the month
    /// <summary>The kinds of the days of a month, which is 0 for the first. Shuffled again and again until the rules of the calendar hold.</summary>
    byte[] Kinds(int seed, int month)
    {
        for (int i = 0; i < 2; i++) if (_of[i] == (seed, month)) return _months[i];
        var days = _months[_last ^= 1];
        _of[_last] = (seed, month);
        for (int attempt = 0; ; attempt++)
        {
            int at = 0;
            for (int kind = 0; kind < Deck.Length; kind++) for (int n = 0; n < Deck[kind]; n++) days[at++] = (byte)kind;
            for (int i = Month - 1; i > 0; i--)
            {
                int j = (int)(Dice(seed, month, attempt * Month + i) % (uint)(i + 1));
                (days[i], days[j]) = (days[j], days[i]);
            }
            if (Holds(days, month == 0)) return days;
        }
    }

    /// <summary>The rules: a month begins fine and doesn't end wet, a new game begins with two fine days, the day after rain is fine, two dry days at least lie between wet ones, and never three days in a row aren't fine.</summary>
    public static bool Holds(ReadOnlySpan<byte> days, bool first)
    {
        const int Wet = (int)WeatherKind.LightRain;
        if (days[0] != 0 || days[^1] >= Wet || (first && days[1] != 0)) return false;
        for (int i = 0; i < days.Length; i++)
        {
            if (days[i] >= Wet && (days[i + 1] != 0 || (i + 2 < days.Length && days[i + 2] >= Wet))) return false;      // the last day is never wet, and the next month begins fine
            if (i >= 2 && days[i] != 0 && days[i - 1] != 0 && days[i - 2] != 0) return false;
        }
        return true;
    }

    /// <summary>day: 1 for the first of a new game.</summary>
    public WeatherDay Day(int seed, int day)
    {
        day = Math.Max(day, 1);
        int month = (day - 1) / Month;
        var kind = (WeatherKind)Kinds(seed, month)[(day - 1) % Month];
        float turn = (Share(Dice(seed, day, -1)) * 2 - 1) * Turns;
        if (kind == WeatherKind.Fine) return new(kind, 0, false, 0, 0, 0, 0, turn);
        // the peak or the rain lies between 9:00 and 18:00, and begins at a full or a half hour
        var (builds, lasts, clears) = kind switch { WeatherKind.Cloudy => (1.5f, 4f, 1.5f), WeatherKind.Grey => (2.5f, 4, 2.5f), WeatherKind.LightRain => (3, 2, 2.5f), WeatherKind.Rain => (3.5f, 3.5f, 3), _ => (4, 4.5f, 3.5f) };
        float peak = 9 + .5f * (Dice(seed, day, -2) % (uint)((18 - 9 - lasts) * 2 + 1));
        // strong ones are the rarest: 3, 3 and 2 of 8
        int strength = kind < WeatherKind.LightRain ? 0 : (Dice(seed, day, -3) % 8) switch { < 3 => 0, < 6 => 1, _ => 2 };
        bool hail = kind == WeatherKind.Storm && month % HailEvery == Dice(seed, month / HailEvery, -4) % HailEvery;
        return new(kind, strength, hail, peak - builds, peak, peak + lasts, peak + lasts + clears, turn);
    }

    // ------------------------------------------------------------ a moment
    /// <summary>The way of a day: moments with what the weather is then, in a straight line from each to the next.</summary>
    ref struct Way(Span<(float Hour, WeatherState State, WeatherNow Is, bool Hail)> keys)
    {
        readonly Span<(float Hour, WeatherState State, WeatherNow Is, bool Hail)> _keys = keys;
        public int Count;

        public void At(float hour, WeatherState state, in WeatherNow what, bool hail = false) => _keys[Count++] = (hour, state, what, hail);
        /// <summary>As it was, until then.</summary>
        public void Stay(float hour) { _keys[Count] = _keys[Count - 1] with { Hour = hour }; Count++; }

        public readonly (WeatherNow Is, WeatherState State) Read(float hour)
        {
            int i = 1;
            while (i < Count - 1 && _keys[i].Hour <= hour) i++;
            var (a, b) = (_keys[i - 1], _keys[i]);
            float share = b.Hour > a.Hour ? Math.Clamp((hour - a.Hour) / (b.Hour - a.Hour), 0, 1) : 1;
            return (WeatherNow.Between(a.Is, b.Is, share) with { Hail = a.Hail && b.Hail }, share < .5f ? a.State : b.State);
        }
    }

    /// <summary>The state in which a day ends, and in which the next one begins.</summary>
    WeatherState EndOf(int seed, int day) => day < 1 ? WeatherState.Fair : Day(seed, day).Kind switch
    {
        WeatherKind.Fine => Drift(seed, day, 3),
        WeatherKind.Storm => WeatherState.Clear,                            // a clear evening
        _ => WeatherState.Fair,
    };

    /// <summary>A fine day drifts between clear and fair: one of the two for each quarter of it.</summary>
    static WeatherState Drift(int seed, int day, int quarter) => Dice(seed, day, quarter) % 2 == 0 ? WeatherState.Clear : WeatherState.Fair;

    (WeatherNow Is, WeatherState State) Read(int seed, int day, float hour)
    {
        Span<(float, WeatherState, WeatherNow, bool)> keys = stackalloc (float, WeatherState, WeatherNow, bool)[28];
        var way = new Way(keys);
        var today = Day(seed, day);
        var all = today.Kind == WeatherKind.Storm ? _storm[today.Strength] : _states;
        void To(ref Way w, float hour, WeatherState state) => w.At(hour, state, all[(int)state]);
        void Wet(ref Way w, float hour, WeatherState state, float rain) => w.At(hour, state, all[(int)state] with { Rain = rain });

        To(ref way, 0, EndOf(seed, day - 1));
        float p = today.Peak;
        switch (today.Kind)
        {
            case WeatherKind.Fine:
                for (int quarter = 0; quarter < 4; quarter++)
                {
                    To(ref way, quarter * 6 + Hour, Drift(seed, day, quarter));
                    way.Stay(quarter * 6 + 6);
                }
                break;
            case WeatherKind.Cloudy:
                To(ref way, Hour, WeatherState.Fair); way.Stay(today.From);
                To(ref way, p, WeatherState.Cloudy); way.Stay(today.Ends);
                To(ref way, today.Clear, WeatherState.Fair);
                break;
            case WeatherKind.Grey:
                To(ref way, Hour, WeatherState.Fair); way.Stay(today.From);
                To(ref way, p - 1.25f, WeatherState.Cloudy);
                To(ref way, p, WeatherState.Overcast); way.Stay(today.Ends);
                To(ref way, today.Ends + 1.25f, WeatherState.Cloudy);
                To(ref way, today.Clear, WeatherState.Fair);
                break;
            case WeatherKind.LightRain:
                To(ref way, Hour, WeatherState.Fair); way.Stay(today.From);
                To(ref way, p - 1.5f, WeatherState.Cloudy);
                To(ref way, p, WeatherState.Overcast);
                Wet(ref way, p + StateTakes, WeatherState.LightRain, RainOfLight[today.Strength]); way.Stay(today.Ends - StateTakes);
                To(ref way, today.Ends, WeatherState.Overcast);
                To(ref way, today.Ends + 1.25f, WeatherState.Cloudy);
                To(ref way, today.Clear, WeatherState.Fair);
                break;
            case WeatherKind.Rain:
                float rain = RainOfRain[today.Strength];
                To(ref way, Hour, WeatherState.Fair); way.Stay(today.From);
                To(ref way, p - 1.75f, WeatherState.Cloudy);
                To(ref way, p, WeatherState.Overcast);
                Wet(ref way, p + .5f, WeatherState.LightRain, rain / 2); way.Stay(p + .75f);
                Wet(ref way, p + 1.25f, WeatherState.Rain, rain); way.Stay(p + 2.5f);
                Wet(ref way, p + 3, WeatherState.LightRain, rain / 2);
                To(ref way, today.Ends, WeatherState.Overcast);
                To(ref way, today.Ends + 1.5f, WeatherState.Cloudy);
                To(ref way, today.Clear, WeatherState.Fair);
                break;
            case WeatherKind.Storm:
                To(ref way, Hour, WeatherState.Fair); way.Stay(today.From);
                To(ref way, p - 2.5f, WeatherState.Cloudy);
                To(ref way, p - 1.5f, WeatherState.Overcast);
                To(ref way, p - 1, WeatherState.Wind); way.Stay(p);                    // the wind comes before the rain
                To(ref way, p + .5f, WeatherState.LightRain); way.Stay(p + 1);
                To(ref way, p + 1.5f, WeatherState.Rain); way.Stay(p + 2);
                To(ref way, p + 2.5f, WeatherState.Storm);
                if (today.Hail)
                {
                    // the burst of hail at the storm's peak: it thins out first, so that only small grains fall
                    var thin = all[(int)WeatherState.Storm] with { Rain = all[(int)WeatherState.Storm].Rain * HailOfRain };
                    way.At(p + 2.75f, WeatherState.Storm, thin);
                    way.At(p + 2.75f, WeatherState.Storm, thin, true);
                    way.At(p + 3, WeatherState.Storm, thin, true);
                    way.At(p + 3, WeatherState.Storm, thin);
                }
                else way.Stay(p + 3);
                To(ref way, p + 3.5f, WeatherState.Rain);
                To(ref way, p + 4, WeatherState.LightRain);
                To(ref way, today.Ends, WeatherState.Overcast);
                To(ref way, today.Ends + 1.25f, WeatherState.Cloudy);
                To(ref way, today.Ends + 2.5f, WeatherState.Fair);
                To(ref way, today.Clear, WeatherState.Clear);
                break;
        }
        way.Stay(24);
        var (now, state) = way.Read(hour);
        // the wind turns to the next day's over the night
        float turn = hour >= TurnsFrom ? float.Lerp(today.Turn, Day(seed, day + 1).Turn, (hour - TurnsFrom) / (24 - TurnsFrom + TurnsUntil))
            : hour < TurnsUntil && day > 1 ? float.Lerp(Day(seed, day - 1).Turn, today.Turn, (hour + 24 - TurnsFrom) / (24 - TurnsFrom + TurnsUntil)) : today.Turn;
        return (now with { Turn = turn }, state);
    }

    /// <summary>The weather on that day, 1 for the first, at that hour of the game's clock. Nothing but these three numbers counts.</summary>
    public WeatherNow At(int seed, int day, double hour) => Read(seed, Math.Max(day, 1), (float)Math.Clamp(hour, 0, 24)).Is;

    /// <summary>The state that the weather is in then, or the closer one of two that it is between.</summary>
    public WeatherState StateAt(int seed, int day, double hour) => Read(seed, Math.Max(day, 1), (float)Math.Clamp(hour, 0, 24)).State;
}
