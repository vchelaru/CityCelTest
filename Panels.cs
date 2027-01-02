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
    /// <summary>Seconds of a gain: the money plate opens and closes, the line stands, it is counted over.</summary>
    public const double GainGrows = .25, GainWaits = 2, GainCounts = 1;
    /// <summary>How much of a bar's width its white part grows in a second, into what was paid for.</summary>
    public const double BarFills = .3;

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

    /// <summary>
    /// A few words over the drive: the rim of the dials around lines of white text, as wide as they are, in the middle of the screen this far from the top. Hidden at first.
    /// widest: a longer line is broken.
    /// </summary>
    public static (ContainerRuntime All, TextRuntime[] Lines) Plate(int lines, int size, float top, Palette colors, float widest = 0)
    {
        var all = Bare();
        (all.Width, all.WidthUnits, all.Height, all.HeightUnits) = (38, DimensionUnitType.RelativeToChildren, 28, DimensionUnitType.RelativeToChildren);
        all.Anchor(Anchor.Top);
        all.Y = top;
        all.Visible = false;
        Panel(all, 12, colors);
        var stack = Bare();
        (stack.Width, stack.WidthUnits, stack.Height, stack.HeightUnits) = (0, DimensionUnitType.RelativeToChildren, 0, DimensionUnitType.RelativeToChildren);
        (stack.ChildrenLayout, stack.StackSpacing) = (ChildrenLayout.TopToBottomStack, 3);
        stack.Anchor(Anchor.Center);
        all.AddChild(stack);
        var texts = new TextRuntime[lines];
        for (int i = 0; i < lines; i++)
        {
            texts[i] = Text(size, Color.White);
            if (widest > 0) texts[i].MaxWidth = widest;
            stack.AddChild(texts[i]);
        }
        return (all, texts);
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
