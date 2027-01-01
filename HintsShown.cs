namespace CityCelTest;

/// <summary>Whether the columns of key hints are on screen, as chosen with I, with the right stick or in the window of Esc: they are in the way of a picture. file: remembers it on this computer.</summary>
public sealed class HintsShown(string? file = null)
{
    public const string Key = "I", Button = "Press right stick";

    public bool On { get; private set; } = Read(file);
    public string Text => $"Key hints: {(On ? "on" : "off")}";

    public void Turn()
    {
        On = !On;
        KeptSettings.Write(file, "hints", On ? "on" : "off");
    }

    /// <summary>As when the game started.</summary>
    public void Reset() => On = Read(file);

    /// <summary>What the screen says for some seconds while they are off, so that nobody has to remember how they come back. button: as the gamepad in use calls it, or null for the key.</summary>
    public static string Off(string? button = null) => $"Key hints are off. {button ?? Key}: show them";

    static bool Read(string? file) => KeptSettings.Read(file, "hints") != "off";
}
