namespace CityCelTest;

/// <summary>Whose letters are printed on the gamepad in use.</summary>
public enum PadKind { Xbox, Nintendo }

/// <summary>What kind a gamepad is, from what it says of itself, and what its buttons are called. The hints are written with the names of an Xbox pad, and this is the one place that turns them into those of another.</summary>
public static class PadNames
{
    static readonly string[] Words = ["nintendo", "switch", "joy-con", "joycon", "pro controller", "057e"];

    /// <summary>name: as SDL or the browser calls it. identifier: SDL's 16 bytes, as MonoGame writes them (a Guid, "00000003-057e-0000-0920-000000000000") or as 32 digits ("030000007e050000..."), with the vendor in bytes 4 and 5. Nintendo's is 057e. All else has the names of an Xbox pad.</summary>
    public static PadKind Kind(string? name, string? identifier)
    {
        if (name != null && Words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase))) return PadKind.Nintendo;
        string id = identifier ?? "";
        bool vendor = id.Length == 36 && id[8] == '-' ? id.AsSpan(9, 4).Equals("057e", StringComparison.OrdinalIgnoreCase) : id.Length == 32 && id.AsSpan(8, 4).Equals("7e05", StringComparison.OrdinalIgnoreCase);
        return vendor ? PadKind.Nintendo : PadKind.Xbox;
    }

    /// <summary>The name of a button on a pad of this kind, from its name on an Xbox pad, or of several with spaces between them. The letters, the sticks and the D-pad are called the same on both.</summary>
    public static string Of(string button, PadKind kind) => kind != PadKind.Nintendo ? button : string.Join(' ', button.Split(' ').Select(b => b switch
    {
        "LB" => "L", "RB" => "R", "LT" => "ZL", "RT" => "ZR", "Back" => "-", "Start" => "+",                  // the map is written with a font that has ASCII alone, so the minus is its hyphen
        _ => b,
    }));

    /// <summary>For the recording: a gamepad as it was met.</summary>
    public static string Met(string? name, string? identifier, string type, PadKind kind) => $"gamepad name=\"{name}\" id={identifier} type={type} kind={kind}";
    /// <summary>For the recording: MonoGame said for the first time that this button of a Nintendo pad went down.</summary>
    public static string Pressed(string button) => $"gamepad button reported={button}";
}
