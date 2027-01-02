using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Gum;
using RenderingLibrary;
using RenderingLibrary.Graphics;
using static CityCelTest.Panels;
using Key = Microsoft.Xna.Framework.Input.Keys;

namespace CityCelTest;

/// <summary>What the window of Esc needs to know about playing together, and what it can do about it.</summary>
public interface ITogether
{
    /// <summary>Hosting, joined, or about to be.</summary>
    bool On { get; }
    /// <summary>What there is to say while it is on, or why it is over.</summary>
    IReadOnlyList<string> Lines { get; }
    /// <summary>What a host needs to know about players who aren't at home, under its code. Empty for everybody else.</summary>
    IReadOnlyList<string> Internet { get; }
    /// <summary>The host's code, which those players type. Null for everybody else.</summary>
    string? Code { get; }
    /// <summary>What is in the boxes: what was typed there the last time since the game was started. Never kept for the next start, because different people play at one computer.</summary>
    string[] Typed { get; }
    /// <summary>Whether Host would work now. If not, Lines say why.</summary>
    bool CanHost();
    /// <summary>It joins with a code and does nothing else, as in a browser, which has no sockets.</summary>
    bool OnlyByCode { get; }
    void Host();
    /// <summary>Whether games at home are looked for from now on.</summary>
    void Search(bool on);
    /// <summary>Those that were found, also the ones that can't be joined.</summary>
    IEnumerable<Online.FoundGame> Games { get; }
    /// <summary>The first questions are still on their way.</summary>
    bool Looking { get; }
    void Join(Online.FoundGame game);
    /// <summary>At the address that was typed.</summary>
    void Join();
    /// <summary>The last game that it tried to join wants the code.</summary>
    bool WantsCode { get; }
    void JoinWithCode();
    /// <summary>Joins the game that has the code which was typed: one at home if there is one, else over the internet.</summary>
    void Find();
    /// <summary>Lines say no more what went wrong before.</summary>
    void Forget();
    void Leave();
}

/// <summary>The window that Esc opens over whatever is on screen. Everything stands still behind it, but not in a game with others. Drawn with Gum, like the screen with the cars.</summary>
public sealed class PauseMenu
{
    const float Edge = 26, Each = 58, Line = 24;
    const int Shown = 5, Stories = 7;                                           // games and stories: as many as fit
    public const int Name = 0, Address = 1, Code = 2, Note = 3;                 // in Typed

    enum Page { Main, Title, Stories, Host, Join, Address, Code, Named, Asks, Note }

    readonly ContainerRuntime _root = Bare();
    readonly Layer _layer = new();                                              // not one of Gum's own, so that it is drawn alone: the map and the free camera show no dashboard
    readonly List<(object Key, RectangleRuntime? Mark, TextRuntime? Text, TextBox? Box, Action Do, Action<int>? Turn)> _rows = new();
    readonly Palette _palette;
    readonly Action _restart;
    /// <summary>False: the row Restart is not there, as in Story Mode, where it would bring the car back for nothing.</summary>
    public Func<bool> Restarts { get; init; } = () => true;
    readonly Action? _exit;
    readonly ITogether? _together;
    readonly Sharpness? _sharpness;
    readonly HintsShown? _hints;
    readonly Func<((string Title, Action Do)[] All, (string Title, Action Do)? Leave, string? But)> _stories;
    readonly (Action Story, Action Free, Action Back, Func<bool> Begun, Action Restart)? _title;
    bool _overTitle;                                                            // the page that asks stands over the title screen
    readonly string[] _typed;
    readonly Func<(string Title, Action Do, string? But)[]> _events;
    (string Title, IReadOnlyList<string> Lines, (string Title, Action Do)[] Rows, Action Back, string No) _asks = ("", [], [], () => { }, "Back");      // of the page that asks whether to do something
    Action? _named;                                                             // what a quest that asks for the name does with it
    (int Mark, Action<string> Done) _noted;                                     // the mark that a note is asked for, and what is done with the note
    ContainerRuntime? _all;
    RectangleRuntime? _behind;                                                  // of the title screen: nothing of the game shows
    Page _page, _before;                                                        // _before: the one that the page for the code came from
    bool _copied;                                                               // the host's code is in the clipboard since this page was made
    string? _copyFailed;
    bool _finds;                                                                // that page was chosen, and no game has asked for its code
    string? _missing;                                                           // what has to be typed first
    int _chosen;
    LetterField? _letters;                                                      // while a gamepad types into the box _typing
    int _typing;
    bool _buttons;
    TextRuntime _foot = null!;
    string _made = "";                                                          // what the window says now
    readonly List<TextRuntime> _lines = new();                                  // the texts that wrap at the window's edge
    // how much earlier a line wraps, at which scale of its font: Gum draws a line wider than it measures it, see Panels.Drawn
    readonly Dictionary<string, (float Less, float Scale)> _narrower = new();
    bool _drawn;                                                                // since the window was made: only then Gum has chosen the fonts
    (float, float) _canvas;

