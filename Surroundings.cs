using System.Collections.Concurrent;
using System.Diagnostics;
using CityGen;
using Effects;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>What there is of the world at one moment. It never changes: another one takes its place, between two frames.</summary>
sealed class Around(IReadOnlyList<(int Index, BuiltRegion Built, bool[] Complete)> regions, IReadOnlyList<(RegionPlan Plan, Rect Land)> all, Batch[] batches, Batch[] models, World world, MiniMapLand[] maps, SteamOutlet[] steam, IReadOnlySet<Layout> towns, FarTown[] farTowns, HillShade? hills)
{
    /// <summary>Of the closest region that lies on a land.</summary>
    public HillShade? Hills => hills;
    public Batch[] Batches => batches;
    /// <summary>Those of Batches that are copies of the shared models, with the shop fronts. The same array as before while none of them has changed: what is made of them alone can stay too.</summary>
    public Batch[] Models => models;
    /// <summary>The same one as before while it is made of the same areas.</summary>
    public World World => world;
    public MiniMapLand[] Maps => maps;
    public SteamOutlet[] Steam => steam;
    /// <summary>The hubs whose buildings are among the batches.</summary>
    public IReadOnlySet<Layout> Towns => towns;
    /// <summary>All towns of these regions, as boxes.</summary>
    public FarTown[] FarTowns => farTowns;
    /// <summary>Those that at least the copies are drawn of.</summary>
    public IReadOnlyList<(int Index, BuiltRegion Built, bool[] Complete)> Regions => regions;

    /// <summary>Whether every area that is no farther from a place is complete.</summary>
    public bool Has(Flat at, float far)
    {
        for (int i = 0; i < all.Count; i++)
        {
            if (Surroundings.Distance(all[i].Land, at) > far) continue;
            bool[]? complete = null;
            BuiltRegion? built = null;
            foreach (var r in regions) if (r.Index == i) (built, complete) = (r.Built, r.Complete);
            if (built == null) return false;
            for (int k = 0; k < complete!.Length; k++) if (!complete[k] && Surroundings.Distance(Surroundings.Land(built, k, all[i].Land), at) <= far) return false;
        }
        return true;
    }
}

/// <summary>
/// Keeps what is around the car, out of a world of any size. Areas nearby are complete, those farther away have only the copies of the
/// shared models, and the rest isn't there. Another thread prepares, in small steps, and the main thread hands a little to the graphics
/// card in each frame. In a browser there is only one thread, and it does some of the steps in each frame.
/// </summary>
sealed class Surroundings(IWorldSource source, Palette palette, bool lights, GraphicsDevice? device, CarPhysics.Movables? things, Action<Around> show, Action? between = null) : IDisposable
{
    /// <summary>m from the car or the camera. Near: complete, with ground. Far: only copies. An area goes again when it is Keep farther away.</summary>
    public const float Near = 1800, Far = 4000, Keep = 300;
    /// <summary>The physics waits when anything this close isn't complete. The traffic lives up to 900 m away.</summary>
    public const float Solid = 1100;
    const float Hurry = 120;                                         // m before that, one thread gives it more time in each frame
    internal const float Tile = 1250;
    const float Moved = 50;                                          // m, before it looks again what is needed
    const float Jump = 200;                                          // m from one frame to the next: more than the fastest camera flies

    sealed class Area { public (string, Batch)[]? Copies; public (string, Batch)[] Trees = []; public Batch[]? Own; public WorldArea? World; public SteamOutlet[] Steam = [];
        /// <summary>Its trees from far away, see LandWoods. Thin: only those that are drawn beyond LandWoods.Thin.</summary>
        public Batch[]? Woods; public bool Thin; }
    sealed class Part(Task<BuiltRegion> task, SceneRegion scene)
    {
        public readonly Task<BuiltRegion> Task = task;               // so that the source keeps it too
        public readonly SceneRegion Scene = scene;
        public readonly Area[] Areas = Enumerable.Range(0, scene.Count).Select(_ => new Area()).ToArray();
        public MiniMapLand? Map;
    }

