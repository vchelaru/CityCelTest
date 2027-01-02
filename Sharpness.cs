using System.Globalization;

namespace CityCelTest;

/// <summary>How many pixels the scene is drawn with for each pixel of the window, across and down, as chosen in the window of Esc. file: remembers it on this computer. first: what it is until somebody chooses.</summary>
public sealed class Sharpness(string? file = null, float first = 2)
{
    public static readonly float[] Steps = { 2, 1.5f, 1, .75f, .5f };
    /// <summary>What a player begins with in a browser, and what marks are drawn with: the fastest one.</summary>
    public const float Playing = .5f;
    /// <summary>What a player begins with: a pixel for each of the window on every desktop, whatever draws it. A browser keeps Playing (issues 96 and 33). What was chosen and kept on a computer stays.</summary>
    public static float Begins(bool browser) => browser ? Playing : 1;

    /// <summary>Of MSAA for each pixel that is drawn. At 2x two are enough: with the four pixels for each one of the window that makes eight. Below that, four. other: a switch asked for this many.</summary>
    public static int Samples(float sharpness, int? other = null) => other ?? (sharpness >= 2 ? 2 : 4);

    /// <summary>Beside the recordings, which aren't in the repository either.</summary>
    public static string File => Path.Combine(CityFiles.Root, "out", "settings.txt");

    int _step = Read(file, first);

    public float Now => Steps[_step];
    public string Text => FormattableString.Invariant($"Sharpness: {Now}x");

    /// <summary>To a less sharp picture, or with -1 to a sharper one. After the last comes the first.</summary>
    public void Turn(int by)
    {
        _step = (_step + by + Steps.Length) % Steps.Length;
        KeptSettings.Write(file, "sharpness", FormattableString.Invariant($"{Now}"));
    }

    /// <summary>As when the game started.</summary>
    public void Reset() => _step = Read(file, first);

    static int Read(string? file, float first)
        => float.TryParse(KeptSettings.Read(file, "sharpness"), CultureInfo.InvariantCulture, out float now) && Array.IndexOf(Steps, now) is >= 0 and var step ? step : Array.IndexOf(Steps, first);
}
