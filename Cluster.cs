using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>
/// The instruments of a car as one half dial of paper, the "wide protractor": a red needle for the speed that comes out from under a cover sheet, and on that sheet the numbers of the
/// speed, a small dial for the turns of the engine, one for the gas and the gear in a seal, so that the needle crosses nothing. In the foot: an arrow for each blinker and the speed as a number.
/// Face is what stands still, for the picture that the dashboard keeps of it; Live is the little that moves, at the same place.
/// </summary>
sealed class Cluster
{
    /// <summary>Of the whole piece with its shadow, and how far its box is from the right and the bottom of the screen.</summary>
    public const float Wide = 372, High = 212, Right = 22, Bottom = 18;
    // the pin, the radius of the dial and of the cover sheet, where the scale of the speed begins and how far it goes (degrees, against the clock from the right)
    const float Cx = 186, Cy = 176, R = 176, C = 130, From = 174, Sweep = 168;
    const float Foot = 34, Line = 2.5f;                                         // below the pin, and the ink around the dial
    static readonly Color Shadow = new Color(25, 20, 45) * .42f;
    const float MiniR = 37, MiniY = Cy - 25, MiniX = 50;                       // the small dials: half circles left and right of the pin
    /// <summary>Degrees the piece is turned, as paper that was put down by hand.</summary>
    internal static float Turn = .5f;
    static readonly Color Brass = new(0xC8, 0x9F, 0x6B), Green = new(0x3A, 0xA7, 0x45);
    static readonly string[] Numbers = Enumerable.Range(0, 1000).Select(i => i.ToString()).ToArray();
    static readonly System.Numerics.Vector2[] Arrow = [new(-12, -5), new(0, -5), new(0, -11), new(13, 0), new(0, 11), new(0, 5), new(-12, 5), new(-12, -5)];

    public readonly ContainerRuntime Face = Box(), Live = Box();
    readonly ContainerRuntime _hand = new() { Width = 0, Height = 0, X = Cx, Y = Cy };
    readonly RectangleRuntime _turns, _gas, _low;
    readonly PolygonRuntime[] _signals = new PolygonRuntime[2];                 // left, right
    readonly TextRuntime _gear = Round(20, Seal, "1"), _speed = Round(21, PaperInk, "0"), _lowText = Round(12, Seal, "gas");
    readonly float _speedTop, _turnsTop;
    int _shownSpeed, _shownGear = 1;

