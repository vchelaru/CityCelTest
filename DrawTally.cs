namespace CityCelTest;

/// <summary>For --costs --list: the instanced draws of a frame by pass and model, so that one can see what a pass is made of. Not in a played game.</summary>
sealed class DrawTally
{
    readonly Dictionary<(string Pass, string Model, string Kinds), (int Draws, long Triangles, int Copies)> _all = new();
    readonly Dictionary<string, (int Draws, long Triangles, bool Shadow)> _other = new();       // draws of no model: the sky, clouds, effects
    readonly Dictionary<string, int> _seen = new();          // by kind: its copies in view
    string _kinds = "";
    int _frames;
    readonly Dictionary<string, int> _theirs = new();        // by pass: the draws that MonoGame made, after a change of state, see OwnDraws

    public void Add(string pass, string model, int triangles, int copies, bool theirs = false)
    {
        if (theirs) _theirs[pass] = _theirs.GetValueOrDefault(pass) + 1;
        var key = (pass, model, _kinds);
        _all.TryGetValue(key, out var had);
        _all[key] = (had.Draws + 1, had.Triangles + (long)triangles * copies, had.Copies + copies);
    }

    /// <summary>Before the draws of a batch. kin: the batches whose copies go into the same draws, see FarKin, LineKin and CasterKin, or else its own sources, as the shop fronts are.
    /// A draw counts for the kinds of them that are in view, and when those are several, for none of them alone.</summary>
    public void By(Batch b, Batch[]? kin)
    {
        var all = kin is { Length: > 1 } ? kin : b.Sources;
        if (all.Length < 2) { _kinds = ""; return; }
        var seen = Array.FindAll(all, s => s.Found.Start < s.Found.End);
        Share((seen.Length > 0 ? seen : all).Select(s => Kind(s.Model.Name)));
    }

    /// <summary>The kinds whose copies the next draws hold.</summary>
    internal void Share(IEnumerable<string> kinds) => _kinds = string.Join(Between, kinds.Distinct().Order(StringComparer.Ordinal));
    const string Between = ", ";

    /// <summary>So many copies of a model are in view.</summary>
    public void Saw(string model, int copies)
    {
        if (copies > 0) _seen[Kind(model)] = _seen.GetValueOrDefault(Kind(model)) + copies;
    }

    /// <summary>Draws that belong to no model.</summary>
    public void Other(string what, int draws, int triangles, bool shadow)
    {
        if (draws == 0) return;
        _other.TryGetValue(what, out var had);
        _other[what] = (had.Draws + draws, had.Triangles + triangles, shadow);
    }

    public void Frame() => _frames++;
    /// <summary>Forgets the frame before: the one that is drawn now is asked for alone.</summary>
    public bool Alone { get; init; }

    /// <summary>What is drawn of one kind of thing in a frame: in the picture, its outlines, and in the shadow maps. The models as they are named in a layout.
    /// InView: its copies in view, whoever draws them. Shared: the kinds whose copies its draws hold together, so that none of them saves the draw by going: then Kind is all of them.</summary>
    internal sealed record Of(string Kind, int Solid, int Lines, int Shadows, long Triangles, string[] Models, int InView = 0, (string Kind, int InView)[]? Shared = null)
    {
        public int Draws => Solid + Lines + Shadows;
    }

    /// <summary>The frame by kind, the one with the most draws first. Draws that hold the copies of several kinds are rows of their own, one for each such group of kinds.</summary>
    public List<Of> Kinds() => _all.GroupBy(e => e.Key.Kinds != "" ? e.Key.Kinds : Kind(e.Key.Model)).Select(g =>
    {
        int Draws(Func<string, bool> pass) => g.Where(e => pass(e.Key.Pass)).Sum(e => e.Value.Draws);
        var shared = g.Key.Contains(Between) ? g.Key.Split(Between).Select(k => (k, _seen.GetValueOrDefault(k))).ToArray() : null;
        return new Of(g.Key, Draws(p => !p.Contains("lines") && !p.Contains("shadow")), Draws(p => p.Contains("lines")), Draws(p => p.Contains("shadow")), g.Sum(e => e.Value.Triangles), g.Select(e => Near(e.Key.Model)).Distinct().ToArray(),
            shared == null ? _seen.GetValueOrDefault(g.Key) : 0, shared);
    }).OrderByDescending(k => k.Draws).ThenByDescending(k => k.Triangles).ToList();

    /// <summary>The draws of the frame that belong to no model, by what they are, the most first.</summary>
    public List<Of> Others() => _other.Select(o => new Of(o.Key, o.Value.Shadow ? 0 : o.Value.Draws, 0, o.Value.Shadow ? o.Value.Draws : 0, o.Value.Triangles, [])).OrderByDescending(k => k.Draws).ThenBy(k => k.Kind, StringComparer.Ordinal).ToList();

    public void Clear()
    {
        _all.Clear();
        _theirs.Clear();
        _other.Clear();
        _seen.Clear();
        _frames = 0;
    }

    /// <summary>For each pass its sum and its largest models, by draws and then triangles, for a frame on average. Then it is empty.</summary>
    public IEnumerable<string> Lines(int most = 12)
    {
        double f = Math.Max(_frames, 1);
        foreach (var pass in _all.GroupBy(e => e.Key.Pass).OrderBy(g => g.Key))
        {
            yield return FormattableString.Invariant($"  {pass.Key}: {pass.Sum(e => e.Value.Draws) / f:0.#} draws, {pass.Sum(e => e.Value.Triangles) / f / 1e6:0.000} M triangles, {pass.Select(e => e.Key.Model).Distinct().Count()} models{(OwnDraws.On ? FormattableString.Invariant($", {_theirs.GetValueOrDefault(pass.Key) / f:0.#} draws by MonoGame") : "")}");
            // kinds: a name up to its first digit or underscore that a number follows, so that office_120x16c and office_160x8c count together
            foreach (var kind in pass.GroupBy(e => Kind(e.Key.Model)).OrderByDescending(g => g.Sum(e => e.Value.Draws)).ThenByDescending(g => g.Sum(e => e.Value.Triangles)).Take(most))
                yield return FormattableString.Invariant($"    {kind.Key,-22} {kind.Sum(e => e.Value.Draws) / f,6:0.#} draws {kind.Sum(e => e.Value.Triangles) / f / 1e6,7:0.000} M {kind.Sum(e => e.Value.Copies) / f,7:0.#} copies {kind.Select(e => e.Key.Model).Distinct().Count(),3} models");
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
