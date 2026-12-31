using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CityCelTest;

/// <summary>What was pushed on the gamepad since the frame before, for the menus. Right and Down: 1 or -1 for a push of the D-pad or the left stick to that side.</summary>
public readonly record struct PadPress(bool A, bool B, bool X, bool LB, bool Start, int Right, int Down);

/// <summary>Turns the states of the gamepad into pushes. The stick counts once, and again after it was let go.</summary>
public sealed class PadButtons
{
    const float Push = .6f, LetGo = .4f;                                        // of the way of a stick: apart, so that a hand that trembles doesn't push twice
    bool _held;

    public PadPress Read(GamePadState pad, GamePadState last)
    {
        bool Pushed(Buttons b) => pad.IsButtonDown(b) && last.IsButtonUp(b);
        int Way(Buttons plus, Buttons minus) => (Pushed(plus) ? 1 : 0) - (Pushed(minus) ? 1 : 0);
        var stick = pad.ThumbSticks.Left;
        float far = Math.Max(Math.Abs(stick.X), Math.Abs(stick.Y));
        bool now = !_held && far > Push, aside = Math.Abs(stick.X) > Math.Abs(stick.Y);
        _held = far > (_held ? LetGo : Push);
        int right = now && aside ? Math.Sign(stick.X) : Way(Buttons.DPadRight, Buttons.DPadLeft), down = now && !aside ? -Math.Sign(stick.Y) : Way(Buttons.DPadDown, Buttons.DPadUp);
        return new(Pushed(Buttons.A), Pushed(Buttons.B), Pushed(Buttons.X), Pushed(Buttons.LeftShoulder), Pushed(Buttons.Start), right, down);
    }

    /// <summary>Something on it is pressed now. A stick at rest is never quite at 0.</summary>
    public static bool Used(GamePadState pad)
    {
        bool Far(Vector2 stick) => stick.LengthSquared() > .25f;
        return pad.Buttons != default || pad.DPad != default || Far(pad.ThumbSticks.Left) || Far(pad.ThumbSticks.Right) || Math.Max(pad.Triggers.Left, pad.Triggers.Right) > .2f;
    }
}

public sealed partial class CityGame
{
    readonly PadButtons _buttons = new();
    PadPress _push;                                                             // of this frame

    /// <summary>The gamepad was used after the keys, so the hints on the screen name its buttons.</summary>
    internal bool ButtonsLast { get; private set; }

    /// <summary>For tests: the gamepad of the hidden game.</summary>
    internal GamePadState HandPad { get; set; }

    void ReadButtons(KeyboardState keys, GamePadState pad, GamePadState last)
    {
        _push = _buttons.Read(pad, last);
        if (!IsActive) return;
        if (keys.GetPressedKeyCount() > 0) ButtonsLast = false;
        else if (PadButtons.Used(pad)) ButtonsLast = true;
        _dashboard.Buttons = _flyKeys!.Buttons = _storyView.Buttons = _carMenu.Buttons = _pause.Buttons = _paintMenu.Buttons = _billMenu.Buttons = ButtonsLast;
    }
}
