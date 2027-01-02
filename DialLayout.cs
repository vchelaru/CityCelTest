namespace CityCelTest;

/// <summary>
/// Where the ticks, the numbers, the red arc and the label of a round dial stand, without drawing: in the dial's own units from its top left corner, y down.
/// Text is placed by the edge of its letters and not by its middle: it keeps Gap to every tick, to the arc, to the hub of the needle and to the rim, however wide it is. UI-STYLE.md has the rule, Tests/DialLayoutTests.cs holds every scale to it.
/// </summary>
public static class DialLayout
{
    /// <summary>Degrees against the clock from the right: where a dial begins, and how far it goes around.</summary>
    public const float From = 225, Sweep = 270;
    /// <summary>What letters keep clear of everything else on a dial, on one as large as the map. As wide as a long tick, and what the ticks keep from the rim. A small dial has 3, as its rim is thinner.</summary>
    public const float Gap = 4;
    /// <summary>The side of the largest dial, as of the map.</summary>
    public const float Size = 188;

    /// <summary>left, top, right, bottom of what is seen of a text.</summary>
    public readonly record struct Box(float Left, float Top, float Right, float Bottom)
    {
        /// <summary>From a point to the box, 0 inside.</summary>
        public float Away(float x, float y) => MathF.Sqrt(Sq(MathF.Max(MathF.Max(Left - x, x - Right), 0)) + Sq(MathF.Max(MathF.Max(Top - y, y - Bottom), 0)));
        public float Away(Box o) => MathF.Sqrt(Sq(MathF.Max(MathF.Max(Left - o.Right, o.Left - Right), 0)) + Sq(MathF.Max(MathF.Max(Top - o.Bottom, o.Top - Bottom), 0)));
        /// <summary>From a point to its farthest corner.</summary>
        public float Far(float x, float y) => MathF.Sqrt(Sq(MathF.Max(x - Left, Right - x)) + Sq(MathF.Max(y - Top, Bottom - y)));
        public Box Wider(float by) => new(Left - by, Top - by, Right + by, Bottom + by);
        static float Sq(float v) => v * v;
    }
    /// <summary>A line from Inner to Outer, measured from the middle, this wide.</summary>
    public readonly record struct Tick(float Angle, float Inner, float Outer, float Wide);
    /// <summary>X, Y: the middle of its line, which is where Gum wants it. Ink: the letters themselves.</summary>
    public readonly record struct Word(string Text, int Size, float X, float Y, Box Ink);
    /// <summary>Between two circles around the middle. Start: its end at the lower angle.</summary>
    public readonly record struct Arc(float Start, float Sweep, float Inner, float Outer);
    /// <summary>Middle: of the dial, in both directions. Face: the radius of the blue inside the rim. Hub: of the disc on the needle. Lamp: the red box behind the label of a dial with names. Window: of the digits of the height. Needle: how long it is from the middle.</summary>
    public sealed record Dial(float Top, float Scale, float Thin, float Middle, float Face, float Hub, float Gap, Tick[] Ticks, Word[] Numbers, Word Label, Arc? Red, Box Lamp, float Needle, Box? Window = null);

    /// <summary>The speed, with room above the fastest the car goes.</summary>
    public static Dial Speed(float topSpeed, bool plane = false)
    {
        float top = plane ? 280 : MathF.Ceiling(topSpeed * 1.08f / 20) * 20;
        float step = top > 420 ? 80 : top > 280 ? 60 : top > 160 ? 40 : top > 80 ? 20 : 10;
        return Round(1, MathF.Ceiling(top / step) * step, step, 2, "km/h", null);       // it ends on a number
    }

    /// <summary>The turns of the engine in thousands, red from the redline on.</summary>
    public static Dial Revs(float redline)
    {
        float top = MathF.Ceiling(redline / 1000 + .4f);
        return Round(.6f, top, 2, 2, "rpm", (redline / 1000, top));
    }

