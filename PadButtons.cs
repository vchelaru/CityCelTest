using Microsoft.Xna.Framework.Input;

namespace CityCelTest;

/// <summary>What was pushed on the gamepad since the frame before, for the menus. Right and Down: 1 or -1 for a push of the D-pad or the left stick to that side. Up: of the D-pad alone.</summary>
public readonly record struct PadPress(bool A, bool B, bool X, bool Up, bool Start, int Right, int Down);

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
        return new(Pushed(Buttons.A), Pushed(Buttons.B), Pushed(Buttons.X), Pushed(Buttons.DPadUp), Pushed(Buttons.Start), right, down);
    }
}

public sealed partial class CityGame
{
    readonly PadButtons _buttons = new();
    PadPress _push;                                                             // of this frame

    void ReadButtons(GamePadState pad, GamePadState last)
    {
        _push = _buttons.Read(pad, last);
        _storyView.NameButtons(ButtonsLast);
        _dashboard.Buttons = _flyKeys!.Buttons = _carMenu.Buttons = _pause.Buttons = _paintMenu.Buttons = _billMenu.Buttons = ButtonsLast;
    }
}
