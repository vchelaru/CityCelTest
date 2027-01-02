namespace CityCelTest;

/// <summary>
/// What the sky should be now: the weather of the plan, or what somebody holds in its place. A quest, a slider of the panels, a state and a mark all hold it the same way, and Release gives it back to the plan.
/// It also counts the days, which the clock doesn't. No graphics.
/// </summary>
public sealed class FreeWeather(WeatherPlan plan, int seed, int day = 1)
{
    WeatherNow? _held;
    double _hour = -1;

    public WeatherPlan Plan => plan;
    public int Seed => seed;
    /// <summary>1 for the first day of a new game.</summary>
    public int Day { get; private set; } = Math.Max(day, 1);
    public bool Held { get; private set; }

    /// <summary>The sky stays as it is, whatever the plan says.</summary>
    public void Hold() => (Held, _held) = (true, null);

    /// <summary>The sky goes to this and stays there.</summary>
    public void Hold(in WeatherNow weather) => (Held, _held) = (true, weather);

    /// <summary>The plan has the sky again.</summary>
    public void Release() => (Held, _held) = (false, null);

    /// <summary>The clock is at this hour now. Past midnight it is another day, also backwards.</summary>
    public void See(double hour)
    {
        if (_hour >= 0 && hour < _hour - 12) NewDay();
        else if (_hour >= 0 && hour > _hour + 12) Day = Math.Max(Day - 1, 1);
        _hour = hour;
    }

    /// <summary>For what passes midnight without the clock showing it, as a sleep of 24 hours.</summary>
    public void NewDay() => Day++;

    /// <summary>What the sky should turn into at this hour, or null while it is held as it is.</summary>
    public WeatherNow? Wanted(double hour) => Held ? _held : plan.At(seed, Day, hour);

    /// <summary>What the plan says for this hour, held or not.</summary>
    public WeatherNow Planned(double hour) => plan.At(seed, Day, hour);
}

/// <summary>Moves the sky toward what is wanted, and never jumps: the clouds close before rain falls, and the rain ends before they open.</summary>
public static class WeatherChaser
{
    /// <summary>The most that changes in a minute of real time: of the clouds, of their wind in m/s, of the rain, and of the wind's way in degrees.</summary>
    public const float Clouds = .35f, Wind = 10, Rain = .6f, Turn = 60;
    /// <summary>Rain only falls under a sky that is at least so cloudy.</summary>
    public const float RainFrom = .9f;

    public static WeatherNow Step(in WeatherNow now, in WeatherNow wanted, float seconds)
    {
        float minutes = seconds / 60;
        // a sky that is asked for with rain under fewer clouds gets its rain there
        float closed = wanted.Rain > 0 ? Math.Min(RainFrom, wanted.Much) : RainFrom;
        float rain = Toward(now.Rain, now.Much >= closed ? wanted.Rain : 0, Rain * minutes);
        float much = Toward(now.Much, rain > 0 ? Math.Max(wanted.Much, Math.Min(closed, now.Much)) : wanted.Much, Clouds * minutes);
        return new(much, Toward(now.Wind, wanted.Wind, Wind * minutes), rain, wanted.Lightning, wanted.Hail, Toward(now.Turn, wanted.Turn, Turn * minutes));
    }

    static float Toward(float from, float to, float by) => Math.Abs(to - from) <= by ? to : from + Math.Sign(to - from) * by;
}
