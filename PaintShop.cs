using CarPhysics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Stories;

namespace CityCelTest;

/// <summary>The paint shop, which a spot in talks/ opens: the player's car in its room, in the look that is marked. The car itself stays where it stopped.</summary>
public sealed partial class CityGame
{
    PaintPlan _paintPlan = null!;
    PaintJobs _paintJobs = null!;
    PaintMenu _paintMenu = null!;
    PaintLook?[] _forSale = [];                                          // as the cards: the first is the look that the car came with
    Batch? _workshop;
    Palette? _workshopOf;
    (Batch Body, Batch Wheels, Batch Bare) _onShow;
    CarState _shown;
    float _shownLength;

    string DrivenFile => _cars[_driven].File;
    internal PaintMenu PaintMenu => _paintMenu;
    internal PaintJobs PaintJobs => _paintJobs;

    /// <summary>paint.txt. The money that the player has stays. With a mistake the file from before stays, and the reason is on screen.</summary>
    bool LoadPaint()
    {
        if (Load("paint.txt", t => PaintPlan.Parse(t, CityFiles.Colors())) is not { } plan) return false;
        _texts.Remove("paint.txt");                                      // no reason not to play together, see FilesHash
        _paintPlan = plan;
        _paintJobs ??= new(plan.Money);
        return true;
    }

    /// <summary>What the player has bought for this car, or tries now. Null: what it came with.</summary>
    PaintLook? LookOf(int car) => car == _driven && _paintMenu.Open && _forSale.Length > 0 ? _forSale[_paintMenu.Marked] : _paintJobs.On(_cars[car].File);

    /// <summary>The materials of the own car's body and roof. Null: the colors of its model.</summary>
    (string? Body, string? Roof) OwnPaint(int car, PaintLook? look) => look != null ? (look.Body, look.Roof) : PaintOf(car, Me) is { } paint ? (paint, paint) : default;
    Coat? OwnCoat(int car) => OwnPaint(car, LookOf(car)) is (string body, string roof) ? new(_scene.Palette[body], _scene.Palette[roof]) : null;

    /// <summary>Enter was pressed at a spot.</summary>
    void Enter(Spot spot)
    {
        Session?.Note($"enter spot={spot.Name}");
        if (spot.Opens == "paint_shop") EnterPaintShop();
    }

    void EnterPaintShop()
    {
        TakeHits();
        var (body, wheels, bare) = _scene.Cars[_driven];
        if (_workshopOf != _scene.Palette)
        {
            _workshop?.Model.Dispose();
            _workshop = new(Workshop.Make(work => work(GraphicsDevice), _workshopOf = _scene.Palette), [new Copy(Vector4.Zero)], true);
        }
        _onShow = (new(Damaged?.Model ?? body.Model, new Copy[1], true) { GlintStrength = 1 }, new(wheels.Model, new Copy[4], true), new(bare.Model, new Copy[4], true));
        var car = new Car(_car.Values, new CarMenu.Level(), _car.Handling);
        car.Place(default, -.62f);
        (_shown, _shownLength) = (car.State, _car.Values.Length);
        _forSale = _paintPlan.Cars.ContainsKey(DrivenFile) ? [null, .. _paintPlan.Looks] : [];
        foreach (var look in _forSale) _carPictures.Draw(_renderer, _scene, _driven, _car.Values, OwnPaint(_driven, look));
        _paintMenu.Show(_car.Values.Name.Replace('_', ' '), Looks(), _paintJobs.Money, _scene.Palette);
    }

    PaintMenu.Look[] Looks() => Array.ConvertAll(_forSale, l => new PaintMenu.Look(l?.Name ?? FirstName(_driven, Me), _paintJobs.Costs(DrivenFile, l), _paintJobs.Owns(DrivenFile, l),
        _paintJobs.On(DrivenFile)?.Name == l?.Name, _carPictures[_car.Values, OwnPaint(_driven, l)]));

    void LeavePaintShop()
    {
        if (!_paintMenu.Open) return;
        var tried = OwnCoat(_driven);
        _paintMenu.Close();
        if (tried != OwnCoat(_driven)) Recolor();
        _renderer.Hills.Hills = _around.Hills;
    }

    /// <summary>The name of the look that a car came with. The car that all begin with has the color of the player's number while playing together.</summary>
    internal string FirstName(int car, int player) => PaintOf(car, player) != null ? "Your color" : _paintPlan.Cars[_cars[car].File];

    /// <summary>Every hit so far is in the shape of the car.</summary>
    void TakeHits()
    {
        Finish();
        Dress();
        Finish();
    }

    /// <summary>What the keys and the mouse do in the shop. Whether it is open.</summary>
    bool InPaintShop(KeyboardState keys, KeyboardState last)
    {
        if (!_paintMenu.Open) return false;
        var before = OwnCoat(_driven);
        var order = _paintMenu.Press(keys, last);
        if (OwnCoat(_driven) != before) Recolor();
        if (order == PaintMenu.Order.Leave) LeavePaintShop();
        else if (order == PaintMenu.Order.Paint && _paintJobs.Paint(DrivenFile, _forSale[_paintMenu.Marked]))
        {
            _paintMenu.Change(Looks(), _paintJobs.Money);
            _carMenu.Picture(_driven, PictureOf(_car.Values));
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

    void DrawPaintShop(GameTime time)
    {
        var r = _renderer;
        var paint = OwnPaint(_driven, LookOf(_driven));
        if (_onShow.Body.Model != (Damaged?.Model ?? _scene.Cars[_driven].Body.Model)) _onShow.Body.Become(Damaged?.Model ?? _scene.Cars[_driven].Body.Model);
        Put(_shown, _car.Values, Damaged, _onShow, NumberOf(paint.Body), NumberOf(paint.Roof));
        _workshop!.Move(0, new Copy(Vector4.Zero), _origin);

        // the light of 14:00, whatever the time and the weather are outside
        var (clouds, bolts, haze, rain) = (r.Clouds, r.Bolts, r.Haze, r.Rain);
        (r.Clouds, r.Bolts, r.Haze, r.Rain, r.Hills.Hills) = (null, null, CityCelTest.Haze.Default, null, null);
        r.SetTime(14, Daylight.Look.Painted());
        var size = GraphicsDevice.PresentationParameters;
        float aspect = (float)size.BackBufferWidth / size.BackBufferHeight, right = PaintMenu.Part(aspect), at169 = PaintMenu.Part(16 / 9f);
        // from further away for a longer car, for a window with less room beside the panel, and for a flat one
        float away = Math.Max(_shownLength / 3.1f, 1) * Math.Max((1 - at169) / (1 - right), aspect / (16 / 9f));
        Vector3 target = new(1.25f * right / at169 * away, 0, 1.12f), eye = target + new Vector3(0, -6.6f, .83f) * away;
        r.Draw([_workshop, _onShow.Body, _onShow.Wheels, _onShow.Bare], Matrix.CreateLookAt(eye, target, Vector3.UnitZ),
            Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(.53f / aspect), aspect, CelRenderer.Near, 6000), eye, origin: _origin);
        (r.Clouds, r.Bolts, r.Haze, r.Rain) = (clouds, bolts, haze, rain);
        _paintMenu.Draw(time);
    }
}
