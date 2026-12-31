using System.Globalization;

namespace CityCelTest;

/// <summary>How many pixels the scene is drawn with for each pixel of the window, across and down, as chosen in the window of Esc. file: remembers it on this computer. Null: it always begins at 2.</summary>
public sealed class Sharpness(string? file = null)
{
    public static readonly float[] Steps = { 2, 1.5f, 1, .75f, .5f };

    /// <summary>Beside the recordings, which aren't in the repository either.</summary>
    public static string File => Path.Combine(CityFiles.Root, "out", "settings.txt");

    int _step = Read(file);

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

    static int Read(string? file)
    {
        try
        {
            if (file != null && System.IO.File.Exists(file))
                foreach (var line in System.IO.File.ReadLines(file))
                    if (line.Split(' ') is ["sharpness", var x] && float.TryParse(x, CultureInfo.InvariantCulture, out float now)) return Math.Max(Array.IndexOf(Steps, now), 0);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return 0;
    }
}
