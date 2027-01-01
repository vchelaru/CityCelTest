using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;

namespace CityCelTest;

/// <summary>How a health from 0 to 1 looks as a bar. No graphics.</summary>
public static class HealthLook
{
    public static readonly Color Full = new(70, 225, 95), Half = new(250, 210, 50), Empty = new(235, 60, 50);

    /// <summary>A negative health has no bar.</summary>
    public static bool Shown(float health) => health >= 0;

    /// <summary>Green when whole, yellow at half, red at the end.</summary>
    public static Color Of(float health)
    {
        float h = Math.Clamp(health, 0, 1);
        return h > .5f ? Color.Lerp(Half, Full, h * 2 - 1) : Color.Lerp(Empty, Half, h * 2);
    }

    /// <summary>In pixels of a picture of this height: how wide and high the part is that fills, and how thick the frame around it. Whole pixels at every sharpness.</summary>
    public static (int Width, int Height, int Frame) Size(int pictureHeight)
    {
        float zoom = pictureHeight / 720f;
        return (Math.Max(8, (int)MathF.Round(84 * zoom)), Math.Max(2, (int)MathF.Round(8 * zoom)), Math.Max(1, (int)MathF.Round(2 * zoom)));
    }

    /// <summary>How many of this many pixels are filled. A car that still has any health shows one at least.</summary>
    public static int Filled(float health, int width) => health <= 0 ? 0 : Math.Clamp((int)MathF.Round(health * width), 1, width);
}

/// <summary>
/// A bar over each car that says how much health it has left, for events. Each is a ProgressBar of Gum. They stand on a layer of their own that is drawn into the picture of the world, as the
/// names over the cars are, and only while one is shown. Their tracks don't clip and all draw from one texture, so all of them are one draw.
/// </summary>
sealed class HealthBars
{
    public static readonly Layer Layer = new();
    readonly ContainerRuntime _root = Panels.Bare();
    readonly ProgressBar[] _bars;
    readonly float[] _health;
    readonly Vector2?[] _at;
    readonly bool[] _above;
    readonly (int X, int Y, int Filled)[] _placed;
    static readonly (int, int, int) Nowhere = (int.MinValue, 0, -1);
    int _height;                                                                // of the picture that they have their size for

    public HealthBars(int cars)
    {
        _root.Dock(Gum.Wireframe.Dock.Fill);
        Hud.Add(_root, Layer);
        (_bars, _health, _at, _above, _placed) = (new ProgressBar[cars], new float[cars], new Vector2?[cars], new bool[cars], new (int, int, int)[cars]);
        for (int i = 0; i < cars; i++)
        {
            (_health[i], _placed[i]) = (-1, Nowhere);
            var bar = _bars[i] = new ProgressBar { Minimum = 0, Maximum = 1, IsVisible = false };
            var look = (ProgressBarVisual)bar.Visual;
            look.HasEvents = false;
            look.TrackInstance.ClipsChildren = false;                           // a clip is a draw of its own, and the fill never reaches beyond its track
            look.TrackColor = Panels.Ink;
            _root.AddChild(look);
        }
    }

    /// <summary>health: from 0 to 1. Negative: no bar.</summary>
    public void Show(int car, float health)
    {
        if ((uint)car >= (uint)_bars.Length) return;
        _health[car] = HealthLook.Shown(health) ? Math.Min(health, 1) : -1;
        if (HealthLook.Shown(health)) ((ProgressBarVisual)_bars[car].Visual).IndicatorColor = HealthLook.Of(health);
        _placed[car] = Nowhere;
    }

    public bool Shows(int car) => (uint)car < (uint)_bars.Length && _health[car] >= 0;
    public bool Any => Array.Exists(_health, h => h >= 0);

    /// <summary>at: a point in shares of the picture from the upper left, which it stands right below, as under a name, or with above on. Null: the car is not in sight.</summary>
    public void Place(int car, Vector2? at, bool above = false) => (_at[car], _above[car]) = (at, above);

    /// <summary>Into what is drawn into now, a picture of this size.</summary>
    public void Draw(Point picture)
    {
        float unit = 720f / picture.Y;                                          // of Gum, for a pixel of the picture
        var (width, height, frame) = HealthLook.Size(picture.Y);
        if (_height != picture.Y)
        {
            _height = picture.Y;
            for (int i = 0; i < _bars.Length; i++)
            {
                var look = (ProgressBarVisual)_bars[i].Visual;
                (look.Width, look.Height) = (width * unit, height * unit);
                var around = look.TrackBackground;                              // the track reaches this far beyond the fill on all sides: the dark frame
                (around.X, around.Y, around.Width, around.Height) = (-frame * unit, -frame * unit, 2 * frame * unit, 2 * frame * unit);
                _placed[i] = Nowhere;
            }
        }
        bool any = false;
        for (int i = 0; i < _bars.Length; i++)
        {
            var bar = _bars[i];
            bool there = _health[i] >= 0 && _at[i] != null;
            if (bar.IsVisible != there) bar.IsVisible = there;
            if (!there) continue;
            any = true;
            var now = ((int)MathF.Round(_at[i]!.Value.X * picture.X) - width / 2, (int)MathF.Round(_at[i]!.Value.Y * picture.Y) + (_above[i] ? -height - frame : 2 * frame), HealthLook.Filled(_health[i], width));
            if (now == _placed[i]) continue;                                    // it stands where it stood: Gum has nothing to lay out
            if (now.Item3 != _placed[i].Filled) bar.Value = now.Item3 / (double)width;
            var look = (ProgressBarVisual)bar.Visual;
            (look.X, look.Y, _placed[i]) = (now.Item1 * unit, now.Item2 * unit, now);
        }
        if (any) Hud.Draw(Layer, picture);
    }

    /// <summary>For tests: each bar that is drawn, as Gum has it, in pixels of the picture: the car, the middle of the fill's track across, its upper edge, how wide the track and the fill are, and the color.</summary>
    public string Shown(Point picture)
    {
        float zoom = picture.Y / 720f;
        return string.Join('\n', Enumerable.Range(0, _bars.Length).Where(i => _bars[i].IsVisible).Select(i =>
        {
            var look = (ProgressBarVisual)_bars[i].Visual;
            var c = look.IndicatorInstance.Color;
            return FormattableString.Invariant($"{i}: {(look.AbsoluteLeft + look.AbsoluteWidth / 2) * zoom:0.#} {look.AbsoluteTop * zoom:0.#} {look.AbsoluteWidth * zoom:0.#} {look.IndicatorInstance.AbsoluteWidth * zoom:0.#} {c.R},{c.G},{c.B}");
        }));
    }
}
