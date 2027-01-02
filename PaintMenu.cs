using System.Globalization;
using Gum;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary.Graphics;
using static CityCelTest.Panels;
using KeyboardState = Microsoft.Xna.Framework.Input.KeyboardState;
using Key = Microsoft.Xna.Framework.Input.Keys;

namespace CityCelTest;

/// <summary>What the paint shop and the shop for mods show over their rooms: a card with a picture for every look or mod, what the marked one costs, and the player's money. Drawn with Gum, in the units and colors of the dashboard.</summary>
public sealed class PaintMenu(MoneyCount count) : ShopPanel(count)
{
    public enum Order { None, Paint, Leave }
    /// <summary>For one look: what a card shows. Costs: 0 when it is the player's. On: the car has it now. About: what it does, in a line of its own.</summary>
    public readonly record struct Look(string Name, int Costs, bool Owned, bool On, Texture2D? Picture, string About = "");

    const int Across = 2;
    const float Each = 212, High = 142, Between = 10;

    sealed record Card(RectangleRuntime Mark, TextRuntime Name, TextRuntime Price, ContainerRuntime Tag);
    readonly List<Card> _cards = [];
    Look[] _looks = [];
    TextRuntime _name = null!, _costs = null!, _left = null!, _rest = null!, _about = null!, _enter = null!;
    long _has;
    string? _damaged;
    bool _clicked;                                                              // on the look that is marked

    /// <summary>The look that is marked, which the car in the room wears.</summary>
    public int Marked { get; private set; }

    /// <summary>looks: none for a car that can't be painted. damaged: why it isn't painted now. The one that the car has now is marked.</summary>
    public void Show(string title, string car, Look[] looks, long money, string? damaged, Palette palette)
    {
        (_looks, _has, _clicked, _damaged) = (looks, money, false, damaged);
        _cards.Clear();
        int rows = (looks.Length + Across - 1) / Across;
        float about = looks.Any(l => l.About != "") ? 24 : 0;
        var all = Begin(title, looks.Length == 0 ? 170 : 34 + rows * (High + Between) + 107 + about, money, palette);
        if (looks.Length == 0)
        {
            Say(all, 30, 40, Size.ShopCar, Color.White, car);
            Say(all, 30, 72, Size.Label, Chrome(palette), "This car can't be painted yet.");
            Keys(all, ("Esc", "B", "Leave"));
            return;
        }
        for (int i = 0; i < looks.Length; i++) _cards.Add(Make(all, i));
        float y = 34 + rows * (High + Between) + 2;
        (_name, _costs) = (Say(all, 30, y, Size.ShopLine, Color.White), Say(all, -30, y, Size.ShopLine, Color.White, right: true));
        _about = Say(all, 30, y + 32, Size.Small, Color.White);
        y += about;
        (_left, _rest) = (Say(all, 30, y + 32, Size.Small, Chrome(palette)), Say(all, -30, y + 32, Size.Small, Chrome(palette), right: true));
        (string, string, string)[] keys = [("Enter", "A", "Buy"), ("Esc", "B", "Leave")];
        _enter = looks.Length > 1 ? Keys(all, [("W A S D", "D-pad", "Choose"), .. keys])[1] : Keys(all, keys)[0];
        Mark(Math.Max(Array.FindIndex(looks, l => l.On), 0));
    }

    /// <summary>After a look was bought or put on, or the car was hit.</summary>
    public void Change(Look[] looks, long money, string? damaged)
    {
        (_looks, _has, _damaged) = (looks, money, damaged);
        ShowMoney(money);
        Mark(Marked);
    }

    /// <summary>What the keys and the pad do, and a click since the last time.</summary>
    public Order Press(KeyboardState keys, KeyboardState last, PadPress push)
    {
        int Pressed(params Key[] any) => any.Any(k => keys.IsKeyDown(k) && last.IsKeyUp(k)) ? 1 : 0;
        if (Pressed(Key.Escape) > 0 || push.B) return Order.Leave;
        if (_looks.Length == 0) return Order.None;
        if (_clicked)
        {
            _clicked = false;
            return Order.Paint;
        }
        int right = Math.Sign(push.Right + Pressed(Key.D, Key.Right) - Pressed(Key.A, Key.Left)), down = Math.Sign(push.Down + Pressed(Key.S, Key.Down) - Pressed(Key.W, Key.Up));
        if (right != 0) Mark((Marked + right + _looks.Length) % _looks.Length);
        if (down != 0 && Marked + down * Across is >= 0 and var to && to < _looks.Length) Mark(to);
        return Pressed(Key.Enter) > 0 || push.A ? Order.Paint : Order.None;
    }