    /// <param name="speedTop">km/h at the end of the scale.</param>
    /// <param name="step">km/h from one number to the next.</param>
    /// <param name="turnsTop">Turns a minute at the end of the small dial, and where its red begins.</param>
    /// <param name="low">Of a tank: below this the gas dial is red.</param>
    public Cluster(float speedTop, float step, float turnsTop, float redline, float low)
    {
        (_speedTop, _turnsTop) = (speedTop, turnsTop);
        // the dial: a half circle on a foot
        Sheet(R, Foot, Line, 5, 6);
        int ticks = (int)MathF.Round(speedTop / step * 4);
        for (int i = 0; i <= ticks; i++) Tick(Cx, Cy, From - Sweep * i / ticks, R - 7, i % 2 == 0 ? 17 : 8, i % 2 == 0 ? 3 : 1.6f);

        // the cover sheet, which the needle comes out from under: so only the end of the needle is ever drawn
        Sheet(C, 0, 2, 3, 3);
        var texts = new List<TextRuntime>();                                // after all shapes: each change between shapes and text costs a draw
        int numbers = (int)MathF.Round(speedTop / step);
        for (int i = 0; i <= numbers; i++)
        {
            var (x, y) = At(Cx, Cy, From - Sweep * i / numbers, C - 17);
            texts.Add(Words(Numbers[(int)(i * step)], 18, x, y - (i == 0 || i == numbers ? 1 : 0)));
        }
        int thousands = (int)MathF.Round(turnsTop / 1000);
        _turns = Mini(Cx - MiniX, thousands, "0", Numbers[thousands], "×1000", (redline / turnsTop, 1), texts);
        _gas = Mini(Cx + MiniX, 8, "E", "F", "gas", (0, low), texts);

        // the gear in a seal
        Face.AddChild(new CircleRuntime { X = Cx - 15, Y = Cy - 80 - 15, Width = 30, Height = 30, IsFilled = true, FillColor = Paper, StrokeColor = Seal, StrokeWidth = 3 });
        // the pin that holds both sheets
        Face.AddChild(new CircleRuntime { X = Cx - 9, Y = Cy - 9, Width = 18, Height = 18, IsFilled = true, FillColor = Brass, StrokeColor = PaperInk, StrokeWidth = 2 });
        Face.AddChild(new RectangleRuntime { X = Cx - 4.5f, Y = Cy - .75f, Width = 9, Height = 1.5f, IsFilled = true, FillColor = PaperInk, StrokeWidth = 0 });
        for (int i = 0; i < 2; i++)
        {
            Face.AddChild(Signal(i, Paper, new Color(PaperInk, .5f)));
            Live.AddChild(_signals[i] = Signal(i, Green, PaperInk));       // before the other shapes that move: after them, a lit one costs a draw more
            _signals[i].Visible = false;
        }
        texts.Add(Words("km/h", 13, Cx + 2, Cy + 23, HorizontalAlignment.Left));
        foreach (var text in texts) Face.AddChild(text);

        // what moves: the shapes first, then the words
        Live.AddChild(_hand);
        _hand.AddChild(new RectangleRuntime { X = C + 1.5f, Width = R - 12 - C - 1.5f, Height = 6, YOrigin = VerticalAlignment.Center, IsFilled = true, FillColor = Seal, StrokeColor = PaperInk, StrokeWidth = 1.6f, CornerRadius = 1.5f });
        Live.AddChild(_turns);
        Live.AddChild(_gas);
        // a tank that is nearly empty: the word of its dial in a seal, which goes on and off
        _low = new RectangleRuntime { X = Cx + MiniX, Y = Cy - 10.5f, Width = 38, Height = 18, XOrigin = HorizontalAlignment.Center, YOrigin = VerticalAlignment.Center, CornerRadius = 5, IsFilled = true, FillColor = Paper, StrokeColor = Seal, StrokeWidth = 2, Visible = false };
        Live.AddChild(_low);
        Place(_lowText, Cx + MiniX, Cy - 10.5f);
        _lowText.Visible = false;
        Live.AddChild(_lowText);
        Place(_gear, Cx, Cy - 80);
        _gear.Rotation = 6;
        Live.AddChild(_gear);
        Place(_speed, Cx - 4, Cy + 21, HorizontalAlignment.Right);
        Live.AddChild(_speed);
        Show(0, 0, 1, 1, 0, false);

        // a half circle of paper around the pin on a foot this high, with its hard shadow. A rectangle can't be it: Gum makes no corner rounder than half the shorter side
        void Sheet(float r, float foot, float line, float right, float down)
        {
            const int parts = 72;
            var points = new List<System.Numerics.Vector2> { new(Cx - r, Cy + foot) };
            for (int i = 0; i <= parts; i++) points.Add(new(Cx - r * MathF.Cos(MathF.PI * i / parts), Cy - r * MathF.Sin(MathF.PI * i / parts)));
            points.Add(new(Cx + r, Cy + foot));
            points.Add(points[0]);
            foreach (var (color, x, y) in new[] { (Shadow, right, down), (Paper, 0f, 0f) })
            {
                var filled = new PolygonRuntime { X = x, Y = y, IsFilled = true, FillColor = color, Color = Color.Transparent, StrokeWidth = 0 };
                filled.SetPoints(points);
                Face.AddChild(filled);
            }
            // the ink line: an arc and straight bars, which are smooth where the line of a polygon is not
            Face.AddChild(Arc(Cx, Cy, r, line, PaperInk, 0, 180));
            Bar(Cx - r - line / 2, Cy + foot - line / 2, 2 * r + line, line);
            if (foot > 0) { Bar(Cx - r - line / 2, Cy, line, foot); Bar(Cx + r - line / 2, Cy, line, foot); }
        }

        void Bar(float x, float y, float wide, float high) => Face.AddChild(new RectangleRuntime { X = x, Y = y, Width = wide, Height = high, IsFilled = true, FillColor = PaperInk, StrokeWidth = 0, CornerRadius = MathF.Min(wide, high) / 2 });

        void Tick(float cx, float cy, float a, float outer, float length, float width)
        {
            var bar = new RectangleRuntime { Width = length, Height = width, XOrigin = HorizontalAlignment.Left, YOrigin = VerticalAlignment.Center, IsFilled = true, FillColor = PaperInk, StrokeWidth = 0, CornerRadius = width / 2, Rotation = a };
            (bar.X, bar.Y) = At(cx, cy, a, outer - length);
            Face.AddChild(bar);
        }

        // a small dial from left to right over a half circle, with a red part. Returns its needle
        RectangleRuntime Mini(float mx, int parts, string left, string right, string name, (float From, float To) red, List<TextRuntime> words)
        {
            Face.AddChild(Arc(mx, MiniY, MiniR - 3, 6, Seal, 180 - 180 * red.To, 180 * (red.To - red.From)));
            Face.AddChild(Arc(mx, MiniY, MiniR, 2, PaperInk, 0, 180));
            for (int i = 0; i <= parts; i++)
            {
                bool major = i == 0 || i == parts || i * 2 == parts;
                Tick(mx, MiniY, 180 - 180f * i / parts, MiniR - 1, major ? 10 : 6, major ? 2.4f : 1.6f);
            }
            Face.AddChild(new CircleRuntime { X = mx - 3.5f, Y = MiniY - 3.5f, Width = 7, Height = 7, IsFilled = true, FillColor = PaperInk, StrokeWidth = 0 });
            words.Add(Words(left, 14, mx - MiniR + 5, Cy - 11));
            words.Add(Words(right, 14, mx + MiniR - 5, Cy - 11));
            words.Add(Words(name, 11, mx, Cy - 10.5f));
            return new RectangleRuntime { X = mx, Y = MiniY, Width = MiniR - 8, Height = 2.6f, XOrigin = HorizontalAlignment.Left, YOrigin = VerticalAlignment.Center, IsFilled = true, FillColor = PaperInk, StrokeWidth = 0, CornerRadius = 1.3f };
        }

        // around a middle, with the middle of its line this far from it
        static ArcRuntime Arc(float mx, float my, float r, float thick, Color color, float from, float sweep) => new()
        {
            X = mx - r - thick / 2, Y = my - r - thick / 2, Width = 2 * r + thick, Height = 2 * r + thick, Thickness = thick, Color = color, StartAngle = from, SweepAngle = sweep, IsEndRounded = false,
        };

        static PolygonRuntime Signal(int side, Color fill, Color line)
        {
            var arrow = new PolygonRuntime { X = side == 0 ? 28 : Wide - 28, Y = Cy + 18, IsFilled = true, FillColor = fill, Color = line, StrokeWidth = 2.5f };
            arrow.SetPoints(Arrow.Select(p => new System.Numerics.Vector2(side == 0 ? -p.X : p.X, p.Y)).ToArray());
            return arrow;
        }
    }

