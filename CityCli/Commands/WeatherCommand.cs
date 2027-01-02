using System.Globalization;
using CityCelTest;

namespace CityCli.Commands;

/// <summary>The calendar of the weather that changes by itself, as WeatherPlan works it out. No game.</summary>
static class WeatherCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("weather", argv, 0, 0, "seed", "days", "from", "hours?");
        var clouds = CloudPlan.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "clouds.txt")));
        int Number(string option, int without, int least) => args.Get(option) is not { } text ? without
            : int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) && n >= least ? n : throw args.Wrong($"--{option} needs a whole number from {least} on, not '{text}'");
        int seed = Number("seed", clouds.Seed, int.MinValue), from = Number("from", 1, 1), days = Number("days", args.Get("hours") != null ? 1 : WeatherPlan.Month, 1);
        return (Calendar(clouds.Changing(), seed, from, days, args.Get("hours") != null), 0);
    }

    internal static string Calendar(WeatherPlan plan, int seed, int from, int days, bool hours)
    {
        var lines = new List<string> { $"seed {seed}, hours of the game's clock" };
        if (hours)
        {
            for (int day = from; day < from + days; day++)
            {
                lines.Add($"day {day}: {Text(plan.Day(seed, day))}");
                lines.Add("hour   state       cloudy  wind of the clouds, at the ground  rain  flashes  hail  wind turned");
                for (int hour = 0; hour < 24; hour++)
                {
                    var now = plan.At(seed, day, hour);
                    lines.Add(FormattableString.Invariant($"{hour,2}:00  {Name(plan.StateAt(seed, day, hour)),-10}  {now.Much,6:F2}  {now.Wind,6:F1} m/s {plan.Ground.Under(now.Wind),10:F1} m/s    {now.Rain,4:F2}  {now.Lightning,7:F2}  {(now.Hail ? "yes" : ""),-4}  {now.Turn,6:F0}"));
                }
            }
            return string.Join("\n", lines);
        }
        lines.Add("day       weather     strength  hail  clouds from  rain or peak    clear by");
        for (int day = from; day < from + days; day++)
        {
            var d = plan.Day(seed, day);
            if (d.Kind != WeatherKind.Fine) { lines.Add($"{day,-8}  {Text(d)}"); continue; }
            int last = day;
            while (last + 1 < from + days && plan.Day(seed, last + 1).Kind == WeatherKind.Fine) last++;
            lines.Add($"{(last == day ? $"{day}" : last == day + 1 ? $"{day}, {last}" : $"{day} to {last}"),-8}  fine");
            day = last;
        }
        return string.Join("\n", lines);
    }

    static string Text(WeatherDay d) => d.Kind == WeatherKind.Fine ? "fine"
        : $"{Name(d.Kind),-10}  {(d.Wet ? new[] { "mild", "normal", "strong" }[d.Strength] : ""),-8}  {(d.Hail ? "yes" : ""),-4}  {Clock(d.From),-11}  {Clock(d.Peak) + " to " + Clock(d.Ends),-14}  {Clock(d.Clear)}";

    static string Name(object kind) => kind.ToString() == "LightRain" ? "light rain" : kind.ToString()!.ToLowerInvariant();

    static string Clock(float hour) => $"{(int)hour}:{(int)MathF.Round((hour - (int)hour) * 60):00}";
}
