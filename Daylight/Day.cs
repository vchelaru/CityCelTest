using System.Globalization;
using System.Numerics;

namespace Daylight;

/// <summary>A clock and the colors that go with it, read from daylight.txt.</summary>
public sealed class Day
{
    const double Gap = .02;                                                 // share of a whole day that the hours without sun take when the night isn't drawn
    double _night = Gap;
    const double GlideTime = .6;                                            // seconds
    /// <summary>Hours that one press of a time key moves the clock.</summary>
    public const double Step = .5;
    readonly List<(double Hour, string Name, Look Look)> _times = new();

    double _glide, _glideLeft;                                              // hours still to go, and seconds left for them

    public double Hour { get; private set; }
    /// <summary>Of real time for a whole day. 0: the clock stands still.</summary>
    public double Minutes { get; private set; }
    /// <summary>The night is drawn: it takes the share of a day that the file gives it, and the keys go through it too.</summary>
    public bool Whole;
    /// <summary>How much of the ground the lamps light at night, and how brightly.</summary>
    public float LampLight { get; private set; } = 1;
    /// <summary>Strength of the headlights, and how many meters they reach.</summary>
    public float Headlights { get; private set; } = 1;
    public float Reach { get; private set; } = 54;
    /// <summary>How far faraway towns turn to one color, 0 to 1.</summary>
    public float FarTowns { get; private set; }
    /// <summary>The clock stands still from now on.</summary>
    public void Hold() => Minutes = 0;
    /// <summary>The clock stands still as long as this is set.</summary>
    public bool Stands;
    /// <summary>The colors now.</summary>
    public Look Look { get; } = new();

    public void Set(double hour)
    {
        Hour = (hour % 24 + 24) % 24;
        int next = _times.FindIndex(t => t.Hour > Hour);
        var (b, a) = (_times[Math.Max(next, 0)], _times[next <= 0 ? ^1 : next - 1]);
        Look.Blend(a.Look, b.Look, (float)((Hour - a.Hour + 24) % 24 / ((b.Hour - a.Hour + 24) % 24)));
    }

    /// <summary>To the next time in the file. Returns its name.</summary>
    public string Next()
    {
        var next = _times.Find(t => t.Hour > Hour + 1e-6);
        if (next.Name == null) next = _times[0];
        _glide = _glideLeft = 0;
        Set(next.Hour);
        return next.Name;
    }

    /// <summary>Glides some hours on or back. Past the end of the day it comes in at the first or last full hour with sun.</summary>
    public void Shift(double hours)
    {
        double from = Hour + _glide, to = ((from + hours) % 24 + 24) % 24;
        if (!Whole && (to < SunPath.Rise || to > SunPath.Set)) to = hours > 0 ? Math.Ceiling(SunPath.Rise) : Math.Floor(SunPath.Set);
        _glide += ((to - from) * Math.Sign(hours) % 24 + 24) % 24 * Math.Sign(hours);           // the way there never turns back
        _glideLeft = GlideTime;
    }

    /// <summary>Glides to this hour, the shorter way.</summary>
    public void Toward(double hour) => (_glide, _glideLeft) = (Math.IEEERemainder(hour - Hour, 24), GlideTime);

    public void Advance(double seconds)
    {
        if (_glideLeft > 0)
        {
            double go = _glide * Math.Min(seconds / _glideLeft, 1);
            (_glide, _glideLeft) = (_glide - go, Math.Max(_glideLeft - seconds, 0));
            Set(Hour + go);
            return;
        }
        if (Minutes <= 0 || Stands) return;
        Set(After(seconds));
    }

    /// <summary>The hour on the clock after so many seconds of real time, as Advance gets there. The hour of now while the clock stands.</summary>
    public double After(double seconds)
    {
        if (Minutes <= 0 || Stands) return Hour;
        double days = seconds / (Minutes * 60), sunny = SunPath.Set - SunPath.Rise, dark = 24 - sunny, hour = Hour;
        double gap = Whole ? _night : Gap;
        while (days > 0)
        {
            bool sun = hour >= SunPath.Rise && hour < SunPath.Set;
            double speed = sun ? sunny / (1 - gap) : dark / gap, left = sun ? SunPath.Set - hour : (SunPath.Rise - hour + 24) % 24;
            double go = Math.Min(days, left / speed);
            hour = go < days ? sun ? SunPath.Set : SunPath.Rise : (hour + go * speed) % 24;
            days -= go;
        }
        return hour;
    }

    /// <summary>At this hour at once, also in the middle of a glide, as after sleeping.</summary>
    public void Jump(double hour)
    {
        _glide = _glideLeft = 0;
        Set(hour);
    }

