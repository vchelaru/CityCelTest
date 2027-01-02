using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>The player's money as the price tag of a delivery. What comes in prints out under it as a receipt, stands still,
/// counts down to nothing while the money counts up, and goes back in.</summary>
sealed class PriceTag
{
    /// <summary>Seconds: the receipt comes out or goes in, stands still, and counts over.</summary>
    internal const double Moves = .22, Waits = 1, Counts = 1;
    /// <summary>Degrees the tag is turned, as a slip that was put down by hand. 0 keeps its letters on whole pixels.</summary>
    internal static float Turn = 1.5f;
    const float High = 44, Line = 2.5f, ReceiptTop = 40, ReceiptHigh = 52, Tooth = 12, Inside = 12;
    static readonly Color String = new(0xC8, 0x9F, 0x6B);

    public readonly ContainerRuntime All = Bare();
    readonly RectangleRuntime _tag;
    readonly ContainerRuntime _slot = Bare(), _receipt = Bare();
    readonly PolygonRuntime _paper = new() { IsFilled = true, FillColor = Color.White, Color = Color.White };
    readonly RectangleRuntime[] _sides = new RectangleRuntime[2];
    readonly TextRuntime _money = Round(31, PaperInk), _gain = Round(23, Seal);
    long _has, _shownMoney = -1, _coming, _shownGain;
    double _gainAt, _last = -1;
    float _out;                                                                 // how far the receipt is out: 0 not at all, 1 all of it

    public PriceTag()
    {
        (All.Width, All.Height) = (10, 10);
        // the receipt first, so that the tag lies on it: it comes out of a slot behind the middle of the tag
        _slot.ClipsChildren = true;
        _slot.Anchor(Anchor.TopRight);
        (_slot.X, _slot.Y, _slot.Height, _slot.Visible) = (-14, High / 2, ReceiptTop + ReceiptHigh, false);
        All.AddChild(_slot);
        _slot.AddChild(_receipt);
        _receipt.Height = ReceiptHigh;
        _receipt.AddChild(_paper);
        for (int i = 0; i < 2; i++)
        {
            _receipt.AddChild(_sides[i] = new RectangleRuntime { Width = Line, Height = ReceiptHigh - Tooth / 2, IsFilled = true, FillColor = PaperInk, StrokeWidth = 0 });
            if (i == 1) _sides[i].Anchor(Anchor.TopRight);
        }
        _receipt.AddChild(_gain);
        _gain.Anchor(Anchor.TopRight);
        (_gain.X, _gain.Y) = (-Inside - Line, 8);

        _tag = Slip(6);
        (_tag.CustomRadiusTopLeft, _tag.CustomRadiusBottomLeft, _tag.Height, _tag.Rotation) = (22, 22, High, Turn);
        _tag.Anchor(Anchor.TopRight);
        All.AddChild(_tag);
        var hole = new CircleRuntime { Width = 14, Height = 14, IsFilled = true, FillColor = PaperInk, StrokeColor = String, StrokeWidth = 3 };
        _tag.AddChild(hole);
        hole.Anchor(Anchor.Left);
        hole.X = 13;
        _tag.AddChild(_money);
        _money.Anchor(Anchor.Right);
        (_money.X, _money.Y) = (-16, -1);
    }

    /// <summary>What the player has.</summary>
    public long Money { set => _has = value; }

    /// <summary>So much came in, and the purse has it already. 0: nothing is coming any more, at once.</summary>
    public void Gain(long yen)
    {
        (_coming, _gainAt) = (yen == 0 ? 0 : _shownGain + yen, -1);
        if (yen == 0) _out = 0;
    }

    /// <summary>For tests: the money on the screen, and what came in while that shows.</summary>
    internal string Shown => _money.Text + (_slot.Visible ? " " + _gain.Text : "");

    public void Show(double now)
    {
        double passed = _last < 0 ? 0 : now - _last;
        _last = now;
        long left = 0;
        if (_coming > 0)
        {
            if (_gainAt < 0) _gainAt = now;
            double counted = (now - _gainAt - Moves - Waits) / Counts;
            left = counted >= 1 ? 0 : (long)Math.Ceiling(_coming * (1 - Math.Max(counted, 0)));
            if (left == 0) _coming = 0;
        }
        float to = Math.Clamp(_out + (float)(passed / Moves) * (left > 0 ? 1 : -1), 0, 1);
        long shows = _has - left;
        if (shows == _shownMoney && left == _shownGain && to == _out && _slot.Visible == to > 0) return;
        if (shows != _shownMoney)
        {
            _money.Text = ShopPanel.Yen(_shownMoney = shows);
            float wide = MathF.Ceiling(Wide(_money)) + 38 + 16 + 2 * Line;
            _tag.Width = left > 0 ? Math.Max(_tag.Width, wide) : wide;          // a 1 is narrower than a 0, and the tag doesn't twitch while it counts
        }
        if (left != _shownGain)
        {
            _gain.Text = "+" + ShopPanel.Yen(left);                             // also at 0: with that it goes back in
            if (left > _shownGain) Cut(MathF.Ceiling(Wide(_gain)) + 2 * (Inside + Line));      // as wide as the most it shows, so that it doesn't shrink while it counts
            _shownGain = left;
        }
        _out = to;
        if (_slot.Visible != to > 0) _slot.Visible = to > 0;
        float eased = 1 - MathF.Pow(1 - to, 3);                                 // fast out and slow to rest, and the same backwards
        _receipt.Y = MathF.Round(ReceiptTop - High / 2 - (1 - eased) * (ReceiptTop - High / 2 + ReceiptHigh));
    }

    /// <summary>In Gum's units, whatever the window's size.</summary>
    static float Wide(TextRuntime text) => text.GetAbsoluteWidth();

    /// <summary>The paper of the receipt this wide, torn off below.</summary>
    void Cut(float wide)
    {
        (_slot.Width, _receipt.Width) = (wide + 1, wide);                   // the slot cuts off at whole pixels
        int teeth = Math.Max((int)MathF.Round(wide / Tooth), 1);
        float each = wide / teeth, low = ReceiptHigh, up = ReceiptHigh - Tooth / 2;
        var points = new List<System.Numerics.Vector2> { new(0, 0), new(wide, 0), new(wide, up) };
        for (int i = teeth - 1; i >= 0; i--)
        {
            points.Add(new((i + .5f) * each, low));
            points.Add(new(i * each, up));
        }
        points.Add(new(0, 0));
        _paper.SetPoints(points.ToArray());
    }
}
