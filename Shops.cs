using CarPhysics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Stories;

namespace CityCelTest;

/// <summary>The places that a spot in talks/ opens: the player's car in a scene of its own, with a panel. The car itself stays where it stopped.</summary>
public sealed partial class CityGame
{
    ShopPrices _prices = null!;
    Purse _purse = null!;
    Bought _gasBought = null!, _repairsBought = null!;                   // at each gas station in liters, at each repair shop in percent of damage
    string _station = "";                                                // the spot of the gas station or the repair shop that is open
    BillMenu _billMenu = null!;
    string? _shop;                                                       // the one that is open, as in StoryBook.Opened
    bool _questShop, _repairFree;                                        // a quest opened it, and pays for one repair there
    readonly Dictionary<string, Batch[]> _shopScenes = [];
    Palette? _shopsOf;
    (Batch Body, Batch Wheels, Batch Bare) _onShow;
    CarState _shown;

    string DrivenFile => _cars[_driven].File;
    internal BillMenu BillMenu => _billMenu;
    internal Purse Purse => _purse;
    internal Bought GasBought => _gasBought;
    internal Bought RepairsBought => _repairsBought;
    internal ShopPrices Prices => _prices;
    /// <summary>Of the driven car, in whole percent, 0 only when it is whole.</summary>
    internal int DamagePercent => Condition < 100 ? Math.Max((int)(100 - Condition), 1) : 0;

    /// <summary>paint.txt and shops.txt. The money that the player has stays. With a mistake the file from before stays, and the reason is on screen.</summary>
    bool LoadShops()
    {
        var paint = Load("paint.txt", t => PaintPlan.Parse(t, CityFiles.Colors()));
        var prices = Load("shops.txt", ShopPrices.Parse);
        foreach (var file in new[] { "paint.txt", "shops.txt" }) _texts.Remove(file);          // no reason not to play together, see Made
        (_paintPlan, _prices) = (paint ?? _paintPlan, prices ?? _prices);
        if (_paintPlan == null || _prices == null) return false;
        if (_purse == null) TakePurse();
        return paint != null && prices != null;
    }

    /// <summary>What is kept of the player's money and of what they bought, in the mode that is played.</summary>
    void TakePurse()
    {
        string mode = _storyMode ? "story_" : "";
        _purse = new(_storyMode ? _paintPlan.StoryMoney : _paintPlan.Money, _settings, mode) { Moved = (yen, tip) => _dashboard.Gain(yen, tip) };
        _paintJobs = new(_purse, _settings, _paintPlan.Looks, mode);
        _mods = new(_purse, _settings, mode);
        _dashboard?.Gain(0);                                             // nothing of another purse still counts; at the start there is no dashboard yet
        (_gasBought, _repairsBought) = (new("gas", _settings, mode), new("repair", _settings, mode));
    }

    /// <summary>At the gas station that is open: what the player pays for a liter there, and how many percent less than the price of shops.txt that is.</summary>
    internal (long Liter, int Off) GasPrice => (_prices.GasAt(_gasBought.At(_station)), _prices.GasOff(_gasBought.At(_station)));

    /// <summary>Enter was pressed at a spot.</summary>
    void Enter(Spot spot)
    {
        Session?.Note($"enter spot={spot.Name}");
        if (spot.Opens == StoryBook.Bed) { if (!EventOff(Online.Held.Shops)) GoToBed(spot); }
        else if (spot.Opens != null) Open(spot.Opens, spot.Called, spot.Name);
    }

    /// <summary>A row of a quest: the repair shop where the car stands. free: one repair there costs nothing. When the shop is left, or the quest is, that is over.</summary>
    internal void RepairShop(bool free)
    {
        _story.Undo("repair", LeaveShop);
        _repairFree = free;
        _questShop = Open("repair_shop", RepairSpot?.Called, RepairSpot?.Name ?? "");
        _repairFree &= _questShop;
        Session?.Note($"quest repair {(free ? "free" : "paid")} open={(_questShop ? 1 : 0)}");
    }

    /// <summary>The repair shop nearest to the car: the one a quest opens, and that repairs when somebody else has it done.</summary>
    Spot? RepairSpot => _story.Book.Spots.Where(s => s.Opens == "repair_shop").MinBy(s => System.Numerics.Vector2.Distance(s.Place, _car.State.InWorld));

