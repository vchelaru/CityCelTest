using System.Globalization;

namespace CarPhysics;

/// <summary>Everything that belongs to one car, in the units of its file in cars/.</summary>
public sealed class CarValues
{
    public float TopSpeed, Acceleration, Braking, Grip, RearSlide, GripLoss, SteerAtSpeed, CurbKick;
    public string Body = "", Wheel = "";
    public float Length, Width, Wheelbase, Track, AxlesAhead, WheelRadius, TireWidth;
    public float ExhaustBack, ExhaustRight, ExhaustHeight, CameraDistance, CameraHeight;
    public float ReverseSpeed, Coasting, AirDrag, AirSpeed, SteerSlow, SteerSpeed, SteerIn, SteerBack, Caster;
    public float FrontWeight, MassHeight, YawInertia, PitchInertia, RollInertia, BrakeFront, SlipPeak;
    public float Spring, Damping, WheelDrop, WheelTravel, Clearance, CurbDrag;
    public float[] Gears = Array.Empty<float>();
    public float LeastPull, ReverseGear, FinalDrive, Idle, Redline, ShiftUp, ShiftDown, ShiftTime;

    public static CarValues Parse(string text) => TextFile.Parse<CarValues>(text, "car");
}

/// <summary>What belongs to the driver and the world rather than to one car: handling.txt.</summary>
public sealed class Handling
{
    public string Car = "";
    public float SidewalkGrip, GrassGrip, WallDrag, WallBounce, DeadZone, StickCurve;

    public static Handling Parse(string text) => TextFile.Parse<Handling>(text, "handling");
}

/// <summary>Reads files such as handling.txt into the public fields of a class.</summary>
public static class TextFile
{
    /// <summary>Lines of "name value # comment", or several values for a list. Every name must be there once, so a typo can't pass unnoticed.</summary>
    public static T Parse<T>(string text, string file) where T : new()
    {
        var h = new T();
        var fields = typeof(T).GetFields().ToDictionary(f => string.Concat(f.Name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLower(c) : char.ToLower(c).ToString())));
        int line = 0;
        foreach (var raw in text.Split('\n'))
        {
            line++;
            var w = raw.Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 0) continue;
            if (!fields.Remove(w[0], out var field)) throw new FormatException($"{file}, line {line}: '{w[0]}' is unknown or there twice");
            if (field.FieldType == typeof(string))
            {
                field.SetValue(h, w.Length == 2 ? w[1] : throw new FormatException($"{file}, line {line}: write a name and one word"));
                continue;
            }
            bool list = field.FieldType == typeof(float[]);
            if (w.Length < 2 || w.Length > 2 && !list) throw new FormatException($"{file}, line {line}: write a name and one number");
            var values = Array.ConvertAll(w[1..], t => float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && v >= 0 ? v
                : throw new FormatException($"{file}, line {line}: '{t}' is not a number of 0 or more"));
            field.SetValue(h, list ? values : values[0]);
        }
        if (fields.Count > 0) throw new FormatException($"{file}: missing {string.Join(", ", fields.Keys)}");
        return h;
    }
}
