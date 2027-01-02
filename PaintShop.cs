using CarPhysics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Stories;

namespace CityCelTest;

/// <summary>The paint shop: the car in the look that is marked. See Shops.cs for what it shares with the others.</summary>
public sealed partial class CityGame
{
    PaintPlan _paintPlan = null!;
    PaintJobs _paintJobs = null!;
    PaintMenu _paintMenu = null!;
    PaintLook?[] _forSale = [];                                          // as the cards: the first is the look that the car came with
    int _toldDamage;                                                     // what the panel says
    bool _toldButton;

    internal PaintMenu PaintMenu => _paintMenu;

    /// <summary>What the player has bought for this car, or tries now. Null: what it came with.</summary>
    PaintLook? LookOf(int car) => car == _driven && _paintMenu.Open && _forSale.Length > 0 ? _forSale[_paintMenu.Marked] : _paintJobs.On(_cars[car].File);

    /// <summary>The materials of the own car's body and roof. Null: the colors of its model.</summary>
    (string? Body, string? Roof) OwnPaint(int car, PaintLook? look) => look != null ? (look.Body, look.Roof) : PaintOf(car, Me) is { } paint ? (paint, paint) : default;
    Coat? OwnCoat(int car) => OwnPaint(car, LookOf(car)) is (string body, string roof) ? new(_scene.Palette[body], _scene.Palette[roof]) : null;

    void ShowPaint(string title, string name)
    {
        _forSale = _paintPlan.Cars.ContainsKey(DrivenFile) ? [null, .. _paintPlan.Looks] : [];
        foreach (var look in _forSale) _carPictures.Draw(_renderer, _scene, _driven, _car.Values, OwnPaint(_driven, look), Barred(_driven));
        _paintMenu.Show(title, name, Looks(), _purse.Money, TooDamaged(), _scene.Palette);
    }

    /// <summary>Why the car isn't painted now, or null.</summary>
    string? TooDamaged() => PaintJobs.Refuses(_paintPlan, _toldDamage = DamagePercent) ? $"Damage {_toldDamage} %, limit {_paintPlan.Limit} %. Repair it first{((_toldButton = ButtonsLast) is var pad && _storyMode ? "" : $" (shop or {(pad ? "D-pad down" : "F")})")}" : null;

    /// <summary>While playing together the car can be hit here.</summary>
    void FollowDamage()
    {
        if (_forSale.Length > 0 && (_toldDamage != DamagePercent || _toldButton != ButtonsLast)) _paintMenu.Change(Looks(), _purse.Money, TooDamaged());
    }

    PaintMenu.Look[] Looks() => Array.ConvertAll(_forSale, l => new PaintMenu.Look(l?.Name ?? FirstName(_driven, Me), _paintJobs.Costs(DrivenFile, l), _paintJobs.Owns(DrivenFile, l),
        _paintJobs.On(DrivenFile)?.Name == l?.Name, _carPictures[_car.Values, OwnPaint(_driven, l), Barred(_driven)]));

    void LeavePaint()
    {
        if (!_paintMenu.Open) return;
        var tried = OwnCoat(_driven);
        _paintMenu.Close();
        if (tried != OwnCoat(_driven)) Recolor();
    }

    /// <summary>The name of the look that a car came with. The car that all begin with has the color of the player's number while playing together.</summary>
    /// <summary>The name of the look that the car has which the player drives: one that was bought, or the one that the car comes with.</summary>
    internal string LookWorn => _paintJobs.On(DrivenFile)?.Name ?? _paintPlan.Cars.GetValueOrDefault(DrivenFile, "");

    /// <summary>For tests: the car that the player drives has this look of paint.txt, paid from the purse the first time. False: there is too little money.</summary>
    internal bool Wear(string look)
    {
        bool painted = _paintJobs.Paint(DrivenFile, _paintPlan.Named(look));
        if (painted) Recolor();
        return painted;
    }

    internal string FirstName(int car, int player) => PaintOf(car, player) != null ? "Your color" : _paintPlan.Cars[_cars[car].File];

    /// <summary>Every hit so far is in the shape of the car.</summary>
    void TakeHits()
    {
        Finish();
        Dress();
        Finish();
    }

    bool InPaintShop(KeyboardState keys, KeyboardState last)
    {
        var before = OwnCoat(_driven);
        var order = _paintMenu.Press(keys, last, _push);
        if (OwnCoat(_driven) != before) Recolor();
        if (order == PaintMenu.Order.Leave) LeaveShop();
        else if (order == PaintMenu.Order.Paint && TooDamaged() == null && _paintJobs.Paint(DrivenFile, _forSale[_paintMenu.Marked]))
        {
            _paintMenu.Change(Looks(), _purse.Money, null);
            _carMenu.Picture(_driven, PictureOf(_car.Values));
            TellPaint();
        }
        return true;
    }

    /// <summary>A dented car has its colors in its model, so another paint means another model.</summary>
    void Recolor()
    {
        Finish();
        if (Damaged == null) return;
        Undress();
        Repaint(DrivenFile);
    }
}
