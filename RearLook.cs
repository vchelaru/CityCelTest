namespace CityCelTest;

/// <summary>
/// Whether the driving camera looks back by itself: while the car rolls backward in reverse gear, and until it rolls forward again. Brake and reverse are the same key, so only the car counts, never the key. No graphics.
/// It changes only after the car has rolled the other way for a while without a pause, so a short roll of a three-point turn swings nothing. A car that stands keeps the view.
/// </summary>
public sealed class RearLook
{
    /// <summary>s that the car rolls the other way before the view turns.</summary>
    public const float After = .5f;
    const float Rolls = .3f;                 // m/s, or it stands
    const float Over = 1.15f;                // of the top speed in reverse: what is faster was thrown backward and doesn't drive there

    public bool On { get; private set; }
    float _since;

    /// <summary>
    /// gear: less than 0 in reverse. A car that a hill or a hit rolls backward in a forward gear is on its way ahead. speed: along the nose, sideways: across it, in m/s; a car that slides more than it rolls is in a spin, and changes nothing.
    /// fastest: in reverse, in m/s.
    /// </summary>
    public void Step(int gear, float speed, float sideways, float fastest, float seconds)
    {
        bool spins = MathF.Abs(sideways) > MathF.Abs(speed), back = gear < 0 && speed < -Rolls && speed > -fastest * Over;
        if (spins || (On ? speed < Rolls : !back)) { _since = 0; return; }
        _since += seconds;
        if (_since >= After - 1e-4f) (On, _since) = (!On, 0);
    }

    /// <summary>The car was put somewhere else, or a scene has the camera.</summary>
    public void Away() => (On, _since) = (false, 0);
}