    /// <summary>
    /// After the dashboard, which starts Gum. exit: null where a game can't close itself. together: null where nobody else can join. sharpness: null for a window without that row.
    /// hints: the same for the row of the key hints. stories: all that can be played from here, how to leave the one that plays, and why none can begin now. title: what Story Mode and Free Mode of the title screen start, and what the row Title screen does; null for a window without it.
    /// </summary>
    public PauseMenu(Palette palette, Action restart, Action? exit, ITogether? together = null, Sharpness? sharpness = null, Func<((string Title, Action Do)[] All, (string Title, Action Do)? Leave, string? But)>? stories = null, HintsShown? hints = null,
        Func<(string Title, Action Do, string? But)[]>? events = null, (Action Story, Action Free, Action Back, Func<bool> Begun, Action Restart)? title = null)
    {
        _events = events ?? (() => []);
        _hints = hints;
        (_stories, _title, _typed) = (stories ?? (() => ([], null, null)), title, together?.Typed ?? ["", "", "", ""]);
        (_palette, _restart, _exit, _together, _sharpness) = (palette, restart, exit, together, sharpness);
        _root.Dock(Dock.Fill);
        _root.AddToManagers(SystemManagers.Default, _layer);
        Make();
    }

    /// <summary>A window that closes gives up the keys: a box takes letters only on a page that is shown, whichever row or key closed it.</summary>
    public bool Open
    {
        get => _open;
        private set
        {
            if (!value) foreach (var r in _rows) if (r.Box is { IsFocused: true } box) box.IsFocused = false;
            _open = value;
        }
    }
    bool _open;
    /// <summary>A box has the keys, as Gum says, which gives the letters to that one: what is typed is text, and no key of the game.</summary>
    internal bool Types => Gum.Wireframe.InteractiveGue.CurrentInputReceiver is TextBoxBase;
    /// <summary>For a mark and the recording: the box that has the keys, or null.</summary>
    internal string? Focused => _rows.FirstOrDefault(r => r.Box is { IsFocused: true }) is { Box: not null } row ? Boxes[(int)row.Key] : Types ? "unknown" : null;
    static readonly string[] Boxes = ["name", "address", "code", "note"];
    /// <summary>Into the recording: a box got or lost the keys, or its text changed.</summary>
    internal Action<string>? Notes { get; init; }
    /// <summary>For a mark: the page that is open.</summary>
    internal string PageOpen => _page.ToString();
    /// <summary>What the player has, for the first page.</summary>
    internal Func<long>? Money { get; init; }
    /// <summary>The gamepad was used last, so the words name its buttons.</summary>
    public bool Buttons
    {
        set
        {
            if (value == _buttons) return;
            _buttons = value;
            _foot.Text = Foot;
        }
    }
    /// <summary>For those who write a story: the keys of CityGame that begin it again at another of its points.</summary>
    readonly List<string> _said = new();
    /// <summary>For tests and the sheet of a quest: the page that asks, with its title, its lines and its rows.</summary>
    internal string Words => string.Join(" | ", _asks.Lines.Prepend(_asks.Title).Concat(_asks.Rows.Select(r => $"[{r.Title}]")).Append($"[{_asks.No}]"));
    /// <summary>For tests: the lines of the window that are no rows.</summary>
    internal IReadOnlyList<string> Said => _said;
    internal const string TryingKeys = "Page Up, Page Down: try another point";
    string Goes => _page == Page.Stories && _chosen < _rows.Count - 1 ? "start" : "go on";
    internal string Foot => _page == Page.Note && _letters == null ? _buttons ? _chosen == 0 ? "A: type     B: cancel" : _chosen == 1 ? "D-pad: choose     A: OK     B: cancel" : "A or B: cancel" : _chosen == 2 ? "Enter or Esc: cancel" : "Enter: OK     Esc: cancel"
        : _letters != null ? _buttons ? "A: type     X: erase     B: done" : "Enter or Esc: done" : _page == Page.Named ? _buttons ? _chosen == 0 ? "A: type" : "A: go on" : "Enter: go on" : _rows[_chosen].Turn != null ? _buttons ? "D-pad: choose, change     A: next     B: resume" : "W, S: choose     A, D: change     Esc: resume" : _page == Page.Title ? _buttons ? "D-pad: choose     A: do it" : "W, S: choose     Enter: do it" : _buttons ? _page != Page.Main ? _rows.Count > 1 ? $"D-pad: choose     A: {Goes}     B: back" : "A or B: cancel" : _rows.Count > 1 ? "D-pad: choose     A: do it     B: resume" : "A or B: resume"
        : _page != Page.Main ? _rows.Count > 1 ? $"Up, Down: choose     Enter: {Goes}     Esc: back" : "Enter or Esc: cancel" : _rows.Count > 1 ? "W, S: choose     Enter: do it     Esc: resume" : "Enter or Esc: resume";

