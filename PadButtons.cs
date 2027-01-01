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

    int _padNow, _padAt = -1;                                                           // where the gamepad was plugged in that was read in the frame before, or none was
    (string? Name, string? Id) _handPadWas;
    readonly HashSet<string> _padsTold = new();                                 // in the recording
    Buttons _lettersTold;
    PadWatch? _padWatch;
    /// <summary>Whose names the buttons of the gamepad in use have.</summary>
    internal PadKind PadKind { get; private set; }

    /// <summary>Another gamepad than in the frame before, or the first one: asks it what it is. Not in every frame, since the answer is made of new texts.</summary>
    void MeetPad(int at)
    {
        _padWatch ??= new PadWatch(text => Session?.Note(text));
        double now = System.Diagnostics.Stopwatch.GetElapsedTime(Began).TotalSeconds;
        for (int i = 0; i < GamePad.MaximumGamePadCount; i++) _padWatch.Look(i, GamePad.GetState(i, GamePadDeadZone.None), i == at, IsActive, now);
        if (at >= 0 && at != _padAt && GamePad.GetCapabilities(at) is var pad) Meet(pad.DisplayName, pad.Identifier, pad.GamePadType.ToString());
        _padAt = at;
    }

    /// <summary>The hints name the buttons of this gamepad from here on, and the recording says once what it is and what was made of it.</summary>
    void Meet(string? name, string? id, string type)
    {
        PadKind = PadNames.Kind(name, id);
        if (PadNames.Met(name, id, type, PadKind) is var met && _padsTold.Add(met)) Session?.Note(met);
    }

    /// <summary>Whether a Nintendo pad gives the letter that is printed on a button, or the one that an Xbox pad has at that place, is a guess until one is plugged in: the recording says what came for each of the four, once.</summary>
    void TellLetters(GamePadState pad, GamePadState last)
    {
        const Buttons letters = Buttons.A | Buttons.B | Buttons.X | Buttons.Y;
        if (PadKind != PadKind.Nintendo || _lettersTold == letters) return;
        foreach (var b in (ReadOnlySpan<Buttons>)[Buttons.A, Buttons.B, Buttons.X, Buttons.Y])
            if ((_lettersTold & b) == 0 && pad.IsButtonDown(b) && last.IsButtonUp(b))
            {
                _lettersTold |= b;
                Session?.Note(PadNames.Pressed(b.ToString()));
            }
    }

    void ReadButtons(GamePadState pad, GamePadState last)
    {
        TellLetters(pad, last);
        _dashboard.Pad = _flyKeys!.Kind = _worldMap.Kind = PadKind;
        _push = _buttons.Read(pad, last);
        _storyView.NameButtons(ButtonsLast);
        _dashboard.Buttons = _flyKeys!.Buttons = _carMenu.Buttons = _pause.Buttons = _paintMenu.Buttons = _modMenu.Buttons = _billMenu.Buttons = _sleepMenu.Buttons = ButtonsLast;
    }
}
