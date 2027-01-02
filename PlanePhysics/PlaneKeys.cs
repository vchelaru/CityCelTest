namespace PlanePhysics;

/// <summary>
/// What the keyboard and the gamepad hold, and the Stick that comes of it in each step. The keys have a switch for the engine, at full gas or off, and the same key pulls in the air and brakes on the ground.
/// The gamepad's triggers move the gas as they always did, and take the engine over from the switch.
/// </summary>
public struct PlaneKeys
{
    /// <summary>s until the key that pulled in the air brakes fully on the ground, so that a touchdown with it held has no jerk.</summary>
    public const float BrakesIn = .8f;

    /// <summary>Switched on or off. Null: not by a key, as after every new start, or the gamepad has it: the gas stays where it is.</summary>
    public bool? Engine;
    /// <summary>1: the nose up, -1: down.</summary>
    public float Nose;
    /// <summary>1: to the left.</summary>
    public float Turn;
    public Stick Pad;
    float _brake;

    /// <summary>Nothing is held. The engine stays as it is.</summary>
    public void LetGo() => (Nose, Turn, Pad) = (0, 0, default);

    public Stick Next(bool rolls, float dt)
    {
        if (Pad.Power > 0 || Pad.Slow > 0) Engine = null;
        bool on = Engine == true || Pad.Power > 0;
        _brake = rolls && !on && Nose > 0 ? Math.Min(_brake + dt / BrakesIn, 1) : 0;
        // with the engine on, pulling early only waits until it is fast enough: it doesn't brake
        float climb = Nose == 0 ? Pad.Climb : rolls && !on ? 0 : Nose;
        // switched off in the air the gas goes back all the way, and the plane sinks with its flaps out
        float slow = rolls ? Math.Max(Pad.Slow, _brake) : Engine == false ? 1 : Pad.Slow;
        return new(climb, Turn != 0 ? Turn : Pad.Turn, Engine == true ? 1 : Pad.Power, slow);
    }
}