    /// <summary>A row of a quest: somebody else has it repaired, at once and without the shop. For the nearest shop it counts as any repair.</summary>
    internal void RepairDone()
    {
        Session?.Note($"quest repair done damage={DamagePercent}");
        _repairsBought.Buy(RepairSpot?.Name ?? "", DamagePercent);
        Repair();
    }

    /// <summary>The player has the money for a repair of this car as it is, at the nearest shop. Never for a car that no shop repairs.</summary>
    internal bool CanPayRepair => _prices.Repair(DrivenFile, DamagePercent, _repairsBought.At(RepairSpot?.Name ?? "")) is var costs && costs <= _purse.Money && (costs > 0 || DamagePercent == 0);

    /// <summary>A row of a quest pays.</summary>
    void Earn(long yen)
    {
        _purse.Earn(yen);
        Session?.Note(FormattableString.Invariant($"pay quest={_story.Playing?.Quest.Name} yen={yen} money={_purse.Money} end={(_story.Closing ? 1 : 0)}"));
    }
    /// <summary>A row of a quest pays a tip on top.</summary>
    void EarnTip(long yen)
    {
        _purse.Tip(yen);
        Session?.Note(FormattableString.Invariant($"tip quest={_story.Playing?.Quest.Name} yen={yen} money={_purse.Money}"));
    }
    /// <summary>The shop that a quest opened is still open.</summary>
    internal bool QuestShop => _questShop;

    /// <summary>False: not during the event that runs. called: the name of this one, for its screen. spot: its own.</summary>
    bool Open(string shop, string? called = null, string spot = "")
    {
        if (EventOff(Online.Held.Shops)) return false;
        TakeHits();
        (_shop, _station) = (shop, spot);
        var (body, wheels, bare) = _scene.Cars[_driven];
        if (_shopsOf != _scene.Palette)
        {
            foreach (var b in _shopScenes.Values.SelectMany(s => s)) b.Model.Dispose();
            _shopScenes.Clear();
            _shopsOf = _scene.Palette;
        }
        if (!_shopScenes.ContainsKey(_shop)) _shopScenes[_shop] = ShopScenes.Make(_shop, work => work(GraphicsDevice), _scene.Palette);
        _onShow = (new(Damaged?.Model ?? body.Model, new Copy[1], true) { GlintStrength = 1 }, new(wheels.Model, new Copy[4], true), new(bare.Model, new Copy[4], true));
        var car = new Car(_car.Values, new CarMenu.Level(), _car.Handling);
        car.Place(default, -.62f);
        _shown = car.State;
        string name = _car.Values.Name.Replace('_', ' ');
        if (_shop == "paint_shop") ShowPaint(called ?? "Paint shop", name);
        else if (_shop == "mod_shop") ShowMods(called ?? "Mods", name);
        else _billMenu.Show(called ?? (_shop == "gas_station" ? "Gas station" : "Repair shop"), TheBill(), _purse.Money, _scene.Palette);
        return true;
    }

    BillMenu.Bill TheBill()
    {
        if (_shop == "gas_station")
        {
            double missing = Math.Max(TankSize - GasLiters, 0);
            if (missing < .05) missing = 0;                              // what the car used while it stood here
            var (liters, costs) = _prices.Fill(missing, _purse.Money, _gasBought.At(_station));
            var (liter, off) = GasPrice;
            string L(double l) => FormattableString.Invariant($"{l:0.0} L");
            return new("Gas", FormattableString.Invariant($"{GasLiters:0.0} of {TankSize:0} L"), GasShare, TankSize > 0 ? (float)(liters / TankSize) : 0, "+" + L(liters),
                liters < missing ? "Fill " + L(liters) : "Fill the tank", "Per liter", ShopPanel.Yen(liter), "Buy", costs, "The tank is full", Off: off, Was: ShopPanel.Yen(_prices.Gas),
                Short: liters < missing ? "Not enough for a full tank" : "");
        }
        int damage = DamagePercent;
        double before = _repairsBought.At(_station);
        var (repair, free) = _prices.Repair(DrivenFile, damage, before, _repairFree);
        return new("Damage", $"{damage} %", 1 - damage / 100f, damage / 100f, $"+{damage} %", "Repair everything", "", "", "Repair", repair, damage == 0 ? "Nothing to repair" : "Not repaired here yet", free,
            free ? 0 : _prices.RepairOff(before), ShopPanel.Yen(_prices.Repair(DrivenFile, damage, 0)));
    }

