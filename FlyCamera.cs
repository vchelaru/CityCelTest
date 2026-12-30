using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CityCelTest;

/// <summary>
/// WASD, Q/E down and up, the arrow keys look, or the mouse with its right button held. Shift is faster. The higher above the ground, the faster.
/// Gamepad: left stick moves, right stick looks, triggers down and up, right shoulder button is faster.
/// </summary>
public sealed class FlyCamera
{
    public Vector3 Eye;
    float _yaw, _pitch;
    FlyTurn _aside = new(), _up = new();
    FlySpeed _speed = new();

    /// <summary>In m/s, with a key held all the way.</summary>
    internal float Speed { get; private set; }

    internal Vector3 Forward => new(MathF.Cos(_pitch) * MathF.Cos(_yaw), MathF.Cos(_pitch) * MathF.Sin(_yaw), MathF.Sin(_pitch));
    public Matrix View => Matrix.CreateLookAt(Eye, Eye + Forward, Vector3.UnitZ);

    public void LookAt(Vector3 eye, Vector3 target)
    {
        Eye = eye;
        (_aside, _up, _speed) = (new(), new(), new());
        var d = Vector3.Normalize(target - eye);
        (_yaw, _pitch) = (MathF.Atan2(d.Y, d.X), MathF.Asin(d.Z));
    }

    /// <summary>ground: how high it is beneath the camera, or null where there is no land.</summary>
    public void Update(KeyboardState keys, MouseState mouse, MouseState last, GamePadState pad, float deadZone, float? ground, float seconds)
    {
        if (mouse.RightButton == ButtonState.Pressed && last.RightButton == ButtonState.Pressed)
        {
            _yaw -= (mouse.X - last.X) * .004f;
            _pitch = Math.Clamp(_pitch - (mouse.Y - last.Y) * .004f, -1.5f, 1.5f);
        }
        float Live(float x) => MathF.Sign(x) * Math.Max(MathF.Abs(x) - deadZone, 0) / (1 - deadZone);
        float Arrows(Keys plus, Keys minus) => (keys.IsKeyDown(plus) ? 1 : 0) - (keys.IsKeyDown(minus) ? 1 : 0);
        _yaw -= Math.Clamp(Live(pad.ThumbSticks.Right.X) + _aside.Step(Arrows(Keys.Right, Keys.Left), seconds), -1, 1) * 2.2f * seconds;
        _pitch = Math.Clamp(_pitch + Math.Clamp(Live(pad.ThumbSticks.Right.Y) + _up.Step(Arrows(Keys.Up, Keys.Down), seconds), -1, 1) * 1.6f * seconds, -1.5f, 1.5f);
        float Axis(Keys plus, Keys minus, float stick) => Math.Clamp((keys.IsKeyDown(plus) ? 1 : 0) - (keys.IsKeyDown(minus) ? 1 : 0) + Live(stick), -1, 1);
        var right = new Vector3(MathF.Sin(_yaw), -MathF.Cos(_yaw), 0);
        Speed = _speed.At(Eye.Z, ground, keys.IsKeyDown(Keys.LeftShift) || pad.IsButtonDown(Buttons.RightShoulder), seconds);
        Eye += (Forward * Axis(Keys.W, Keys.S, pad.ThumbSticks.Left.Y) + right * Axis(Keys.D, Keys.A, pad.ThumbSticks.Left.X) + Vector3.UnitZ * Axis(Keys.E, Keys.Q, pad.Triggers.Right - pad.Triggers.Left)) * (Speed * seconds);
        Eye.Z = Math.Max(Eye.Z, .3f);
    }
}
