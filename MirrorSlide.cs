namespace CityCelTest;

/// <summary>
/// When the rear-view mirror is there: once the car really backs up, and a moment longer, so that it stays through the stop between back and forth. No graphics.
/// The gear alone brings nothing: brake and reverse are one key, so the gear is reverse while a car that braked stands, and even while it still rolls forward.
/// </summary>
public sealed class MirrorSlide
{
    /// <summary>s that the car rolls backward with reverse held before the mirror comes. A car is at Rolls about .06 s after it starts.</summary>
    public const float After = .18f;
    /// <summary>s that it stays after the car stopped rolling backward.</summary>
    public const float Hold = .5f;
    const float Rolls = .3f;                 // m/s backward, or it stands
    const float Slide = .22f;                // seconds: in or out

    float _way, _stays, _since;

    /// <summary>From 0, above the window, to 1, in its place. Fast at first, and it comes to rest softly.</summary>
    public float Share => _way * (2 - _way);

    /// <summary>
    /// gear: less than 0 in reverse. speed: along the nose, in m/s. held: the driver holds reverse, which is the brake too; who lets go of the brake a little late rolls back a bit, and that brings nothing.
    /// Once it is there it stays for as long as the car rolls backward in reverse gear, held or not.
    /// </summary>
    public void Step(int gear, float speed, bool held, float seconds)
    {
        bool back = gear < 0 && speed < -Rolls;
        if (_stays > 0) _stays = back ? Hold : Math.Max(_stays - seconds, 0);
        else
        {
            _since = back && held ? _since + seconds : 0;
            if (_since >= After - 1e-4f) (_stays, _since) = (Hold, 0);
        }
        _way = Math.Clamp(_way + (_stays > 0 ? seconds : -seconds) / Slide, 0, 1);
    }

    /// <summary>The car was put somewhere else.</summary>
    public void Away() => _way = _stays = _since = 0;
}
