using System.Globalization;
using System.Numerics;
using System.Reflection;

namespace CarPhysics;

/// <summary>Everything that belongs to one car, in the units of its file in cars/.</summary>
public sealed class CarValues
{
    public float TopSpeed, Acceleration, Braking, Grip, RearSlide, GripLoss, SteerAtSpeed, CurbKick;
    public string Body = "", Wheel = "";
    public float Length, Width, Wheelbase, Track, AxlesAhead, WheelRadius, TireWidth;
    public float ExhaustBack, ExhaustHeight, CameraDistance, CameraHeight;
    public float ReverseSpeed, Coasting, AirDrag, AirSpeed, SteerSlow, SteerSpeed, SteerIn, SteerBack, Caster;
    public float FrontWeight, MassHeight, YawInertia, PitchInertia, RollInertia, BrakeFront, SlipPeak;
    public float Spring, Damping, WheelDrop, WheelTravel, Clearance, CurbDrag;
    [Signed] public float[] ExhaustRight = Array.Empty<float>();
    public float[] Gears = Array.Empty<float>();
    public float LeastPull, ReverseGear, FinalDrive, Idle, Redline, ShiftUp, ShiftDown, ShiftTime;
    // The first recordings have none of these. Without them a car is as all cars were then
    [Optional] public string Name = "Car";
    [Optional] public float Mass = 700, RearDrive = 0, Climb = 0, LooseGrip = 1, SmokeLate = 1, WindTaken = 1, WindRise = 0, Downforce = 0;
    [Optional] public float Tank = 0, TankLasts = 40, IdleUse = 0;
    [Optional] public float RoofHeight = 1.5f, RoofBack = .88f, RoofAhead = .25f, RoofWidth = .86f, SideHeight = .85f;

    /// <summary>The end of one of its tailpipes, on the car.</summary>
    public Vector3 Exhaust(int pipe) => new(-ExhaustBack, -ExhaustRight[pipe], ExhaustHeight);

    Vector3[]? _corners;
    /// <summary>
    /// Of the body: ahead and left in half lengths and widths of the car, and m up. On each side the roof, rear and front, and the side below
    /// the windows, rear and front. The underside has its bumpers.
    /// </summary>
    public Vector3[] Corners => _corners ??= new float[] { -1, 1 }.SelectMany(side => new Vector3[]
        { new(-RoofBack, RoofWidth * side, RoofHeight), new(RoofAhead, RoofWidth * side, RoofHeight), new(-1, side, SideHeight), new(1, side, SideHeight) }).ToArray();

    public static CarValues Parse(string text) => TextFile.Parse<CarValues>(text, "car");
}

/// <summary>What belongs to the driver and the world rather than to one car: handling.txt.</summary>
public sealed class Handling
{
    public string Car = "";
    public float SidewalkGrip, GrassGrip, WallDrag, WallBounce, DeadZone, StickCurve;
    // recordings from before the wind have none
    [Optional] public float WindPush = 0, WindSide = 1, WindThings = 0, WindBoxes = 0;

    public static Handling Parse(string text) => TextFile.Parse<Handling>(text, "handling");
}

/// <summary>A value that a file may leave out. It is then what the class says.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class OptionalAttribute : Attribute;

/// <summary>A value that may be below 0.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class SignedAttribute : Attribute;

/// <summary>Reads files such as handling.txt into the public fields of a class.</summary>
public static class TextFile
{
    /// <summary>Lines of "name value # comment", or several values for a list. Every name that isn't optional must be there once, so a typo can't pass unnoticed.</summary>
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
            bool list = field.FieldType == typeof(float[]), signed = field.IsDefined(typeof(SignedAttribute), false);
            if (w.Length < 2 || w.Length > 2 && !list) throw new FormatException($"{file}, line {line}: write a name and one number");
            var values = Array.ConvertAll(w[1..], t => float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && (v >= 0 || signed) ? v
                : throw new FormatException($"{file}, line {line}: '{t}' is not a number{(signed ? "" : " of 0 or more")}"));
            field.SetValue(h, list ? values : values[0]);
        }
        foreach (var (name, _) in fields.Where(f => f.Value.GetCustomAttribute<OptionalAttribute>() != null).ToArray()) fields.Remove(name);
        if (fields.Count > 0) throw new FormatException($"{file}: missing {string.Join(", ", fields.Keys)}");
        return h;
    }
}