    static ContainerRuntime Box()
    {
        var box = new ContainerRuntime { Width = Wide, Height = High, Rotation = Turn, HasEvents = false };
        box.Anchor(Anchor.BottomRight);
        (box.X, box.Y) = (-Right, -Bottom);
        return box;
    }

    static (float X, float Y) At(float cx, float cy, float degrees, float r) => (cx + MathF.Cos(MathHelper.ToRadians(degrees)) * r, cy - MathF.Sin(MathHelper.ToRadians(degrees)) * r);

    static TextRuntime Words(string text, int size, float x, float y, HorizontalAlignment from = HorizontalAlignment.Center) => Place(Round(size, PaperInk, text), x, y, from);

    static TextRuntime Place(TextRuntime text, float x, float y, HorizontalAlignment from = HorizontalAlignment.Center)
    {
        (text.XOrigin, text.YOrigin, text.X, text.Y) = (from, VerticalAlignment.Center, x, y);
        return text;
    }

    /// <summary>speed: km/h. turns: of the engine in a minute. gear: 0 or less is reverse. gas: 0 to 1. signal: the blinker that is lit now, 1 left and -1 right. low: the seal of an empty tank shows.</summary>
    public void Show(float speed, float turns, int gear, float gas, int signal, bool low)
    {
        _hand.Rotation = From - Sweep * Math.Clamp(speed / _speedTop, 0, 1);
        _turns.Rotation = 180 - 180 * Math.Clamp(turns / _turnsTop, 0, 1);
        _gas.Rotation = 180 - 180 * Math.Clamp(gas, 0, 1);
        int whole = Math.Clamp((int)MathF.Round(speed), 0, Numbers.Length - 1);
        if (whole != _shownSpeed) _speed.Text = Numbers[_shownSpeed = whole];
        if (gear != _shownGear) _gear.Text = (_shownGear = gear) <= 0 ? "R" : Numbers[gear];
        for (int i = 0; i < 2; i++) if (_signals[i].Visible != (signal == 1 - 2 * i)) _signals[i].Visible = signal == 1 - 2 * i;
        if (_low.Visible != low) _low.Visible = _lowText.Visible = low;
    }

    /// <summary>For tests, read back from what is on screen: the km/h and the turns that the needles point at, the gear, how full the gas dial says the tank is, and the number in the foot.</summary>
    internal float Speed => (From - _hand.Rotation) / Sweep * _speedTop;
    internal float Turns => (180 - _turns.Rotation) / 180 * _turnsTop;
    internal string Gear => _gear.Text!;
    internal float Gas => (180 - _gas.Rotation) / 180;
    internal string Number => _speed.Text!;
    internal bool Low => _low.Visible;
    internal string Signal => _signals[0].Visible ? "left" : _signals[1].Visible ? "right" : "none";
}
