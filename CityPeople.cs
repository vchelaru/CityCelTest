using CarPhysics;
using CityGen;
using Microsoft.Xna.Framework;
using Traffic;

namespace CityCelTest;

/// <summary>The people in the game: which of their pictures is drawn where.</summary>
public sealed partial class CityGame
{
    PeopleSettings _peopleSettings = null!;
    People? _people;                         // null: nobody, as in the pictures of citycli
    Danger[] _dangers = new Danger[16];

    internal People? People => _people;
    void LoadPeople() => _peopleSettings = Load("people.txt", PeopleSettings.Parse) ?? _peopleSettings ?? throw new FormatException(_problem);

    /// <summary>Not in a browser yet: their models are not part of the page.</summary>
    int HowMany => _runs.Traffic && _runs.City == null && !Web ? (int)_peopleSettings.People : 0;

    void NewPeople()
    {
        _people = null;
        if (HowMany == 0) return;
        var source = _source;
        _people = new People(_traffic?.Map ?? new RoadMap(source.Regions, source.AskRegion), _peopleSettings, _traffic?.All ?? []) { World = _world };
    }

    void MovePeople(in Player player)
    {
        if (_people is not { } people) return;
        // parked cars that somebody pushes. Those of the traffic it knows
        int n = 0;
        if (_car.Things is { } things)
            for (int k = 0; k < things.Awake; k++)
            {
                int i = things.AwakeOne(k);
                if (i < things.Count && _traffic != null && i >= things.Count - _traffic.All.Count || things.Kind(i).Wheels.Length == 0) continue;
                if (n == _dangers.Length) Array.Resize(ref _dangers, n * 2);
                var (at, turn) = things.Place(i, _car.Latest.Origin);
                var ahead = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, turn);
                var velocity = things.Motion(i).Velocity;
                _dangers[n++] = new((double)_car.Latest.Origin.X + at.X, (double)_car.Latest.Origin.Y + at.Y, at.Z, MathF.Atan2(ahead.Y, ahead.X), 1.95f, -2.02f, .81f, new(velocity.X, velocity.Y));
            }
        people.Move(player, _traffic?.Seconds ?? 0, _dangers.AsSpan(0, n));
    }

    /// <summary>Everybody as a copy of the picture that they are now.</summary>
    void DrawPeople()
    {
        if (_people is not { } people) return;
        foreach (var kind in _scene.People) foreach (var b in kind) b.Count = 0;
        foreach (var p in people.All)
        {
            if (p.Does == Does.Away) continue;
            var batch = _scene.People[p.Number % PersonKind.All.Length][p.Picture];
            // the models look toward -y
            batch.Move(batch.Count++, new Copy(new Vector4((float)(p.X - _origin.X), (float)(p.Y - _origin.Y), p.Z, p.Heading + MathF.PI / 2)), _origin);
        }
    }
}
