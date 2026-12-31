using CarPhysics;
using Effects;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>Which trees may catch fire: nothing burns close to where people live or drive.</summary>
static class Burnable
{
    const float FromRoad = 4.5f;                                         // m from the trunk to the closest road

    /// <summary>Leaves out those that stand too close to a building, a parked car or a road. near: counted from the same point as the trees.</summary>
    public static List<Fuel> Only(List<Fuel> trees, World near, float clear)
    {
        var parked = new List<Standing>();
        trees.RemoveAll(t =>
        {
            var p = new Flat(t.At.X, t.At.Y);
            if (near.Clear(p, clear) < clear) return true;
            parked.Clear();
            near.Standing(p, clear, parked);
            if (parked.Exists(c => c.Kind is "car" or "taxi" or "truck")) return true;
            for (int i = 0; i < 8; i++)
            {
                var (sin, cos) = MathF.SinCos(i * MathF.Tau / 8);
                if (near.GroundAt(p + new Flat(cos, sin) * FromRoad, t.At.Z + 2).Surface == Surface.Road) return true;
            }
            return false;
        });
        return trees;
    }
}
