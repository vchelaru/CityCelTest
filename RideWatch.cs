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
    float _eye, _look;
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

    /// <summary>Of a frame: from the car to the eye.</summary>
    public void Eye(Vector3 fromCar)
    {
        if (_eyeKnown) _eye = Math.Max(_eye, (fromCar - _eyeWas).Length());
        (_eyeWas, _eyeKnown) = (fromCar, true);
    }

    /// <summary>The car or the camera was put somewhere: what they do in that frame is no jerk.</summary>
    public void Placed() => (_eyeKnown, _lookKnown) = (false, false);

    /// <summary>For the end of the line "frames", and begins anew.</summary>
    public string Line()
    {
        string line = string.Create(CultureInfo.InvariantCulture,
            $" eye={_eye * 100:0.0} look={_look * 100:0.0} hops={_hops}/{_frames} lost={(_steps == 0 ? 0 : 100f * _lost / _steps):0.#}");
        (_steps, _lost, _frames, _hops, _eye, _look) = (0, 0, 0, 0, 0, 0);
        return line;
    }
}
