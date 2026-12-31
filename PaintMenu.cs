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

/// <summary>What the paint shop shows over its room: a card with a picture for every look, what the marked one costs, and the player's money. Drawn with Gum, in the units and colors of the dashboard.</summary>
public sealed class PaintMenu
{
    public enum Order { None, Paint, Leave }
    /// <summary>For one look: what a card shows. Costs: 0 when it is the player's. On: the car has it now.</summary>
    public readonly record struct Look(string Name, int Costs, bool Owned, bool On, Texture2D? Picture);

    const int Across = 2;
    const float Each = 212, High = 142, Between = 10, Edge = 14, Inside = 26, Wide = Across * (Each + Between) - Between;
    static readonly Color Green = new(120, 214, 150), Red = new(240, 120, 124);

    sealed record Card(RectangleRuntime Mark, TextRuntime Name, TextRuntime Price, ContainerRuntime Tag);
    readonly ContainerRuntime _root = Bare();
    readonly List<Card> _cards = [];
    readonly List<GraphicalUiElement> _hidden = [];
    Look[] _looks = [];
    Palette _palette = null!;
    TextRuntime _money = null!, _name = null!, _costs = null!, _left = null!, _rest = null!, _enter = null!;
    long _has;
    bool _clicked;                                                              // on the look that is marked

    /// <summary>After the dashboard, which starts Gum.</summary>
    public PaintMenu()
    {
        _root.Dock(Dock.Fill);
        _root.Visible = false;
        _root.AddToRoot();
    }

    /// <summary>How much of a window of this shape is covered by the panel, from the right.</summary>
    public static float Part(float aspect) => (Wide + 2 * Inside + Edge) / (720 * aspect);
    public bool Open => _root.Visible;
    /// <summary>The look that is marked, which the car in the room wears.</summary>
    public int Marked { get; private set; }

    static string Yen(long amount) => "¥" + amount.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>looks: none for a car that can't be painted. The one that the car has now is marked.</summary>
    public void Show(string car, Look[] looks, long money, Palette palette)
    {
        (_palette, _looks, _has, _clicked) = (palette, looks, money, false);
        for (int i = _root.Children.Count - 1; i >= 0; i--) ((GraphicalUiElement)_root.Children[i]).Parent = null;
        _cards.Clear();
        _root.Visible = true;
        MakeMoney();
        int rows = (looks.Length + Across - 1) / Across;
        var all = new ContainerRuntime { Width = Wide + 2 * Inside, Height = looks.Length == 0 ? 170 : 34 + rows * (High + Between) + 107 };       // takes the mouse, so that it is for nothing behind it
        all.Anchor(Anchor.TopRight);
        (all.X, all.Y) = (-Edge, 112);
        _root.AddChild(all);
        Panel(all, 16, palette);
        Tab(all, 22, -22, 24, palette).Text = "Paint shop";
        if (looks.Length == 0)
        {
            Say(all, 30, 40, 22, Color.White, car);
            Say(all, 30, 72, 17, palette["chrome"].Mid, "This car can't be painted yet.");
            Keys(all, ("Esc", "Leave"));
            return;
        }
        for (int i = 0; i < looks.Length; i++) _cards.Add(Make(all, i));
        float y = 34 + rows * (High + Between) + 2;
        (_name, _costs) = (Say(all, 30, y, 25, Color.White), Say(all, -30, y, 25, Color.White, right: true));
        (_left, _rest) = (Say(all, 30, y + 32, 15, palette["chrome"].Mid), Say(all, -30, y + 32, 15, palette["chrome"].Mid, right: true));
        _enter = Keys(all, ("W A S D", "Choose"), ("Enter", "Buy"), ("Esc", "Leave"))[1];
        Mark(Array.FindIndex(looks, l => l.On));
    }

