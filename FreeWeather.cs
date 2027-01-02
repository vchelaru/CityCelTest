namespace CityCelTest;

/// <summary>
/// What the sky should be now: the weather of the plan, or what somebody holds in its place. A quest, a slider of the panels, a state and a mark all hold it the same way, and Release gives it back to the plan.
/// It also counts the days, which the clock doesn't. No graphics.
/// </summary>
public sealed class FreeWeather(WeatherPlan plan, int seed, int day = 1)
{
    WeatherNow _held, _story;
    double _hour = -1;

    public WeatherPlan Plan => plan;
    public int Seed => seed;
    /// <summary>1 for the first day of a new game.</summary>
    public int Day { get; private set; } = Math.Max(day, 1);
    /// <summary>Something holds the sky until Release.</summary>
    public bool Held { get; private set; }
    /// <summary>A story holds the sky, which wins over all else.</summary>
    public bool InStory { get; private set; }

    /// <summary>The sky goes to this and stays there, whatever the plan says.</summary>
    public void Hold(in WeatherNow weather) => (Held, _held) = (true, weather);

    /// <summary>The plan has the sky again.</summary>
    public void Release() => Held = false;

    /// <summary>A story wants this sky: what it was when the story began, or what a row of it asks for.</summary>
    public void Story(in WeatherNow weather) => (InStory, _story) = (true, weather);

    /// <summary>The story is over: the sky goes back to what holds it, or to the plan.</summary>
    public void StoryEnds() => InStory = false;

    /// <summary>The clock is at this hour now. Where it goes or glides over midnight it is another day, also backwards. A jump of the clock, as a story makes and takes back, is none.</summary>
    public void See(double hour)
    {
        double by = hour - _hour;
        if (_hour >= 0 && by < -23) Day++;
        else if (_hour >= 0 && by > 23) Day = Math.Max(Day - 1, 1);
        _hour = hour;
    }

    /// <summary>The clock jumped to this hour, in a sleep or by the key T. nextDay: past midnight, which a sleep of 24 hours doesn't show on the clock.</summary>
    public void Slept(double hour, bool nextDay)
    {
        if (nextDay) Day++;
        _hour = hour;
    }

    /// <summary>What the sky should turn into at this hour.</summary>
    public WeatherNow Wanted(double hour) => InStory ? _story : Held ? _held : plan.At(seed, Day, hour);
}

/// <summary>What a saved game keeps of the weather, in the file of KeptSettings: the seed and the day, for each mode as its money.</summary>
public static class WeatherKept
{
    /// <summary>At a start of the game. The seed is kept the first time, from then on it is the kept one. And every start is the next day, 1 the first time.</summary>
    public static (int Seed, int Day) Start(string? file, string mode, int seed)
    {
        if (int.TryParse(KeptSettings.Read(file, mode + "weatherseed"), System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int kept)) seed = kept;
        else KeptSettings.Write(file, mode + "weatherseed", seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        int day = int.TryParse(KeptSettings.Read(file, mode + "day"), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int last) && last >= 1 ? last + 1 : 1;
        Day(file, mode, day);
        return (seed, day);
    }

    /// <summary>At midnight.</summary>
    public static void Day(string? file, string mode, int day) => KeptSettings.Write(file, mode + "day", day.ToString(System.Globalization.CultureInfo.InvariantCulture));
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
