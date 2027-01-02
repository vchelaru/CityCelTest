using System.Numerics;
using CarPhysics;
using PlanePhysics;

namespace CityCelTest;

/// <summary>What is seen of a plane at a moment. Elevator, Aileron, Rudder: -1 to 1, as in PlaneState. Flaps: 0 to 1. Prop: how far the propeller has turned, in radians.
/// Spin: how fast it turns, in radians per second, see PropLook.</summary>
public readonly record struct PlanePose(Vector3 At, Quaternion Turn, float Elevator, float Aileron, float Rudder, float Flaps, float Prop, float Spin = 0);

/// <summary>A plane in the scene: its body, and what moves on it. The models are from art/planes.py, where 0 is the center of mass of the body and the hinge of each part.</summary>
sealed class PlaneLook
{
    static readonly Vector3 Prop = new(1.98f, 0, -.12f), Aileron = new(-.50f, 3.95f, .82f), Flap = new(-.50f, 1.62f, .77f), Elevator = new(-5.36f, 0, .12f), Rudder = new(-5.42f, 0, .70f);
    const float ElevatorUp = .45f, ElevatorDown = .36f, AileronTurns = .33f, RudderTurns = .32f, FlapTurns = .52f;       // radians

    const int Blades = 6, Disc = 7;                          // in CityFiles.Plane: the propeller as it turns, in place of the one that stands (1)

    /// <summary>Where each part hangs on it, by the number of its model.</summary>
    public static readonly (int Model, Vector3 At)[] Hinges = [(0, default), (1, Prop), (2, Aileron), (2, Aileron * new Vector3(1, -1, 1)), (3, Flap), (3, Flap * new Vector3(1, -1, 1)), (4, Elevator), (5, Rudder)];

    public readonly Batch[] Batches;
    public bool Seen { get; private set; }

    /// <summary>models: made from CityFiles.Plane, in their order. They belong to whoever made them.</summary>
    public PlaneLook(CelModel[] models) => Batches = Array.ConvertAll(models, m => new Batch(m, Enumerable.Repeat(SceneRegion.Below(new(Microsoft.Xna.Framework.Vector4.Zero)), m.Name is "plane_aileron" or "plane_flap" ? 2 : 1).ToArray(), true, moves: true) { GlintStrength = 1, Sheer = m.Name is "plane_blades" or "plane_disc" });

    public void PutAway()
    {
        Seen = false;
        foreach (var b in Batches) for (int i = 0; i < b.Places.Length; i++) b.Move(i, SceneRegion.Below(new(Microsoft.Xna.Framework.Vector4.Zero)), b.From);
    }

    /// <summary>Draws it there, counted from origin. paint: the number of a paint for what is red on it, or 0.</summary>
    public void Put(in PlanePose p, float paint, Vector2 origin)
    {
        Seen = true;
        var (at, turn) = (p.At, p.Turn);
        One(0, 0, default, Quaternion.Identity);
        // It stands with its ink line and its shadow. As it turns, its blades are see-through and fade into the disc, see PropLook
        bool stands = p.Spin == 0;
        var blades = Quaternion.CreateFromAxisAngle(Vector3.UnitX, p.Prop);
        if (stands) One(1, 0, Prop, blades);
        else Away(1);
        if (stands) { Away(Blades); Away(Disc); }
        else
        {
            (Batches[Blades].GlintStrength, Batches[Disc].GlintStrength) = (PropLook.Blades(p.Spin), PropLook.Disc(p.Spin));
            One(Blades, 0, Prop, blades);
            One(Disc, 0, Prop, Quaternion.CreateFromAxisAngle(Vector3.UnitX, p.Prop / PropLook.StreaksSlower));
        }
        // around the y axis a part behind its hinge goes up
        for (int i = 0; i < 2; i++)
        {
            var side = new Vector3(1, i == 0 ? 1 : -1, 1);
            One(2, i, Aileron * side, Quaternion.CreateFromAxisAngle(Vector3.UnitY, p.Aileron * side.Y * AileronTurns));
            One(3, i, Flap * side, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -p.Flaps * FlapTurns));
        }
        One(4, 0, Elevator, Quaternion.CreateFromAxisAngle(Vector3.UnitY, p.Elevator * (p.Elevator > 0 ? ElevatorUp : ElevatorDown)));
        One(5, 0, Rudder, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -p.Rudder * RudderTurns));

        void Away(int batch) => Batches[batch].Move(0, SceneRegion.Below(new(Microsoft.Xna.Framework.Vector4.Zero)), Batches[batch].From);
        void One(int batch, int copy, Vector3 hinge, Quaternion moved) => Batches[batch].Move(copy, Copy.Turned(at + Vector3.Transform(hinge, turn), turn * moved, paint), origin);
    }
}
