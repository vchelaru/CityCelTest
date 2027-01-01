using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// What the window showed around a mark in the frames right after it, for what comes and goes: one picture of a mark can't show that, and drawing the view again
/// (citycli mark) doesn't have the moment. The ring and the number of the mark wait until it is done, so that they are not in it.
/// </summary>
sealed class MarkFilm(int number, Point at, string? model)
{
    public const int Frames = 30, Half = 48, Across = 10;
    /// <summary>A frame differs from the one before when more than this share of its pixels does.</summary>
    const float Share = .02f;
    readonly List<Color[]> _frames = new();
    readonly List<int> _copies = new();

    public static string Picture(int number) => Path.Combine(CityFiles.Root, "out", "marks", $"{number}_frames.png");

    /// <summary>After a frame is in the window. True: that was the last one, and the mark has its line.</summary>
    public bool Grab(GraphicsDevice device, Batch[] batches)
    {
        int wide = device.PresentationParameters.BackBufferWidth, high = device.PresentationParameters.BackBufferHeight;
        if (wide < 2 * Half || high < 2 * Half) return true;
        var crop = new Color[4 * Half * Half];
        device.GetBackBufferData(new Rectangle(Math.Clamp(at.X - Half, 0, wide - 2 * Half), Math.Clamp(at.Y - Half, 0, high - 2 * Half), 2 * Half, 2 * Half), crop, 0, crop.Length);
        for (int i = 0; i < crop.Length; i++) crop[i].A = 255;                // the window doesn't show its alpha, see Capture.Save
        _frames.Add(crop);
        _copies.Add(model == null ? 0 : batches.Where(b => b.Full == 0 && b.Model.Name == model).Sum(b => b.Found.End - b.Found.Start));
        if (_frames.Count < Frames) return false;
        string path = Picture(number);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Png.Save(path, Sheet(_frames, 2 * Half, Across), Across * 2 * Half, (Frames + Across - 1) / Across * 2 * Half);
        File.AppendAllText(ZMark.List, Text(_frames, _copies, model, Path.GetRelativePath(CityFiles.Root, path).Replace('\\', '/')) + "\n");
        return true;
    }

    /// <summary>All frames on one picture, row by row.</summary>
    internal static Color[] Sheet(IReadOnlyList<Color[]> frames, int size, int across)
    {
        int rows = (frames.Count + across - 1) / across;
        var sheet = new Color[across * size * rows * size];
        for (int f = 0; f < frames.Count; f++)
            for (int y = 0; y < size; y++) Array.Copy(frames[f], y * size, sheet, ((f / across * size + y) * across + f % across) * size, size);
        return sheet;
    }

    /// <summary>The line of a mark in marks.txt: which frames differ from the one before, and how many copies of the marked model the culling had in view.</summary>
    internal static string Text(IReadOnlyList<Color[]> frames, IReadOnlyList<int> copies, string? model, string picture)
    {
        static int Apart(Color a, Color b) => Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
        var differ = new List<string>();
        for (int f = 1; f < frames.Count; f++)
        {
            int n = 0;
            for (int i = 0; i < frames[f].Length; i++) if (Apart(frames[f][i], frames[f - 1][i]) > 40) n++;
            if (n > Share * frames[f].Length) differ.Add(string.Create(CultureInfo.InvariantCulture, $"{f + 1} ({100f * n / frames[f].Length:0} %)"));
        }
        string seen = model == null ? "" : $" copies of {model} in view: {string.Join(", ", copies.GroupBy(c => c).OrderByDescending(g => g.Count()).Select(g => g.Count() == copies.Count ? $"{g.Key} in all" : $"{g.Key} in {g.Count()}"))}.";
        return string.Create(CultureInfo.InvariantCulture, $"  frames: {frames.Count} after the mark, {(int)Math.Sqrt(frames[0].Length)} pixels around it. {(differ.Count == 0 ? "None differs" : differ.Count + " differ")} from the one before in over {Share * 100:0} % of the pixels{(differ.Count == 0 ? "" : ": " + string.Join(", ", differ))}.{seen} {picture}");
    }
}

/// <summary>
/// What tells the player that a mark was taken. The words are there from the frame of the mark on and stay, at a place the film doesn't take,
/// so that nothing shows, goes and comes back. So is the button below them, which opens a box for a note on the mark. The ring is around the marked spot, in the middle of the film, and waits for its end.
/// </summary>
sealed class MarkNote
{
    public const double Seconds = 4;
    double _left;

    bool _offered, _asked;

    public void Start() => (_left, _offered, _asked) = (Seconds, true, false);
    public void Step(double seconds) => _left -= seconds;
    /// <summary>The words are read at full strength until they go.</summary>
    public bool Words => _left > 0;
    /// <summary>How strong the ring is, which fades in its last second.</summary>
    public float Ring(bool filming) => filming ? 0 : (float)Math.Clamp(_left, 0, 1);

    /// <summary>The button that offers a note is there with the words, until it is used.</summary>
    public bool Offers => Words && _offered;
    /// <summary>Its key, its button of the gamepad or a click on it.</summary>
    public void Ask()
    {
        if (Offers) (_offered, _asked) = (false, true);
    }
    /// <summary>Whether the box for the note opens now. It waits for the film: behind the box the game stands, and all its frames would be alike.</summary>
    public bool Opens(bool filming)
    {
        if (!_asked || filming) return false;
        _asked = false;
        return true;
    }

    /// <summary>The same for the words and the button below them, each in the middle.</summary>
    public static (Rectangle Words, Rectangle Button) Places(Point window, Point mouse, Point words, Point button)
    {
        const int between = 6;
        var all = Place(window, mouse, new(Math.Max(words.X, button.X), words.Y + between + button.Y));
        return (new(all.X + (all.Width - words.X) / 2, all.Y, words.X, words.Y), new(all.X + (all.Width - button.X) / 2, all.Bottom - button.Y, button.X, button.Y));
    }

    /// <summary>Where the words of this size go in the window: in the middle under the notices at the top, or at the bottom when the film takes that.</summary>
    public static Rectangle Place(Point window, Point mouse, Point size)
    {
        var film = new Rectangle(Math.Clamp(mouse.X - MarkFilm.Half, 0, Math.Max(0, window.X - 2 * MarkFilm.Half)), Math.Clamp(mouse.Y - MarkFilm.Half, 0, Math.Max(0, window.Y - 2 * MarkFilm.Half)), 2 * MarkFilm.Half, 2 * MarkFilm.Half);
        var top = new Rectangle((window.X - size.X) / 2, window.Y * 100 / 720, size.X, size.Y);
        return top.Intersects(film) ? top with { Y = window.Y - top.Y - size.Y } : top;
    }
}