    /// <summary>For tests: the middle of the row with this text, or with "" of the box.</summary>
    internal (float X, float Y) Middle(string row) => (row == "" ? _rows[0].Box!.Visual : _rows.First(r => r.Text?.Text == row).Text!.Parent) is GraphicalUiElement r ? ((r.AbsoluteLeft + r.AbsoluteRight) / 2, (r.AbsoluteTop + r.AbsoluteBottom) / 2) : default;

    internal void Show(bool open)
    {
        (Open, _overTitle) = (open, false);
        Go(Page.Main);
    }

    /// <summary>The title screen: the name of the game over Story Mode, Free Mode and Exit, and nothing of the game behind it.</summary>
    internal void ShowTitle()
    {
        Open = true;
        Go(Page.Title);
    }
    internal bool OnTitle => Open && _page == Page.Title;
    internal const string GameName = "It Started With a Car";

    /// <summary>Asks the player's name, which is the one for playing together too.</summary>
    internal void AskName(Action done)
    {
        (Open, _named) = (true, done);
        if (_buttons) (_page, _typing) = (Page.Named, Name);
        if (_buttons) Type(Name); else Go(Page.Named);
    }

    /// <summary>Asks for a note on a mark, in a box with OK and Cancel. done: with what was typed, after OK.</summary>
    internal void AskNote(int mark, Action<string> done)
    {
        (Open, _noted, _typed[Note]) = (true, (mark, done), "");
        if (_buttons) (_page, _typing) = (Page.Note, Note);
        if (_buttons) Type(Note); else Go(Page.Note);
        if (_rows[0].Box is { IsFocused: true } box) (box.IsFocused, _waits) = (false, true);
    }
    bool _waits;                                                                // the box of the note is marked after Gum has taken the letter of the key that opened it

    /// <summary>
    /// A page that asks whether to do something, as before an event begins for everybody: its words, a row for each thing that can be done, which closes the window first, and Back.
    /// back: what Back, Esc and B do after the window has closed. no: what stands on that row.
    /// </summary>
    internal void Ask(string title, IReadOnlyList<string> lines, (string Title, Action Do)[] rows, Action back, string no = "Back")
    {
        (Open, _asks) = (true, (title, lines, rows, back, no));
        Go(Page.Asks);
    }

    /// <summary>The row Restart of the title screen: asks once, over the title screen, with No chosen. Yes begins the story anew, and No, Esc and B lead back.</summary>
    void AskRestart()
    {
        _overTitle = true;
        Ask("Restart the story?", [RestartLoses], [("Yes", _title!.Value.Restart)], ShowTitle, "No");
        Choose(_rows.Count - 1);
    }
    internal const string RestartLoses = "Progress and money are lost.";

    /// <summary>For pictures: as if it was typed.</summary>
    internal void Answer(string name)
    {
        _typed[Name] = name;
        Go(Page.Named);
        _rows[^1].Do();
    }

    void Go(Page page)
    {
        (_page, _letters, _missing, _from, _copied, _copyFailed) = (page, null, null, 0, false, null);
        _together?.Search(Open && (page == Page.Join || page == Page.Code && _finds));
        Make();
        Choose(Math.Max(_rows.FindIndex(r => r.Key.Equals("Resume")), 0));            // and not the row of the code above it
    }

    /// <summary>Cancels what is under way, or goes one page back.</summary>
    void Back()
    {
        if (_page == Page.Asks)
        {
            Show(false);
            _asks.Back();
            return;
        }
        if (_page == Page.Note) { Show(false); return; }
        if (_page == Page.Title) return;                                        // nothing lies behind it
        if (_together?.On == true) { _together.Leave(); return; }
        _together?.Forget();
        Go(_page switch { Page.Address => Page.Join, Page.Code => _before, _ => Page.Main });
    }

    /// <summary>Goes on when this box isn't empty, or else says so.</summary>
    void With(int box, Action action)
    {
        _missing = null;
        if (box == Name ? Online.Party.IsName(_typed[Name]) : _typed[box].Any(char.IsAsciiLetterOrDigit)) { action(); return; }
        _together?.Forget();
        _missing = box == Name ? "Type your name first, in English letters or digits." : "Type the code first.";
        Choose(0);
    }

