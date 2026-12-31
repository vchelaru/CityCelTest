using CityCelTest; using CityGen; using Xunit; using Xunit.Abstractions;
/// <summary>In work, not for main: counts the meters of road on a bank over 1 m high on both sides, by reason. Becomes the check of banks without a reason.</summary>
public class BanksTmp(ITestOutputHelper o)
{
    [Fact]
    public void Count()
    {
        var region = RegionTests.Region; var g = new LandGround(region); var L = region.Plan.Land!.Land;
        double all = 0, total = 0, one = 0;
        foreach (var f in region.Freeways)
        {
            var why = new SortedDictionary<string, int>(); int dam = 0, open = 0, high = 0; var runs = new List<string>(); double from = -1, worst = 0; int slope = 0;
            for (double s = 0; s < f.Line.Length; s++)
            {
                bool Dam(out string reason)
                {
                    reason = "";
                    if (f.Over!.Kind(s) != "") return false;
                    double z = f.Z(s), h = f.HalfAt(s) + Landscape.Verge, a = 1e9, b = -1e9;
                    foreach (int side in new[] { -1, 1 }) { var (x, y) = f.Line.At(s, side * (h + 4)); double d = z - g.Natural(x, y).Z; a = Math.Min(a, d); b = Math.Max(b, d); }
                    if (b > 1) slope++;
                    if (a <= 1) return false;
                    worst = Math.Max(worst, a);
                    for (double t = -60; t <= 60; t += 4) if (s + t > 0 && s + t < f.Line.Length && f.Over.Kind(s + t) == "bridge") { reason = "ramp"; return true; }
                    var (px, py) = f.Line.At(s);
                    if (region.Freeways.Any(k => k != f && k.Line.Distance(px, py, 30) < 30)) { reason = "road"; return true; }
                    for (double off = -30; off <= 30; off += 3) { var (x, y) = f.Line.At(s, off); if (L.Shaped(x, y).Bank < 0 || L.Shore(x, y) < 0) { reason = "water"; return true; } }
                    for (double t = -10; t <= 10; t += 2) if (f.Line.At(Math.Clamp(s + t, 0, f.Line.Length)) is var (x, y) && L.Ground(x, y, true) is var (gz, w) && w > gz) { reason = "ravine"; return true; }
                    return true;
                }
                bool d = Dam(out var r);
                if (d) { dam++; if (r != "") why[r] = why.GetValueOrDefault(r) + 1; else { open++; if (f.Z(s) - g.Natural(f.Line.At(s).X, f.Line.At(s).Y).Z > 2) high++; } }
                bool now = d && r == "";
                if (now && from < 0) from = s; if (!now && from >= 0) { if (s - from > 25) runs.Add($"{from:0}-{s:0}"); from = -1; }
            }
            total += f.Line.Length; all += open; one += dam;
            o.WriteLine($"B {f.Plan.Name} {f.Line.Length:0} m, bank on both sides {dam}, no reason {open} (over 2 m {high}), highest {worst:0.0}, a side over 1 m {slope} | {string.Join(", ", why.Select(w => w.Key + " " + w.Value))} | {string.Join(" ", runs.Take(14))}");
        }
        o.WriteLine($"B total {total:0} both {one} none {all}");
    }
}
