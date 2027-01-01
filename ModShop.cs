using CityGen;
using Microsoft.Xna.Framework.Input;

namespace CityCelTest;

/// <summary>The shop for mods: a card for each of Mods.All, and the car wears the one that is marked. See Shops.cs for what it shares with the others.</summary>
public sealed partial class CityGame
{
    Mods _mods = null!;
    PaintMenu _modMenu = null!;

    internal PaintMenu ModMenu => _modMenu;
    /// <summary>For tests: the car in the room.</summary>
    internal CelModel OnShow => _onShow.Body.Model;

    void ShowMods(string title, string name)
    {
        PictureWithBar();
        _modMenu.Show(title, name, ModCards(), _purse.Money, null, _scene.Palette);
        TakeHits();                                                      // and it wears the bar
    }

    PaintMenu.Look[] ModCards() => Array.ConvertAll(Mods.All, m => new PaintMenu.Look(m.Name, _mods.Owns(DrivenFile, m.Id) ? 0 : _prices.Mods[m.Id], _mods.Owns(DrivenFile, m.Id), _mods.Owns(DrivenFile, m.Id),
        _carPictures[_car.Values, OwnPaint(_driven, LookOf(_driven)), true], m.About));

    /// <summary>The player has bought one for this car.</summary>
    bool Barred(int car) => _mods.Owns(_cars[car].File, Mods.RamBar);

    /// <summary>The whole car with its bar and nothing else, at once.</summary>
    CelModel WithBar(int car)
    {
        Beside.Wait(FittedModel(car, new(null, true)).Model);
        return Fitted(car, new(null, true))!;
    }

    /// <summary>The picture of the driven car with its bar, for the card and for the screen with the cars.</summary>
    void PictureWithBar()
    {
        _carPictures.Draw(_renderer, _scene, _driven, _car.Values, OwnPaint(_driven, LookOf(_driven)), true);
    }

    bool InModShop(KeyboardState keys, KeyboardState last)
    {
        var order = _modMenu.Press(keys, last, _push);
        if (order == PaintMenu.Order.Leave) LeaveShop();
        else if (order == PaintMenu.Order.Paint && Mods.All[_modMenu.Marked] is var m && _mods.Buy(DrivenFile, m.Id, _prices.Mods[m.Id]))
        {
            Session?.Note($"mod bought car={DrivenFile} mod={m.Id}");
            _modMenu.Change(ModCards(), _purse.Money, null);
            _carMenu.Picture(_driven, PictureOf(_car.Values));
            TellLoad();
        }
        return true;
    }
}
