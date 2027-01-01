using Microsoft.Xna.Framework.Input;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>Something on the map that can be chosen. At: its middle in pixels. Place: on the land.</summary>
public readonly record struct MapTarget(Flat At, Flat Place, string Name);

/// <summary>
/// Moves and zooms the open map, with the mouse, the keys or a gamepad, and says what was chosen. With a gamepad there is a ring, which stands for the mouse. A sign under either says its name.
/// Pixels are those of the window. No graphics.
/// </summary>
public sealed class MapHand
{
    const float Speed = 760, Edge = 120, Near = 26, Apart = 6;                    // pixels in a window of 1280 x 720: for each second, the ring from the edge, the ring from a target, a drag from a click
    const float Twice = .4f;                 // s between the two clicks of a double click

    int _width, _height;
    float _unit = 1;
    MapView _whole;
    public MapView View { get; private set; }

    Flat? _pressed;                          // where the mouse button went down
    bool _drags;
    Flat? _clicked;                          // the click before, for so long that another one makes it a double click
    float _since;
    double _wheel;                           // of the zoom that is still to come
    Flat _wheelAt;
    Flat? _ring;

    /// <summary>The ring is on the map: a gamepad was the last in use.</summary>
    public bool Pad { get; private set; }
    /// <summary>The middle of the ring, once there was one.</summary>
    public Flat Ring => _ring ?? default;
    /// <summary>What the ring lies on, or the mouse without one: the map says its name.</summary>
    public MapTarget? On { get; private set; }
    /// <summary>What the last step chose is a place to go to at once: the second click of a double click, or X.</summary>
    public bool Fast { get; private set; }
    /// <summary>In the last step the map moved or zoomed, or it will go on to.</summary>
    public bool Moves { get; private set; }

    /// <summary>Opens the map with a view. whole: all the way out. pad: opened with a gamepad.</summary>
    public void Open(MapView view, MapView whole, int width, int height, bool pad)
    {
        (_width, _height, _unit, _whole) = (width, height, MapLabels.Unit(width, height), whole);
        View = view.Within(whole, width, height);
        (_pressed, _drags, _clicked, _wheel, _ring, On, Pad, Moves, Fast) = (null, false, null, 0, null, null, pad, false, false);
    }

    /// <summary>The window has another size: the land in its middle stays there.</summary>
    public void Resize(MapView whole, int width, int height)
    {
        var middle = View.ToLand(new(_width / 2f, _height / 2f));
        double scale = View.Scale <= _whole.Scale ? whole.Scale : View.Scale;
        (_width, _height, _unit, _whole) = (width, height, MapLabels.Unit(width, height), whole);
        View = new MapView(middle.X - width / 2f / scale, middle.Y + height / 2f / scale, scale).Within(whole, width, height);
        _ring = null;
    }

    /// <summary>Pixels for each meter all the way in: a car is well visible there.</summary>
    double Most => Math.Max(6 * _unit, _whole.Scale);

    void Zoom(Flat at, double by) => View = View.Zoom(at, Math.Clamp(View.Scale * by, _whole.Scale, Most) / View.Scale).Within(_whole, _width, _height);

    /// <summary>One frame. car: where it is on the land. targets: what the ring settles on. Gives the pixel that was chosen, with a click, A or X.</summary>
    public Flat? Step(KeyboardState keys, MouseState mouse, MouseState last, GamePadState pad, GamePadState lastPad, float deadZone, IReadOnlyList<MapTarget> targets, Flat car, float seconds)
    {
        var before = View;
        Fast = false;
        if ((_since += seconds) > Twice) _clicked = null;
        var chosen = Mouse(mouse, last);
        float Axis(Keys plus, Keys other, Keys minus, Keys otherMinus) => (keys.IsKeyDown(plus) || keys.IsKeyDown(other) ? 1 : 0) - (keys.IsKeyDown(minus) || keys.IsKeyDown(otherMinus) ? 1 : 0);
        var go = new Flat(Axis(Keys.D, Keys.Right, Keys.A, Keys.Left), Axis(Keys.S, Keys.Down, Keys.W, Keys.Up)) * (Speed * _unit * seconds);
        if (go != default) View = View.Move(-go).Within(_whole, _width, _height);
        float closer = Axis(Keys.OemPlus, Keys.Add, Keys.OemMinus, Keys.Subtract);
        if (closer != 0) Zoom(new(_width / 2f, _height / 2f), Math.Exp(closer * 2 * seconds));
        if (_wheel != 0)
        {
            double part = Math.Abs(_wheel) < .002 ? _wheel : _wheel * (1 - Math.Exp(-16 * seconds));
            _wheel -= part;
            Zoom(_wheelAt, Math.Exp(part));
        }
        chosen = Gamepad(pad, lastPad, deadZone, targets, car, seconds) ?? chosen;
        if (!Pad) On = Under(new(mouse.X, mouse.Y), targets);
        Moves = View != before || _wheel != 0;
        return chosen;
    }

