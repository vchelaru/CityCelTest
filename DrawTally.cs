namespace CityCelTest;

/// <summary>For --costs --list: the instanced draws of a frame by pass and model, so that one can see what a pass is made of. Not in a played game.</summary>
sealed class DrawTally
{
    readonly Dictionary<(string Pass, string Model), (int Draws, long Triangles, int Copies)> _all = new();
    int _frames;
    readonly Dictionary<string, int> _theirs = new();        // by pass: the draws that MonoGame made, after a change of state, see OwnDraws

    public void Add(string pass, string model, int triangles, int copies, bool theirs = false)
    {
        if (theirs) _theirs[pass] = _theirs.GetValueOrDefault(pass) + 1;
        var key = (pass, model);
        _all.TryGetValue(key, out var had);
        _all[key] = (had.Draws + 1, had.Triangles + (long)triangles * copies, had.Copies + copies);
    }

    public void Frame() => _frames++;
    /// <summary>Forgets the frame before: the one that is drawn now is asked for alone.</summary>
    public bool Alone { get; init; }

    /// <summary>What is drawn of one kind of thing in a frame: in the picture, its outlines, and in the shadow maps. The models as they are named in a layout.</summary>
    internal sealed record Of(string Kind, int Solid, int Lines, int Shadows, long Triangles, string[] Models)
    {
        public int Draws => Solid + Lines + Shadows;
    }

    /// <summary>The frame by kind, the one with the most draws first.</summary>
    public List<Of> Kinds() => _all.GroupBy(e => Kind(e.Key.Model)).Select(g =>
    {
        int Draws(Func<string, bool> pass) => g.Where(e => pass(e.Key.Pass)).Sum(e => e.Value.Draws);
        return new Of(g.Key, Draws(p => !p.Contains("lines") && !p.Contains("shadow")), Draws(p => p.Contains("lines")), Draws(p => p.Contains("shadow")), g.Sum(e => e.Value.Triangles), g.Select(e => Near(e.Key.Model)).Distinct().ToArray());
    }).OrderByDescending(k => k.Draws).ThenByDescending(k => k.Triangles).ToList();

    public void Clear()
    {
        _all.Clear();
        _theirs.Clear();
        _frames = 0;
    }

    /// <summary>For each pass its sum and its largest models, by draws and then triangles, for a frame on average. Then it is empty.</summary>
    public IEnumerable<string> Lines(int most = 12)
    {
        double f = Math.Max(_frames, 1);
        foreach (var pass in _all.GroupBy(e => e.Key.Pass).OrderBy(g => g.Key))
        {
            yield return FormattableString.Invariant($"  {pass.Key}: {pass.Sum(e => e.Value.Draws) / f:0.#} draws, {pass.Sum(e => e.Value.Triangles) / f / 1e6:0.000} M triangles, {pass.Count()} models{(OwnDraws.On ? FormattableString.Invariant($", {_theirs.GetValueOrDefault(pass.Key) / f:0.#} draws by MonoGame") : "")}");
            // kinds: a name up to its first digit or underscore that a number follows, so that office_120x16c and office_160x8c count together
            foreach (var kind in pass.GroupBy(e => Kind(e.Key.Model)).OrderByDescending(g => g.Sum(e => e.Value.Draws)).ThenByDescending(g => g.Sum(e => e.Value.Triangles)).Take(most))
                yield return FormattableString.Invariant($"    {kind.Key,-22} {kind.Sum(e => e.Value.Draws) / f,6:0.#} draws {kind.Sum(e => e.Value.Triangles) / f / 1e6,7:0.000} M {kind.Sum(e => e.Value.Copies) / f,7:0.#} copies {kind.Count(),3} models");
        }
        Clear();
    }

    /// <summary>The model that one for the distance stands for.</summary>
    static string Near(string model) => model.StartsWith("far_") ? model[4..] : model.StartsWith("farthest_") ? model[9..] : model;

    internal static string Kind(string model)
    {
        string name = Near(model);
        int end = 0;
        while (end < name.Length && !char.IsDigit(name[end])) end++;
        return name[..end].TrimEnd('_') is { Length: > 0 } kind ? kind : model;
    }
}
