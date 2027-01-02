using CarPhysics;
using Effects;
using Online;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace CityCelTest;

/// <summary>
/// A player's car that is out, as in an event: it looks as a car of the traffic that can't drive any more, and burns as those do, see WreckFire. Only the look: it drives
/// as before unless something holds it, and nothing is sent. Whoever knows that a player is out tells every computer, and each calls SetWreck for that car.
/// </summary>
public sealed partial class CityGame
{
    readonly bool[] _wrecks = new bool[Party.Players];                   // by the number of the player
    bool _anyWreck;
    readonly (float Due, int Side)[] _wreckFires = new (float, int)[Party.Players];

    /// <summary>Is this player's car a wreck? player: the number in the party, and that of the own car is Me, 0 when alone.</summary>
    internal bool IsWreck(int player) => (uint)player < _wrecks.Length && _wrecks[player];

    /// <summary>
    /// This player's car is a wreck from now on, or whole again. It stays one when it is repaired or becomes another car, and when the player isn't there yet.
    /// player: as for IsWreck. The event says this in every frame, see CityEvent.
    /// </summary>
    internal void SetWreck(int player, bool wreck)
    {
        if ((uint)player >= _wrecks.Length || _out[player] == wreck) return;
        _out[player] = wreck;
        Wrecked(player);
    }

    /// <summary>The same without an event, for tests and pictures: it is a wreck while either says so.</summary>
    internal void TryWreck(int player, bool wreck)
    {
        if ((uint)player >= _wrecks.Length || _tried[player] == wreck) return;
        _tried[player] = wreck;
        Wrecked(player);
    }

    readonly bool[] _out = new bool[Party.Players], _tried = new bool[Party.Players];

    void Wrecked(int player)
    {
        bool wreck = _out[player] || _tried[player];
        if (_wrecks[player] == wreck) return;
        _wrecks[player] = wreck;
        _anyWreck = Array.Exists(_wrecks, w => w);
        (_wreckFires[player], _wreckBalls[player]) = (default, 0);
        Session?.Note($"out player={player} is={(wreck ? 1 : 0)}");
        if (wreck) return;
        if (player == Me) Unwreck();
        else if (_others.TryGetValue(player, out var o)) Whole(o);
    }

    /// <summary>What makes a wreck of the driven car now, see CarDamage.MakeWreck. Null: nothing.</summary>
    (float GivesUp, float Holds)? OwnWreck => IsWreck(Me) ? Wrecks() : null;

    /// <summary>Every car that was a wreck while it was driven is whole.</summary>
    void Unwreck()
    {
        Finish();
        foreach (var (file, _) in _damage.Where(d => d.Value.Wrecked).ToArray())
        {
            if (file == _cars[_driven].File) { Repair(); continue; }
            _damage.Remove(file);
            if (!_looks.Remove(file, out var look)) continue;
            look.Over = true;
            look.Dispose();
        }
    }

    /// <summary>Where the wrecks of players burn or smoke now: the number of each, its shape, the middle of the car on the ground as it is drawn, counted from origin, how it is turned there and without what hangs, and how it moves.</summary>
    IEnumerable<(int Player, WreckFire.Shape Shape, Flat3 At, Quaternion Turn, Quaternion Stands, Flat3 Velocity)> PlayerWrecks(Flat origin)
    {
        if (IsWreck(Me) && !Flies && Damaged is { Fire: { } own } mine)
        {
            var m = _car.Motion;
            yield return Of(Me, own, mine, _car.Latest, _car.Values, new(m.Velocity, m.Rising));
        }
        foreach (var (number, o) in _others)
            if (number != Me && IsWreck(number) && !o.Now.Flies && o.Pose is { } s && o.Look is { Fire: { } shape } look) yield return Of(number, shape, look, s, _cars[o.Type].Values, o.Now.Velocity);

        (int, WreckFire.Shape, Flat3, Quaternion, Quaternion, Flat3) Of(int player, WreckFire.Shape shape, BentLook look, in CarState s, CarValues values, Flat3 velocity)
        {
            var (stands, hangs) = (s.Drawn(values), (s with { Pitch = s.Pitch + look.Sag.Y, Roll = s.Roll + look.Sag.X }).Drawn(values));
            var turn = Turned(hangs);
            return (player, shape, new Flat3(s.Position + (s.Origin - origin), hangs.Height) - Flat3.Transform(Flat3.UnitZ, turn) * look.Down, turn, Turned(stands), velocity);
        }

        static Quaternion Turned(in CarState s) => Quaternion.CreateFromAxisAngle(Flat3.UnitZ, s.Heading) * Quaternion.CreateFromAxisAngle(Flat3.UnitY, s.Pitch) * Quaternion.CreateFromAxisAngle(Flat3.UnitX, s.Roll);
    }

    /// <summary>One step of their fires and their smoke. Each has a place of its own after those of the traffic.</summary>
    void BurnPlayers()
    {
        if (!_anyWreck) return;                                          // nothing is made for it in a frame without one
        foreach (var w in PlayerWrecks(_effects.Origin))
        {
            int made = _effects.Puffs.Fires!.Made;
            WreckFire.Burn(_effects, CarEffects.Wrecks + w.Player, w.Shape, w.At, w.Turn, w.Stands, w.Velocity, ref _wreckFires[w.Player].Due, ref _wreckFires[w.Player].Side);
            _wreckBalls[w.Player] += _effects.Puffs.Fires.Made - made;
        }
    }

    /// <summary>The light of their fires at night, as HitCars.Shine.</summary>
    void ShinePlayers(List<Microsoft.Xna.Framework.Vector4> fires)
    {
        if (!_anyWreck) return;
        foreach (var w in PlayerWrecks(_origin))
        {
            if (WreckFire.Flames(w.Shape, w.Velocity, w.Stands) is not { } flames) continue;
            var at = w.At + Flat3.Transform(new(flames.Ahead, 0, 0), w.Turn);
            float t = _effects.Time + w.Player * 1.7f + 40;
            fires.Add(new(at.X, at.Y, at.Z, Math.Min(_effects.Settings.FireAmount, 1) * (1 + .07f * MathF.Sin(t * 9) + .05f * MathF.Sin(t * 23))));
        }
    }

    /// <summary>
    /// For tests, what is drawn of this player's car: is it the model of a wreck, how many wheels are off, are the lamps that blink and brake gone, how far ahead of the foot
    /// of the windshield the middle of its fire is (null: it only smokes, or not even that), and how many balls of fire and smoke it has made so far.
    /// </summary>
    internal (bool Wreck, int WheelsOff, bool Dark, float? FireAhead, int Balls) WreckSeen(int player)
    {
        var (look, drawn) = player == Me ? (Damaged, _scene.Cars[_driven].Body.Model) : _others.TryGetValue(player, out var o) ? (o.Look, o.Batches.Body.Model) : default;
        if (look is not { Fire: { } shape } || drawn != look.Model) return default;
        float? ahead = null;
        foreach (var w in PlayerWrecks(_origin))
            if (w.Player == player && _effects.Puffs.Fires!.Stays(CarEffects.Wrecks + player) > 0 && WreckFire.Flames(shape, w.Velocity, w.Stands) is { } flames) ahead = flames.Ahead - shape.Hood.Back;
        return (true, look.Off.Count(off => off), look.Brakes == null && look.Signals is [null, null], ahead, _wreckBalls[player]);
    }

    readonly int[] _wreckBalls = new int[Party.Players];
}
