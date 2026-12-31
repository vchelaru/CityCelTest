using System.Globalization;

namespace CityCelTest;

/// <summary>How many pixels the scene is drawn with for each pixel of the window, across and down, as chosen in the window of Esc. file: remembers it on this computer. first: what it is until somebody chooses.</summary>
public sealed class Sharpness(string? file = null, float first = 2)
{
    public static readonly float[] Steps = { 2, 1.5f, 1, .75f, .5f };
    /// <summary>What a player begins with: the fastest one, whose look the user likes.</summary>
    public const float Playing = .5f;

    /// <summary>Beside the recordings, which aren't in the repository either.</summary>
    public static string File => Path.Combine(CityFiles.Root, "out", "settings.txt");

    int _step = Read(file, first);

    public float Now => Steps[_step];
    public string Text => FormattableString.Invariant($"Sharpness: {Now}x");

    /// <summary>To a less sharp picture, or with -1 to a sharper one. After the last comes the first.</summary>
    public void Turn(int by)
    {
        _step = (_step + by + Steps.Length) % Steps.Length;
        if (file == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            System.IO.File.WriteAllText(file, FormattableString.Invariant($"sharpness {Now}\n"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }          // it holds until the game ends
    }

    /// <summary>As when the game started.</summary>
    public void Reset() => _step = Read(file, first);

    static int Read(string? file, float first)
    {
        try
        {
            if (file != null && System.IO.File.Exists(file))
                foreach (var line in System.IO.File.ReadLines(file))
                    if (line.Split(' ') is ["sharpness", var x] && float.TryParse(x, CultureInfo.InvariantCulture, out float now) && Array.IndexOf(Steps, now) is >= 0 and var step) return step;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return Array.IndexOf(Steps, first);
    }
}
