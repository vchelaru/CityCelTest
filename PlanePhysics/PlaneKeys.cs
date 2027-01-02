namespace PlanePhysics;

/// <summary>What the keys switch the engine to. Low taxis on the ground and sinks gently in the air.</summary>
public enum EngineStep { Off, Low, Full }

/// <summary>
/// What the keyboard and the gamepad hold, and the Stick that comes of it in each step. The keys have three steps for the engine, the one that takes a step down brakes on the ground, and the one that pulls in the air does too.
/// The gamepad's triggers move the gas as they always did, and take the engine over from the keys.
/// </summary>
public struct PlaneKeys
{
    /// <summary>s until a key that is held brakes fully on the ground, so that a touchdown with it held has no jerk.</summary>
    public const float BrakesIn = .8f;
    /// <summary>m/s on the ground with the engine in low.</summary>
    public const float Taxis = 5;
    const float LowInAir = .35f;                 // of the engine. Level flight needs .6 at the least

    /// <summary>Null: not by a key, as after every new start, or the gamepad has it: the gas stays where it is.</summary>
    public EngineStep? Engine;
    /// <summary>1: the nose up, -1: down.</summary>
    public float Nose;
    /// <summary>1: to the left.</summary>
    public float Turn;
    /// <summary>The key for less power is held.</summary>
    public bool Brakes;
    public Stick Pad;
    float _brake, _away = Skips;                 // s that it is off the ground
    const float Skips = 2;                       // s: a fast landing lifts off again at once, and that doesn't end the braking

    public PlaneKeys() { }

    // ---- what one press does
    public void More() => Engine = EngineStep.Full;
    /// <summary>lever: where the gas is, for a gamepad that had it.</summary>
    public void Less(float lever) => Engine = (Engine ?? (lever > .5f ? EngineStep.Full : EngineStep.Off)) == EngineStep.Full ? EngineStep.Low : EngineStep.Off;

    /// <summary>Nothing is held. The engine stays as it is.</summary>
    public void LetGo() => (Nose, Turn, Brakes, Pad) = (0, 0, false, default);

    /// <summary>rolls: it has weight on its wheels. speed: over the ground. lever: of EasyPilot.</summary>
    public Stick Next(bool rolls, float speed, float lever, float dt)
    {
        if (Pad.Power > 0 || Pad.Slow > 0) Engine = null;
        _away = rolls ? 0 : _away + dt;
        // at full, pulling early only waits until it is fast enough: it doesn't brake
        bool starts = Engine == EngineStep.Full || Pad.Power > 0, brakes = _away < Skips && (Brakes || Nose > 0 && !starts);
        _brake = brakes ? Math.Min(_brake + dt / BrakesIn, 1) : 0;
        float climb = Nose == 0 ? Pad.Climb : rolls && !starts ? 0 : Nose, power = Pad.Power, slow = Pad.Slow;
        if (brakes)
        {
            // the one key stands still, where EasyPilot parks without any gas, and the other one rolls back
            (climb, power) = (rolls ? 0 : -1, 0);
            slow = Brakes && speed < 1.4f ? 0 : Math.Max(slow, _brake);
        }
        else if (Engine == EngineStep.Full) power = 1;
        else if (Engine == EngineStep.Low && rolls) (power, slow) = (Math.Clamp((Taxis - speed) * .25f, 0, 1), Math.Clamp((speed - Taxis - 1) * .3f, 0, .35f));
        // slow above 0: it doesn't add power by itself to hold its height
        else if (Engine == EngineStep.Low) (power, slow) = (Math.Clamp((LowInAir - lever) * 5, 0, .5f), Math.Clamp((lever - LowInAir) * 5, .01f, 1));
        else if (Engine == EngineStep.Off && !rolls) slow = 1;
        return new(climb, Turn != 0 ? Turn : Pad.Turn, power, slow);
    }
}
