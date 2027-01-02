using CarPhysics;
using Microsoft.Xna.Framework.Input;

namespace CityCelTest;

/// <summary>The cars to choose from: every file in cars/, and the screen where that happens.</summary>
public sealed partial class CityGame
{
    readonly List<(string File, CarValues Values)> _cars = new();
    int _driven;                             // which of them
    int _first;                              // the one that a game begins with, which is the player's own in Story Mode
    CarMenu _carMenu = null!;
    CarPictures _carPictures = null!;

    CarValues[] AllCars => _cars.Select(c => c.Values).ToArray();

    /// <summary>All of them. Returns the one with this name, which is driven from now on.</summary>
    CarValues LoadCars(string name)
    {
        _cars.Clear();
        foreach (var f in CityFiles.Cars()) _cars.Add((f, Load(f, CarValues.Parse) ?? throw new FormatException(_problem)));
        _driven = _cars.FindIndex(c => c.File == $"cars/{name}.txt");
        if (_driven < 0) throw new FormatException($"there is no cars/{name}.txt");
        _first = _driven;
        return _cars[_driven].Values;
    }

    /// <summary>With a mistake in its file a car stays as it is.</summary>
    void LoadCarsAgain()
    {
        for (int i = 0; i < _cars.Count; i++) _cars[i] = (_cars[i].File, Load(_cars[i].File, CarValues.Parse) ?? _cars[i].Values);
        _dashboard.Build(_car.Values = _cars[_driven].Values);
        TakeTank();
    }

    /// <summary>The screen with the cars, ready to be opened.</summary>
    IEnumerable<float?> MakeCarMenu(Palette palette)
    {
        foreach (var step in _carPictures.Draw(_renderer, _scene, AllCars, File.ReadAllText(CityFiles.Materials), PaintedAs, Barred)) yield return step;
        _carMenu.Make(AllCars, _car.Handling, palette, PictureOf);
        yield return 0;
    }

    /// <summary>The materials that the player has painted a car in.</summary>
    (string?, string?) PaintedAs(int car) => _paintJobs.On(_cars[car].File) is { } look ? (look.Body, look.Roof) : default;
    Microsoft.Xna.Framework.Graphics.Texture2D? PictureOf(CarValues car) => _cars.FindIndex(c => c.Values == car) is var i ? _carPictures[car, PaintedAs(i), Barred(i)] : null;

    internal bool CarsOpen => _carMenu.Open;
    internal CarMenu CarMenu => _carMenu;
    internal int Driven => _driven;
    internal CarValues Values => _cars[_driven].Values;
    internal CarPictures CarPictures => _carPictures;
    internal void ShowCars(bool open)
    {
        if (!open) { _carMenu.Close(); return; }
        _free = false;
        _carMenu.Show(AllCars, _car.Handling, _driven, _scene.Palette, PictureOf);
    }

    /// <summary>What the keys and the pad do for the screen with the cars. Whether they were for it.</summary>
    bool ChooseCar(KeyboardState keys, KeyboardState last)
    {
        bool was = _carMenu.Open;
        bool asks = !_storyMode && (keys.IsKeyDown(Keys.G) && last.IsKeyUp(Keys.G) || _push.X);          // in the story only a quest gives another car
        if (!was && Flies) return false;
        if (!was && asks && EventOff(Online.Held.Car)) return false;          // the car that somebody came in stays
        if (asks || was && _push.B) ShowCars(!was);
        else if (was && _carMenu.Keys(keys, last, _push.Right, _push.Down, _push.A))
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
        Put(position, heading, "car", spot?.Height);
    }

    internal void ChangeTo(string name) => Change(_cars.FindIndex(c => c.File == $"cars/{name}.txt"));

    void Take(int to)
    {
        Finish();
        if (Damaged is { } bent) bent.Took = null;                       // nobody saw it in time
        _hits.Clear();
        Undress();
        _scene.PutAway(_driven);
        _driven = to;
        _on = default;                                                   // until Dress has run, which waits while a menu is open or the car jumps to another place
        _dashboard.Build(_car.Values = _cars[to].Values);
        PrepareDamage();
        TakeTank();
        TellCar();
    }

    /// <summary>For a recorded drive: the car of this file, if there still is one.</summary>
    internal void DriveFile(string file)
    {
        int i = _cars.FindIndex(c => c.File == file);
        if (i >= 0 && i != _driven) Take(i);
    }
}