    // ---- only for who prepares
    readonly SortedDictionary<int, Part> _parts = new();
    PieceModels? _models;
    /// <summary>The batches of the models with all their copies, and of the shop fronts, and what they were made of: the copies and trees of each area, the fronts, and the point they count from.</summary>
    (List<Array> Of, List<Fronts.Joined> Fronts, Flat From, Batch[] Made)? _joined;
    /// <summary>The world of the areas that have their ground, and those areas. Putting it together sorts every area into its squares again, 1.9 MB each time.</summary>
    (WorldArea[] Of, World Made)? _world;
    // ---- from there to the main thread, in this order
    readonly ConcurrentQueue<Action<GraphicsDevice>> _work = new();
    // ---- only for the main thread
    Task? _thread;
    bool _others;
    IEnumerator<bool>? _steps;                                       // instead of a thread
    (Flat3 Car, Flat3 Eye)? _done;                                   // what it prepared last, or does now
    (Flat3 Car, Flat3 Eye)? _last;                                   // where they were the last time
    int _jumps, _landed;                                             // how often the car or the camera jumped, and up to which of these everything is there
    public Around? Now { get; private set; }
    /// <summary>Where the ground around the first place is kept for the next start, see LandKept. Null: nowhere.</summary>
    public string? KeptIn { get; init; }
    /// <summary>The ground around every later place is kept there too: hidden pictures jump to hundreds of places, run after run.</summary>
    public bool KeepsAll { get; init; }
    /// <summary>The most pieces of work for the graphics card that waited at once. Each keeps up to 1 MB in memory, and often the whole model.</summary>
    internal int Waited { get; set; }
    /// <summary>Everything around the car is there since it last jumped.</summary>
    internal bool AllThere => _landed == _jumps;
    int _jobs, _finished;                                            // of the first load. A model counts 1, and an area, which takes longer, 20
    /// <summary>How much of the first load is made, 0 to 1.</summary>
    public float Made => _jobs == 0 ? 0 : (float)_finished / _jobs;

    internal static float Distance(in Rect r, Flat p) => MathF.Sqrt((float)(Math.Pow(Math.Max(Math.Max(r.X0 - p.X, p.X - r.X1), 0), 2) + Math.Pow(Math.Max(Math.Max(r.Y0 - p.Y, p.Y - r.Y1), 0), 2)));
    /// <summary>area: a hub, or after them the land between, which takes up the whole region.</summary>
    internal static Rect Land(BuiltRegion built, int area, Rect all) => area < built.Region.Hubs.Count ? built.Region.Hubs[area].Bounds : area > built.Region.Hubs.Count ? built.Tiles!.At(area - built.Region.Hubs.Count - 1) : all;
    /// <summary>Up to where an area is complete. The squares of a land end sooner: beyond them the whole land is there roughly.</summary>
    static float Complete(BuiltRegion built, int area) => area > built.Region.Hubs.Count ? Tile : Near;

    /// <summary>How much farther a camera high up can see complete areas, in m: as from a height of 100 m. The memory of a browser ends at 2 GB, and from 800 m up it was full.</summary>
    const float HigherInBrowser = 480;

    /// <summary>From the car or the camera. A camera high up sees farther.</summary>
    static float Distance(Rect r, (Flat3 Car, Flat3 Eye) at) => Math.Min(Distance(r, new Flat(at.Car.X, at.Car.Y)), Distance(r, new Flat(at.Eye.X, at.Eye.Y)) - Math.Min(6 * Math.Max(at.Eye.Z - 20, 0), Beside.Alone ? HigherInBrowser : float.MaxValue));

    // ------------------------------------------------------------ preparing, on any thread. Every step is short; true: it waits for the source
    /// <summary>moving: where things still move, which need their ground. jumps: how many there were before it began. jumped: nothing is there yet since the last of them, and the game waits for it.</summary>
    IEnumerable<bool> Prepare((Flat3 Car, Flat3 Eye) at, Flat[] moving, int jumps, bool jumped)
    {
        bool first = _parts.Count == 0;
        // what a car stands on first, so that a jump waits for no more than that
        if (!first) foreach (bool wait in Fill(at, Solid, Solid, moving, jumped)) yield return wait;
        foreach (bool wait in Fill(at, Near, Far, moving, first)) yield return wait;
        _work.Enqueue(_ => _landed = jumps);
    }

    /// <summary>Does all of it, each part on a thread of its own.</summary>
    static void AtOnce(IEnumerable<IEnumerable<object?>> work) => Task.WhenAll(work.Select(w => Task.Run(() => Beside.Told("Area", () => { foreach (var _ in w) { } return true; })))).GetAwaiter().GetResult();

