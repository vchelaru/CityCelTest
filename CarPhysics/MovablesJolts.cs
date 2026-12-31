using System.Numerics;

namespace CarPhysics;

/// <summary>The hits that things take which break and are no cars, such as a vending machine.</summary>
public sealed partial class Movables
{
    /// <summary>Of one hit, while it goes on: what it did to the speed in this step, and so far.</summary>
    struct Jolt
    {
        public Vector3 Step, Sum;
        public int Steps;
    }

    /// <summary>Called when a hit on a thing that breaks is over, or its fall on the ground: its number, and what that did to its speed.</summary>
    public Action<int, Vector3>? Broken;

    /// <summary>At the end of a step, for one thing.</summary>
    void EndJolt(int i)
    {
        ref var jolt = ref _bodies[i].Jolt;
        bool on = jolt.Step.LengthSquared() > Car.Presses * Car.Presses;
        if (on) (jolt.Sum, jolt.Steps) = (jolt.Sum + jolt.Step, jolt.Steps + 1);
        jolt.Step = default;
        if (jolt.Steps == 0 || on && jolt.Steps < Car.Longest) return;
        var sum = jolt.Sum;
        jolt = default;
        Broken?.Invoke(i, sum);
    }
}