    /// <summary>After a look was bought or put on.</summary>
    public void Change(Look[] looks, long money)
    {
        (_looks, _has) = (looks, money);
        _money.Text = Yen(money);
        Mark(Marked);
    }

    public void Close() => _root.Visible = false;

    /// <summary>What the keys do, and a click since the last time.</summary>
    public Order Press(KeyboardState keys, KeyboardState last)
    {
        int Pressed(params Key[] any) => any.Any(k => keys.IsKeyDown(k) && last.IsKeyUp(k)) ? 1 : 0;
        if (Pressed(Key.Escape) > 0) return Order.Leave;
        if (_looks.Length == 0) return Order.None;
        if (_clicked)
        {
            _clicked = false;
            return Order.Paint;
        }
        int right = Pressed(Key.D, Key.Right) - Pressed(Key.A, Key.Left), down = Pressed(Key.S, Key.Down) - Pressed(Key.W, Key.Up);
        if (right != 0) Mark((Marked + right + _looks.Length) % _looks.Length);
        if (down != 0 && Marked + down * Across is >= 0 and var to && to < _looks.Length) Mark(to);
        return Pressed(Key.Enter) > 0 ? Order.Paint : Order.None;
    }

    /// <summary>Over the room, and without the rest of what Gum shows.</summary>
    public void Draw(GameTime time)
    {
        foreach (var e in GumService.Default.Root.Children.OfType<GraphicalUiElement>()) if (e != _root && e.Visible) _hidden.Add(e);
        foreach (var e in _hidden) e.Visible = false;
        GumService.Default.Update(time);
        GumService.Default.Draw();
        foreach (var e in _hidden) e.Visible = true;
        _hidden.Clear();
    }

    /// <summary>For tests: what can be read.</summary>
    internal string Seen => _looks.Length == 0 ? "no looks" : $"{_money.Text}; {string.Join(' ', _looks.Select((l, i) => $"{(i == Marked ? ">" : "")}[{l.Name} {(_cards[i].Tag.Visible ? "Owned" : _cards[i].Price.Text)}]"))}; {_name.Text} {_costs.Text}; {_left.Text} {_rest.Text}; Enter {_enter.Text}";
    /// <summary>For tests: the middle of a card.</summary>
    internal Vector2 Middle(int look) => _cards[look].Mark is var m ? new((m.AbsoluteLeft + m.AbsoluteRight) / 2, (m.AbsoluteTop + m.AbsoluteBottom) / 2) : default;

    void Mark(int look)
    {
        Marked = look;
        for (int i = 0; i < _cards.Count; i++)
        {
            var (card, l, on) = (_cards[i], _looks[i], i == look);
            card.Mark.FillColor = _palette[on ? "orange" : "indigo"].Mid;
            card.Name.Color = on ? Ink : Color.White;
            card.Price.Color = on ? Ink : _palette["yellow"].Mid;
            (card.Price.Visible, card.Tag.Visible) = (!l.Owned, l.Owned);
        }
        var now = _looks[look];
        bool enough = now.Costs <= _has;
        _name.Text = now.Name;
        _costs.Text = now.Owned ? "Owned" : Yen(now.Costs);
        _costs.Color = now.Owned ? Green : enough ? _palette["yellow"].Mid : Red;
        _left.Text = now.On ? "Your car has it now" : now.Owned ? "Putting it on again is free" : enough ? "Money left after this" : "You don't have enough money";
        _rest.Text = now.Owned || !enough ? "" : Yen(_has - now.Costs);
        _enter.Text = now.Owned ? "Put on" : "Buy";
        _enter.Parent!.Visible = !now.On && enough;
    }

