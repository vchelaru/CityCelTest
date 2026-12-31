namespace CityCelTest;

/// <summary>
/// Models with the same far model share its draws, in the solids and in the outlines: the signs of a street differ in their letters, which from 250 m on are a block each, so all words
/// of one length are the same there. The first of such batches draws the copies of all of them from Batch.FarFrom on (Batch.Afar). Closer by each draws its own, as ever.
/// Only for what stands still and is drawn as it is, as CasterKin.
/// </summary>
static class FarKin
{
    /// <summary>Finds the batches with the same far model, among new ones that nothing draws yet. Returns how many draw nothing from afar any more.</summary>
    public static int Join(IEnumerable<Batch> batches)
    {
        int spared = 0;
        foreach (var kin in batches.Where(Fits).GroupBy(b => (b.Far!.Look, b.FarFrom, b.Tinted, b.GlintStrength, b.Model.Ground, b.Model.Land)))
        {
            var all = kin.OrderBy(b => b.Model.Name, StringComparer.Ordinal).ToArray();
            if (all.Length < 2) continue;
            all[0].Afar = all;
            foreach (var b in all.AsSpan(1)) b.Afar = [];
            spared += all.Length - 1;
        }
        return spared;
    }

    internal static bool Fits(Batch b) =>
        b.Far is { Look: not 0 } && b.Farthest == null && b.Distant == null && b.Until == float.MaxValue && !b.Moves && !b.Trees && !b.Small && !b.AtNight && !b.Own && b.Full == 0 && !b.Joined && b.Sources.Length == 1
        && b.Model.Sections.Length == 0 && b.Model.Lower.Length == 0 && !b.Model.Car && b.Places.Length > 0 && !b.Sways;
}
