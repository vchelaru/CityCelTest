using Microsoft.Xna.Framework.Input;

namespace CityCelTest;

/// <summary>Writes down how far a gamepad gets, for the recording: that it was plugged in, the first thing that came from it, that nothing came, that the game didn't listen, and that it is gone. So a pad that "does nothing" says which of these it was.</summary>
public sealed class PadWatch(Action<string> note)
{
    const float Moved = .02f;                                                   // of a stick or trigger: anything at all, far less than what steers
    static readonly double[] SilentAfter = [10, 30, 120];                       // s plugged in without anything from it, each told once

    sealed class Seen { public bool In, Spoke, Ignored; public double Since; public int Told; }
    readonly Seen[] _pads = [new(), new(), new(), new()];

    /// <summary>at: where it is plugged in. used: whether the game plays with this one, the first that is plugged in. listens: whether the window is the one in front. now: seconds on any clock.</summary>
    public void Look(int at, GamePadState pad, bool used, bool listens, double now)
    {
        if (at >= _pads.Length) return;
        var seen = _pads[at];
        if (pad.IsConnected != seen.In)
        {
            if (seen.In) note($"gamepad gone at={at} spoke={(seen.Spoke ? 1 : 0)}");
            _pads[at] = seen = new Seen { In = pad.IsConnected, Since = now };
            if (seen.In) note($"gamepad plugged at={at} used={(used ? 1 : 0)}");
        }
        if (!seen.In) return;
        string? what = First(pad);
        if (what == null)
        {
            if (!seen.Spoke && seen.Told < SilentAfter.Length && now - seen.Since >= SilentAfter[seen.Told]) note($"gamepad silent at={at} seconds={SilentAfter[seen.Told++]:0} used={(used ? 1 : 0)} window={(listens ? "front" : "behind")}");
            return;
        }
        if (!seen.Spoke) note($"gamepad first at={at} input={what} used={(used ? 1 : 0)} window={(listens ? "front" : "behind")}");
        seen.Spoke = true;
        if (!seen.Ignored && (!used || !listens))
        {
            seen.Ignored = true;
            note($"gamepad ignored at={at} why={(used ? "window behind" : "another gamepad is used")}");
        }
    }

    /// <summary>A button that is down or a stick or trigger that is moved, or null.</summary>
    static string? First(GamePadState pad)
    {
        var (left, right, triggers) = (pad.ThumbSticks.Left, pad.ThumbSticks.Right, pad.Triggers);
        if (pad.Buttons == default && pad.DPad == default && left.Length() < Moved && right.Length() < Moved && Math.Max(triggers.Left, triggers.Right) < Moved) return null;
        foreach (var b in Enum.GetValues<Buttons>()) if (b != Buttons.None && pad.IsButtonDown(b)) return b.ToString();
        return left.Length() >= Moved ? "LeftStick moved" : right.Length() >= Moved ? "RightStick moved" : triggers.Left >= Moved ? "LeftTrigger" : "RightTrigger";
    }
}
