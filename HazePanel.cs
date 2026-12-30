using Gum;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>The window that V opens to try other values of the haze while driving. Below the clock, beside what a talk on the radio and the dials cover.</summary>
public sealed class HazePanel
{
    const float Edge = 24, Each = 50;

    readonly ContainerRuntime _all = Bare();
    readonly List<(Slider Slider, TextRuntime Number, Func<Haze, float> Of, Func<Haze, string> Text)> _rows = new();
    readonly List<GraphicalUiElement> _hidden = new();
    readonly Palette _palette;
    readonly HazeNow _haze;
    bool _following;
    Haze? _shown;

    /// <summary>After the dashboard, which starts Gum.</summary>
    public HazePanel(Palette palette, HazeNow haze)
    {
        (_palette, _haze) = (palette, haze);
        Panel(_all, 14, palette);
        Tab(_all, 18, -18, 18, palette).Text = "Haze";
        Row("Haze", 0, 2, .01f, h => h.Level, h => $"{h.Level * 100:0} %", (_, x) => Haze.At(x));
        Row("Begins at", 0, 2000, 10, h => h.Begins, h => $"{h.Begins:0} m", (h, x) => h with { Begins = x });
        Row("Builds up over", 100, 6000, 50, h => h.Deep, h => $"{h.Deep:0} m", (h, x) => h with { Deep = x });
        Row("Most", 0, .95f, .01f, h => h.Most, h => $"{h.Most * 100:0} %", (h, x) => h with { Most = x });
        var reset = new Button { Text = "Reset", Width = 90 };
        var look = (ButtonVisual)reset.Visual;
        (look.HeightUnits, look.Height) = (DimensionUnitType.Absolute, 28);
        (look.BackgroundColor, look.ForegroundColor) = (palette["orange"].Mid, Ink);
        (look.TextInstance.Font, look.TextInstance.IsBold, look.TextInstance.FontSize) = (Latin, true, 15);
        reset.Visual.Anchor(Anchor.BottomLeft);
        (reset.X, reset.Y) = (Edge, -20);
        reset.Click += (_, _) => _haze.Set(Haze.Default);
        _all.AddChild(reset.Visual);
        var foot = Text(15, palette["chrome"].Mid, "V: close");
        foot.Anchor(Anchor.BottomRight);
        (foot.X, foot.Y) = (-Edge, -25);
        _all.AddChild(foot);
        (_all.Width, _all.Height) = (316, 26 + _rows.Count * Each + 52);
        _all.Anchor(Anchor.TopRight);
        (_all.X, _all.Y) = (-14, 152);
        _all.HasEvents = true;                                                  // the mouse on it is for nothing behind it
        _all.Visible = false;
        _all.AddToRoot();
    }

    public bool Open { get; set; }

    /// <summary>For tests: as if the thumb was dragged there.</summary>
    internal void Move(int row, float to) => _rows[row].Slider.Value = to;
    internal string Numbers => string.Join(", ", _rows.Select(r => r.Number.Text));

    void Row(string name, float least, float most, float step, Func<Haze, float> of, Func<Haze, string> text, Func<Haze, float, Haze> with)
    {
        float y = 24 + _rows.Count * Each;
        var label = Text(15, Color.White, name);
        (label.X, label.Y) = (Edge, y);
        _all.AddChild(label);
        var number = Text(16, _palette["yellow"].Mid);
        number.Anchor(Anchor.TopRight);
        (number.X, number.Y) = (-Edge, y);
        _all.AddChild(number);
        var slider = new Slider { Minimum = least, Maximum = most, TicksFrequency = step, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, X = Edge - 4, Y = y + 20, Width = 316 - 2 * Edge + 8, Height = 22 };
        var look = (SliderVisual)slider.Visual;
        look.TrackBackgroundColor = Ink;
        look.ThumbInstance!.BackgroundColor = _palette["orange"].Mid;
        slider.ValueChanged += (_, _) => { if (!_following) _haze.Set(with(_haze.Now, (float)slider.Value)); };
        _all.AddChild(slider.Visual);
        _rows.Add((slider, number, of, text));
    }

    /// <summary>Every frame, before Gum draws. The sliders show what is there now, also when something else changed it.</summary>
    public void Follow(bool room)
    {
        if (_all.Visible != (Open && room)) _all.Visible = Open && room;
        if (!_all.Visible || _shown == _haze.Now) return;
        var haze = _haze.Now;
        _shown = haze;
        _following = true;
        foreach (var r in _rows)
        {
            r.Slider.Value = r.Of(haze);
            r.Number.Text = r.Text(haze);
        }
        _following = false;
    }

    /// <summary>With the free camera, which shows nothing else of Gum but its keys.</summary>
    public void DrawAlone(GameTime time, GraphicalUiElement keys, bool paused)
    {
        if (!_all.Visible && !keys.Visible) return;
        foreach (var e in GumService.Default.Root.Children.OfType<GraphicalUiElement>()) if (e != _all && e != keys && e.Visible) _hidden.Add(e);
        foreach (var e in _hidden) e.Visible = false;
        if (!paused) GumService.Default.Update(time);
        GumService.Default.Draw();
        foreach (var e in _hidden) e.Visible = true;
        _hidden.Clear();
    }
}