    string Status => NearbyGames.Says(_together!.Looking, _together.Games.Any(), OperatingSystem.IsMacOS());
    string Told => _stories() is var (all, leave, but) ? $"{string.Join(' ', all.Select(q => q.Title))} {leave?.Title} {but}" : "";
    /// <summary>For tests: each text of the window, and how far its widest line reaches beyond the inner right edge. Above 0: it spills.</summary>
    internal IEnumerable<(string Text, float Over)> Spills => Texts(_all!).Select(t => (t.Text ?? "", t.AbsoluteLeft + Drawn(t).Width - (_all!.AbsoluteRight - Edge)));
    static IEnumerable<TextRuntime> Texts(GraphicalUiElement in_) => in_.Children.OfType<GraphicalUiElement>().SelectMany(c => c is TextRuntime t ? [t] : Texts(c));
    string Says => $"{_page} {(_page == Page.Main ? string.Join('|', _events().Select(e => $"{e.Title} {e.But}")) : _page == Page.Asks ? _asks.Title + string.Join('|', _asks.Lines) : "")} {_missing} {_together?.On} {_together?.Code} {_copied} {_copyFailed} {_buttons} {(_page == Page.Join ? $"{Status} {string.Join(' ', _together!.Games)}" : "")} {Told} {string.Join('\n', (_together?.Lines ?? []).Concat(_together?.Internet ?? []))}";

    /// <summary>The rows have just been made and the mouse still lies where it was then: what it clicks now was meant for a row that stood there before, as the second half of a double click is.</summary>
    bool Stale => Gum.Forms.FormsUtilities.Cursor is { } mouse && (mouse.X, mouse.Y) == _mouseWas && System.Diagnostics.Stopwatch.GetElapsedTime(_madeAt).TotalSeconds < Settles;
    const double Settles = .5;                                                  // seconds: longer than between the clicks of a double click
    (int, int) _mouseWas;
    long _madeAt;