    /// <summary>For tests: what can be read.</summary>
    internal string Seen => _looks.Length == 0 ? "no looks" : $"{MoneyShown}; {string.Join(' ', _looks.Select((l, i) => $"{(i == Marked ? ">" : "")}[{l.Name} {(_cards[i].Tag.Visible ? "Owned" : _cards[i].Price.Text)}]"))}; {_name.Text} {_costs.Text}; {_left.Text} {_rest.Text}; {Go} {(_enter.Parent!.Visible ? _enter.Text : "nothing")}";
    /// <summary>For tests: the middle of a card.</summary>
    internal Vector2 Middle(int look) => _cards[look].Mark is var m ? new((m.AbsoluteLeft + m.AbsoluteRight) / 2, (m.AbsoluteTop + m.AbsoluteBottom) / 2) : default;

    void Mark(int look)
    {
        Marked = look;
        for (int i = 0; i < _cards.Count; i++)
        {
            var (card, l, on) = (_cards[i], _looks[i], i == look);
            card.Mark.FillColor = Colors[on ? "orange" : "indigo"].Mid;
            card.Name.Color = on ? Ink : Color.White;
            card.Price.Color = on ? Ink : Yellow(Colors);
            (card.Price.Visible, card.Tag.Visible) = (!l.Owned, l.Owned);
        }
        var now = _looks[look];
        bool enough = now.Costs <= _has;
        (_name.Text, _about.Text) = (now.Name, now.About);
        _costs.Text = now.Owned ? "Owned" : Yen(now.Costs);
        _costs.Color = now.Owned ? Green : enough ? Yellow(Colors) : Red;
        _left.Color = _damaged != null && !now.On ? Red : Chrome(Colors);
        _left.Text = _damaged != null && !now.On ? _damaged : now.On ? "Your car has it now" : now.Owned ? "Putting it on again is free" : enough ? "Money left after this" : "You don't have enough money";
        _rest.Text = now.Owned || !enough || _damaged != null ? "" : Yen(_has - now.Costs);
        _enter.Text = now.Owned ? "Put on" : "Buy";
        _enter.Parent!.Visible = !now.On && enough && _damaged == null;
    }

    // ------------------------------------------------------------ what it is made of
    Card Make(ContainerRuntime all, int number)
    {
        var look = _looks[number];
        var card = new ContainerRuntime { X = Inside + number % Across * (Each + Between), Y = 34 + number / Across * (High + Between), Width = Each, Height = High };
        card.RollOver += (_, _) => { if (number != Marked) Mark(number); };
        card.Click += (_, _) => { Mark(number); _clicked = true; };
        all.AddChild(card);
        var mark = Fill(card, 0, Corner.Card, Ink);
        var name = Say(card, 12, 7, Size.Label, Color.White);
        name.Text = look.Name;
        var price = Say(card, -11, 8, Size.Small, Color.White, right: true);
        price.Text = Yen(look.Costs);
        var tag = Bare();
        (tag.Width, tag.WidthUnits, tag.Height) = (16, DimensionUnitType.RelativeToChildren, 21);
        tag.Anchor(Anchor.TopRight);
        (tag.X, tag.Y) = (-9, 6);
        card.AddChild(tag);
        Fill(tag, 0, Corner.Tag, Ink);
        Fill(tag, 2, Corner.TagInside, Green);
        var owned = Text(Size.Dial, Ink, "Owned");
        tag.AddChild(owned);
        owned.Anchor(Anchor.Center);
        var plate = Bare();
        (plate.X, plate.Y, plate.Width, plate.Height) = (9, 32, Each - 18, High - 41);
        card.AddChild(plate);
        Fill(plate, 0, Corner.Picture, CarPictures.Back(Colors));
        const float size = (Each - 26) / CarPictures.Wide;
        var picture = new SpriteRuntime { Texture = look.Picture, WidthUnits = DimensionUnitType.Absolute, HeightUnits = DimensionUnitType.Absolute, Width = CarPictures.Wide * size, Height = CarPictures.High * size };
        plate.AddChild(picture);
        picture.Anchor(Anchor.Center);
        return new(mark, name, price, tag);
    }
}
