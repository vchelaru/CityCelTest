using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using static CityCelTest.Panels;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>A window with sliders that a key opens, to try other values while driving. Below the clock, beside what a talk on the radio and the dials cover.</summary>
public sealed class SliderPanel
{
    const float Edge = 24, Narrow = 316;
    readonly float _each;                                                       // the height of a row
    /// <summary>From where on each level of the EF scale is, in m/s at the ground: 65, 86, 111, 136, 166 and 201 mph.</summary>
    static readonly (float At, string Name)[] Tornados = [(29, "EF0"), (38, "EF1"), (50, "EF2"), (61, "EF3"), (74, "EF4"), (90, "EF5")];

    static readonly string[] Compass = ["N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW"];

    readonly ContainerRuntime _all = Bare();
    readonly List<(Slider Slider, TextRuntime Number, Func<float> Now, Func<float, string> Text)> _rows = new();
    readonly List<(Slider Slider, float At, TextRuntime Name)> _marks = new();
    readonly List<GraphicalUiElement> _hidden = new();
    readonly Palette _palette;
    Dial? _dial;
    readonly List<(RadioButton Button, Func<bool> Now)> _choices = new();
    readonly List<float> _shown = new();
    bool _following;
    float _next = 24;                                                           // where the next row begins

    /// <summary>After the dashboard, which starts Gum.</summary>
    SliderPanel(Palette palette, string title, string key, float width, Action usual, float each = 50)
    {
        (_palette, _each) = (palette, each);
        Panel(_all, Corner.Sliders, palette);
        Tab(_all, 18, -18, Panels.Size.SliderTab, palette).Text = title;
        Press("Reset", Edge, 90, usual);
        var foot = Text(Panels.Size.Small, Chrome(palette), $"{key}: close");
        foot.Anchor(Anchor.BottomRight);
        (foot.X, foot.Y) = (-Edge, -25);
        _all.AddChild(foot);
        _all.Width = width;
        _all.Anchor(Anchor.TopRight);
        (_all.X, _all.Y) = (-14, 170);                                           // its tab under the clock and the money
        _all.HasEvents = true;                                                  // the mouse on it is for nothing behind it
        _all.Visible = false;
        _all.AddToRoot();
    }

    /// <summary>A button at the lower edge.</summary>
    void Press(string text, float x, float width, Action act)
    {
        var button = new Button { Text = text, Width = width };
        var look = (ButtonVisual)button.Visual;
        (look.HeightUnits, look.Height) = (DimensionUnitType.Absolute, 28);
        (look.BackgroundColor, look.ForegroundColor) = (Orange(_palette), Ink);
        (look.TextInstance.Font, look.TextInstance.IsBold, look.TextInstance.FontSize) = (Latin, true, Panels.Size.Small);
        button.Visual.Anchor(Anchor.BottomLeft);
        (button.X, button.Y) = (x, -20);
        button.Click += (_, _) => act();
        _all.AddChild(button.Visual);
    }

    /// <summary>V.</summary>
    public static SliderPanel Of(Palette palette, HazeNow haze)
    {
        var panel = new SliderPanel(palette, "Haze", "V", Narrow, () => haze.Set(Haze.Default));
        panel.Row("Haze", 0, 2, .01f, () => haze.Now.Level, Share, x => haze.Set(Haze.At(x)));
        panel.Row("Begins at", 0, 2000, 10, () => haze.Now.Begins, Meters, x => haze.Set(haze.Now with { Begins = x }));
        panel.Row("Builds up over", 100, 6000, 50, () => haze.Now.Deep, Meters, x => haze.Set(haze.Now with { Deep = x }));
        panel.Row("Most", 0, .95f, .01f, () => haze.Now.Most, Share, x => haze.Set(haze.Now with { Most = x }));
        return panel;
    }