    internal void LeaveShop()
    {
        if (_shop == null) return;
        _shop = null;
        (_questShop, _repairFree) = (false, false);
        LeavePaint();
        _modMenu.Close();
        _billMenu.Close();
        _sleepMenu.Close();
        _renderer.Hills.Hills = _around.Hills;
    }

    /// <summary>What the keys and the mouse do in a shop. Whether one is open.</summary>
    bool InShop(KeyboardState keys, KeyboardState last)
    {
        if (_shop == null) return false;
        if (_shop == "paint_shop") return InPaintShop(keys, last);
        if (_shop == "mod_shop") return InModShop(keys, last);
        if (_shop == StoryBook.Bed) return InBed(keys, last);
        var order = _billMenu.Press(keys, last, _push);
        if (order == BillMenu.Order.Leave) LeaveShop();
        else if (order == BillMenu.Order.Pay)
        {
            TakeHits();
            var bill = TheBill();
            if (bill.Costs == 0 && !bill.Free || !_purse.Pay(bill.Costs)) return true;
            _billMenu.Paid();
            if (_shop == "gas_station")
            {
                _gasBought.Buy(_station, bill.Adds * TankSize);
                AddGas(bill.Adds * TankSize);
                Session?.Note(FormattableString.Invariant($"shop gas station={_station} yen={bill.Costs} bought={_gasBought.At(_station):0.###}"));
            }
            else
            {
                _repairsBought.Buy(_station, DamagePercent);
                Repair();
                if (_story.Closing) _repaired += bill.Costs;
                Session?.Note(FormattableString.Invariant($"shop repair shop={_station} yen={bill.Costs} repaired={_repairsBought.At(_station):0.###}"));
                if (bill.Free) Session?.Note("shop repair free");
                _repairFree = false;                                     // once
            }
            _billMenu.Change(TheBill(), _purse.Money);
        }
        return true;
    }

    void DrawShop(GameTime time)
    {
        var r = _renderer;
        if (_shop == "paint_shop") FollowDamage();
        else if (_shop != "mod_shop") _billMenu.Change(TheBill(), _purse.Money);       // while playing together the car can be hit here
        var paint = OwnPaint(_driven, LookOf(_driven));
        var model = Damaged?.Model ?? (_on.Bar ? Fitted(_driven, _on) : null) ?? Whole(_driven);
        if (_onShow.Body.Model != model) _onShow.Body.Become(model);
        Put(_shown, _car.Values, Damaged, _onShow, NumberOf(paint.Body), NumberOf(paint.Roof));
        var scene = _shopScenes[_shop!];
        foreach (var b in scene) for (int i = 0; i < b.Places.Length; i++) b.Move(i, b.Places[i], _origin);

        // the light of 14:00, whatever the time and the weather are outside
        var (clouds, bolts, haze, rain) = (r.Clouds, r.Bolts, r.Haze, r.Rain);
        (r.Clouds, r.Bolts, r.Haze, r.Rain, r.Hills.Hills) = (null, null, CityCelTest.Haze.Default, null, null);
        r.SetTime(14, Daylight.Look.Painted());
        var size = GraphicsDevice.PresentationParameters;
        float aspect = (float)size.BackBufferWidth / size.BackBufferHeight, right = ShopPanel.Part(aspect), at169 = ShopPanel.Part(16 / 9f);
        // from further away for a longer car, for a window with less room beside the panel, and for a flat one
        float away = Math.Max(_car.Values.Length / 3.1f, 1) * Math.Max((1 - at169) / (1 - right), aspect / (16 / 9f));
        Vector3 target = new(1.25f * right / at169 * away, 0, 1.12f), eye = target + new Vector3(0, -6.6f, .83f) * away;
        r.Draw([.. scene, _onShow.Body, _onShow.Wheels, _onShow.Bare], Matrix.CreateLookAt(eye, target, Vector3.UnitZ),
            Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(.53f / aspect), aspect, CelRenderer.Near, 6000), eye, origin: _origin, more: true);      // its window goes into the same picture
        (r.Clouds, r.Bolts, r.Haze, r.Rain) = (clouds, bolts, haze, rain);
        if (_shop == "paint_shop") _paintMenu.Draw(time); else if (_shop == "mod_shop") _modMenu.Draw(time); else _billMenu.Draw(time);
    }
}