    // Of a part, in short steps. Those of different areas can go on at the same time
    static IEnumerable<object?> Copies(Part part, int i)
    {
        var copies = new List<(string, Batch)>();
        Beside.Doing = "Copies";
        foreach (var step in part.Scene.Copies(i))
        {
            if (step is { } c) copies.Add(c);
            yield return null;
        }
        part.Areas[i].Copies = copies.ToArray();
    }

    static IEnumerable<object?> Own(Part part, int i, bool atOnce)
    {
        var area = part.Areas[i];
        var own = new List<Batch>();
        Beside.Doing = "Ground";
        foreach (var b in part.Scene.Own(i, atOnce))
        {
            if (b != null) own.Add(b);
            yield return null;
        }
        Beside.Doing = "WorldArea";
        foreach (var step in WorldArea.Steps(part.Task.Result, i))
        {
            area.World = step;
            yield return null;
        }
        Beside.Doing = "Trees";
        var trees = new List<(string, Batch)>();
        foreach (var step in part.Scene.Trees(i))
        {
            if (step is { } t) trees.Add(t);
            yield return null;
        }
        area.Trees = trees.ToArray();
        area.Steam = part.Scene.Steam(i);
        area.Own = own.ToArray();
        yield return null;
    }

    static IEnumerable<object?> Woods(Part part, int i, bool thin)
    {
        Beside.Doing = "Woods";
        var woods = new List<Batch>();
        foreach (var step in part.Scene.Woods(i, thin))
        {
            if (step is var (_, w)) woods.Add(w);
            yield return null;
        }
        (part.Areas[i].Woods, part.Areas[i].Thin) = (woods.ToArray(), thin);
    }

    static IEnumerable<object?> Map(Part part)
    {
        if (part.Map != null) yield break;
        Beside.Doing = "Map";
        foreach (var step in MiniMapLand.Steps(part.Task.Result.Region))
        {
            part.Map = step;
            yield return null;
        }
    }

    IEnumerable<object?> Counted(IEnumerable<object?> job, int counts)
    {
        foreach (var _ in job) yield return null;
        Interlocked.Add(ref _finished, counts);
    }

