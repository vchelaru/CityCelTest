namespace CityGen;

/// <summary>A platform as the plan orders it: along the track behind the station, on the side of the station.</summary>
public sealed record PlatformPlan(double Width, Written Line)
{
    public const double Least = 2, Most = 8, Usual = 3;              // m: the standard asks for 2 where trains stop on one side
}

/// <summary>
/// Where people wait for a train. All of it follows from a few numbers: as long as the train that stops there, as high as the floor of its cars, and as wide as the plan says.
/// From S0 to S1 along the line, on one side of it: 1 for the left. Gate: where one comes in from the station, and Steps: how deep the stairs there can be, 0 for none. Boards: where its name stands.
/// </summary>
public sealed record Platform(Curve Line, double S0, double S1, int Side, double Width, double Gate, double Steps, double[] Boards)
{
    /// <summary>From the middle of the track to its edge. A car is 1.35 m to each side, and its doors stick out a little.</summary>
    public const double Edge = 1.5;
    /// <summary>Its top over the bed: 2 cm under the foot of the doors, which is .9 m up in the model of a car.</summary>
    public const double High = .9 + Railway.Stands - .02;
    /// <summary>So much longer than the train, at each end.</summary>
    public const double More = 1.5;
    /// <summary>The board with the name: how wide and high it is, from where over the platform, and how far it stands from the back.</summary>
    public const double BoardWide = 2.4, BoardHigh = .9, BoardLow = 1.25, BoardBack = .55;
    public const double GateHalf = 2.5;

    /// <summary>Its roof at the front and at the back, over the floor, and how thick it is.</summary>
    public const double RoofFront = 3.05, RoofBack = 2.75, RoofThick = .14;
    /// <summary>The middle of a lamp under the roof, from the track.</summary>
    public const double Lamp = Edge + 1.41;

    public double Back => Edge + Width;
    /// <summary>The roof in parts of one length, each with a lamp: over the middle, as far as there is room between the boards.</summary>
    public (double A, double B)[] Roof
    {
        get
        {
            double half = Math.Min((S1 - S0) / 5, 12), middle = Math.Clamp(Gate, S0 + half + 2, S1 - half - 2);
            half = Math.Min(half, Boards.Min(b => Math.Abs(b - middle)) - BoardWide);
            int n = Math.Max((int)Math.Ceiling(half / 2 - 1e-6), 1);
            return Enumerable.Range(0, n).Select(i => (middle - half + 2 * half * i / n, middle - half + 2 * half * (i + 1) / n)).ToArray();
        }
    }
    /// <summary>A place on it: so far along the line, and so far from the middle of the track toward the platform.</summary>
    public (double X, double Y) At(double s, double off) => Line.At(s, Side * off);
}