    /// <summary>From here down the tank is low: the arc is red and a lamp blinks.</summary>
    public const float Low = .13f;
    static readonly string[] GasNames = ["E", "", "F"], PowerNames = ["0", "", "1"];
    /// <summary>What is left in the tank, or in the plane how far the engine is opened. "power" is too wide to stand between two names at the rim, so it is above the needle, as the label of the height is.</summary>
    public static Dial Gas(bool plane = false) => Round(.5f, 1, .5f, 2, plane ? "power" : "gas", plane ? null : (.02f, Low), plane ? PowerNames : GasNames, plane);

    /// <summary>From 0 to top with a number every step and parts ticks for each. scale: 1 is as large as the map. names: instead of the numbers, and each in place of its tick; an empty one leaves the tick. above: the label is over the hub and not under it.</summary>
    public static Dial Round(float scale, float top, float step, int parts, string unit, (float From, float To)? red, string[]? names = null, bool above = false)
    {
        float middle = Size * scale / 2, thin = MathF.Max(scale, .75f), gap = Gap * thin, ring = middle - 17 * thin, face = middle - 13 * thin, hub = 12 * scale;
        int count = (int)MathF.Round(top / step * parts), size = scale < 1 ? 13 : 17;
        var ticks = new List<Tick>();
        var numbers = new List<Word>();
        for (int i = 0; i <= count; i++)
        {
            bool major = i % parts == 0;
            float value = i * step / parts, a = Angle(value, top), length = (major ? 13 : 7) * scale;
            string? name = major ? names?[i / parts] : null;
            if (name is null or "") ticks.Add(new(a, ring - length, ring, (major ? 4 : 2.5f) * thin));
            if (!major || name == "") continue;
            string text = name ?? ((int)MathF.Round(value)).ToString();
            var (wide, up, down) = Ink(text, size);
            float hw = wide / 2, hh = (up + down) / 2, cos = MathF.Cos(a * MathF.PI / 180), sin = MathF.Sin(a * MathF.PI / 180);
            float reach = hw * MathF.Abs(cos) + hh * MathF.Abs(sin);           // how far its box goes on from its middle, towards the rim
            // a number: its outer edge the gap inside its tick. A name: as far out as the ticks go, with its farthest corner
            float r = name == null ? ring - 13 * scale - gap - reach : -reach + MathF.Sqrt(reach * reach - (hw * hw + hh * hh - ring * ring));
            numbers.Add(Place(text, size, middle + cos * r, middle - sin * r));
        }

        // the label: where it always was, or higher if its lower corners would come too near the rim
        int small = scale < 1 ? 11 : 14;
        var (lw, lu, ld) = Ink(unit, small);
        float bottom = MathF.Min(middle + 62 * scale + Baseline * small + ld, middle + MathF.Sqrt(Sq(face - gap) - Sq(lw / 2)));
        // above: in the middle between the hub and the tick at the top
        var label = Place(unit, small, middle, above ? middle - (hub + ring - 13 * scale) / 2 : bottom - (lu + ld) / 2);
        // the lamp: around the label, and no nearer to a name than the gap
        Box lamp = label.Ink.Wider(gap + 1);

        Arc? arc = null;
        if (red is var (from, to))
        {
            float low = Angle(to, top), high = Angle(from, top), inner = ring - 9 * scale;
            bool Near(float angle)
            {
                float cos = MathF.Cos(angle * MathF.PI / 180), sin = MathF.Sin(angle * MathF.PI / 180);
                foreach (var n in numbers)
                    for (float r = inner; r <= ring + .01f; r += (ring - inner) / 4)
                        if (n.Ink.Away(middle + cos * r, middle - sin * r) < gap) return true;
                return false;
            }
            // it ends before a letter, and doesn't run into it
            while (high > low && Near(high)) high -= .5f;
            while (low < high && Near(low)) low += .5f;
            arc = new(low, high - low, inner, ring);
        }
        // the needle ends just inside the numbers, so it doesn't hide the one it points at; only a wide number (100 on the speed, 10 on a small dial) reaches under it, or the needle would be a stub
        float needle = Math.Clamp(numbers.Min(n => n.Ink.Away(middle, middle)) - 1, 34 * scale, 42 * scale);
        return new(top, scale, thin, middle, face, hub, gap, ticks.ToArray(), numbers.ToArray(), label, arc, lamp, needle);
    }