    /// <summary>atOnce: the game waits for it, so all processors make it.</summary>
    IEnumerable<bool> Fill((Flat3 Car, Flat3 Eye) at, float near, float far, Flat[] moving, bool atOnce)
    {
        ToGraphics? graphics = device == null ? null : _work.Enqueue;
        _models ??= new PieceModels(graphics, palette);
        bool changed = false, first = atOnce && _parts.Count == 0;
        var gone = new List<Batch>();
        Beside.Doing = "Regions";
        var all = source.Regions.Select((r, i) => (Index: i, r.Land, Far: Distance(r.Land, at))).OrderBy(r => r.Far).ToArray();
        int closest = all[0].Index;                                  // always there, for the maps
        var wanted = all.Where(r => r.Far <= far || r.Index == closest).ToArray();
        // all at once: they are built beside each other
        var asked = wanted.Where(r => !_parts.ContainsKey(r.Index)).ToDictionary(r => r.Index, r => source.Ask(r.Index));
        foreach (var (index, land, _) in wanted)
        {
            if (!_parts.TryGetValue(index, out var part))
            {
                var task = asked[index];
                while (!task.IsCompleted)
                {
                    Beside.Step();
                    yield return true;
                }
                var built = task.GetAwaiter().GetResult();
                CityFiles.CheckModels(built.Region);
                yield return false;
                _parts[index] = part = new Part(task, new SceneRegion(built, palette, _models, graphics, lights));
                if (first && KeptIn != null && built.Tiles != null && !Beside.Alone) part.Scene.Kept = new(KeptIn, built.Region, palette);
                changed = true;
                yield return false;
            }
            var missing = part.Areas.Select((area, i) => (Index: i, Area: area, Far: Distance(Land(part.Task.Result, i, land), at)));
            var copies = missing.Where(m => m.Far <= far && m.Area.Copies == null).Select(m => (m.Index, m.Far, Copies(part, m.Index))).ToArray();
            var own = missing.Where(m => m.Far <= Math.Min(near, Complete(part.Task.Result, m.Index)) && m.Area.Own == null).Select(m => (m.Index, m.Far, Own(part, m.Index, atOnce))).ToArray();
            // the squares of the land without ground of their own, and those that give it up below
            var woods = missing.Where(m => far == Far && m.Index > part.Task.Result.Region.Hubs.Count && m.Far > Complete(part.Task.Result, m.Index) && m.Far <= LandWoods.Reach && (m.Area.Woods == null || m.Area.Thin && m.Far < LandWoods.Thin))
                .OrderBy(m => m.Far).Select(m => (m.Index, Woods(part, m.Index, m.Far > LandWoods.Thin + Keep))).ToArray();
            changed |= copies.Length + own.Length + woods.Length > 0;
            if (atOnce)
            {
                // nobody drives yet, so all processors can work on it
                IEnumerable<object?>[] models = copies.SelectMany(c => part.Scene.Pieces(c.Index)).Concat(part.Scene.TreeModels).Distinct().Select(p => Counted(_models.Load(p), 1)).ToArray(),
                    rest = copies.Concat(own).Select(w => w.Item3).Append(Map(part)).Append(_models.Fronts()).Select(j => Counted(j, 20)).Concat(woods.Select(w => Counted(w.Item2, 2))).ToArray();
                _jobs += models.Length + 20 * (rest.Length - woods.Length) + 2 * woods.Length;
                foreach (var jobs in new[] { models, rest })
                    if (!Beside.Alone) AtOnce(jobs);
                    else foreach (var _ in jobs.SelectMany(j => j)) yield return false;
                part.Scene.Kept?.Clean();
                if (!KeepsAll) part.Scene.Kept = null;
                yield return false;
            }
            else foreach (var step in copies.Concat(own).OrderBy(w => w.Far).ThenBy(w => w.Index).SelectMany(w => w.Item3).Concat(own.Length > 0 ? Map(part) : []).Concat(woods.SelectMany(w => w.Item2))) yield return false;
        }
        if (far == Far)
            foreach (var (index, part) in _parts.ToArray())
            {
                var land = source.Regions[index].Land;
                for (int i = 0; i < part.Areas.Length; i++)
                {
                    var area = part.Areas[i];
                    var ground = Land(part.Task.Result, i, land);
                    float distance = Distance(ground, at);
                    if (Array.Exists(moving, p => Distance(ground, p) < Keep)) continue;
                    if (distance > Complete(part.Task.Result, i) + Keep && area.Own != null)
                    {
                        gone.AddRange(area.Own);
                        (area.Own, area.World, area.Steam, area.Trees, changed) = (null, null, [], [], true);
                    }
                    if (distance > LandWoods.Reach + Keep && area.Woods != null) (area.Woods, changed) = (null, true);
                    if (distance > Far + Keep && area.Copies != null) (area.Copies, changed) = (null, true);
                }
                if (Array.TrueForAll(part.Areas, a => a.Own == null)) part.Map = null;
                if (index != closest && Array.TrueForAll(part.Areas, a => a.Copies == null)) changed |= _parts.Remove(index);
            }
        if (!changed) yield break;

        Beside.Doing = "Batches";
        var from = CarPhysics.Car.Near(new(at.Car.X, at.Car.Y));
        var batches = new List<Batch>();
        // Most of the time another square of the land came or went, and no copy of any model: then their batches stay, as those of the ground do.
        // Putting them together again copied every copy around the car, 4.5 MB each 50 m of a drive, and the collection that follows stops the frame
        var of = new List<Array>();
        foreach (var a in _parts.Values.SelectMany(p => p.Areas))
        {
            if (a.Copies is { Length: > 0 } copies) of.Add(copies);
            if (a.Trees.Length > 0) of.Add(a.Trees);
        }
        var fronts = new List<Fronts.Joined>();
        foreach (var step in _models.Fronts())
        {
            fronts.AddRange(step ?? []);
            yield return false;
        }
        if (_joined is var (same, sameFronts, sameFrom, made) && sameFrom == from && same.SequenceEqual(of) && sameFronts.SequenceEqual(fronts)) batches.AddRange(made);
        else
        {
            foreach (var model in _parts.Values.SelectMany(p => p.Areas).SelectMany(a => (a.Copies ?? []).Concat(a.Trees)).GroupBy(c => c.Item1, c => c.Item2))
            {
                batches.Add(new Batch(model.ToArray(), from));
                yield return false;
            }
            foreach (var f in fronts)
                if (batches.Where(b => Array.IndexOf(f.Pieces, b.Model.Name) >= 0).ToArray() is { Length: > 0 } own)
                    batches.Add(new Batch(f.Model, own, Array.ConvertAll(own, b => f.Of[Array.IndexOf(f.Pieces, b.Model.Name)])) { Far = f.Far });
            Beside.Doing = "Kin";
            CasterKin.Join(batches);                       // before those that are drawn already
            FarKin.Join(batches);
            LineKin.Join(batches);
            _joined = (of, fronts, from, batches.ToArray());
        }
        var shared = _joined.Value.Made;
        yield return false;
        var areas = _parts.Values.SelectMany(p => p.Areas).Where(a => a.Own != null).ToArray();
        batches.AddRange(areas.SelectMany(a => a.Own!));
        batches.AddRange(_parts.Values.SelectMany(p => p.Areas).Where(a => a.Woods != null).SelectMany(a => a.Woods!));
        var going = areas.Where(a => a.Woods != null).SelectMany(a => a.Woods!).ToHashSet();
        foreach (var part in _parts.Values)
            if (part.Scene.Whole is { } whole && batches.IndexOf(whole) is >= 0 and var at0)
                batches[at0] = new Batch(whole.Model, whole.Places, false) { From = whole.From, Sights = whole.Sights, Hidden = Array.ConvertAll(part.Areas[(part.Task.Result.Region.Hubs.Count + 1)..], a => a.Own != null) };
        yield return false;
        Beside.Doing = "Around";
        var solid = Array.ConvertAll(areas, a => a.World!);
        if (_world is not var (sameAreas, world) || !sameAreas.AsSpan().SequenceEqual(solid)) _world = (solid, world = new World(solid));
        var next = new Around(_parts.Select(p => (p.Key, p.Value.Task.Result, Array.ConvertAll(p.Value.Areas, a => a.Own != null))).ToArray(), source.Regions, batches.ToArray(), shared,
            world, _parts.Values.Select(p => p.Map).OfType<MiniMapLand>().ToArray(), areas.SelectMany(a => a.Steam).ToArray(),
            _parts.Values.SelectMany(p => p.Task.Result.Region.Hubs.Where((_, i) => p.Areas[i].Copies != null)).ToHashSet(), _parts.Values.SelectMany(p => p.Scene.Towns).ToArray(),
            wanted.Select(r => _parts[r.Index].Scene.Hills).FirstOrDefault(h => h != null));
        yield return false;
        _work.Enqueue(_ =>
        {
            foreach (var b in batches) if (b.Full > 0) b.Going = going.Contains(b);
            if (_landed != _jumps) LeaveOutGoing(batches);
            var before = Now?.Batches ?? [];
            Beside.Doing = "Show";
            show(Now = next);
            foreach (var b in before) if (b.Fixed != null && !next.Batches.Contains(b)) b.Fixed.Dispose();
        });
        foreach (var b in gone) _work.Enqueue(_ => b.Model.Dispose());
    }