    // ------------------------------------------------------------ what it is made of
    Card Make(ContainerRuntime all, int number)
    {
        var look = _looks[number];
        var card = new ContainerRuntime { X = Inside + number % Across * (Each + Between), Y = 34 + number / Across * (High + Between), Width = Each, Height = High };
        card.RollOver += (_, _) => { if (number != Marked) Mark(number); };
        card.Click += (_, _) => { Mark(number); _clicked = true; };
        all.AddChild(card);
        var mark = Fill(card, 0, 10, Ink);
        var name = Say(card, 12, 7, 17, Color.White);
        name.Text = look.Name;
        var price = Say(card, -11, 8, 15, Color.White, right: true);
        price.Text = Yen(look.Costs);
        var tag = Bare();
        (tag.Width, tag.WidthUnits, tag.Height) = (16, DimensionUnitType.RelativeToChildren, 21);
        tag.Anchor(Anchor.TopRight);
        (tag.X, tag.Y) = (-9, 6);
        card.AddChild(tag);
        Fill(tag, 0, 6, Ink);
        Fill(tag, 2, 4, Green);
        var owned = Text(13, Ink, "Owned");
        tag.AddChild(owned);
        owned.Anchor(Anchor.Center);
        var plate = Bare();
        (plate.X, plate.Y, plate.Width, plate.Height) = (9, 32, Each - 18, High - 41);
        card.AddChild(plate);
        Fill(plate, 0, 7, CarPictures.Back(_palette));
        const float size = (Each - 26) / CarPictures.Wide;
        var picture = new SpriteRuntime { Texture = look.Picture, WidthUnits = DimensionUnitType.Absolute, HeightUnits = DimensionUnitType.Absolute, Width = CarPictures.Wide * size, Height = CarPictures.High * size };
        plate.AddChild(picture);
        picture.Anchor(Anchor.Center);
        return new(mark, name, price, tag);
    }

    void MakeMoney()
    {
        var all = Bare();
        (all.Width, all.WidthUnits, all.Height) = (40, DimensionUnitType.RelativeToChildren, 52);
        all.Anchor(Anchor.TopRight);
        (all.X, all.Y) = (-Edge, Edge);
        _root.AddChild(all);
        Panel(all, 12, _palette);
        var line = Row(all, 30, 12);
        line.Anchor(Anchor.Center);
        Say(line, 0, 8, 15, _palette["yellow"].Mid).Text = "Your money";
        _money = Say(line, 0, 1, 25, Color.White);
        _money.Text = Yen(_has);
    }

    static ContainerRuntime Row(ContainerRuntime parent, float high, float between)
    {
        var row = Bare();
        (row.Width, row.WidthUnits, row.Height, row.ChildrenLayout, row.StackSpacing) = (0, DimensionUnitType.RelativeToChildren, high, ChildrenLayout.LeftToRightStack, between);
        parent.AddChild(row);
        return row;
    }

    /// <summary>right: x counts from the right edge, where the text ends.</summary>
    static TextRuntime Say(ContainerRuntime to, float x, float y, int size, Color color, string text = "", bool right = false)
    {
        var said = Text(size, color, text);
        if (right) said.Anchor(Anchor.TopRight);
        (said.X, said.Y) = (x, y);
        to.AddChild(said);
        return said;
    }

    /// <summary>The keys as KeyHints has them, beside each other below everything. Returns what they do.</summary>
    TextRuntime[] Keys(ContainerRuntime all, params (string Key, string Text)[] keys)
    {
        var line = Row(all, 24, 18);
        line.Anchor(Anchor.Bottom);
        line.Y = -22;
        return Array.ConvertAll(keys, k =>
        {
            var one = Row(line, 24, 8);
            var cap = Bare();
            (cap.Width, cap.WidthUnits, cap.Height) = (14, DimensionUnitType.RelativeToChildren, 24);
            one.AddChild(cap);
            Fill(cap, -2.5f, 7, Ink);
            Fill(cap, 0, 5, _palette["chrome"].Mid);
            var letters = Text(16, Ink, k.Key);
            letters.Anchor(Anchor.Center);
            cap.AddChild(letters);
            return Say(one, 0, 2, 17, Color.White, k.Text);
        });
    }
}