    /// <summary>each: the height of a row with its gap. chosen: the row to choose, or the one that is chosen now.</summary>
    void Make(float each = Each, object? chosen = null)
    {
        _made = Says;
        (_mouseWas, _madeAt) = (Gum.Forms.FormsUtilities.Cursor is { } mouse ? (mouse.X, mouse.Y) : default, System.Diagnostics.Stopwatch.GetTimestamp());
        chosen ??= _chosen < _rows.Count ? _rows[_chosen].Key : null;
        var (first, caret) = _rows.Count > 0 ? (_rows[0].Key, _rows[0].Box?.CaretIndex) : (null, null);          // somebody may be typing while a game is found
        foreach (var r in _rows) if (r.Box != null) r.Box.IsFocused = false;
        _rows.Clear();
        _said.Clear();
        _lines.Clear();
        _drawn = false;
        if (_all != null) _all.Parent = null;
        if (_behind != null) (_behind.Parent, _behind) = (null, null);
        if (_page == Page.Title || _page == Page.Asks && _overTitle) _behind = Fill(_root, -2, 0, Ink);             // over each edge, since Gum smooths the edges of a shape
        var all = _all = Bare();
        _root.AddChild(all);
        Panel(all, Corner.Window, _palette);
        bool on = _together?.On == true;
        if (_page is not (Page.Named or Page.Title)) Tab(all, 22, -22, Size.Row, _palette).Text = _page switch { Page.Stories => "Stories", Page.Host => "Host a game", Page.Join or Page.Address or Page.Code => "Join a game", Page.Asks => _asks.Title, Page.Note => $"Note on mark {_noted.Mark}", _ => on ? "Playing together" : "Paused" };
        float y = 36;
        all.Width = _page == Page.Title ? 600 : _page == Page.Main && _together is not { Lines.Count: > 0 } ? 430 : _page == Page.Main && _together.Internet.Count > 1 ? 640 : 520;         // wider for why the internet can't be used, or the window is taller than a small screen                     // first, because the lines wrap in it
        if (_page == Page.Main)
        {
            Words(_together?.Lines ?? [], Color.White);
            if (_together?.Internet is { Count: > 0 } internet)
            {
                Words(["Playing over the internet"], _palette["yellow"].Light, 0);
                if (_together.Code is { } code) Row($"Code: {code}", () => Copy(code), key: "code", but: _copyFailed ?? (_copied ? CopiedSays : _buttons ? "A: copy it, to send it to a friend" : "Click or Enter: copy it, to send it to a friend"));
                Words(internet, Color.White);
            }
            Row("Resume", () => Open = false);
            if (Restarts()) Row("Restart", () => { Open = false; _restart(); });
            var (stories, leave, but) = _stories();
            if (leave is { } way)
            {
                Row(way.Title, () => { Open = false; way.Do(); });
                if (!OperatingSystem.IsBrowser()) Words([TryingKeys], _palette["yellow"].Light);
            }
            if (stories.Length > 0) Row("Stories", () => { if (but == null) Go(Page.Stories); }, but: but);
            foreach (var (title, does, not) in _events()) Row(title, () => { if (not == null) { Open = false; does(); } }, but: not);
            if (on)
            {
                Row("Leave the game", _together!.Leave);
            }
            else if (_together != null)
            {
                if (!_together.OnlyByCode) Row("Host a game", () => { if (_together.CanHost()) Go(Page.Host); });
                Row("Join a game", () => Go(Page.Join));
            }
            if (_hints != null)
            {
                int number = _rows.Count;
                Row(_hints.Text, Turn, _ => Turn(), _hints);
                void Turn()
                {
                    _hints.Turn();
                    _rows[number].Text!.Text = _hints.Text;
                }
            }
            if (_sharpness != null)
            {
                int number = _rows.Count;
                Row(_sharpness.Text, () => Turn(1), Turn, _sharpness);
                void Turn(int by)
                {
                    _sharpness.Turn(by);
                    _rows[number].Text!.Text = _sharpness.Text;
                }
            }
            if (_title is { } asks && !on) Row("Title screen", () => { Open = false; asks.Back(); });
            if (_exit != null) Row("Exit", _exit);
        }
        else if (_page == Page.Title)
        {
            var name = Text(Size.Title, Color.White, GameName);
            all.AddChild(name);
            name.Anchor(Anchor.Top);
            name.Y = y + 6;
            y += 92;
            if (_title!.Value.Begun())
            {
                Row("Continue", () => { Open = false; _title!.Value.Story(); });
                Row("Restart", AskRestart);
            }
            else Row("Story Mode", () => { Open = false; _title!.Value.Story(); });
            Row("Free Mode", () => { Open = false; _title!.Value.Free(); });
            if (_exit != null) Row("Exit", _exit);
        }
        else if (_page == Page.Asks) Words(_asks.Lines, Color.White);
        else if (_page == Page.Note) Box("", "what you saw here", Note, 200);
        else if (on) Words(_together!.Lines, Color.White);
        else
        {
            if (_page == Page.Code) Words([_finds ? "The host sees the code of its game in the window of Esc, under Playing over the internet. It finds the game wherever it is." : "This game is not on your home network, so it asks for a code. The host sees it in the window of Esc, under Playing over the internet."], Color.White);
            if (_page == Page.Named)
            {
                var asks = Text(Size.Asked, Color.White, "What is your name?");
                all.AddChild(asks);
                asks.Anchor(Anchor.Top);
                asks.Y = y - 4;
                y += 44;
                Box("", "", Name, Online.Party.LongestName);
            }
            if (_page is Page.Host or Page.Join) Box("Your name", "", Name, Online.Party.LongestName);
            if (_page == Page.Address) Box("Address of the host", "192.168.1.20", Address, 60);
            if (_page == Page.Code) Box("Code", "on the host's screen", Code, 12);
            if (_letters == null || _missing != null) Words(_missing != null ? [_missing] : _together?.Lines ?? [], _palette["yellow"].Light);
        }
        if (_letters != null) y += _letters.Make(all, Edge, y + 4) + 8;
        else if (_page == Page.Asks)
        {
            foreach (var (title, does) in _asks.Rows) Row(title, () => { Show(false); does(); });
            Row(_asks.No, Back);
        }
        else if (_page == Page.Note)
        {
            Row("OK", () => { Show(false); _noted.Done(_typed[Note]); });
            _rows[0] = _rows[0] with { Do = _rows[1].Do };                      // Enter in the box
            Row("Cancel", Back);
        }
        else if (_page is Page.Main or Page.Title) { }
        else if (on) Row("Cancel", Back);
        else
        {
            if (_page == Page.Named)
            {
                Row("Done", () => With(Name, () => { Open = false; _named!(); }));
                _rows[0] = _rows[0] with { Do = _rows[1].Do };                  // Enter in the box goes on: nothing else is asked here
            }
            if (_page == Page.Stories)
            {
                int count = _stories().All.Length, rows = Math.Min(count, Stories);
                _from = Math.Min(_from, count - rows);
                for (int i = 0; i < rows; i++)
                {
                    int at = i;
                    Row(_stories().All[_from + i].Title, () => { Open = false; _stories().All[_from + at].Do(); }, key: i);
                }
                if (count > rows) Words([Shows], Color.White);
                _range = count > rows ? (TextRuntime)all.Children[^1] : null;
            }
            if (_page == Page.Host) Row("Start", () => With(Name, () => { _together!.Host(); Go(Page.Main); }));
            if (_page == Page.Join)
            {
                bool code = _together!.OnlyByCode;
                Words([code ? "Somebody hosts a game on a PC or a Mac and sends you its code." : Status], Color.White);
                foreach (var game in _together.Games.Take(Shown)) Row(NearbyGames.Title(game), () => With(Name, () => _together.Join(game)), null, game.Id, NearbyGames.Reason(game));
                if (_together.Games.Count() is > Shown and var many) Words([$"and {many - Shown} more"], Color.White);
                Row("Join with a code", () => With(Name, () => { _together.Forget(); (_finds, _before) = (true, Page.Join); Go(Page.Code); }));
                if (!code) Row("Type an address", () => With(Name, () => { _together.Forget(); Go(Page.Address); }));
            }
            if (_page == Page.Address) Row("Join", () => { _together!.Join(); if (!_together.On) Choose(0); });
            if (_page == Page.Code) Row("Join", () => With(Code, _finds ? _together!.Find : _together!.JoinWithCode));
            if (_page != Page.Named) Row("Back", Back);
        }
        if (_page == Page.Main && each == Each && y + 72 - (GraphicalUiElement.CanvasHeight - 2 * Edge) is > 0 and var over)      // while a story plays: lower rows, or the first and the last thing lie outside the screen
        {
            Make(MathF.Max(Each - over / _rows.Count, 40), chosen ?? "");
            return;
        }
        all.Height = y + 72;
        all.Anchor(Anchor.Center);
        var foot = _foot = Text(Size.Small, Chrome(_palette));
        all.AddChild(foot);
        foot.Anchor(Anchor.Bottom);
        foot.Y = -40;
        var built = Text(Size.Dial, _palette["chrome"].Shade, _page == Page.Named ? "" : Built.Line);
        all.AddChild(built);
        built.Anchor(Anchor.Bottom);
        built.Y = -18;
        if (_rows[0].Box is { } typed) typed.CaretIndex = Math.Min(_rows[0].Key.Equals(first) && caret is { } was ? was : int.MaxValue, typed.Text?.Length ?? 0);
        Choose(Math.Max(_rows.FindIndex(r => r.Key.Equals(chosen)), 0));

        void Words(IReadOnlyList<string> lines, Color color, float below = 8)
        {
            foreach (var line in lines)
            {
                if (_page == Page.Asks && line.Contains('¥')) { Priced(line, color); continue; }
                var text = Text(Size.Label, color);
                _said.Add(line);
                (text.IsBbCodeEnabled, text.Text) = (false, line);              // names are in it, which others chose
                (text.X, text.Y, text.Width, text.WidthUnits) = (Edge, y, -2 * Edge - _narrower.GetValueOrDefault(line).Less, DimensionUnitType.RelativeToParent);
                all.AddChild(text);
                _lines.Add(text);
                y += text.GetAbsoluteHeight() + 4;
            }
            if (lines.Count > 0) y += below;
        }
        // a line of an offer that names money: the yen in Yellow, as every pay
        void Priced(string line, Color color)
        {
            var row = Panels.Bare();
            (row.X, row.Y, row.Width, row.WidthUnits, row.Height, row.HeightUnits, row.ChildrenLayout) = (Edge, y, 0, DimensionUnitType.RelativeToChildren, 0, DimensionUnitType.RelativeToChildren, Gum.Managers.ChildrenLayout.LeftToRightStack);
            all.AddChild(row);
            _said.Add(line);
            bool gap = false;                                                   // a space at an end of a text has no width
            foreach (string part in System.Text.RegularExpressions.Regex.Split(line, @"(¥[\d,]+)"))
            {
                if (part.Trim() == "") { gap |= part != ""; continue; }
                var text = Text(Size.Label, part[0] == '¥' ? Yellow(_palette) : color);
                (text.IsBbCodeEnabled, text.Text) = (false, part.Trim());
                if (gap || part[0] == ' ') text.X = 5;
                gap = part[^1] == ' ';
                row.AddChild(text);
            }
            y += 21 + 4;
        }
        ContainerRuntime Place()
        {
            var row = new ContainerRuntime { X = Edge, Y = y, Width = -2 * Edge, WidthUnits = DimensionUnitType.RelativeToParent, Height = each - 6 };
            all.AddChild(row);
            y += each;
            return row;
        }
        // key: to know it again when the window is made anew. but: why it can't be done
        void Row(string name, Action action, Action<int>? turn = null, object? key = null, string? but = null)
        {
            int number = _rows.Count;
            var row = Place();
            var mark = Fill(row, 0, Corner.Row, Blue(_palette));
            var text = Text(Size.RowNow, Color.White, name);
            row.AddChild(text);
            text.Anchor(Anchor.Center);
            if (text.GetAbsoluteWidth() > all.Width - 2 * Edge - 20) text.FontSize = Size.Label;
            if (but != null)
            {
                (text.FontSize, text.Y) = (Size.Label, -10);
                var why = Text(Size.Small, _palette["yellow"].Light, but);
                row.AddChild(why);
                why.Anchor(Anchor.Center);
                why.Y = 11;
            }
            row.Click += (_, _) => { if (!Stale) action(); };
            row.RollOn += (_, _) => { if (_rows[_chosen].Box == null) Choose(number); };          // not while somebody types
            _rows.Add((key ?? name, mark, text, null, action, turn));
        }
        void Box(string name, string hint, int typed, int most)
        {
            int number = _rows.Count;
            var row = Place();
            var text = Text(Size.JoinRow, Color.White, name);
            row.AddChild(text);
            text.Anchor(Anchor.Left);
            var box = new TextBox { Width = 270, Height = 40, MaxLength = most, Placeholder = hint, Text = _typed[typed] };
            box.Visual.Anchor(Anchor.Right);
            if (name == "") (box.Visual.Width, box.Visual.WidthUnits) = (0, DimensionUnitType.RelativeToParent);
            ((TextBoxVisual)box.Visual).BackgroundColor = Ink;
            var page = _page;
            // shown: the window is open and this box is on its page. The name is no secret here; an address, a code and a note are only counted
            string Where() => $"box={Boxes[typed]} page={page} shown={(Open && _rows.Any(r => r.Box == box) ? 1 : 0)}";
            box.TextChanged += (_, _) =>
            {
                string was = _typed[typed];
                _typed[typed] = box.Text ?? "";
                _missing = null;
                if (was != _typed[typed]) Notes?.Invoke($"box text {Where()} focused={(box.IsFocused ? 1 : 0)} letters={_typed[typed].Length}" + (typed == Name ? $" old={was.Replace(' ', '_')} new={_typed[typed].Replace(' ', '_')}" : ""));
            };
            box.GotFocus += (_, _) => { Notes?.Invoke($"box focus {Where()} on=1"); if (_chosen != number) Choose(number); };
            box.LostFocus += (_, _) => Notes?.Invoke($"box focus {Where()} on=0");
            row.AddChild(box.Visual);
            _rows.Add((typed, null, null, box, () => Choose(number + 1), null));
        }
    }

