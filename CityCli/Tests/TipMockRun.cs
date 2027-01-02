using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;
using Flat = System.Numerics.Vector2;

/// <summary>
/// MOCK. Pictures of the three looks of TipMock.cs in the real city, with made-up values: the offer, the drive with all of the time, a third of it and none, and the pay with its tip.
/// Nothing of it is the feature, and nothing is saved.
/// </summary>
static class TipMockRun
{
    public static string Play(string folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Map: true)], "out", null, size: new(1920, 1080)) { Traffic = true });
        game.ShowMap(false);
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Name("Alex");
        Directory.CreateDirectory(folder);
        var lines = new List<string>();
        var story = game.Story;
        var shop = story.Book.Spots.First(s => s.Plays == "pizza_job");
        var job = story.Book.Played.Find(q => q.Quest.Name == shop.Plays)!;
        game.Load(GameState.Parse(FormattableString.Invariant($"state job\nat {shop.Place.X},{shop.Place.Y}\nhour 13:00\nmoney 12300\nfinished {string.Join(' ', job.Opens!.After)}"))[0]);
        story = game.Story;
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Until(Func<bool> there, string what)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 120) throw new InvalidOperationException($"never came: {what}");
        }
        void Press(Keys key) { down.Add(key); game.RunOneFrame(); down.Remove(key); game.RunOneFrame(); }
        void See(string what) { Frames(12); Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{what}.png")); lines.Add(what); }
        void Stand(Flat at) { game.Put(at, 0, "test"); Until(() => game.Cover == 0 && !game.Jumps, "the car"); Frames(60); }

        const long pay = 2460, tip = 490;
        const double time = 360;
        string yen = ShopPanel.Yen(pay), more = ShopPanel.Yen(tip), within = TipMock.Time(time);
        string[][] offers =
        [
            [$"y:{yen}|", $"Tip |y:{more}| in {within}"],
            [$"y:{yen}|, tip |y:{more}| in {within}"],
            [$"c:Pay\ty:{yen}|", $"c:Tip in {within}\ty:{more}|"],
        ];
        Until(() => !game.StateComes, "the job");
        Stand(shop.Place);
        for (int look = 1; look <= 3; look++)
        {
            game.Pause.Ask("Pizza delivery", offers[look - 1], [("Yes", () => { })], () => { }, "No");
            See($"{look}_offer");
            Press(Keys.Escape);
            Frames(5);
        }
        Stand(shop.Place + new Flat(40, 0));
        Stand(shop.Place);
        Until(() => game.StoryView.Seen.Contains("hint"), "the hint");
        Press(Keys.Enter);
        Until(() => game.Pause.Open, "the offer");
        See("0_offer");
        Press(Keys.Enter);
        Until(() => game.StoryView.Talks, "the load");
        game.StoryView.Finish();
        Press(Keys.Enter);
        Until(() => story.Doing is { Drives: true } && game.WayOfQuest() != null, "the drive");
        Frames(30);
        See("0_drive");
        for (int look = 1; look <= 3; look++)
            foreach (var (left, name) in new[] { (time - 4, "start"), (time / 3, "third"), (0, "out") })
            {
                game.StoryView.MockTip(look, left, time, tip);
                See($"{look}_drive_{name}");
            }
        game.StoryView.MockTip(0, 0, time, tip);
        Stand(story.DrivesTo!.Place);
        Until(() => game.StoryView.Talks, "the customer");
        game.StoryView.Finish();
        Press(Keys.Enter);
        Until(() => story.Playing == null, "the end");
        Until(() => !game.Dashboard.GainComes && !game.Dashboard.MoneyShown.Contains('+'), "the real gain");
        Frames(60);
        for (int look = 1; look <= 3; look++)
        {
            TipMock.Gain = look switch { 1 => $"+{yen}\n+{more} tip", 2 => $"+{ShopPanel.Yen(pay + tip)} with tip", _ => null };
            game.Purse.Pay(game.Purse.Money - 12300);
            Frames(5);
            game.Purse.Earn(pay + tip);
            game.Dashboard.Gain(pay + tip);
            if (look == 3) game.Notify($"In time! Tip [Red=242][Green=176][Blue=44]{more}[/Blue][/Green][/Red]", "mock", 5);
            Until(() => game.Dashboard.MoneyShown.Contains('+'), "the gain");
            See($"{look}_paid");
            Until(() => !game.Dashboard.MoneyShown.Contains('+'), "the gain gone");
            Frames(40);
            game.Notify("", "mock", 0);
        }
        TipMock.Gain = null;
        return string.Join('\n', lines);
    }
}