    // ------------------------------------------------------------ the main thread
    void Card(Action<GraphicsDevice> work)
    {
        long began = Stopwatch.GetTimestamp();
        Beside.Doing = "card";
        work(device!);
        Beside.Took(Beside.Doing, began);
    }

    static bool Next(IEnumerator<bool> steps)
    {
        long began = Stopwatch.GetTimestamp();
        bool more = steps.MoveNext();
        Beside.Took(Beside.Doing, began);
        return more;
    }

    /// <summary>Goes on for so many milliseconds, or one step. True: everything around these places is there.</summary>
    bool Go((Flat3 Car, Flat3 Eye) at, double ms, float slack)
    {
        foreach (var (plan, _) in source.Regions) if (plan.Land is { } on) at.Eye.Z -= (float)Math.Max(on.Land.Height(at.Eye.X, at.Eye.Y), 0);
        long start = Stopwatch.GetTimestamp();
        bool told = false;
        bool Time()
        {
            double took = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (took >= 1000 * Beside.Long) Beside.Waits("the ground around the car", start, ref told);          // Need gives it all the time there is
            return took < ms;
        }
        Waited = Math.Max(Waited, _work.Count);
        while (_work.TryDequeue(out var work))
        {
            Card(work);
            if (!Time()) return false;
        }
        if (_steps != null)
        {
            // in turns with the other work: the roads of the traffic were never made while there was ground to make, and then the game stood still for all of them
            while (true)
            {
                _others = !_others;
                if (_others && Beside.Step() && !Time()) return false;
                if (!Next(_steps)) break;
                // before the next step: a jump waits for all of them, and what they made for the card would fill the memory of the browser
                while (_work.TryDequeue(out var made))
                {
                    Card(made);
                    if (!Time()) return false;
                }
                if (!Time()) return false;
            }
            _steps = null;
            return false;
        }
        // The roads of the traffic and whatever else stands in the line, while there is time. Need has all the time there is and waits for the ground only:
        // it gives each of them one turn. A piece of that work that can't end in this frame would keep it here for ever, and in a browser the page with it.
        for (int turns = ms == double.MaxValue ? Beside.Waiting : int.MaxValue; turns > 0 && Beside.Step(); turns--) if (!Time()) return false;
        if (_thread != null)
        {
            if (!_thread.IsCompleted) return false;
            var done = _thread;
            _thread = null;
            if (done.IsFaulted) _done = null;                        // it is tried again
            done.GetAwaiter().GetResult();
            return false;
        }
        if (_done is var (car, eye) && Flat3.Distance(car, at.Car) <= slack && Flat3.Distance(eye, at.Eye) <= slack) return true;
        _done = at;
        var moving = things?.AwakeAt() ?? [];
        var prepare = Prepare(at, moving, _jumps, _landed != _jumps);
        if (Beside.Alone) _steps = prepare.GetEnumerator();
        else _thread = Task.Run(() => Beside.Told("Surroundings", () => { foreach (bool wait in prepare) { if (wait) Thread.Sleep(1); between?.Invoke(); } return true; }));
        return false;
    }

