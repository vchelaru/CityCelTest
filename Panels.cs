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
    // The values of UI-STYLE.md. No other file of the interface writes a color, a text size, a corner or a time: InterfaceValueTests.
    public static readonly Color Ink = new(26, 28, 44), Green = new(120, 214, 150), Red = new(240, 120, 124);
    /// <summary>Not in the guide yet: the text of a quest that is over, in the list.</summary>
    public static readonly Color Pale = new(160, 170, 200);
    public static Color Navy(Palette colors) => colors["indigo"].Shade;
    public static Color Blue(Palette colors) => colors["indigo"].Mid;
    public static Color Chrome(Palette colors) => colors["chrome"].Mid;
    public static Color Orange(Palette colors) => colors["orange"].Mid;
    public static Color Yellow(Palette colors) => colors["yellow"].Mid;

    /// <summary>Text sizes.</summary>
    public static class Size
    {
        public const int Title = 44, Story = 27, Row = 24, Line = 21, Label = 17, Small = 15, Dial = 13;
        // not the guide's yet, see its list "To bring in line"
        public const int Loading = 30, Asked = 26, ShopLine = 25, RowNow = 23, Speaker = 22, ShopCar = 22, Answer = 22, Letter = 20, WrapUp = 19,
            PromptKey = 18, Step = 18, JoinRow = 18, SliderTab = 18, AnswerSmall = 18, HintWords = 16, ShopKey = 16, Far = 16, Goal = 16, SliderValue = 16,
            North = 12, Space = 11;
        // instruments
        public const int Gear = 37;
    }

    /// <summary>How round a corner is.</summary>
    public static class Corner
    {
        public const float Window = 16, Plate = 12, Row = 10, Tab = 10, Bar = 8, Cap = 5;
        // not the guide's yet, see its list "To bring in line"
        public const float Talk = 14, Sliders = 14, Loading = 13, Card = 10, QuestRow = 9, AnswerEdge = 8, Answer = 7, Badge = 7, Picture = 7, Letter = 7, PromptKey = 7,
            TimeBar = 7, TimeLeft = 3, Tag = 6, TagInside = 3, Gauge = 5, GaugeInside = 3, BarEnd = 3;
        // instruments
        public const float GearBadge = 8, Lamp = 5, MirrorStem = 6;
    }

    /// <summary>Seconds a notice stays unless its caller asks for more, and a wrap-up.</summary>
    public const float NoticeFor = 5, TellFor = 6;
    /// <summary>Story text appears at this speed.</summary>
    public const int LettersASecond = 45;
    public const string Latin = "Arial", Japanese = "Noto Sans JP";             // the second comes with the game, see Font/Font.targets
    /// <summary>Seconds of a gain: the money plate opens and closes, the line stands, it is counted over.</summary>
    public const double GainGrows = .25, GainWaits = 2, GainCounts = 1;
    /// <summary>How much of a bar's width its white part grows in a second, into what was paid for.</summary>
    public const double BarFills = .3;

    /// <summary>The sign for the next turn and its chevrons on the road (TurnSign.cs).</summary>
    public static class Turn
    {
        /// <summary>The pink of the line on the maps. On the road it has a white edge inside one of Ink, as on the maps.</summary>
        public static readonly Color Pink = new(236, 0, 140);
        /// <summary>The plate, top middle: its sides, from the top of the screen, and from its lower edge to what stands under it while it shows.</summary>
        public const float Wide = 78, High = 80, Top = 14, Under = 6;
        /// <summary>The meters on it, in Size.Small: from the lower edge of the plate to theirs.</summary>
        public const float TextUp = 13;
        /// <summary>
        /// The arrow on it: from the top of the plate to where its shaft bends, the shaft below that, the radius of the bend, the shaft after it, how wide the shaft is,
        /// and the head: how long, and half as wide.
        /// </summary>
        public const float BendDown = 38, Tail = 15, Round = 6, Straight = 4, Shaft = 6, Head = 11, HeadHalf = 8;
        /// <summary>How much of the turn the arrow shows from the first moment, so that the side is known at once. At the turn it shows all of it.</summary>
        public const float FirstShare = .25f;
        /// <summary>A chevron on the road, in m: to each side, back from its middle, ahead of it, and how wide its lines of Ink, white and pink are.</summary>
        public const float Across = 1.1f, Back = .9f, Ahead = .7f, InkLine = .8f, WhiteLine = .66f, PinkLine = .4f;
        /// <summary>It shows this many seconds before the turn at the speed of the car, at least and at most this many m before it, and goes this many m after its end.</summary>
        public const float Seconds = 8, AtLeast = 80, AtMost = 250, Past = 6;
        /// <summary>MOCK of the flowing looks: seconds in which a chevron flows on by the room to the next, the shades of the pink on their sides, and where the meters stand under them.</summary>
        public const float FlowStep = .3f, FlowMetersAt = 108;
        public static readonly Color PinkMid = new(178, 0, 110), PinkShade = new(118, 0, 82);
    }

    /// <summary>Starts Gum, before anything is made with it. Its units are 1/720 of the window's height.</summary>
    public static void Start(Game game)
    {
        if (GumService.Default.IsInitialized) return;
        TextRuntime.UseFontOversampling = true;                                 // sharp numbers when the window is enlarged
        GumService.Default.Initialize(game);
        if (CustomSetPropertyOnRenderable.InMemoryFontCreator is { } fonts and not Figures) CustomSetPropertyOnRenderable.InMemoryFontCreator = new Figures(fonts);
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

    /// <summary>
    /// For tests: the rounded shapes on the screen that break the rule of UI-STYLE.md, "none" without one. A shape's seam lies its corner radius inside its upper and its lower edge;
    /// a shape drawn over another must not have a seam on a seam of the lower one. It walks Gum's root and the roots of Hud, each for itself; turned shapes are left out.
    /// </summary>
    internal static string Seams()
    {
        var shapes = new List<(RectangleRuntime Shape, float Upper, float Lower)>();
        var found = new List<string>();
        void Walk(GraphicalUiElement e)
        {
            if (!e.Visible) return;
            if (e is RectangleRuntime { Rotation: 0 } r)
            {
                float half = Math.Min(r.GetAbsoluteWidth(), r.GetAbsoluteHeight()) / 2;
                float up = Math.Min(Math.Max(r.CustomRadiusTopLeft ?? r.CornerRadius, r.CustomRadiusTopRight ?? r.CornerRadius), half), down = Math.Min(Math.Max(r.CustomRadiusBottomLeft ?? r.CornerRadius, r.CustomRadiusBottomRight ?? r.CornerRadius), half);
                if (up > 0 || down > 0)
                {
                    var over = (r, r.AbsoluteTop + up, r.AbsoluteBottom - down);
                    foreach (var under in shapes)
                        if (under.Shape.AbsoluteLeft < r.AbsoluteRight && r.AbsoluteLeft < under.Shape.AbsoluteRight && under.Shape.AbsoluteTop < r.AbsoluteBottom && r.AbsoluteTop < under.Shape.AbsoluteBottom)
                            foreach (float seam in new[] { over.Item2, over.Item3 })
                                if (Math.Abs(seam - under.Upper) < .05f || Math.Abs(seam - under.Lower) < .05f)
                                    found.Add(FormattableString.Invariant($"{r.GetAbsoluteWidth():0.#}x{r.GetAbsoluteHeight():0.#} round {Math.Max(up, down):0.#} on {under.Shape.GetAbsoluteWidth():0.#}x{under.Shape.GetAbsoluteHeight():0.#} at y {seam:0.#}"));
                    shapes.Add(over);
                }
            }
            foreach (var child in e.Children) Walk(child);
        }
        foreach (var root in Hud.Added.Prepend(GumService.Default.Root))
        {
            shapes.Clear();                                                     // what is under another root is not drawn with it
            Walk(root);
        }
        return found.Count == 0 ? "none" : string.Join(" and ", found.Distinct());
    }

    /// <summary>The rim of the dials around a box.</summary>
    public static void Panel(ContainerRuntime parent, float round, Palette colors)
    {
        Fill(parent, 0, round, Ink);
        Fill(parent, 4, round - 3, Chrome(colors));
        Fill(parent, 9, round - 7, Ink);
        Fill(parent, 11, round - 8, Navy(colors));
    }

    /// <summary>The cap of a key: chrome with an ink edge, this high, around its letters in the middle. around: how much wider than they are.</summary>
    public static (ContainerRuntime Cap, TextRuntime Letters) Cap(float high, float around, int size, Palette colors, string key = "")
    {
        var cap = Bare();
        (cap.Width, cap.WidthUnits, cap.Height) = (around, DimensionUnitType.RelativeToChildren, high);
        Fill(cap, -2.5f, Corner.Cap + 2, Ink);
        Fill(cap, 0, Corner.Cap, Chrome(colors));
        var letters = Text(size, Ink, key);
        letters.Anchor(Anchor.Center);
        cap.AddChild(letters);
        return (cap, letters);
    }

    /// <summary>What a key does now, in the middle at the bottom, this far from the edge. Hidden at first.</summary>
    public static (ContainerRuntime All, ContainerRuntime Key, TextRuntime Text) Prompt(string keyName, float bottom, Palette colors, string words = "")
    {
        var all = Bare();
        (all.Width, all.WidthUnits, all.Height) = (44, DimensionUnitType.RelativeToChildren, 52);
        all.Anchor(Anchor.Bottom);
        all.Y = -bottom;
        all.Visible = false;
        Panel(all, Corner.Plate, colors);
        var line = Bare();
        (line.Width, line.WidthUnits, line.Height) = (0, DimensionUnitType.RelativeToChildren, 28);
        (line.ChildrenLayout, line.StackSpacing) = (ChildrenLayout.LeftToRightStack, 10);
        line.Anchor(Anchor.Center);
        all.AddChild(line);
        var key = Bare();
        (key.Width, key.WidthUnits, key.Height) = (20, DimensionUnitType.RelativeToChildren, 28);
        line.AddChild(key);
        Fill(key, 0, Corner.PromptKey, Yellow(colors));
        var name = Text(Size.PromptKey, Ink, keyName);
        name.Anchor(Anchor.Center);
        key.AddChild(name);
        var text = Text(Size.Line, Color.White, words);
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
        Panel(all, Corner.Plate, colors);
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
        Fill(tab, 0, Corner.Tab, Ink);
        Fill(tab, 4, Corner.Tab - 3, Orange(colors));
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

    /// <summary>
    /// Every text of the interface. A number in it stands still while it counts: Gum measures the last letter of a line by its ink and not by its step,
    /// so that a text ending in 1 is narrower than one ending in 0 and a number that is held at its right or its middle jumps with its last digit (vchelaru/Gum#10079).
    /// A text that ends in a digit is therefore made as much wider as that digit's step is. <see cref="Figures"/> does the rest, in the fonts.
    /// </summary>
    public static TextRuntime Text(int size, Color color, string text = "")
    {
        var made = new TextRuntime
        {
            Font = Latin, IsBold = true, FontSize = size, Color = color, Text = text,
            WidthUnits = DimensionUnitType.RelativeToChildren, HeightUnits = DimensionUnitType.RelativeToChildren, Width = 0, Height = 0,
        };
        float more = 0;
        void Fit()
        {
            if (made.WidthUnits != DimensionUnitType.RelativeToChildren || made.Width != more) return;       // somebody gave it a width of its own
            float now = made.Text is { Length: > 0 } says && says[^1] is >= '0' and <= '9' and var last ? Behind(made, last) : 0;
            if (now != more) made.Width = more = now;
        }
        made.PropertyChanged += (_, changed) => { if (changed.PropertyName is nameof(TextRuntime.Text) or nameof(TextRuntime.FontSize)) Fit(); };
        Fit();
        return made;
    }

    static readonly string[] Digits = [.. "0123456789".Select(d => d.ToString())];

    /// <summary>How much of a digit's step lies behind its ink, in the text's units: what Gum leaves out of the width of a line that ends in it.</summary>
    static float Behind(TextRuntime text, char digit)
    {
        var shown = (RenderingLibrary.Graphics.Text)text.RenderableComponent;
        return shown.MeasureString(Digits[digit - '0'], RenderingLibrary.Graphics.HorizontalMeasurementStyle.Full) - shown.MeasureString(Digits[digit - '0'], RenderingLibrary.Graphics.HorizontalMeasurementStyle.TrimRight);
    }

    /// <summary>
    /// Gum's maker of fonts, with digits that all take the same room in every font it makes: the same step (Gum's MakeNumbersMonospaced; Arial's are alike already)
    /// and no pair of digits that is drawn closer together. Arial draws 11 closer than 10, by a pixel and more in a large window, which moved every digit before it.
    /// </summary>
    sealed class Figures(RenderingLibrary.Graphics.Fonts.IInMemoryFontCreator makes) : RenderingLibrary.Graphics.Fonts.IInMemoryFontCreator, RenderingLibrary.Graphics.Fonts.IGrowableFontCreator,
        RenderingLibrary.Graphics.Fonts.IPremultipliableFontCreator, RenderingLibrary.Graphics.Fonts.IGlyphQueryFontCreator<RenderingLibrary.Graphics.BitmapFont>
    {
        readonly List<WeakReference<RenderingLibrary.Graphics.BitmapFont>> _made = new();     // letters that one font gets later reach the others of its kind too

        public RenderingLibrary.Graphics.BitmapFont? TryCreateFont(RenderingLibrary.Graphics.Fonts.BmfcSave save)
        {
            var font = makes.TryCreateFont(save);
            if (font == null) return null;
            _made.RemoveAll(f => !f.TryGetTarget(out _));
            _made.Add(new(font));
            Even(font);
            return font;
        }

        public IReadOnlyList<int>? TryAddGlyphs(RenderingLibrary.Graphics.BitmapFont font, RenderingLibrary.Graphics.Fonts.BmfcSave save, string characters)
        {
            var failed = ((RenderingLibrary.Graphics.Fonts.IGrowableFontCreator)makes).TryAddGlyphs(font, save, characters);
            foreach (var each in _made) if (each.TryGetTarget(out var one)) Even(one);
            return failed;
        }

        public bool PremultiplyAlpha
        {
            get => ((RenderingLibrary.Graphics.Fonts.IPremultipliableFontCreator)makes).PremultiplyAlpha;
            set => ((RenderingLibrary.Graphics.Fonts.IPremultipliableFontCreator)makes).PremultiplyAlpha = value;
        }

        public bool? ContainsGlyph(RenderingLibrary.Graphics.BitmapFont font, int codepoint) => ((RenderingLibrary.Graphics.Fonts.IGlyphQueryFontCreator<RenderingLibrary.Graphics.BitmapFont>)makes).ContainsGlyph(font, codepoint);

        internal static void Even(RenderingLibrary.Graphics.BitmapFont font)
        {
            if (font.HasCharacter('0')) font.MakeNumbersMonospaced();       // without a 0 it would take the step of the sign for a missing letter
            for (int first = '0'; first <= '9'; first++)
                if (font.HasCharacter(first) && font.Characters[first].SecondLetterKearning is { Count: > 0 } pairs)
                    for (int second = '0'; second <= '9'; second++) pairs.Remove(second);
            if (font.ShadowFont is { } shadow) Even(shadow);
        }
    }
}
