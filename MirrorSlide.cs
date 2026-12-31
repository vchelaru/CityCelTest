namespace CityCelTest;

/// <summary>When the rear-view mirror is there: in reverse, and a moment longer, so that it stays while a car goes back and forth to park. No graphics.</summary>
public sealed class MirrorSlide
{
    const float Slide = .22f, Hold = 1;      // seconds: in or out, and that it stays after the reverse gear

    float _way, _stays;
    bool _new;                               // drawn in the last frame

    /// <summary>From 0, above the window, to 1, in its place. Fast at first, and it comes to rest softly.</summary>
    public float Share => _way * (2 - _way);

    public void Step(bool reverse, float seconds)
    {
        _stays = reverse ? Hold : Math.Max(_stays - seconds, 0);
        _way = Math.Clamp(_way + (_stays > 0 ? seconds : -seconds) / Slide, 0, 1);
    }

    /// <summary>Whether its picture is drawn in this frame: in every second one, since it costs as much as half of the large one. At once when it wasn't seen or has another size.</summary>
    public bool Draws(bool shown, bool resized = false) => _new = shown && (!_new || resized);

    /// <summary>The car was put somewhere else.</summary>
    public void Away() => (_way, _stays, _new) = (0, 0, false);
}
