using System.Globalization;
using System.Numerics;
using CarPhysics;

namespace CityCelTest;

/// <summary>
/// Whether a drive on a road is calm, for the recording's line of every ten seconds: a car that chatters on a smooth road and a camera that jerks against the car
/// show here without reading steps. It keeps four largest values and three counts. No graphics.
/// </summary>
public sealed class RideWatch
{
    int _steps, _lost, _frames, _hops;
    float _eye, _look, _moved, _around, _down;
    Vector3 _eyeWas;
    float _lookWas;
    bool _eyeKnown, _lookKnown;

    static bool OnRoad(ReadOnlySpan<WheelContact> wheels)
    {
        foreach (var w in wheels) if (w.Surface != Surface.Road) return false;
        return true;
    }

    static bool Carries(ReadOnlySpan<WheelContact> wheels, bool all)
    {
        int n = 0;
        foreach (var w in wheels) if (w.Touches) n++;
        return all ? n == wheels.Length : n > 0;
    }

    /// <summary>After a step of the car.</summary>
    public void Step(ReadOnlySpan<WheelContact> wheels)
    {
        if (!OnRoad(wheels)) return;
        _steps++;
        if (!Carries(wheels, true)) _lost++;
    }

    /// <summary>After a frame. above: how far the camera looks above the car's height.</summary>
    public void Looks(float above, ReadOnlySpan<WheelContact> wheels)
    {
        if (_lookKnown) _look = Math.Max(_look, MathF.Abs(above - _lookWas));
        (_lookWas, _lookKnown) = (above, true);
        if (!OnRoad(wheels)) return;
        _frames++;
        if (!Carries(wheels, false)) _hops++;
    }

    /// <summary>Of a frame: from the car to the eye. Returns where it was in the frame before, or null after Placed.</summary>
    public Vector3? Eye(Vector3 fromCar)
    {
        Vector3? was = _eyeKnown ? _eyeWas : null;
        if (_eyeKnown) _eye = Math.Max(_eye, (fromCar - _eyeWas).Length());
        (_eyeWas, _eyeKnown) = (fromCar, true);
        return was;
    }

    /// <summary>Of a frame: what holds the eye. moved: m from where it wants to be. around: radians that CameraOrbit has turned it along a wall.</summary>
    public void Held(float moved, float around, Vector3 eye, Vector3 target)
    {
        var way = target - eye;
        (_moved, _around) = (Math.Max(_moved, moved), Math.Max(_around, MathF.Abs(around)));
        _down = Math.Max(_down, MathF.Atan2(-way.Z, MathF.Sqrt(way.X * way.X + way.Y * way.Y)));
    }

    /// <summary>The car or the camera was put somewhere: what they do in that frame is no jerk.</summary>
    public void Placed() => (_eyeKnown, _lookKnown) = (false, false);

    /// <summary>For the end of the line "frames", and begins anew.</summary>
    public string Line()
    {
        string line = string.Create(CultureInfo.InvariantCulture,
            $" eye={_eye * 100:0.0} look={_look * 100:0.0} hops={_hops}/{_frames} lost={(_steps == 0 ? 0 : 100f * _lost / _steps):0.#}" +
            $" moved={_moved:0.0} around={_around * 180 / MathF.PI:0} down={_down * 180 / MathF.PI:0}");
        (_steps, _lost, _frames, _hops, _eye, _look, _moved, _around, _down) = (0, 0, 0, 0, 0, 0, 0, 0, 0);
        return line;
    }
}
