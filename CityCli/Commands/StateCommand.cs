using CityCelTest;
using Microsoft.Xna.Framework;

namespace CityCli.Commands;

/// <summary>Pictures of states of states.txt, each in one step: the hidden game goes there and nobody plays to it. The label stands above the picture, where it covers nothing.</summary>
static class StateCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("state", argv, 0, int.MaxValue, "size", "dir", "alone?");
        var size = args.Get("size") is not { } s ? new Point(1280, 720) : s.Split('x') is [var w, var h] && int.TryParse(w, out int wide) && int.TryParse(h, out int high) && wide > 0 && high > 0 ? new(wide, high)
            : throw args.Wrong($"--size needs a width and a height such as 1280x720, not '{s}'");
        City.Open();
        try
        {
            if (args.Positional.Count == 0) return (string.Join('\n', GameState.Read().Select(s => $"{s.Name}: {s.Label}{(s.Place == null ? "" : $", at {s.Place}")}{(s.Shows == "" ? "" : $", shows {s.Shows} {s.What}".TrimEnd())}")), 0);
            var states = args.Positional.Select(GameState.Read).ToList();
            var folder = Path.GetFullPath(args.Get("dir") ?? Path.Combine(CityFiles.Root, "out", "states"));
            Directory.CreateDirectory(folder);
            var game = QuestShow.Game(TalkCommand.Region(), size).Game;
            return (string.Join('\n', states.Select(s => Take(game, s, Path.Combine(folder, $"{s.Name}.png")))), 0);
        }
        catch (FormatException e) { return (e.Message, 1); }
    }

    internal static string Take(CityGame game, GameState state, string file)
    {
        game.Load(state);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); game.StateComes; game.RunOneFrame())
            if (since.Elapsed.TotalMinutes > 3) throw new CliError($"{state.Name}: the land there didn't come");
        for (int i = 0; i < 12 || game.Story.Passes || game.Jumps || game.Cover > 0 || game.Darkens || game.Dashboard.GainComes; i++) game.RunOneFrame();      // rain shows only after some, a gain after its plate has opened
        game.StoryView.Finish();
        game.RunOneFrame();
        var picture = Capture.Pixels(game.GraphicsDevice);
        string shows = string.Join("; ", new[] { game.Pause.Open ? $"[{(state.Shows == "offer" ? game.Pause.Words : $"{game.Pause.Seen}: {string.Join(" | ", game.Pause.Said)}")}]" : "", game.StoryView.Seen, game.StoryView.Over ?? "", $"money {game.Dashboard.MoneyShown}", $"{Dashboard.Clock(game.Day.Hour)}" }.Where(t => t != ""));
        // the label is drawn by the game's own font over a frame that is not the picture
        game.Caption = state.Label;
        for (int i = 0; i < 2; i++) game.RunOneFrame();
        var (width, strip) = (game.GraphicsDevice.PresentationParameters.BackBufferWidth, game.CaptionHigh);
        var label = Capture.Pixels(game.GraphicsDevice)[..(width * strip)];
        game.Caption = null;
        int left = Enumerable.Range(0, width).First(x => Black(label[x])), right = Enumerable.Range(0, width).Last(x => Black(label[x]));
        for (int i = 0; i < label.Length; i++) if (i % width < left || i % width > right) label[i] = Color.Black;
        Png.Save(file, [.. label.Concat(picture).Select(c => new Color(c, 255))], width, strip + picture.Length / width);
        return $"{file}  {state.Label}: {shows}";
    }

    static bool Black(Color c) => c.R + c.G + c.B == 0;
}
