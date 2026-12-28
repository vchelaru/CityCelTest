using CarPhysics;
using Gum;
using Gum.GueDeriving;
using Gum.Renderables;
using Gum.Wireframe;
using KernSmith.Gum;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;

namespace CityCelTest;

/// <summary>
/// Tachometer with the gear at the bottom left, speedometer at the bottom right, clock at the top right. Drawn with Gum, in units of 1/720 of the
/// window's height, so it keeps its proportions in any window.
/// </summary>
public sealed class Dashboard
{
    const float Size = 188, Margin = 14, From = 225, Sweep = 270;           // degrees, counterclockwise from the right
    static readonly string[] GearNames = Enumerable.Range(0, 20).Select(i => i == 0 ? "R" : i.ToString()).ToArray();

    static readonly string[] Times = Enumerable.Range(0, 1440).Select(i => $"{i / 60}:{i % 60:00}").ToArray();          // of every minute

    /// <summary>The time of day as text, in steps of so many minutes.</summary>
    public static string Clock(double hour, int step = 1) => Times[Minute(hour, step)];
    static int Minute(double hour, int step) => (int)(hour * 60 + .01) / step * step % 1440;

    Palette _palette = null!;
    /// <summary>The colors for the next Build.</summary>
    public Palette Palette { set => _palette = value; }
    readonly ContainerRuntime _root = new();
    RectangleRuntime _speed = null!, _rpm = null!;
    TextRuntime _gear = null!, _clock = null!;
    float _speedTop, _rpmTop;
    int _shownGear, _shownTime;

    public Dashboard(Game game)
    {
        TextRuntime.UseFontOversampling = true;                             // sharp numbers when the window is enlarged
        GumService.Default.Initialize(game);
        ShapeRenderer.Self.Initialize();
        CustomSetPropertyOnRenderable.InMemoryFontCreator = new KernSmithFontCreator(game.GraphicsDevice);
        GumService.Default.EnableZoomToWindow(defaultZoom: game.GraphicsDevice.PresentationParameters.BackBufferHeight / 720f);
        _root.Dock(Dock.Fill);
        _root.AddToRoot();
    }

    /// <summary>Makes the dials for this car, so the needles always have room.</summary>
    public void Build(CarValues car)
    {
        for (int i = _root.Children.Count - 1; i >= 0; i--) ((GraphicalUiElement)_root.Children[i]).Parent = null;
        _speedTop = MathF.Ceiling(car.TopSpeed * 1.08f / 20) * 20;
        _rpmTop = MathF.Ceiling(car.Redline / 1000 + .4f) * 1000;
        _rpm = Dial(Anchor.BottomLeft, _rpmTop / 1000, 1, 2, "x1000 rpm", car.Redline / 1000);
        _speed = Dial(Anchor.BottomRight, _speedTop, _speedTop > 160 ? 40 : _speedTop > 80 ? 20 : 10, 2, "km/h", null);

        var badge = new RectangleRuntime { Width = 58, Height = 66, CornerRadius = 9, IsFilled = true, FillColor = Color("yellow"), StrokeColor = Ink, StrokeWidth = 4 };
        badge.Anchor(Anchor.BottomLeft);
        badge.X = Margin + Size + 6;
        badge.Y = -Margin;
        _root.AddChild(badge);
        _gear = Text("1", 50, Ink);
        badge.AddChild(_gear);
        _gear.Anchor(Anchor.Center);
        _shownGear = 1;

        var plate = new RectangleRuntime { Width = 116, Height = 50, CornerRadius = 9, IsFilled = true, FillColor = _palette["indigo"].Shade, StrokeColor = Ink, StrokeWidth = 4 };
        plate.Anchor(Anchor.TopRight);
        (plate.X, plate.Y) = (-Margin, Margin);
        _root.AddChild(plate);
        var rim = new RectangleRuntime { Width = 108, Height = 42, CornerRadius = 6, IsFilled = false, StrokeColor = Color("chrome"), StrokeWidth = 4 };
        plate.AddChild(rim);
        rim.Anchor(Anchor.Center);
        _clock = Text(Times[_shownTime], 28, Microsoft.Xna.Framework.Color.White);
        plate.AddChild(_clock);
        _clock.Anchor(Anchor.Center);
    }

    static readonly Color Ink = new(26, 28, 44);
    Color Color(string name) => _palette[name].Mid;

