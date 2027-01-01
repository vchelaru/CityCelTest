namespace CityCelTest;

/// <summary>How far the driving camera looks up or down while the arrow keys or the right stick turn it. The eye stays where it is. No graphics.</summary>
public sealed class CameraTilt
{
    /// <summary>Radians that it looks up at most, and down.</summary>
    public const float Up = 45 * MathF.PI / 180, Down = 12 * MathF.PI / 180;
    const float Quickness = 30;              // per second, as CameraSwing
    const float Rest = .35f;                 // of the left stick's way up or down: a thumb that steers also moves it that much

    /// <summary>Radians above where the camera looks otherwise.</summary>
    public float Angle { get; private set; }
    float _speed;

    /// <summary>
    /// How far to look up, for Turn: -1 to 1. keys: Home and End, which count while an arrow key is held (keysLook), and then the gamepad doesn't.
    /// Else the left stick's way up, from its dead zone on, while the right stick is pushed as far as CameraSwing asks. Up and down alone: steering changes nothing.
    /// </summary>
    public static float Toward(float keys, bool keysLook, float stickRight, float stickUp, float leftUp)
    {
        if (keysLook) return keys;
        if (MathF.Sqrt(stickRight * stickRight + stickUp * stickUp) < CameraSwing.Pushed) return 0;
        float far = MathF.Abs(leftUp);
        return far <= Rest ? 0 : MathF.Sign(leftUp) * MathF.Min((far - Rest) / (1 - Rest), 1);
    }

    /// <summary>up: -1 to 1, from Toward. 0 is level again.</summary>
    public void Turn(float up, float seconds)
    {
        float target = Math.Clamp(up, -1, 1) * (up > 0 ? Up : Down), off = Angle - target;
        // a critically damped spring, solved exactly, as in CameraSwing
        float push = _speed + Quickness * off, left = MathF.Exp(-Quickness * seconds);
        float now = (off + push * seconds) * left;
        _speed = (_speed - Quickness * push * seconds) * left;
        Angle = target + now;
        if (MathF.Abs(now) < 1e-4f && MathF.Abs(_speed) < 1e-2f) (Angle, _speed) = (target, 0);
    }

    /// <summary>A look that goes along meters level and up meters high, raised by angle.</summary>
    public static (float Along, float Up) Raised(float along, float up, float angle)
    {
        var (sin, cos) = MathF.SinCos(angle);
        return (along * cos - up * sin, along * sin + up * cos);
    }
}