    Flat? Mouse(MouseState mouse, MouseState last)
    {
        Flat at = new(mouse.X, mouse.Y), was = new(last.X, last.Y);
        bool inside = at.X >= 0 && at.Y >= 0 && at.X < _width && at.Y < _height, down = mouse.LeftButton == ButtonState.Pressed;
        int turned = mouse.ScrollWheelValue - last.ScrollWheelValue;
        if (at != was || down || turned != 0) Pad = false;
        if (turned != 0 && inside) (_wheel, _wheelAt) = (Math.Clamp(_wheel + turned / 120.0 * .3, -2, 2), at);
        if (down && last.LeftButton == ButtonState.Released && inside) (_pressed, _drags) = (at, false);
        if (_pressed is not { } from) return null;
        if (down)
        {
            if (!_drags && Flat.Distance(at, from) > Apart * _unit) (_drags, was) = (true, from);
            if (_drags) View = View.Move(at - was).Within(_whole, _width, _height);
            return null;
        }
        _pressed = null;
        if (_drags) { _clicked = null; return null; }
        Fast = _clicked is { } first && Flat.Distance(first, from) <= Apart * _unit;
        (_clicked, _since) = (Fast ? null : from, 0);
        return from;
    }

    Flat? Gamepad(GamePadState pad, GamePadState last, float deadZone, IReadOnlyList<MapTarget> targets, Flat car, float seconds)
    {
        Flat left = new(pad.ThumbSticks.Left.X, -pad.ThumbSticks.Left.Y);
        float push = Live(left.Length()), zoom = pad.ThumbSticks.Right.Y;
        zoom = MathF.Sign(zoom) * Live(MathF.Abs(zoom));
        bool fast = pad.IsButtonDown(Buttons.X) && last.IsButtonUp(Buttons.X), chooses = fast || pad.IsButtonDown(Buttons.A) && last.IsButtonUp(Buttons.A), shown = Pad;
        if (push > 0 || zoom != 0 || chooses) Pad = true;
        if (!Pad) { On = null; return null; }
        var free = MapLabels.Free(_width, _height);
        var ring = Inside(_ring ?? View.ToPicture(car.X, car.Y), free, 0);
        var close = Closest();
        if (push > 0)
        {
            var by = left / left.Length() * push * push * (Speed * _unit * seconds * (close == null ? 1 : .45f));
            var to = ring + by;
            // what goes past the edge moves the map, and at the end of the land the ring goes on alone
            var past = to - Inside(to, free, Edge * _unit);
            past = new(past.X * by.X > 0 ? past.X : 0, past.Y * by.Y > 0 ? past.Y : 0);
            var view = View;
            View = View.Move(-past).Within(_whole, _width, _height);
            ring = Inside(to - new Flat((float)((View.X0 - view.X0) * View.Scale), (float)((view.Y1 - View.Y1) * View.Scale)), free, 0);
        }
        else if (close is { } settle) ring += (settle.At - ring) * (1 - MathF.Exp(-14 * seconds));
        if (zoom != 0) Zoom(ring, Math.Exp(zoom * 2 * seconds));
        _ring = ring;
        On = Closest();
        if (!chooses || !shown) return null;
        Fast = fast;
        return On?.At ?? ring;

        float Live(float x) => Math.Clamp((x - deadZone) / (1 - deadZone), 0, 1);
        MapTarget? Closest() => Find(ring, targets, Near);
    }

    static Flat Inside(Flat p, Box free, float edge) => Flat.Clamp(p, new(free.X0 + edge, free.Y0 + edge), new(free.X1 - edge, free.Y1 - edge));

    MapTarget? Find(Flat pixel, IReadOnlyList<MapTarget> targets, float within)
    {
        MapTarget? best = null;
        float most = within * _unit;
        foreach (var t in targets) if (Flat.Distance(t.At, pixel) is var far && far <= most) (best, most) = (t, far);
        return best;
    }

    /// <summary>The sign or goal at a pixel.</summary>
    public MapTarget? Under(Flat pixel, IReadOnlyList<MapTarget> targets) => Find(pixel, targets, 14);
}
