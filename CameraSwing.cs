namespace CityCelTest;

/// <summary>How far the arrow keys, the right stick or a drive in reverse have turned the driving camera around the car. No graphics.</summary>
public sealed class CameraSwing
{
    const float Quickness = 30;              // per second: after 0.2 s, 2% of the way is left
    const float Calm = 8;                    // and when it turns by itself: after 0.7 s

    /// <summary>Radians to the left of straight ahead.</summary>
    public float Angle { get; private set; }
    /// <summary>
    /// 0 to 1: how much the view is to a side, all of it from 45 degrees on. Ahead and behind the camera shows the car. To a side the player looks along the road, so there the camera
    /// keeps its height and its direction when something solid leaves it no room, and only comes closer.
    /// </summary>
    public float Aside => AsideAt(Angle);
    public static float AsideAt(float angle) { float t = Math.Min(MathF.Abs(MathF.Sin(angle)) / .7071f, 1); return t * t * (3 - 2 * t); }
    float _speed;
    bool _back, _calm;

    internal const float Pushed = .35f;              // a stick turns the view all the way at once, so a resting or springing one must not count

    /// <summary>Where to look, for Turn: where the keys point, or else the right stick (right and up: 1), which counts once it is pushed a third of the way.</summary>
    public static (float Right, float Ahead) Toward(float keysRight, float keysAhead, float stickRight, float stickUp) =>
        keysRight != 0 || keysAhead != 0 || MathF.Sqrt(stickRight * stickRight + stickUp * stickUp) < Pushed ? (keysRight, keysAhead) : (stickRight, stickUp);

    /// <summary>right, ahead: -1 to 1, where the keys or the stick point. 0, 0 is straight ahead, or behind with back, see RearLook. Goes the short way around, and a new direction in mid-swing bends the motion without a jerk.</summary>
    public void Turn(float right, float ahead, float seconds, bool back = false)
    {
        bool held = right != 0 || ahead != 0;
        if (held) _calm = false;                                     // what is held wins at once, and letting go is as quick
        else if (back != _back) _calm = true;
        _back = back;
        float quickness = _calm ? Calm : Quickness;
        float target = !held ? back ? MathF.PI : 0 : MathF.Atan2(0 - right, ahead);      // 0 - 0 is 0, but -0f would turn behind into -180 degrees
        float off = MathF.IEEERemainder(Angle - target, 2 * MathF.PI);
        // a critically damped spring, solved exactly, so that it is the same at any frame rate
        float push = _speed + quickness * off, left = MathF.Exp(-quickness * seconds);
        float now = (off + push * seconds) * left;
        _speed = (_speed - quickness * push * seconds) * left;
        Angle = target + now;
        if (MathF.Abs(now) < 1e-4f && MathF.Abs(_speed) < 1e-2f) (Angle, _speed, _calm) = (target, 0, false);
    }

    /// <summary>Straight ahead at once: the car was put somewhere.</summary>
    public void Ahead() => (Angle, _speed, _back, _calm) = (0, 0, false, false);
}
