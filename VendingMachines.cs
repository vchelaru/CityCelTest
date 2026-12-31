using CarPhysics;
using Microsoft.Xna.Framework;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace CityCelTest;

/// <summary>
/// The vending machines that were hit, and their cans. A machine is drawn as those that stand in the towns until its first dent. From then on it is a copy of one of the models of
/// Things.Wrecks, painted in its color. When too many are dented, the one that is farthest from the car becomes whole again. The cans are things as all others, and so roll,
/// get pushed and blow away: when all are out, the one that is farthest from the car goes, and each one goes that lies more than 100 m from it.
/// </summary>
sealed class VendingMachines
{
    public const int Most = 64;
    const float Farthest = 100;                                         // m
    const float Harmless = 1;                                           // m/s that a hit may take or give without a trace
    static readonly float[] From = [.5f, 6, 15];                        // of each look: what all hits together were harder than that, in m/s
    const float Emptied = 14;                                           // m/s: one hit so hard throws out all that it has
    const float Spits = 6;                                              // of the cans that are due, the share per second that comes out

    sealed class One(int body, int place, float cans)
    {
        public readonly int Body = body, Place = place;                 // its numbers in Movables and in the batches
        public float Hurt, Left = cans, Due;                            // cans: still in it, and of them on their way out
        public int Look;                                                // 0: whole
        public bool Behind;                                             // what hit it stands before its front
    }

    readonly Movables _things;
    readonly Batch[] _batches;
    readonly int _firstCan;
    readonly bool[] _out;                                               // of the cans
    readonly Dictionary<int, One> _machines = [];
    readonly Stack<int> _free = new(Enumerable.Range(0, Most));
    readonly List<(int Body, Flat3 Change)> _hits = new(64);
    readonly HashSet<int> _dark = [];
    int _luck;

    /// <summary>Told what the physics got for every can that comes out or goes, for the recording.</summary>
    public Action<Movables.Thrown>? Thrown;
    /// <summary>Told when the pane of a machine breaks.</summary>
    public Action<int>? Shattered;
    /// <summary>Told the place of one that has left it: its light doesn't shine there any more.</summary>
    public Action<double, double>? Dark;
    /// <summary>How many cans are in a machine.</summary>
    public Func<float> Cans = () => 24;

    public VendingMachines(Movables things, Scene scene)
    {
        (_things, _batches) = (things, scene.Machines);
        int[] cans = Enumerable.Range(0, things.Count).Where(i => things.Begins(i).Kind == Things.Can).ToArray();
        (_firstCan, _out) = (cans.FirstOrDefault(), new bool[cans.Length]);
        things.Broken = (body, change) => _hits.Add((body, change));
    }

    /// <summary>How it looks: 0 for whole, and then as in Things.Wrecks from 1 on.</summary>
    public int Look(int body) => _machines.TryGetValue(body, out var m) ? m.Look : 0;
    public int CansOut => _out.Count(o => o);

    void Hit(int body, Flat3 change)
    {
        float speed = change.Length();
        if (speed <= Harmless) return;
        if (!_machines.TryGetValue(body, out var m))
        {
            if (_free.Count == 0 && !MakeRoom(body)) return;
            _machines[body] = m = new(body, _free.Pop(), Cans());
        }
        m.Hurt += speed - Harmless;
        m.Behind = Flat3.Dot(change, Flat3.Transform(-Flat3.UnitY, _things.Place(body, _things.Origin).Turn)) < -.3f * speed;
        int look = m.Look;
        while (look < From.Length && m.Hurt >= From[look]) look++;
        float cans = look == From.Length ? m.Left : Math.Min(MathF.Ceiling(Cans() * speed / Emptied), m.Left);
        (m.Left, m.Due) = (m.Left - cans, m.Due + cans);
        if (look == m.Look) return;
        if (m.Look < 2 && look >= 2) Shattered?.Invoke(body);
        Leave(m);
        m.Look = look;
        _things.Again(body);
    }

    bool MakeRoom(int body)
    {
        var far = _machines.Values.MaxBy(m => _things.FromCar(m.Body))!;
        if (_things.FromCar(far.Body) < _things.FromCar(body)) return false;
        Forget(far);
        return true;
    }

    /// <summary>It is drawn as the whole ones, or somewhere else.</summary>
    void Leave(One m)
    {
        if (m.Look > 0) _batches[m.Look - 1].Move(m.Place, SceneRegion.Below(new(Vector4.Zero)), _batches[m.Look - 1].From);
    }

