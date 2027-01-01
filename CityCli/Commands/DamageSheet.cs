using CityCelTest;

namespace CityCli.Commands;

/// <summary>
/// The player's car at several damages side by side, at a place as "look" shows it in a quest, so that who writes "damage over 40" picks the number by looking once.
/// Each picture has the percent on it that was asked for and the one that the car has. The car is hit where a new game begins, as on the sheet of a quest that waits.
/// </summary>
static class DamageSheet
{
    const float Away = 7;                                                       // m from the car to the camera

    public static string Run(CityGen.Region region, Stories.QuestPlace place, float[] levels, string folder, Microsoft.Xna.Framework.Point size)
    {
        Directory.CreateDirectory(folder);
        var game = QuestShow.Game(region, size).Game;
        game.ToStart();
        for (int i = 0; i < 30; i++) game.RunOneFrame();
        var (start, heading) = (game.Car.InWorld, game.Car.Heading);
        string file = Path.Combine(folder, $"{place.Name}_damage.png");
        var sheet = new Sheet(file, Math.Min(levels.Length, 4), levels.Length);
        var got = new List<string>();
        var near = place with { Front = place.Stop, Eye = place.Stop + System.Numerics.Vector2.Normalize(place.Eye - place.Stop) * Away };      // from the side that "look" has, and close enough to see a dent
        for (int n = 0; n < levels.Length; n++)
        {
            game.ShowPlace(null);
            game.Put(start, heading, "test");                                   // "test": it keeps its damage
            for (int hits = 0; game.DamagePercent <= levels[n]; hits++)
            {
                float was = game.Condition;
                game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 7, 9, 9));
                for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Condition == was && since.Elapsed.TotalSeconds < 20;) game.RunOneFrame();
                if (game.Condition == was || hits > 60) throw new CliError($"the car never got damage over {levels[n]}");
            }
            game.CarryTo(place.Stop);
            game.ShowPlace(near);
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !game.LooksThere || game.Jumps || game.Cover > 0; game.RunOneFrame())
                if (since.Elapsed.TotalMinutes > 2) throw new CliError($"the land at {place.Name} didn't come");
            for (int f = 0; f < 12; f++) game.RunOneFrame();
            game.Caption = FormattableString.Invariant($"damage over {levels[n]}: here {game.DamagePercent} %");
            for (int f = 0; f < 2; f++) game.RunOneFrame();
            sheet.Add(game.GraphicsDevice, n, Capture.Pixels(game.GraphicsDevice));
            game.Caption = null;
            got.Add($"{game.DamagePercent} %");
        }
        game.ShowPlace(null);
        game.ToStart();
        return $"{file}  the car at {place.Name} with damage {string.Join(", ", got)}, each with its number";
    }
}
