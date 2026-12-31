using CityCelTest;
using Daylight;
using Microsoft.Xna.Framework;

namespace CityCli.Commands;

/// <summary>Measures how much flickers in the whole picture, from places named as for "shot".</summary>
static class FlickerCommand
{
    const int Frames = 16;
    const float Step = .003f;                    // as in MarkCommand

    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("flicker", argv, 1, 100, "hour");
        string? hour = args.Get("hour");
        double? time = hour == null ? null : Day.Clock(hour) ?? throw args.Wrong($"--hour needs a time such as 17:45, not '{hour}'");
        City.Open();
        var region = City.Build();
        var spots = args.Positional.Select(s => Spot.Read(s, region)).ToArray();
        if (spots.Any(s => s.Map || s.Click != null)) throw args.Wrong("the map doesn't flicker: name places in the city");
        Blender.Export(City.ToExport(region));
        var lines = new List<string>();
        var frames = new List<Color[]>();
        var size = new Point(1280, 720);
        void Seen(Color[] pixels)
        {
            frames.Add(pixels);
            if (frames.Count < Frames) return;
            var (count, _) = MarkCommand.Flickering(frames, size, new(size.X / 2, size.Y / 2), int.MaxValue);
            lines.Add($"{count} pixels flicker - {args.Positional[lines.Count]}");
            frames.Clear();
        }
        CityGame.Take(new CityRuns(spots.SelectMany(Shots), Path.Combine(CityFiles.Root, "out"), time, Seen, size) { Picture = Path.Combine(CityFiles.Root, "out", "flicker.png"), Built = CityGame.Play(region) });
        return (string.Join("\n", lines), 0);
    }

    /// <summary>The view of the spot, then a slow move ahead. The car stands still, behind which the camera is where the game has it on level ground.</summary>
    static IEnumerable<CityRuns.Shot> Shots(CityRuns.Shot spot)
    {
        if (spot.Eye == null)
        {
            var car = City.Car().Values;
            var (sin, cos) = MathF.SinCos(MathHelper.ToRadians(spot.Degrees));
            spot = spot with
            {
                Eye = new(spot.X - cos * car.CameraDistance, spot.Y - sin * car.CameraDistance, car.CameraHeight),
                Target = new(spot.X + cos * car.CameraDistance / 2, spot.Y + sin * car.CameraDistance / 2, car.CameraHeight * .46f),
            };
        }
        var by = Vector3.Normalize(spot.Target - spot.Eye!.Value) * Step;
        return Enumerable.Range(0, Frames).Select(i => spot with { Eye = spot.Eye + by * i, Target = spot.Target + by * i });
    }
}
