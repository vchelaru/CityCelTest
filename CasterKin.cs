namespace CityCelTest;

/// <summary>
/// Models that throw the same shadow share one draw in each shadow map: the signs of a street differ in their letters, which are decals that CasterVS leaves out, and vending
/// machines or flowers in their colors. The first of such batches draws the copies of all of them with its own model (Batch.Casters), so the picture stays and fewer triangles are sent.
/// Only for what stands still and is drawn as it is: nothing that moves, bends, folds or is lower than its model.
/// </summary>
static class CasterKin
{
    /// <summary>Finds the batches that throw the same shadows, among new ones that nothing draws yet. Returns how many draw nothing into the shadow maps any more.</summary>
    public static int Join(IEnumerable<Batch> batches)
    {
        int spared = 0;
        foreach (var kin in batches.Where(Fits).GroupBy(b => (b.Model.CasterShape, b.Far?.CasterShape, b.Farthest?.CasterShape, b.FarShadows, b.ShadowMaps)))
        {
            // the one whose model has the fewest triangles besides those that count
            var all = kin.OrderBy(b => b.Model.Triangles).ThenBy(b => b.Model.Name, StringComparer.Ordinal).ToArray();
            if (all.Length < 2) continue;
            all[0].Casters = all;
            foreach (var b in all.AsSpan(1)) b.Casters = [];
            spared += all.Length - 1;
        }
        return spared;
    }

    internal static bool Fits(Batch b) =>
        b.CastsShadow && !b.Moves && !b.Trees && !b.AtNight && b.Full == 0 && !b.Joined && b.Sources.Length == 1 && b.Model.Sections.Length == 0 && b.Model.Lower.Length == 0 && !b.Model.Car
        && b.Places.Length > 0 && !b.Sways && b.Places[0].Paint.X is > -.5f and < 500;
}
