using CarPhysics;
using Microsoft.Xna.Framework.Input;

namespace CityCelTest;

/// <summary>The cars to choose from: every file in cars/, and the screen where that happens.</summary>
public sealed partial class CityGame
{
    readonly List<(string File, CarValues Values)> _cars = new();
    int _driven;                             // which of them
    CarMenu _carMenu = null!;

    CarValues[] AllCars => _cars.Select(c => c.Values).ToArray();

    /// <summary>All of them. Returns the one with this name, which is driven from now on.</summary>
    CarValues LoadCars(string name)
    {
        _cars.Clear();
        foreach (var f in CityFiles.Cars()) _cars.Add((f, Load(f, CarValues.Parse) ?? throw new FormatException(_problem)));
        _driven = _cars.FindIndex(c => c.File == $"cars/{name}.txt");
        if (_driven < 0) throw new FormatException($"there is no cars/{name}.txt");
        return _cars[_driven].Values;
    }

    /// <summary>With a mistake in its file a car stays as it is.</summary>
    void LoadCarsAgain()
    {
        for (int i = 0; i < _cars.Count; i++) _cars[i] = (_cars[i].File, Load(_cars[i].File, CarValues.Parse) ?? _cars[i].Values);
        _dashboard.Build(_car.Values = _cars[_driven].Values);
    }

    internal bool CarsOpen => _carMenu.Open;
    internal void ShowCars(bool open)
    {
        if (!open) { _carMenu.Close(); return; }
        _free = false;
        _carMenu.Show(AllCars, _car.Handling, _driven, _scene.Palette);
    }

    /// <summary>What the keys and the pad do for the screen with the cars. Whether they were for it.</summary>
    bool ChooseCar(KeyboardState keys, KeyboardState last, GamePadState pad, GamePadState lastPad)
    {
        bool Pushed(Buttons b) => pad.IsButtonDown(b) && lastPad.IsButtonUp(b);
        bool was = _carMenu.Open;
        if (keys.IsKeyDown(Keys.G) && last.IsKeyUp(Keys.G) || Pushed(Buttons.X)) ShowCars(!was);
        else if (was && _carMenu.Keys(keys, last, Pushed(Buttons.DPadLeft), Pushed(Buttons.DPadRight), Pushed(Buttons.A)))
        {
            _carMenu.Close();
            if (_carMenu.Chosen != _driven) Change(_carMenu.Chosen);
        }
        return was || _carMenu.Open;
    }

    /// <summary>Another car stands where this one is, or as close to it as it can.</summary>
    internal void Change(int to)
    {
        var next = _cars[to].Values;
        var spot = CarSwap.Spot(_car, next);
        Take(to);
        Session?.Uses("car", CarTexts);
        var (position, heading) = spot is { } s ? (s.Position, s.Heading) : LaneSpots.Nearest(Region, _world, next, _car.Latest.InWorld);
        Put(position, heading, "car", spot?.Height ?? 0);
    }

    internal void ChangeTo(string name) => Change(_cars.FindIndex(c => c.File == $"cars/{name}.txt"));

    void Take(int to)
    {
        Finish();
        _hits.Clear();
        Undress();
        _scene.PutAway(_driven);
        _driven = to;
        _dashboard.Build(_car.Values = _cars[to].Values);
        PrepareDamage();
    }

    /// <summary>For a recorded drive: the car of this file, if there still is one.</summary>
    internal void DriveFile(string file)
    {
        int i = _cars.FindIndex(c => c.File == file);
        if (i >= 0 && i != _driven) Take(i);
    }
}
