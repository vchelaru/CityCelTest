using Gum;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>A window with sliders that a key opens, to try other values while driving. Below the clock, beside what a talk on the radio and the dials cover.</summary>
public sealed class SliderPanel
{
    const float Edge = 24, Each = 50;

    readonly ContainerRuntime _all = Bare();
    readonly List<(Slider Slider, TextRuntime Number, Func<float> Now, Func<float, string> Text)> _rows = new();
    readonly List<GraphicalUiElement> _hidden = new();
    readonly Palette _palette;
    readonly List<float> _shown = new();
    bool _following;

    /// <summary>After the dashboard, which starts Gum.</summary>
    SliderPanel(Palette palette, string title, string key, int rows, Action usual)
    {
        _palette = palette;
        Panel(_all, 14, palette);
        Tab(_all, 18, -18, 18, palette).Text = title;
        var reset = new Button { Text = "Reset", Width = 90 };
        var look = (ButtonVisual)reset.Visual;
        (look.HeightUnits, look.Height) = (DimensionUnitType.Absolute, 28);
        (look.BackgroundColor, look.ForegroundColor) = (palette["orange"].Mid, Ink);
        (look.TextInstance.Font, look.TextInstance.IsBold, look.TextInstance.FontSize) = (Latin, true, 15);
        reset.Visual.Anchor(Anchor.BottomLeft);
        (reset.X, reset.Y) = (Edge, -20);
        reset.Click += (_, _) => usual();
        _all.AddChild(reset.Visual);
        var foot = Text(15, palette["chrome"].Mid, $"{key}: close");
        foot.Anchor(Anchor.BottomRight);
        (foot.X, foot.Y) = (-Edge, -25);
        _all.AddChild(foot);
        (_all.Width, _all.Height) = (316, 26 + rows * Each + 52);
        _all.Anchor(Anchor.TopRight);
        (_all.X, _all.Y) = (-14, 152);
        _all.HasEvents = true;                                                  // the mouse on it is for nothing behind it
        _all.Visible = false;
        _all.AddToRoot();
    }

    /// <summary>V.</summary>
    public static SliderPanel Of(Palette palette, HazeNow haze)
    {
        var panel = new SliderPanel(palette, "Haze", "V", 4, () => haze.Set(Haze.Default));
        panel.Row("Haze", 0, 2, .01f, () => haze.Now.Level, Share, x => haze.Set(Haze.At(x)));
        panel.Row("Begins at", 0, 2000, 10, () => haze.Now.Begins, Meters, x => haze.Set(haze.Now with { Begins = x }));
        panel.Row("Builds up over", 100, 6000, 50, () => haze.Now.Deep, Meters, x => haze.Set(haze.Now with { Deep = x }));
        panel.Row("Most", 0, .95f, .01f, () => haze.Now.Most, Share, x => haze.Set(haze.Now with { Most = x }));
        return panel;
    }

    /// <summary>K. usual: what clouds.txt says.</summary>
    public static SliderPanel Of(Palette palette, CloudSkyNow sky, Func<CloudSky> usual)
    {
        var panel = new SliderPanel(palette, "Clouds", "K", 3, () => sky.Set(usual()));
        panel.Row("How cloudy", 0, 1, .01f, () => sky.Now.Much, Share, x => sky.Set(sky.Now with { Much = x }));
        panel.Row("Wind", 0, 100, 1, () => sky.Now.Wind.Length(), x => $"{x:0} m/s", x => sky.Set(sky.Now.Blowing(x)));
        panel.Row("Height", 200, 2000, 10, () => sky.Now.Foot, Meters, x => sky.Set(sky.Now with { Foot = x }));
        return panel;
    }

    static string Share(float x) => $"{x * 100:0} %";
    static string Meters(float x) => $"{x:0} m";

    public bool Open { get; set; }

    /// <summary>For tests: as if the thumb was dragged there.</summary>
    internal void Move(int row, float to) => _rows[row].Slider.Value = to;
    internal string Numbers => string.Join(", ", _rows.Select(r => r.Number.Text));

    void Row(string name, float least, float most, float step, Func<float> now, Func<float, string> text, Action<float> set)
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
        slider.ValueChanged += (_, _) => { if (!_following) set((float)slider.Value); };
        _all.AddChild(slider.Visual);
        _rows.Add((slider, number, now, text));
        _shown.Add(float.NaN);
    }

    /// <summary>Every frame, before Gum draws. The sliders show what is there now, also when something else changed it.</summary>
    public void Follow(bool room)
    {
        if (_all.Visible != (Open && room)) _all.Visible = Open && room;
        if (!_all.Visible) return;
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