    /// <summary>The width and the height of one digit in the window of the height, and of the rim around them.</summary>
    public const float DigitWide = 7.6f, DigitHigh = 12.5f, DigitRim = 1.3f;
    /// <summary>How far the middle of that window is under the middle of the dial.</summary>
    public const float WindowLow = 15;

    /// <summary>The height of the plane: a tick every 20 m around the whole dial, a number in place of the tick of every 100 m, and under the hub a window of four digits. At the rim the numbers keep clear of that window.</summary>
    public static Dial Height(float scale = .6f)
    {
        const int parts = 5;
        float middle = Size * scale / 2, thin = MathF.Max(scale, .75f), gap = Gap * thin, ring = middle - 17 * thin;
        int count = (int)(HeightText.Around / 100) * parts;
        var ticks = new List<Tick>();
        var numbers = new List<Word>();
        for (int i = 0; i < count; i++)
        {
            float a = 90 - 360f * i / count;
            if (i % parts != 0) { ticks.Add(new(a, ring - 3, ring, 2 * thin)); continue; }
            string text = (i / parts).ToString();
            var (wide, up, down) = Ink(text, 13);
            float hw = wide / 2, hh = (up + down) / 2, cos = MathF.Cos(a * MathF.PI / 180), sin = MathF.Sin(a * MathF.PI / 180), reach = hw * MathF.Abs(cos) + hh * MathF.Abs(sin);
            float r = -reach + MathF.Sqrt(reach * reach - (hw * hw + hh * hh - ring * ring));
            numbers.Add(Place(text, 13, middle + cos * r, middle - sin * r));
        }
        var (_, lu, ld) = Ink("x 100 m", 9);
        var label = Place("x 100 m", 9, middle, middle - 16.5f + Baseline * 9 + ld - (lu + ld) / 2);       // the middle of its line is 16.5 over the middle
        float left = middle - 2 * DigitWide - DigitRim, top = middle + WindowLow - DigitHigh / 2 - DigitRim;
        return new(HeightText.Around, scale, thin, middle, middle - 13 * thin, 12 * scale, gap, ticks.ToArray(), numbers.ToArray(), label, null, default, 40, new Box(left, top, 2 * middle - left, top + DigitHigh + 2 * DigitRim));
    }

    static float Sq(float v) => v * v;
    public static float Angle(float value, float top) => From - Sweep * Math.Clamp(value / top, 0, 1);

    /// <summary>A text whose letters have their middle here.</summary>
    public static Word Place(string text, int size, float x, float y)
    {
        var (wide, up, down) = Ink(text, size);
        float half = (up + down) / 2;
        return new(text, size, x, y + half - down - Baseline * size, new(x - wide / 2, y - half, x + wide / 2, y + half));
    }

    // Arial Bold, in parts of its size: how far the line the letters stand on is below the middle of Gum's text (.29 to .39 as drawn, with the size), the height of capitals and digits, of small letters, how far g and p hang down,
    // and what the first and the last letter of a text leave empty at its sides
    const float Baseline = .36f, Cap = .716f, Small = .519f, Below = .21f, Side = .05f;
    static float Wide(char c) => c switch { 'E' => .667f, 'm' => .889f, 'w' => .778f, 'r' => .389f, 'F' or 'g' or 'h' or 'o' or 'p' => .611f, '/' or ' ' => .278f, _ => .556f };

    /// <summary>What is seen of a text of this size: its width, and how far it goes up and down from the line it stands on.</summary>
    public static (float Wide, float Up, float Down) Ink(string text, float size)
    {
        float wide = 0;
        bool tall = false, deep = false;
        foreach (char c in text)
        {
            wide += Wide(c);
            tall |= !"acegmnoprsuvwxz ".Contains(c);
            deep |= "gjpqy".Contains(c);
        }
        return ((wide - Side) * size, (tall ? Cap : Small) * size, deep ? Below * size : 0);
    }
}