    /// <summary>K. plan: what clouds.txt says. reset: what its button does. The wind is that at the ground, and the clouds go with it. heading: where the picture looks to. strike: what the button Lightning does.</summary>
    public static SliderPanel Of(Palette palette, CloudSkyNow sky, Func<CloudPlan> plan, Action reset, Func<float> heading, Action strike)
    {
        var panel = new SliderPanel(palette, "Clouds, rain, hail", "K", 422, reset, 44);     // tight, or it would reach the dials
        panel.Press("Lightning", Edge + 100, 110, strike);
        panel.Row("How cloudy", 0, 1, .01f, () => sky.Now.Much, Share, x => sky.Set(sky.Now with { Much = x }));
        panel.Row("Wind", 0, 100, 1, () => plan().AtGround(sky.Now.Wind).Length(), Wind, x => sky.Set(sky.Now.Blowing(plan().Over(x))), Tornados);
        panel.Turns("Wind direction", heading, () => sky.Now.Wind, way => sky.Set(sky.Now.Toward(way)));
        panel.Row("Height", 200, 2000, 10, () => sky.Now.Foot, Meters, x => sky.Set(sky.Now with { Foot = x }));
        panel.Row("Precipitation", 0, 1, .01f, () => sky.Now.Rain, Share, x => sky.Set(sky.Now with { Rain = x }));
        panel.Choose(("Rain", () => !sky.Now.Hail, () => sky.Set(sky.Now with { Hail = false })), ("Hail", () => sky.Now.Hail, () => sky.Set(sky.Now with { Hail = true })));
        return panel;
    }

    static string Share(float x) => $"{x * 100:0} %";
    static string Meters(float x) => $"{x:0} m";
    static string Wind(float x)
    {
        int level = Array.FindLastIndex(Tornados, t => x > t.At - .05f);        // what the slider sets comes back a hair off
        return $"{x:0.#} m/s{(level < 0 ? "" : "  " + Tornados[level].Name)}";
    }

    public bool Open { get; set; }

    /// <summary>For tests: as if the thumb was dragged there.</summary>
    internal void Move(int row, float to) => _rows[row].Slider.Value = to;
    /// <summary>For tests: each mark, the left and right end of its label and its top, and where the middle of the thumb is with that value.</summary>
    internal (string Name, float Left, float Right, float Top, float Thumb)[] Marks() => [.. _marks.Select(m =>
    {
        double before = m.Slider.Value;
        var thumb = ((SliderVisual)m.Slider.Visual).ThumbInstance!;
        _following = true;
        m.Slider.Value = m.At;
        float middle = thumb.AbsoluteLeft + thumb.GetAbsoluteWidth() / 2;
        m.Slider.Value = before;
        _following = false;
        return (m.Name.Text!, m.Name.AbsoluteLeft, m.Name.AbsoluteLeft + m.Name.GetAbsoluteWidth(), m.Name.AbsoluteTop, middle);
    })];
    internal string Numbers => string.Join(", ", _rows.Select(r => r.Number.Text));

    void Row(string name, float least, float most, float step, Func<float> now, Func<float, string> text, Action<float> set, (float At, string Name)[]? marks = null)
    {
        float y = _next;
        var number = Head(name);
        var slider = new Slider { Minimum = least, Maximum = most, TicksFrequency = step, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, X = Edge - 4, Y = y + 20, Width = _all.Width - 2 * Edge + 8, Height = 22 };
        var look = (SliderVisual)slider.Visual;
        look.TrackBackgroundColor = Ink;
        look.ThumbInstance!.BackgroundColor = Orange(_palette);
        slider.ValueChanged += (_, _) => { if (!_following) set((float)slider.Value); };
        _all.AddChild(slider.Visual);
        foreach (var (at, says) in marks ?? [])
        {
            // on the track, which is as long as the way of the thumb's middle, and placed in % as the thumb is
            var line = new RectangleRuntime { IsFilled = true, FillColor = Chrome(_palette), StrokeWidth = 0, Width = 2, Height = 5, Y = 24 };
            var under = Text(Panels.Size.Dial, Chrome(_palette), says);
            under.Y = 29;
            foreach (var e in new GraphicalUiElement[] { line, under })
            {
                (e.XUnits, e.X, e.XOrigin) = (GeneralUnitType.Percentage, 100 * (at - least) / (most - least), HorizontalAlignment.Center);
                look.TrackInstance.AddChild(e);
            }
            _marks.Add((slider, at, under));
        }
        Takes(marks == null ? _each : _each + 20);
        _rows.Add((slider, number, now, text));
        _shown.Add(float.NaN);
    }

