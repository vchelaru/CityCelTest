namespace CarPhysics;

/// <summary>
/// The blinker of a car that a person drives. A tap for a side turns it on, a second one for the same side off, and one for the other side makes it blink there.
/// It also goes off once the driver steers to the other side for a while. A short correction on a straight road is none.
/// </summary>
public sealed class TurnSignal
{
    /// <summary>Seconds from one flash to the next, and the share of them that the lamp is lit: as the cars of the traffic blink.</summary>
    public const float Beat = .62f, LitShare = .55f;
    /// <summary>Of the way of the steering: less to the other side counts for nothing. And how long all of the way has to be held to turn the blinker off, in seconds; half of the way takes twice as long.</summary>
    public const float Least = .2f, Against = .35f;

    float _against, _since;

    /// <summary>1 left, -1 right, 0 off.</summary>
    public int Side { get; private set; }
    /// <summary>The lamp is lit at this moment. A beat begins with the light on.</summary>
    public bool Lit => Side != 0 && _since % Beat < Beat * LitShare;
    /// <summary>What changed Side last: "tap" or "steering".</summary>
    public string By { get; private set; } = "";

    /// <summary>left, right: the button of that side was pushed in this frame. steer: 1 all the way to the left. Whether Side is another one now.</summary>
    public bool Step(bool left, bool right, float steer, float seconds)
    {
        int before = Side;
        if (left != right)
        {
            int to = left ? 1 : -1;
            (Side, By, _against, _since) = (Side == to ? 0 : to, "tap", 0, 0);
        }
        else if (Side != 0)
        {
            _since += seconds;
            float other = -Side * steer;
            _against = other > Least ? _against + other * seconds : 0;
            if (_against >= Against) (Side, By) = (0, "steering");
        }
        return Side != before;
    }
}
