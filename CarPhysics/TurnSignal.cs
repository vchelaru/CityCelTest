namespace CarPhysics;

/// <summary>
/// The blinker of a car that a person drives. A tap for a side turns it on, a second one for the same side off, and one for the other side makes it blink there.
/// It also goes off once the driver steers to the other side for a while. A short correction on a straight road is none.
/// And as the stalk of a real car it goes off by itself after the turn that it announced: the car has turned to that side by more than Turned since the tap,
/// and the steering is near the middle again for Straight. A change of lanes turns the car less and back, so it keeps blinking. A turn around does end it,
/// and so does a long bend to that side once it is past Turned, because the steering of a gentle bend is near the middle all the time.
/// </summary>
public sealed class TurnSignal
{
    /// <summary>Seconds from one flash to the next, and the share of them that the lamp is lit: as the cars of the traffic blink.</summary>
    public const float Beat = .62f, LitShare = .55f;
    /// <summary>Of the way of the steering: less to the other side counts for nothing. And how long all of the way has to be held to turn the blinker off, in seconds; half of the way takes twice as long.</summary>
    public const float Least = .2f, Against = .35f;

    /// <summary>Radians that the car has to turn to the side of the blinker before it can go off by itself: more than any change of lanes, 5 to 15 degrees, and less than a turn at a crossing, 60 to 90.</summary>
    public const float Turned = 45 * MathF.PI / 180;
    /// <summary>Seconds that the steering has to be nearer to the middle than Least after that. Longer than a stick or two keys take to pass the middle within a bend.</summary>
    public const float Straight = .3f;

    float _against, _since, _turned, _heading, _straight;

    /// <summary>1 left, -1 right, 0 off.</summary>
    public int Side { get; private set; }
    /// <summary>The lamp is lit at this moment. A beat begins with the light on.</summary>
    public bool Lit => Side != 0 && _since % Beat < Beat * LitShare;
    /// <summary>What changed Side last: "tap", "steering" to the other side, or the "turn" that it was for.</summary>
    public string By { get; private set; } = "";

    /// <summary>The car was put elsewhere, which is no turn.</summary>
    public void Placed(float heading) => _heading = heading;

    /// <summary>left, right: the button of that side was pushed in this frame. steer: 1 all the way to the left. heading: of the car, radians, more to the left. Whether Side is another one now.</summary>
    public bool Step(bool left, bool right, float steer, float seconds, float heading = 0)
    {
        int before = Side;
        if (left != right)
        {
            int to = left ? 1 : -1;
            (Side, By, _against, _since, _turned, _straight) = (Side == to ? 0 : to, "tap", 0, 0, 0, 0);
        }
        else if (Side != 0)
        {
            _since += seconds;
            float other = -Side * steer;
            _against = other > Least ? _against + other * seconds : 0;
            _turned += Side * MathF.IEEERemainder(heading - _heading, MathF.Tau);
            _straight = MathF.Abs(steer) < Least && _turned > Turned ? _straight + seconds : 0;
            if (_against >= Against) (Side, By) = (0, "steering");
            else if (_straight >= Straight) (Side, By) = (0, "turn");
        }
        _heading = heading;
        return Side != before;
    }
}
