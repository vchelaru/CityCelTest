using System.Globalization;
using Gum;
using Gum.DataTypes;
using Gum.Managers;
using Gum.Wireframe;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>What all shops have in common on the screen: a panel on the right over their scene, and the player's money above it. Drawn with Gum, in the units and colors of the dashboard.</summary>
public abstract class ShopPanel
{
    protected const float Edge = 14, Inside = 26, Wide = 434;
    protected internal static readonly Color Green = new(120, 214, 150), Red = new(240, 120, 124);
    readonly ContainerRuntime _root = Bare();
    readonly List<GraphicalUiElement> _hidden = [];
    readonly List<(TextRuntime Letters, string Key, string Button)> _caps = [];
    bool _buttons;
    readonly MoneyCount _count;
    MoneyPlate? _money;
    long _has;
    double _drawn = -1;
    protected Palette Colors { get; private set; } = null!;

    /// <summary>After the dashboard, which starts Gum.</summary>
    protected ShopPanel(MoneyCount count)
    {
        _count = count;
        _root.Dock(Dock.Fill);
        _root.Visible = false;
        _root.AddToRoot();
    }

    /// <summary>How much of a window of this shape is covered by the panel, from the right.</summary>
    public static float Part(float aspect) => (Wide + 2 * Inside + Edge) / (720 * aspect);
    public bool Open => _root.Visible;
    public void Close() => _root.Visible = false;

    /// <summary>The gamepad was used last, so the caps name its buttons.</summary>
    public bool Buttons
    {
        set
        {
            if (value == _buttons) return;
            _buttons = value;
            foreach (var (letters, key, button) in _caps) letters.Text = value ? button : key;
        }
    }
    /// <summary>For tests: what the cap for paying says.</summary>
    private protected string Go => _caps.First(c => c.Key == "Enter").Letters.Text!;

    internal static string Yen(long amount) => Stories.Story.Money(amount);
    /// <summary>What the purse holds. The plate shows it without what still counts, see MoneyPlate.</summary>
    protected void ShowMoney(long money) => _has = money;
    /// <summary>For tests: the money on the plate, and under it what was paid while that shows.</summary>
    private protected string MoneyShown => _money!.Shown;
    /// <summary>For tests: the second of the game in which the panel was drawn last.</summary>
    internal double Drawn => _drawn;
    /// <summary>For tests: how high the money's plate is.</summary>
    internal float MoneyHigh => _money!.Box.GetAbsoluteHeight();

    /// <summary>What moves in the panel by itself, each frame it is drawn.</summary>
    protected virtual void Step(double seconds) { }

    /// <summary>An empty panel with its title. It takes the mouse, so that it is for nothing behind it. money: null where nothing is paid for.</summary>
    protected ContainerRuntime Begin(string title, float high, long? money, Palette colors)
    {
        Colors = colors;
        for (int i = _root.Children.Count - 1; i >= 0; i--) ((GraphicalUiElement)_root.Children[i]).Parent = null;
        _root.Visible = true;
        _caps.Clear();
        _money = null;
        if (money is { } has)
        {
            // the plate of the dashboard, which a shop hides, with the same count
            _money = new(_count, colors);
            (_money.Box.X, _money.Box.Y) = (-Edge, Edge);
            _root.AddChild(_money.Box);
            ShowMoney(has);
        }
        var all = new ContainerRuntime { Width = Wide + 2 * Inside, Height = high };
        all.Anchor(Anchor.TopRight);
        (all.X, all.Y) = (-Edge, 112);
        _root.AddChild(all);
        Panel(all, 16, colors);
        Tab(all, 22, -22, 24, colors).Text = title;
        return all;
    }

    /// <summary>Over the scene, and without the rest of what Gum shows.</summary>
    public void Draw(GameTime time)
    {
        foreach (var e in GumService.Default.Root.Children.OfType<GraphicalUiElement>()) if (e != _root && e.Visible) _hidden.Add(e);
        foreach (var e in _hidden) e.Visible = false;
        double now = time.TotalGameTime.TotalSeconds;
        Step(_drawn < 0 ? 0 : Math.Clamp(now - _drawn, 0, .1));
        _drawn = now;
        _money?.Show(_has, now);
        if (_money is { Moves: true }) _money.Arrange(0);
        Hud.Update(time);
        Hud.Windows();
        foreach (var e in _hidden) e.Visible = true;
        _hidden.Clear();
    }

    protected static ContainerRuntime Row(ContainerRuntime parent, float high, float between)
    {
        var row = Bare();
        (row.Width, row.WidthUnits, row.Height, row.ChildrenLayout, row.StackSpacing) = (0, DimensionUnitType.RelativeToChildren, high, ChildrenLayout.LeftToRightStack, between);
        parent.AddChild(row);
        return row;
    }

    /// <summary>right: x counts from the right edge, where the text ends.</summary>
    protected static TextRuntime Say(ContainerRuntime to, float x, float y, int size, Color color, string text = "", bool right = false)
    {
        var said = Text(size, color, text);
        if (right) said.Anchor(Anchor.TopRight);
        (said.X, said.Y) = (x, y);
        to.AddChild(said);
        return said;
    }

    /// <summary>The keys as KeyHints has them, or the buttons of the gamepad, beside each other below everything. Returns what they do.</summary>
    protected TextRuntime[] Keys(ContainerRuntime all, params (string Key, string Button, string Text)[] keys)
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
            Fill(cap, 0, 5, Colors["chrome"].Mid);
            var letters = Text(16, Ink, _buttons ? k.Button : k.Key);
            _caps.Add((letters, k.Key, k.Button));
            letters.Anchor(Anchor.Center);
            cap.AddChild(letters);
            return Say(one, 0, 2, 17, Color.White, k.Text);
        });
    }
}
