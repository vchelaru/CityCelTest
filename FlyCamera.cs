using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CityCelTest;

/// <summary>
/// WASD, Q/E down and up, hold the right mouse button to look, Shift is faster.
/// Gamepad: left stick moves, right stick looks, triggers down and up, right shoulder button is faster.
/// </summary>
public sealed class FlyCamera
{
    public Vector3 Eye;
    float _yaw, _pitch;

    Vector3 Forward => new(MathF.Cos(_pitch) * MathF.Cos(_yaw), MathF.Cos(_pitch) * MathF.Sin(_yaw), MathF.Sin(_pitch));
    public Matrix View => Matrix.CreateLookAt(Eye, Eye + Forward, Vector3.UnitZ);

    public void LookAt(Vector3 eye, Vector3 target)
    {
        Eye = eye;
        var d = Vector3.Normalize(target - eye);
        (_yaw, _pitch) = (MathF.Atan2(d.Y, d.X), MathF.Asin(d.Z));
    }

    public void Update(KeyboardState keys, MouseState mouse, MouseState last, GamePadState pad, float deadZone, float seconds)
    {
        if (mouse.RightButton == ButtonState.Pressed && last.RightButton == ButtonState.Pressed)
        {
            _yaw -= (mouse.X - last.X) * .004f;
            _pitch = Math.Clamp(_pitch - (mouse.Y - last.Y) * .004f, -1.5f, 1.5f);
        }
        float Live(float x) => MathF.Sign(x) * Math.Max(MathF.Abs(x) - deadZone, 0) / (1 - deadZone);
        _yaw -= Live(pad.ThumbSticks.Right.X) * 2.2f * seconds;
        _pitch = Math.Clamp(_pitch + Live(pad.ThumbSticks.Right.Y) * 1.6f * seconds, -1.5f, 1.5f);
        float Axis(Keys plus, Keys minus, float stick) => Math.Clamp((keys.IsKeyDown(plus) ? 1 : 0) - (keys.IsKeyDown(minus) ? 1 : 0) + Live(stick), -1, 1);
        var right = new Vector3(MathF.Sin(_yaw), -MathF.Cos(_yaw), 0);
        float step = seconds * (keys.IsKeyDown(Keys.LeftShift) || pad.IsButtonDown(Buttons.RightShoulder) ? 40 : 9);
        Eye += (Forward * Axis(Keys.W, Keys.S, pad.ThumbSticks.Left.Y) + right * Axis(Keys.D, Keys.A, pad.ThumbSticks.Left.X) + Vector3.UnitZ * Axis(Keys.E, Keys.Q, pad.Triggers.Right - pad.Triggers.Left)) * step;
        Eye.Z = Math.Max(Eye.Z, .3f);
    }
}
