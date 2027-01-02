using Gum;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>What the panels of the talks, the quests and the cars are made of, in Gum: navy with the rim of the dials.</summary>
static class Panels
{
    public static readonly Color Ink = new(26, 28, 44);
    public const string Latin = "Arial", Japanese = "Noto Sans JP";             // the second comes with the game, see Font/Font.targets

    /// <summary>Starts Gum, before anything is made with it. Its units are 1/720 of the window's height.</summary>
    public static void Start(Game game)
    {
        if (GumService.Default.IsInitialized) return;
        TextRuntime.UseFontOversampling = true;                                 // sharp numbers when the window is enlarged
        GumService.Default.Initialize(game);
        // shapes and text come in turns in the dials and the key hints, and each change is a draw: Gum puts what doesn't overlap together, for the same pixels
        RenderingLibrary.Graphics.Renderer.SiblingOrdering = RenderingLibrary.Graphics.BatchKeyGroupedOrderer.Instance;
        RenderingLibrary.Graphics.Renderer.TextureFilter = Microsoft.Xna.Framework.Graphics.TextureFilter.Linear;          // the pictures of the cars are drawn smaller than they are
        GumService.Default.EnableZoomToWindow(defaultZoom: game.GraphicsDevice.PresentationParameters.BackBufferHeight / 720f);
    }

    /// <summary>A container that lets the mouse through.</summary>
    public static ContainerRuntime Bare() => new() { HasEvents = false };

    public static RectangleRuntime Fill(ContainerRuntime parent, float inside, float round, Color color)
    {
        var r = new RectangleRuntime { CornerRadius = round, IsFilled = true, FillColor = color, StrokeWidth = 0 };
        r.Dock(Dock.Fill);
        (r.Width, r.Height) = (-2 * inside, -2 * inside);
        parent.AddChild(r);
        return r;
    }

    /// <summary>The rim of the dials around a box.</summary>
    public static void Panel(ContainerRuntime parent, float round, Palette colors)
    {
        Fill(parent, 0, round, Ink);
        Fill(parent, 4, round - 3, colors["chrome"].Mid);
        Fill(parent, 9, round - 7, Ink);
        Fill(parent, 11, round - 8, colors["indigo"].Shade);
    }

    /// <summary>What a key does now, in the middle at the bottom, this far from the edge. Hidden at first.</summary>
    public static (ContainerRuntime All, ContainerRuntime Key, TextRuntime Text) Prompt(string keyName, float bottom, Palette colors, string words = "")
    {
        var all = Bare();
        (all.Width, all.WidthUnits, all.Height) = (44, DimensionUnitType.RelativeToChildren, 52);
        all.Anchor(Anchor.Bottom);
        all.Y = -bottom;
        all.Visible = false;
        Panel(all, 12, colors);
        var line = Bare();
        (line.Width, line.WidthUnits, line.Height) = (0, DimensionUnitType.RelativeToChildren, 28);
        (line.ChildrenLayout, line.StackSpacing) = (ChildrenLayout.LeftToRightStack, 10);
        line.Anchor(Anchor.Center);
        all.AddChild(line);
        var key = Bare();
        (key.Width, key.WidthUnits, key.Height) = (20, DimensionUnitType.RelativeToChildren, 28);
        line.AddChild(key);
        Fill(key, 0, 7, colors["yellow"].Mid);
        var name = Text(18, Ink, keyName);
        name.Anchor(Anchor.Center);
        key.AddChild(name);
        var text = Text(21, Color.White, words);
        text.Y = 2;
        line.AddChild(text);
        return (all, key, text);
    }

    /// <summary>Another name on the key of a prompt.</summary>
    public static void Name(ContainerRuntime key, string name) => key.Children.OfType<TextRuntime>().First().Text = name;

    /// <summary>An orange tab over the upper edge of a box, as wide as its text.</summary>
    public static TextRuntime Tab(ContainerRuntime parent, float x, float y, int size, Palette colors)
    {
        var tab = Bare();
        (tab.X, tab.Y, tab.Width, tab.WidthUnits, tab.Height) = (x, y, 48, DimensionUnitType.RelativeToChildren, size + 20);
        parent.AddChild(tab);
        Fill(tab, 0, 10, Ink);
        Fill(tab, 4, 7, colors["orange"].Mid);
        var text = Text(size, Ink);
        tab.AddChild(text);
        text.Anchor(Anchor.Center);
        return text;
    }

