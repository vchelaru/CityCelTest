namespace CityCelTest;

/// <summary>
/// Models with the same outlines share their draws of them: the signs of a street differ in their letters, which have no outlines, and vending machines in their colors, which lines
/// don't have. The first of such batches draws the outlines of the copies of all of them (Batch.Outlined), from a list of its own that Culling writes (Batch.LineStart). The solid
/// parts stay with each batch. Only for what stands still and is drawn as it is, as CasterKin.
/// </summary>
static class LineKin
{
    /// <summary>For comparing, with LINES=apart before any run or citycli: every batch draws its own outlines, as before.</summary>
    internal static bool Apart = Environment.GetEnvironmentVariable("LINES") == "apart";

    /// <summary>Finds the batches with the same outlines at every distance, among new ones that nothing draws yet, after FarKin. Returns how many draw no outlines any more.</summary>
    public static int Join(IEnumerable<Batch> batches)
    {
        if (Apart) return 0;
        var fit = batches.Where(Fits).ToHashSet();
        // those that FarKin has joined go together or not at all: the first of them draws the others' outlines from afar
        var whole = new HashSet<Batch>();
        foreach (var first in batches)
            if (first.Afar is { Length: > 0 } afar && afar.All(b => fit.Contains(b) && Key(b) == Key(first))) whole.UnionWith(afar);
        fit.RemoveWhere(b => b.Afar != null && !whole.Contains(b));
        int spared = 0;
        foreach (var kin in fit.GroupBy(Key))
        {
            var all = kin.OrderBy(b => b.Model.Name, StringComparer.Ordinal).ToArray();
            if (all.Length < 2) continue;
            all[0].Outlined = all;
            foreach (var b in all.AsSpan(1)) b.Outlined = [];
            spared += all.Length - 1;
        }
        return spared;
    }

    static (ulong, ulong, ulong, int) Key(Batch b) => (b.Model.LineShape, b.Far?.LineShape ?? 1, b.Farthest?.LineShape ?? 1, b.FarFrom);

    internal static bool Fits(Batch b) =>
        !b.Moves && !b.Trees && !b.Small && !b.Own && b.Full == 0 && !b.Joined && b.Sources.Length == 1 && b.Distant == null && b.Model.Sections.Length == 0 && b.Model.Lower.Length == 0 && !b.Model.Car
        && b.Places.Length > 0 && !b.Sways && b.Model.LineShape > 1 && (b.Far?.LineShape ?? 1) != 0 && (b.Farthest?.LineShape ?? 1) != 0;

    /// <summary>The copies that the lists of outlines need room for, besides those of the views and the shadow maps.</summary>
    internal static int Room(Batch[] batches)
    {
        int room = 0;
        foreach (var b in batches) if (b.Outlined is { Length: > 0 } kin) foreach (var k in kin) room += k.Places.Length;
        return room;
    }
}