    /// <summary>One of a few, side by side under the row before.</summary>
    void Choose(params (string Name, Func<bool> Now, Action Set)[] these)
    {
        float x = Edge;
        foreach (var (name, now, set) in these)
        {
            var button = new RadioButton { Text = name, X = x, Y = _next, Width = 84, Height = 22 };
            var look = (RadioButtonVisual)button.Visual;
            (look.BackgroundColor, look.RadioColor, look.ForegroundColor) = (Ink, Orange(_palette), Color.White);
            (look.RadioBackground.Width, look.RadioBackground.Height) = (20, 20);
            (look.TextInstance.Font, look.TextInstance.FontSize) = (Latin, Panels.Size.Small);
            button.Checked += (_, _) => { if (!_following) set(); };
            _all.AddChild(button.Visual);
            _choices.Add((button, now));
            x += 100;
        }
        Takes(26);
    }

    /// <summary>For tests: the middle of a choice's circle, and whether it is the one.</summary>
    internal (float X, float Y, bool On) Choice(int i) => (_choices[i].Button.Visual.AbsoluteLeft + 10, _choices[i].Button.Visual.AbsoluteTop + 11, _choices[i].Button.IsChecked == true);

    /// <summary>The name of a row, and room for what it is set to.</summary>
    TextRuntime Head(string name)
    {
        var label = Text(Panels.Size.Small, Color.White, name);
        (label.X, label.Y) = (Edge, _next);
        _all.AddChild(label);
        var number = Text(Panels.Size.SliderValue, Yellow(_palette));
        number.Anchor(Anchor.TopRight);
        (number.X, number.Y) = (-Edge, _next);
        _all.AddChild(number);
        return number;
    }

    void Takes(float height) => _all.Height = (_next += height) + 54;

    void Turns(string name, Func<float> heading, Func<Flat> now, Action<Flat> set)
    {
        _dial = new(_palette, Head(name), heading, now, set) { Box = { X = 170, Y = _next } };
        _all.AddChild(_dial.Box);
        Takes(Dial.Size - 6);
    }

    /// <summary>
    /// A disc with an arrow that the mouse turns: to where something blows. It lies as the round map does, with ahead at the top, so that its N is at the same place of the rim
    /// and the arrow points the way things fly in the picture. Gum has no control like it.
    /// </summary>
    internal sealed class Dial
    {
        public const float Size = 84;
        const float Middle = Size / 2, Rim = 32;
        public readonly ContainerRuntime Box = new() { Width = Size, Height = Size };
        readonly ContainerRuntime _north = new() { HasEvents = false, Width = 20, Height = 20, XOrigin = HorizontalAlignment.Center, YOrigin = VerticalAlignment.Center };
        readonly PolygonRuntime _arrow;
        readonly TextRuntime _says;
        readonly Func<float> _heading;
        readonly Func<Flat> _now;
        (Flat Wind, float Heading) _shown = (default, float.NaN);

