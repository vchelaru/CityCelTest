using CarPhysics;
using Damage;

namespace CityCelTest;

/// <summary>
/// The blinkers of the cars that people drive. Q and E, or the shoulder buttons of a gamepad, turn the own one on and off, see TurnSignal. The other players see it:
/// its side travels with the place of the car, and each computer lets it blink by its own clock.
/// </summary>
public sealed partial class CityGame
{
    readonly TurnSignal _signal = new();
    readonly Dictionary<string, CelModel?[]> _signalLamps = [];         // of whole cars, by file: on the left and on the right
    double _blinkClock;                                                 // seconds, for those of the others

    bool _braking;                                                      // the driven car, in this step

    /// <summary>Whether a car's brake lamps are on: the brake is held while it rolls, or the pedal asks for the way against the one that it rolls. Driving backward lights nothing.</summary>
    internal static bool Braking(DriverInput input, float speed) => input.Stop && MathF.Abs(speed) > .3f || input.Throttle < 0 && speed > .5f || input.Throttle > 0 && speed < -.5f;

    /// <summary>For tests too: the tail lamps of the driven car shine now. Those of a wreck are dark.</summary>
    internal bool BrakesLit => _braking && !IsWreck(Me) && !HidesCar;

    /// <summary>For tests: the side on which the driven car blinks, 1 left and -1 right, and what the dashboard shows of it at this moment.</summary>
    internal int Signal => _signal.Side;
    /// <summary>For tests: a blinker is in the picture at this moment.</summary>
    internal bool BlinkerDrawn => _scene.Signal is { } lamp && lamp.Places[0].Place.Z > -1000;
    internal string SignalShown => _dashboard.SignalShown;

    void StepSignal(bool left, bool right, float steer, float seconds)
    {
        if (Flies) return;                                              // that of the car stays as it was left
        if (_signal.Step(left, right, steer, seconds, _car.State.Heading)) Session?.Note($"signal side={_signal.Side} by={_signal.By}");
    }

    /// <summary>The lamps of one side of a car, bent as it is. Those of a whole car are there once it can bend, because that knows where they are.</summary>
    CelModel? SignalLamp(int type, BentLook? look, int side)
    {
        if (look != null) return look.Signals[side > 0 ? 0 : 1];
        string file = _cars[type].File;
        if (!_signalLamps.TryGetValue(file, out var known))
        {
            if (_bends.GetValueOrDefault((file, default)) is not { IsCompletedSuccessfully: true } bend) return null;
            var whole = new CarDamage(bend.Result.Body);
            _signalLamps[file] = known = [bend.Result.Signal(work => work(GraphicsDevice), whole, 1), bend.Result.Signal(work => work(GraphicsDevice), whole, -1)];
        }
        return known[side > 0 ? 0 : 1];
    }

    /// <summary>lit: the side whose lamps are on at this moment, 0 for none. body: where the car is drawn.</summary>
    void ShowSignal(Batch lamp, int type, BentLook? look, int lit, Copy body)
    {
        var model = lit == 0 ? null : SignalLamp(type, look, lit);
        if (model != null) lamp.Become(model);
        lamp.Move(0, model != null ? body : SceneRegion.Below(body), _origin);
    }

    /// <summary>The colors changed: the lamps are made again when they are next lit.</summary>
    void ForgetSignals()
    {
        foreach (var lamp in _signalLamps.Values.SelectMany(l => l)) lamp?.Dispose();
        _signalLamps.Clear();
    }
}
