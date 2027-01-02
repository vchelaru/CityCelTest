using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// What came in or was paid and isn't counted into the total on the screen yet, with the steps that show it. One for the game: the plate over the road and the plate of a shop
/// show the same count, so that it goes on where the player leaves a shop. Purse.Moved feeds it, so that nothing that earns or pays can leave it out.
/// </summary>
public sealed class MoneyCount
{
    Dashboard.GainSteps _steps;
    double _at = -1;

    /// <summary>So much came in, or below 0 was paid, and the purse has it already. 0: nothing shows, at once. tip: it came in as a tip.</summary>
    public void Add(long yen, bool tip = false) => _steps.Add(yen, tip);

    /// <summary>The steps up to this second of the game. Each plate that is drawn asks, and the second one of a frame changes nothing.</summary>
    public void To(double now)
    {
        _steps.Step(_at < 0 ? 0 : Math.Clamp(now - _at, 0, .1));
        _at = now;
    }

    public double Open => _steps.Open;
    public long Left => _steps.Left;
    /// <summary>The part of Left that is a tip.</summary>
    public long Tip => _steps.Tip;
    public bool Shows => _steps.Shows;
}

/// <summary>
/// The plate with the player's money, over the road and in a shop. For a gain or a cost it opens by a line, as wide as that line needs, before the line shows: "+¥2,550" in green,
/// "−¥1,216" in red. A tip has a second line under the pay that it came with: "+¥490 tip". The total above them is the money without what stands on the lines.
/// </summary>
sealed class MoneyPlate
{
    public const float Pad = 19;
    const float Up = 14, Gap = 3;
    readonly MoneyCount _count;
    readonly TextRuntime _money, _line, _tip;
    long _shown = -1, _shownLeft, _shownTip;
    float _lineWide;
    int _lines = 1;

    public ContainerRuntime Box { get; } = Panels.Bare();
    /// <summary>Arrange has to be asked: something in it changed, or it moves.</summary>
    public bool Moves { get; private set; } = true;

    public MoneyPlate(MoneyCount count, Palette colors)
    {
        _count = count;
        Box.Anchor(Anchor.TopRight);
        Panels.Panel(Box, Panels.Corner.Plate, colors);
        Box.AddChild(_money = Panels.Text(Panels.Size.Line, Color.White));
        Box.AddChild(_line = Panels.Text(Panels.Size.Line, Panels.Green));
        Box.AddChild(_tip = Panels.Text(Panels.Size.Line, Panels.Green));
        foreach (var text in new[] { _money, _line, _tip }) text.Anchor(Anchor.TopRight);
        _line.Visible = _tip.Visible = false;
    }

    /// <summary>has: what the purse holds. now: the second of the game.</summary>
    public void Show(long has, double now)
    {
        _count.To(now);
        long left = _count.Left, tip = _count.Tip, shows = has - left;
        bool line = _count.Shows;
        if (shows == _shown && left == _shownLeft && tip == _shownTip && line == _line.Visible) return;
        _money.Text = ShopPanel.Yen(_shown = shows);
        // also before it shows: the plate opens as wide as it needs
        if (left != 0) (_line.Text, _line.Color) = ((left > 0 ? "+" : "−") + ShopPanel.Yen(Math.Abs(left - tip)), left > 0 ? Panels.Green : Panels.Red);
        if (tip != 0) _tip.Text = $"+{ShopPanel.Yen(tip)} tip";
        if (_line.Visible != line) _line.Visible = line;
        if (_tip.Visible != (line && tip != 0)) _tip.Visible = line && tip != 0;
        (_shownLeft, _shownTip, Moves) = (left, tip, true);
    }

    /// <summary>Sizes the plate to its texts, which are 8 from the rim. The line's room opens and closes with the count.</summary>
    public void Arrange()
    {
        float open = MathHelper.SmoothStep(0, 1, (float)_count.Open);
        Moves = _count.Open > 0;                                            // it moves, or the line in it counts
        _lineWide = _count.Open > 0 ? Math.Max(_lineWide, Math.Max(_line.GetAbsoluteWidth(), _count.Tip != 0 ? _tip.GetAbsoluteWidth() : 0)) : 0;      // as wide as it was at most, so that nothing twitches while it counts
        _lines = _count.Open > 0 ? Math.Max(_lines, _count.Tip != 0 ? 2 : 1) : 1;               // and as high
        float wm = _money.GetAbsoluteWidth(), hm = _money.GetAbsoluteHeight();
        float sums = wm + Math.Max(_lineWide - wm, 0) * open;
        (Box.Width, Box.Height) = (sums + 2 * Pad, hm + 2 * Up + (Gap + hm) * _lines * open);
        (_money.X, _money.Y, _line.X, _line.Y, _tip.X, _tip.Y) = (-Pad, Up, -Pad, Up + hm + Gap, -Pad, Up + 2 * (hm + Gap));
    }

    /// <summary>For tests: the money on the screen, and the line under it while that shows.</summary>
    public string Shown => _money.Text + (_line.Visible ? " " + _line.Text : "") + (_tip.Visible ? " " + _tip.Text : "");
}