    /// <summary>How many seconds of real time the clock takes for its next so many hours: what Advance needs to get as far. 0 when the file stops the clock.</summary>
    public double SecondsFor(double hours)
    {
        if (Minutes <= 0) return 0;
        double sunny = SunPath.Set - SunPath.Rise, dark = 24 - sunny, gap = Whole ? _night : Gap, hour = Hour, days = 0;
        while (hours > 1e-9)
        {
            bool sun = hour >= SunPath.Rise && hour < SunPath.Set;
            double speed = sun ? sunny / (1 - gap) : dark / gap, left = sun ? SunPath.Set - hour : (SunPath.Rise - hour + 24) % 24;
            double go = Math.Min(hours, left);
            hour = go < left ? (hour + go) % 24 : sun ? SunPath.Set : SunPath.Rise;
            (days, hours) = (days + go / speed, hours - go);
        }
        return days * Minutes * 60;
    }

    /// <summary>Adds the times of another file.</summary>
    public Day With(Day more)
    {
        _times.AddRange(more._times);
        _times.Sort((a, b) => a.Hour.CompareTo(b.Hour));
        Set(Hour);
        return this;
    }

    /// <summary>"start", "minutes", "night", "lamplight", "headlights" and "fartowns", then one block for every "time". Every line of a block must be there once.</summary>
    public static Day Parse(string text)
    {
        var day = new Day();
        double start = -1, minutes = -1;
        var missing = new HashSet<string>();
        Look? look = null;
        int line = 0;
        foreach (var raw in text.Split('\n'))
        {
            line++;
            int comment = raw.IndexOf("# ", StringComparison.Ordinal);
            var w = (comment >= 0 ? raw[..comment] : raw.TrimEnd().EndsWith('#') ? "" : raw).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) continue;
            Exception Bad(string what) => new FormatException($"daylight, line {line}: {what}");
            Vector3 Color(int i) => w.Length > i && w[i].Length == 7 && w[i][0] == '#' && w[i][1..].All(char.IsAsciiHexDigit) ? Look.Color(w[i]) : throw Bad("write a color as #RRGGBB");
            float Number(int i) => w.Length > i && float.TryParse(w[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && v >= 0 ? v : throw Bad("a number of 0 or more is missing");
            Vector4 Ring(int i) => Number(i + 1) <= 1 ? new(Color(i), Number(i + 1)) : throw Bad("write a number from 0 to 1 after each color");
            Vector4 Turn() => Number(2) <= 1 ? Look.Turn(Color(1), Number(2)) : throw Bad("write a number from 0 to 1 after the color");
            if (w[0] == "start") { start = Clock(w.ElementAtOrDefault(1)) ?? throw Bad("write a time as 14:00"); continue; }
            if (w[0] == "minutes") { minutes = Number(1); continue; }
            if (w[0] == "night") { day._night = Number(1) is > 0 and < 1 ? Number(1) : throw Bad("write a number between 0 and 1"); continue; }
            if (w[0] == "lamplight") { day.LampLight = (float)Number(1); continue; }
            if (w[0] == "headlights") { (day.Headlights, day.Reach) = ((float)Number(1), Math.Max((float)Number(2), 5)); continue; }
            if (w[0] == "fartowns") { day.FarTowns = Math.Clamp((float)Number(1), 0, 1); continue; }
            if (w[0] == "time")
            {
                if (missing.Count > 0) throw Bad($"the time before this one has no {string.Join(", ", missing)}");
                double hour = Clock(w.ElementAtOrDefault(1)) ?? throw Bad("write a time as 14:00");
                if (day._times.Count > 0 && hour <= day._times[^1].Hour) throw Bad("the times must go up");
                day._times.Add((hour, string.Join(' ', w[2..]), look = new Look()));
                missing = new() { "sky", "light", "mid", "shadow", "clouds", "mountain", "ink", "sun", "rings" };
                continue;
            }
            if (look == null || !missing.Remove(w[0])) throw Bad($"'{w[0]}' is unknown or there twice");
            switch (w[0])
            {
                case "sky":
                    if (w.Length is < 3 or > Look.Bands + 1) throw Bad("the sky needs 2 to 8 colors");
                    look.SetSky(Enumerable.Range(1, w.Length - 1).Select(Color).ToArray());
                    break;
                case "light": look.Light = Turn(); break;
                case "mid": look.Mid = Turn(); break;
                case "shadow": look.Shadow = Turn(); break;
                case "clouds": look.Clouds = Turn(); break;
                case "mountain": look.Mountain = Turn(); break;
                case "ink": look.Ink = Color(1); break;
                case "sun": look.Sun = Color(1); break;
                case "rings": (look.Outer, look.Inner) = (Ring(1), Ring(3)); break;
            }
        }
        if (start < 0 || minutes < 0 || day._times.Count < 2 || missing.Count > 0)
            throw new FormatException("daylight: it needs start, minutes and at least two whole times" + (missing.Count > 0 ? $"; the last one has no {string.Join(", ", missing)}" : ""));
        day.Minutes = minutes;
        day.Set(start);
        return day;
    }

    /// <summary>"14:30" as 14.5, or null.</summary>
    public static double? Clock(string? text) => TimeOnly.TryParseExact(text, new[] { "H:mm", "HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.Hour + t.Minute / 60.0 : null;
}