        public Dial(Palette palette, TextRuntime says, Func<float> heading, Func<Flat> now, Action<Flat> set)
        {
            (_says, _heading, _now) = (says, heading, now);
            void Disc(ContainerRuntime on, float r, Color color) => on.AddChild(new CircleRuntime { X = on.Width / 2 - r, Y = on.Height / 2 - r, Width = r * 2, Height = r * 2, IsFilled = true, FillColor = color, StrokeWidth = 0 });
            Disc(Box, Rim + 4, Ink);
            Disc(Box, Rim + 1, Chrome(palette));
            Disc(Box, Rim - 3, Ink);
            _arrow = new() { X = Middle, Y = Middle, IsFilled = true, FillColor = Orange(palette), Color = Orange(palette) };
            Box.AddChild(_arrow);
            Disc(_north, 10, Ink);
            Disc(_north, 8, Chrome(palette));
            var n = Text(Panels.Size.North, palette["red"].Mid, "N");
            _north.AddChild(n);
            n.Anchor(Anchor.Center);
            Box.AddChild(_north);
            void Turn(object? _, EventArgs e)
            {
                var mouse = (ICursor)((InputEventArgs)e).InputDevice!;
                var to = new Flat(mouse.XRespectingGumZoomAndBounds() - Box.AbsoluteLeft - Middle, mouse.YRespectingGumZoomAndBounds() - Box.AbsoluteTop - Middle);
                if (to.Length() > 2) set(Round.ToLand(to + Low));                   // its very middle is no way
            }
            Box.Push += Turn;
            Box.Dragging += Turn;                                               // also beside it, while the button is down
        }

        // the round map, as large as 1 m, with the car in its middle
        static readonly Flat Low = new(0, MiniMapView.Low);
        MiniMapView Round => new(default, _heading(), 1 + MiniMapView.Low);

        public string Says => _says.Text!;

        public void Follow()
        {
            var now = (_now(), _heading());
            if (now == _shown) return;
            _shown = now;
            var (wind, heading) = now;
            var to = Flat.Normalize(Round.ToDial(Flat.Normalize(wind)) - Low);
            var aside = new Flat(-to.Y, to.X);
            Flat At(float along, float across) => to * along + aside * across;
            _arrow.SetPoints([At(24, 0), At(6, 12), At(6, 4), At(-20, 4), At(-20, -4), At(6, -4), At(6, -12), At(24, 0)]);
            var north = MiniMapView.North(heading) * Rim;
            (_north.X, _north.Y) = (Middle + north.X, Middle + north.Y);
            float degrees = MathF.Round(MathF.Atan2(wind.X, wind.Y) * 180 / MathF.PI + 360) % 360;
            _says.Text = $"blows to {Compass[(int)MathF.Round(degrees / 22.5f) % 16]}  {degrees:0}°";
        }
    }

    /// <summary>For tests.</summary>
    internal Dial? Direction => _dial;

    /// <summary>Every frame, before Gum draws. The sliders show what is there now, also when something else changed it.</summary>
    public void Follow(bool room)
    {
        if (_all.Visible != (Open && room)) _all.Visible = Open && room;
        if (!_all.Visible) return;
        _dial?.Follow();
        _following = true;
        for (int i = 0; i < _rows.Count; i++)
        {
            var r = _rows[i];
            float now = r.Now();
            if (now == _shown[i]) continue;
            _shown[i] = now;
            r.Slider.Value = now;
            r.Number.Text = r.Text(now);
        }
        foreach (var (button, now) in _choices) if (now() && button.IsChecked != true) button.IsChecked = true;
        _following = false;
    }

    /// <summary>With the free camera, which shows no other window of Gum.</summary>
    public void DrawAlone(GameTime time, bool paused)
    {
        if (!_all.Visible) return;
        foreach (var e in GumService.Default.Root.Children.OfType<GraphicalUiElement>()) if (e != _all && e.Visible) _hidden.Add(e);
        foreach (var e in _hidden) e.Visible = false;
        if (!paused) Hud.Update(time);
        Hud.Windows();
        foreach (var e in _hidden) e.Visible = true;
        _hidden.Clear();
    }
}