    static TextRuntime Text(string text, int size, Color color) => new()
    {
        Font = "Arial", IsBold = true, FontSize = size, Color = color, Text = text,
        WidthUnits = Gum.DataTypes.DimensionUnitType.RelativeToChildren, HeightUnits = Gum.DataTypes.DimensionUnitType.RelativeToChildren, Width = 0, Height = 0,
    };

    /// <summary>A round dial from 0 to top with a number every step. Returns its needle.</summary>
    RectangleRuntime Dial(Anchor corner, float top, float step, int parts, string unit, float? red)
    {
        const float middle = Size / 2;
        var dial = new ContainerRuntime { Width = Size, Height = Size };
        dial.Anchor(corner);
        dial.X = corner == Anchor.BottomLeft ? Margin : -Margin;
        dial.Y = -Margin;
        _root.AddChild(dial);

        Disc(middle, Ink);
        Disc(middle - 4, Color("chrome"));
        Disc(middle - 10, Ink);
        Disc(middle - 13, _palette["indigo"].Shade);
        if (red is { } from)
        {
            float a = Angle(from, top), b = Angle(top, top), r = middle - 17;
            dial.AddChild(new ArcRuntime { X = middle - r, Y = middle - r, Width = r * 2, Height = r * 2, StartAngle = b, SweepAngle = a - b, Thickness = 9, Color = Color("red") });
        }
        int count = (int)MathF.Round(top / step);
        for (int i = 0; i <= count * parts; i++)
        {
            bool major = i % parts == 0;
            float value = i * step / parts, a = Angle(value, top), length = major ? 13 : 7;
            var tick = Bar(length, major ? 4 : 2.5f, Microsoft.Xna.Framework.Color.White, 0);
            (tick.X, tick.Y) = At(a, middle - 17 - length);
            tick.Rotation = a;
            if (!major) continue;
            var number = Text(((int)MathF.Round(value)).ToString(), 17, Microsoft.Xna.Framework.Color.White);
            (number.XOrigin, number.YOrigin) = (HorizontalAlignment.Center, VerticalAlignment.Center);
            (number.X, number.Y) = At(a, middle - 43);
            dial.AddChild(number);
        }
        var label = Text(unit, 14, Color("yellow"));
        (label.XOrigin, label.YOrigin, label.X, label.Y) = (HorizontalAlignment.Center, VerticalAlignment.Center, middle, middle + 62);
        dial.AddChild(label);

        // ends just inside the numbers, so it never hides the one it points at
        var needle = Bar(42, 8.5f, Color("orange"), 4);
        (needle.X, needle.Y) = (middle, middle);
        (needle.StrokeColor, needle.StrokeWidth) = (Ink, 1.5f);
        Disc(12, Ink);
        Disc(8, Color("chrome"));
        return needle;

        (float X, float Y) At(float degrees, float r) => (middle + MathF.Cos(MathHelper.ToRadians(degrees)) * r, middle - MathF.Sin(MathHelper.ToRadians(degrees)) * r);
        void Disc(float r, Color color) => dial.AddChild(new CircleRuntime { X = middle - r, Y = middle - r, Width = r * 2, Height = r * 2, IsFilled = true, FillColor = color, StrokeWidth = 0 });
        // turns around the middle of its left end
        RectangleRuntime Bar(float length, float width, Color color, float round)
        {
            var bar = new RectangleRuntime { Width = length, Height = width, XOrigin = HorizontalAlignment.Left, YOrigin = VerticalAlignment.Center, IsFilled = true, FillColor = color, StrokeWidth = 0, CornerRadius = round };
            dial.AddChild(bar);
            return bar;
        }
    }

    static float Angle(float value, float top) => From - Sweep * Math.Clamp(value / top, 0, 1);

    /// <summary>What the needles point at, read back from their angles.</summary>
    public string Shown => $"{(From - _speed.Rotation) / Sweep * _speedTop:F1} km/h {(From - _rpm.Rotation) / Sweep * _rpmTop:F0} rpm {_gear.Text}";

    /// <summary>step: minutes from one time on the clock to the next.</summary>
    public void Draw(GameTime time, in CarState car, double hour, int step)
    {
        _speed.Rotation = Angle(MathF.Abs(car.Speed) * 3.6f, _speedTop);
        _rpm.Rotation = Angle(car.Rpm, _rpmTop);
        if (car.Gear != _shownGear) _gear.Text = GearNames[Math.Max(_shownGear = car.Gear, 0)];
        int now = Minute(hour, step);
        if (now != _shownTime) _clock.Text = Times[_shownTime = now];
        GumService.Default.Update(time);
        GumService.Default.Draw();
    }
}