    /// <summary>Nobody saw the far trees of where a jump leads, so they don't fade there.</summary>
    void Look((Flat3 Car, Flat3 Eye) at)
    {
        if (_last is not var (car, eye) || Flat3.Distance(car, at.Car) > Jump || Flat3.Distance(eye, at.Eye) > Jump)
        {
            _jumps++;
            LeaveOutGoing(Now?.Batches ?? []);
        }
        _last = at;
    }

    static void LeaveOutGoing(IReadOnlyList<Batch> batches)
    {
        foreach (var b in batches) if (b.Going) b.Left = 0;
    }

    /// <summary>Once in every frame.</summary>
    public void Follow(Flat3 car, Flat3 eye)
    {
        Look((car, eye));
        // one thread draws and makes the ground: with 2 ms it wasn't there when the car came close, and the game stood still for the rest of it, up to 2 s
        Go((car, eye), !Beside.Alone ? 2 : Now?.Has(new(car.X, car.Y), Solid + Hurry) == true ? 8 : 20, Moved);
    }

    /// <summary>Returns when what the physics at a place needs is there, which it nearly always is already. all: when everything is.</summary>
    public void Need(Flat3 car, Flat3 eye, bool all)
    {
        Look((car, eye));
        while (all || Now?.Has(new(car.X, car.Y), Solid) != true)
            if (Go((car, eye), double.MaxValue, 0)) return;
            else _thread?.Wait(1);
    }

    /// <summary>The same as Need, one short turn in each frame. True: it is there.</summary>
    public bool Comes(Flat3 at)
    {
        Look((at, at));
        return Now?.Has(new(at.X, at.Y), Solid) == true || Go((at, at), 4, 0);
    }

    /// <summary>The same as Need for everything, in turns of so many milliseconds. After each, how much is made.</summary>
    public IEnumerable<float> Load(Flat3 at, double ms)
    {
        Look((at, at));
        while (!Go((at, at), ms, 0)) yield return Made;
    }

    /// <summary>Until it goes on, no other thread works for it.</summary>
    public void Rest()
    {
        try { _thread?.Wait(); }
        catch (AggregateException) { }                               // the next step throws it
    }

    public void Dispose()
    {
        Rest();
        while (_work.TryDequeue(out var work)) work(device!);        // so that all there is can be disposed
        foreach (var b in _parts.Values.SelectMany(p => p.Areas).SelectMany(a => a.Own ?? [])) b.Model.Dispose();
        foreach (var b in _parts.Values.SelectMany(p => p.Areas).SelectMany(a => a.Woods ?? [])) b.Fixed?.Dispose();
        _models?.Dispose();
    }
}
