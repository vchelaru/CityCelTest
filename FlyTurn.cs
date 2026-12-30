namespace CityCelTest;

/// <summary>How an arrow key turns the free camera: it starts slowly, so that a tap aims finely, and stops softly.</summary>
public sealed class FlyTurn
{
    const float Start = .4f, Stop = .1f;        // s to the full speed, and from there to rest
    float _now;

    /// <summary>held: 1, -1 or 0. Returns the share of the full speed, with the sign of the direction.</summary>
    public float Step(float held, float seconds)
    {
        float most = seconds / (held == 0 || held * _now < 0 ? Stop : Start);
        return _now += Math.Clamp(held - _now, -most, most);
    }
}
