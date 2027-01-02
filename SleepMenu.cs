using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;
using static CityCelTest.Panels;
using KeyboardState = Microsoft.Xna.Framework.Input.KeyboardState;
using Key = Microsoft.Xna.Framework.Input.Keys;

namespace CityCelTest;

/// <summary>What a bed shows, over the street where the car stopped: the hour now, and a slider with the next 24 full hours to wake up at, see Daylight.Sleep.</summary>
public sealed class SleepMenu(MoneyCount count) : ShopPanel(count)
{
    public enum Order { None, Sleep, Leave }

    /// <summary>When the panel opens: the morning.</summary>
    const int Usual = 7;
    Slider? _slider;
    TextRuntime _now = null!, _wake = null!, _day = null!, _lasts = null!;
    double _hour;
    bool _following;

    /// <summary>Which of the next full hours is chosen, from 1, see Daylight.Sleep.</summary>
    public int Choice => (int)Math.Round(_slider!.Value);

    public void Show(double now, Palette colors)
    {
        var all = Begin("Sleep", 254, null, colors);
        Say(all, 30, 36, Size.Label, Chrome(colors), "Now");
        _now = Say(all, -30, 36, Size.Label, Color.White, right: true);
        Say(all, 30, 70, Size.ShopLine, Color.White, "Wake up at");
        _wake = Say(all, -30, 70, Size.ShopLine, Yellow(colors), right: true);
        if (_slider == null)
        {
            _slider = new Slider { Minimum = 1, Maximum = Daylight.Sleep.Choices, TicksFrequency = 1, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, X = 26, Y = 116, Width = Wide + 2 * Inside - 52, Height = 22 };
            _slider.ValueChanged += (_, _) => { if (!_following) Tell(); };
        }
        var look = (SliderVisual)_slider.Visual;
        (look.TrackBackgroundColor, look.ThumbInstance!.BackgroundColor) = (Ink, Orange(colors));
        all.AddChild(_slider.Visual);
        (_day, _lasts) = (Say(all, 30, 150, Size.Small, Chrome(colors)), Say(all, -30, 150, Size.Small, Chrome(colors), right: true));
        Keys(all, [.. KeyHints.Sleeping.Zip(KeyHints.SleepingButtons, (key, button) => (key.Key, button.Key, key.Text))]);
        _hour = now;
        Choose(Daylight.Sleep.Choice(now, Usual));
    }

    /// <summary>While others play here too, the clock goes on: the hour to wake up at stays the chosen one.</summary>
    public void Follow(double now)
    {
        if (!Open || now == _hour) return;
        int wakes = Daylight.Sleep.Hour(_hour, Choice);
        _hour = now;
        Choose(Daylight.Sleep.Choice(now, wakes));
    }

    void Choose(int choice)
    {
        _following = true;
        _slider!.Value = choice;
        _following = false;
        Tell();
    }

    void Tell()
    {
        int minutes = ((int)Math.Floor(_hour) + Choice) * 60 - (int)(_hour * 60 + .01);      // from the minute that the clock shows
        _now.Text = Dashboard.Clock(_hour);
        _wake.Text = Dashboard.Clock(Daylight.Sleep.Hour(_hour, Choice));
        _day.Text = Daylight.Sleep.NextDay(_hour, Choice) ? "tomorrow" : "today";
        _lasts.Text = $"{minutes / 60} h {minutes % 60:00} min of sleep";
    }

    /// <summary>A and D, the arrows, the D-pad or the left stick: an hour earlier or later.</summary>
    public Order Press(KeyboardState keys, KeyboardState last, PadPress push)
    {
        bool Pressed(Key k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        int way = Math.Sign((Pressed(Key.D) || Pressed(Key.Right) ? 1 : 0) - (Pressed(Key.A) || Pressed(Key.Left) ? 1 : 0) + push.Right);
        if (way != 0) _slider!.Value = Math.Clamp(Choice + way, 1, Daylight.Sleep.Choices);
        return Pressed(Key.Escape) || push.B ? Order.Leave : Pressed(Key.Enter) || push.A ? Order.Sleep : Order.None;
    }

    /// <summary>For tests: what can be read.</summary>
    internal string Seen => $"now {_now.Text}; wake up at {_wake.Text} {_day.Text}; {_lasts.Text}; {Go} Sleep";
}