    /// <summary>For tests: what the row of the host's code says under it.</summary>
    internal string? CodeSays => _rows.FirstOrDefault(r => r.Key.Equals("code")).Text?.Parent?.Children.OfType<TextRuntime>().Last().Text;
    internal const string CopiedSays = "Copied. Paste it into a message to your friend.";

    /// <summary>The code into the clipboard, as it is shown: the page for it takes it with or without the dash.</summary>
    void Copy(string code)
    {
        try
        {
            Gum.Clipboard.ClipboardImplementation.PushStringToClipboard(code);
            (_copied, _copyFailed) = (true, null);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { (_copied, _copyFailed) = (false, "This computer has no clipboard to copy to."); }       // TextCopy starts a program for it on Linux, which may be missing
    }

    void Choose(int row)
    {
        _chosen = row;
        for (int i = 0; i < _rows.Count; i++)
        {
            var (_, mark, text, box, _, _) = _rows[i];
            if (box != null)
            {
                bool on = i == row && Open;
                if (box.IsFocused != on) box.IsFocused = on;
                continue;
            }
            mark!.FillColor = i == row ? Orange(_palette) : Blue(_palette);
            text!.Color = i == row ? Ink : Color.White;
            foreach (var why in text.Parent!.Children.OfType<TextRuntime>().Where(t => t != text)) why.Color = i == row ? Ink : _palette["yellow"].Light;
        }
        _foot.Text = Foot;
    }

    /// <summary>Opens, closes and chooses. Whether the keys and the pad were for this window, also those that just closed it.</summary>
    public bool Keys(KeyboardState keys, KeyboardState last, PadPress push, GamePadState pad, float seconds)
    {
        bool Pressed(Key k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        bool was = Open;
        if (was && _letters is { } letters)
        {
            if (Pressed(Key.Escape) || Pressed(Key.Enter) || push.B || push.Start)
            {
                if (_page == Page.Named)                                        // the name is all that is asked: with one it goes on, and the box alone would only be confirmed
                {
                    With(Name, () => { (_letters, Open) = (null, false); _named!(); });
                    return true;
                }
                _letters = null;
                Make();
                Choose(1);
                return true;
            }
            letters.Step(push, pad, seconds);
            var box = _rows[0].Box!;
            var text = box.Text ?? "";
            if (push.A && text.Length < box.MaxLength) box.Text = text + letters.Letter;
            if (push.X && text != "") box.Text = text[..^1];
            if (push.A || push.X) box.CaretIndex = box.Text!.Length;
            return true;
        }
        if (Pressed(Key.Escape) || push.Start || was && push.B)
        {
            if (was && _page != Page.Main) Back();
            else Show(!was);
        }
        else if (was)
        {
            bool types = _rows[_chosen].Box != null;
            int by = (Pressed(Key.S) && !types || Pressed(Key.Down) || push.Down > 0 ? 1 : 0) - (Pressed(Key.W) && !types || Pressed(Key.Up) || push.Down < 0 ? 1 : 0);
            if (by != 0) Move(by);
            int turn = (Pressed(Key.D) || Pressed(Key.Right) || push.Right > 0 ? 1 : 0) - (Pressed(Key.A) || Pressed(Key.Left) || push.Right < 0 ? 1 : 0);
            if (turn != 0) _rows[_chosen].Turn?.Invoke(turn);
            if (push.A && types) Type((int)_rows[_chosen].Key);
            else if (Pressed(Key.Enter) || push.A) _rows[_chosen].Do();
        }
        return was || Open;
    }

    int _from;                                                                  // the first story that is shown
    TextRuntime? _range;                                                        // which ones are, when that isn't all
    string Shows => $"{_from + 1} to {_from + Stories} of {_stories().All.Length}";
    /// <summary>For tests: what it says.</summary>
    internal string? Range => _range?.Text;

    /// <summary>To the next row or the one before, around the ends. A list that is longer than the window moves along.</summary>
    void Move(int by)
    {
        int last = Math.Min(_rows.Count - 2, Stories - 1), to = (_chosen + by + _rows.Count) % _rows.Count;
        if (_page == Page.Stories)
        {
            if (by > 0 && _chosen == last && Scroll(1) || by < 0 && _chosen == 0 && Scroll(-1)) to = _chosen;
            else if (to == 0 && by > 0) Scroll(-_from);
            else if (to == last && by < 0 && _chosen > last) Scroll(_stories().All.Length);
        }
        Choose(to);
    }

    /// <summary>The rows stay and get other words: new ones under a mouse that lies still would be chosen by it. Whether the list moved.</summary>
    bool Scroll(int by)
    {
        var all = _stories().All;
        int from = Math.Clamp(_from + by, 0, Math.Max(all.Length - Stories, 0));
        if (from == _from) return false;
        _from = from;
        for (int i = 0; i < Stories; i++) _rows[i].Text!.Text = all[from + i].Title;
        _range!.Text = Shows;
        return true;
    }

    /// <summary>Only what fits into each box, which is the first row of its page.</summary>
    void Type(int box)
    {
        _typing = box;
        _letters = box switch
        {
            Address => new("0123456789.:", 12, _palette),
            Code => new(Online.Host.Letters, 9, _palette),
            _ => new("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 ", 13, _palette),
        };
        Make();
        Choose(0);
    }

    /// <summary>For tests: what A types now.</summary>
    internal char? Letter => _letters?.Letter;
    /// <summary>For tests: what a page of its own says beside its box.</summary>
    internal string? Message => !Open || _page == Page.Main ? null : _missing ?? _together?.Lines.FirstOrDefault();
    /// <summary>For tests and CityWeb/joins.mjs: what is on the window, and what is marked.</summary>
    internal string Seen => !Open ? "closed" : _letters != null ? $"{_page} types {_typing}" : $"{_page} {(_rows[_chosen].Text?.Text ?? $"box {_chosen}")}";

    /// <summary>Over all else, into the same picture. Only this window gets the mouse, and no time passes for the rest of Gum.</summary>
    public void Draw(GameTime time)
    {
        if (Open && _together?.WantsCode == true && _page is Page.Join or Page.Address)
        {
            (_before, _finds) = (_page, false);
            Go(Page.Code);
        }
        if (_drawn && Fit() || _made != Says) Make();
        Hud.Update(time, _root);
        if (_waits)
        {
            _waits = false;
            Choose(_chosen);
        }
        if (Open && _page == Page.Stories) Scroll(-Math.Sign((float)Gum.Forms.FormsUtilities.Cursor.ScrollWheelChange));
        var canvas = (GraphicalUiElement.CanvasWidth, GraphicalUiElement.CanvasHeight);
        if (canvas != _canvas)                                                  // Gum follows the size of the window only with what is in its own root
        {
            _canvas = canvas;
            _root.UpdateLayout();
        }
        Hud.Windows(_layer);
        _drawn = true;
    }

    /// <summary>Whether a line has to wrap elsewhere, so that it is drawn inside the window: it ended outside, or its font has changed with the size of the window.</summary>
    bool Fit()
    {
        bool again = false;
        foreach (var text in _lines)
        {
            var (had, (width, scale)) = (_narrower.GetValueOrDefault(text.Text), Drawn(text));
            if (had.Less > 0 && had.Scale != scale) again |= _narrower.Remove(text.Text);
            else if (width - (_all!.Width - 2 * Edge) is > 0 and var over) (_narrower[text.Text], again) = ((had.Less + over + 1, scale), true);
        }
        return again;
    }
}