    void Forget(One m)
    {
        Leave(m);
        _machines.Remove(m.Body);
        _free.Push(m.Place);
        _things.Again(m.Body);
    }

    float Luck() => MathF.Abs(MathF.Sin(++_luck * 12.9898f) * 43758.547f % 1);

    /// <summary>One can flies out of its front, or beside that when the front lies on the ground or against what hit it.</summary>
    void Spit(One m)
    {
        var (at, turn) = _things.Place(m.Body, _things.Origin);
        Flat3 front = Flat3.Transform(-Flat3.UnitY, turn), right = Flat3.Transform(Flat3.UnitX, turn);
        Flat3 from, way;
        if (m.Behind || front.Z < -.4f)
        {
            float side = MathF.Abs(right.Z) > .4f ? MathF.Sign(right.Z) : Luck() < .5f ? -1 : 1;
            (from, way) = (new(side * .62f, .1f + .4f * Luck(), .3f + 1.2f * Luck()), right * side);
        }
        else (from, way) = (new(.7f * Luck() - .35f, -.1f, .3f + 1.1f * Luck()), front);
        var place = at + Flat3.Transform(from, turn);

        int n = Array.IndexOf(_out, false);
        if (n < 0)
        {
            n = 0;
            for (int i = 1; i < _out.Length; i++) if (_things.FromCar(_firstCan + i) > _things.FromCar(_firstCan + n)) n = i;
            if (_things.FromCar(_things.Origin, place) > _things.FromCar(_firstCan + n)) return;
        }
        var (velocity, spin) = _things.Motion(m.Body);
        var arm = place - at - Flat3.Transform(_things.Kind(m.Body).Solid.Center, turn);
        Throw(n, new(_firstCan + n, default, 0, _things.Origin, place, Quaternion.CreateFromAxisAngle(Flat3.Normalize(new(Luck() - .5f, Luck() - .5f, .1f)), 3 * Luck()),
            velocity + Flat3.Cross(spin, arm) + way * (1.2f + 2.4f * Luck()) + new Flat3(Luck() - .5f, Luck() - .5f, .8f + 1.8f * Luck()), new Flat3(Luck() - .5f, Luck() - .5f, Luck() - .5f) * 24), true);
    }

    void Throw(int n, in Movables.Thrown t, bool there)
    {
        _things.Throw(t);
        _out[n] = there;
        _things.Again(_firstCan + n);
        Thrown?.Invoke(t);
    }

    /// <summary>After the steps of a frame, and before it is drawn.</summary>
    public void Follow(float seconds)
    {
        foreach (var (body, change) in _hits) Hit(body, change);
        _hits.Clear();
        foreach (var m in _machines.Values)
            for (float most = MathF.Ceiling(m.Due * Spits * seconds); most > 0 && m.Due > 0; most--, m.Due--) Spit(m);
        for (int n = 0; n < _out.Length; n++)
            if (_out[n] && !_things.IsAwake(_firstCan + n) && _things.FromCar(_firstCan + n) > Farthest)
                Throw(n, new(_firstCan + n, default, 0, default, new(0, 0, Movables.Nowhere), Quaternion.Identity, default, default), false);
        for (int k = 0; k < _things.Awake; k++)
        {
            int i = _things.AwakeOne(k);
            if (!_things.Kind(i).Breaks || i <= _things.Count || _dark.Contains(i)) continue;
            var stood = _things.Stood(i - _things.Pushed(0));
            if (Flat3.Distance(_things.Place(i, _things.Origin).At, new((float)(stood.X - _things.Origin.X), (float)(stood.Y - _things.Origin.Y), stood.Height)) < .1f) continue;
            _dark.Add(i);
            Dark?.Invoke(stood.X, stood.Y);
        }
    }

    /// <summary>Where to draw its copy among the others. One that is dented stands here instead, and a can that isn't out nowhere.</summary>
    public Copy Put(int body, Copy copy, Flat origin)
    {
        if (body >= _firstCan && body < _firstCan + _out.Length) return _out[body - _firstCan] ? copy : SceneRegion.Below(copy);
        if (!_machines.TryGetValue(body, out var m) || m.Look == 0) return copy;
        _batches[m.Look - 1].Move(m.Place, copy, origin);
        return SceneRegion.Below(copy);
    }

    /// <summary>All of them are whole and full, and no can lies around. Returns whether the light of any was gone.</summary>
    public bool Clear()
    {
        foreach (var m in _machines.Values.ToArray()) Forget(m);
        _hits.Clear();
        Array.Clear(_out);
        _luck = 0;
        bool dark = _dark.Count > 0;
        _dark.Clear();
        return dark;
    }
}