    /// <summary>Of money that came in.</summary>
    public static readonly Color Earned = new(120, 214, 150);
    static readonly System.Text.RegularExpressions.Regex Amount = new(@"¥\d+(,\d{3})*"), Marks = new(@"\[/?(Color|IsBold|Font|FontSize)[^\]]*\]");
    /// <summary>The line with every amount of money in it, such as ¥1,500, bold and in this color (Gum's BBCode), so that nobody who writes a line has to mark one.</summary>
    public static string Money(string text, Color color) => text.Contains('¥') ? Amount.Replace(text, $"[Color=0x{color.R:X2}{color.G:X2}{color.B:X2}][IsBold=true]$0[/IsBold][/Color]") : text;
    /// <summary>The line as it was written, for tests.</summary>
    public static string Plain(string? text) => text == null ? "" : text.Contains('[') ? Marks.Replace(text, "") : text;

    // ------------------------------------------------------------ the paper of a delivery job: slips, tags, receipts and a red seal
    public static readonly Color Paper = new(0xFB, 0xF3, 0xDC), PaperInk = new(0x2B, 0x2A, 0x33), Seal = new(0xD8, 0x36, 0x2B), Rule = new(0xC5, 0xDF, 0xEA), Marker = new(0xFF, 0xE3, 0x6E);
    static readonly Color Shadow = new Color(25, 20, 45) * .42f;
    /// <summary>The fonts of the paper, both with Japanese letters and both with the game, see Font/Font.targets: what the interface says, and what people say.</summary>
    public const string RoundFont = "Zen Maru Gothic", HandFont = "Klee One";
    /// <summary>How much larger than its line an amount of money in a line of paper is written.</summary>
    const float AmountLarger = 1.18f;

    /// <summary>A slip of paper: the ink line around it and its hard shadow, which keep it readable on pale walls.</summary>
    public static RectangleRuntime Slip(float round = 5) => new()
    {
        CornerRadius = round, IsFilled = true, FillColor = Paper, StrokeColor = PaperInk, StrokeWidth = 2.5f,
        HasDropshadow = true, DropshadowOffsetX = 5, DropshadowOffsetY = 6, DropshadowBlur = 0, DropshadowColor = Shadow,
    };

    /// <summary>Words of the interface on paper.</summary>
    public static TextRuntime Round(int size, Color color, string text = "")
    {
        var made = Text(size, color, text);
        made.Font = RoundFont;
        return made;
    }

    /// <summary>The line with every amount of money in it as paper shows it: in the red of the seal, in the font of the interface and larger than a line of this size.</summary>
    public static string PaperMoney(string text, int size) => text.Contains('¥')
        ? Amount.Replace(text, $"[Color=0x{Seal.R:X2}{Seal.G:X2}{Seal.B:X2}][Font={RoundFont}][FontSize={(int)MathF.Round(size * AmountLarger)}]$0[/FontSize][/Font][/Color]") : text;

    /// <summary>
    /// How wide the widest line of a text is drawn, and at which scale of its font. Gum wraps and measures a text with the font of its size,
    /// but draws it with the font that it makes for the size of the window, whose letters are a little wider or narrower: a line that fits by Gum's width can end outside.
    /// </summary>
    public static (float Width, float Scale) Drawn(TextRuntime text)
    {
        var shown = (RenderingLibrary.Graphics.Text)text.RenderableComponent;
        float scale = ((RenderingLibrary.Graphics.IText)shown).FontScale;
        if (scale == text.FontScale || shown.BitmapFont is not { } font) return (shown.WrappedTextWidth, scale);          // its own font is drawn
        return (shown.WrappedText.Select(l => font.MeasureString(l.TrimEnd())).DefaultIfEmpty().Max() * scale, scale);
    }

    public static TextRuntime Text(int size, Color color, string text = "") => new()
    {
        Font = Latin, IsBold = true, FontSize = size, Color = color, Text = text,
        WidthUnits = DimensionUnitType.RelativeToChildren, HeightUnits = DimensionUnitType.RelativeToChildren, Width = 0, Height = 0,
    };
}
