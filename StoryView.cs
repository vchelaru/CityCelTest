using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary;
using RenderingLibrary.Graphics;
using Stories;
using static CityCelTest.Panels;
using KeyboardState = Microsoft.Xna.Framework.Input.KeyboardState;
using Buttons = Microsoft.Xna.Framework.Input.Buttons;
using GamePadState = Microsoft.Xna.Framework.Input.GamePadState;
using Key = Microsoft.Xna.Framework.Input.Keys;

namespace CityCelTest;

/// <summary>
/// Shows the story with Gum, in the units and colors of the dashboard: a talk in a box at the bottom, a radio call at the top, the quest of now at the top left and the list
/// of all quests. The box types the text and splits what is too long into pages (Gum's DialogBox). How it all looks is in StoryLook.cs.
/// </summary>
public sealed partial class StoryView
{
    const float TellFor = 6;                                                    // seconds: a quest that is over
    readonly Palette _palette;
    readonly ContainerRuntime _root = Bare(), _driving = Bare();                // the second: what is on screen while driving, with the dials
    readonly Box _talk, _radio;
    readonly QuestPlate _quest;
    readonly Wrap _wrap;
    float _wraps;                                                               // seconds that it still shows
    readonly QuestList _list;
    readonly Hint _hint;
    Spot? _hinted;
    bool _closed;
    bool _press;                                                                // the hint names the key
    Story _story = new(StoryBook.Empty);
    int _shown = -1, _chosen, _marked = -1;
    string _hintKey = "";
    bool _asking;                                                               // the line is read, and the choices are there
    bool _typing;
    float _read;                                                                // seconds until a radio call goes on by itself
    Quest? _over;
    float _tell;

    /// <summary>After the dashboard, which starts Gum.</summary>
    public StoryView(Palette palette)
    {
        _palette = palette;
        _root.Dock(Dock.Fill);
        _root.AddToRoot();
        _driving.Dock(Dock.Fill);
        Hud.Add(_driving, Dashboard.Layer);
        _hint = MakeHint();
        _quest = MakeQuest();
        _wrap = MakeWrap();
        _radio = MakeRadio();
        _talk = MakeTalk();
        _list = MakeList();
        foreach (var box in new[] { _talk, _radio })
        {
            box.Dialog.LettersPerSecond = 45;
            box.Dialog.FinishedTypingPage += (_, _) => Typed(box);
            box.Dialog.PageAdvanced += (_, _) => (_typing, _read) = (true, 0);
            box.Dialog.FinishedShowing += (_, _) => { _story.Next(); Refresh(); };
            for (int i = 0; i < box.Rows.Length; i++)
            {
                int number = i;
                box.Rows[i].Back.Click += (_, _) => Pick(number);
                box.Rows[i].Back.RollOn += (_, _) => Choose(number);
            }
        }
        for (int i = 0; i < _list.Rows.Length; i++)
        {
            int row = i;
            _list.Rows[i].Back.Click += (_, _) => { _list.Chosen = _list.First + row; Follow(); };
        }
    }

    public Story Story
    {
        set
        {
            _story = value;
            (_over, _tell, _shown) = (value.Over, 0, -1);
            _list.All.Visible = false;
        }
    }

    /// <summary>A talk that takes the keys is on screen.</summary>
    public bool Talks => _story.Talk is { Radio: false };
    /// <summary>After Enter began something at a spot.</summary>
    public Action<Spot>? Entered;
    /// <summary>See CityGame.ButtonsLast.</summary>
    public Func<bool> ButtonsLast = () => false;
    /// <summary>The list of all quests is open.</summary>
    public bool Lists => _list.All.Visible;

    // ------------------------------------------------------------ keys and mouse
    /// <summary>What the keys do here: Enter begins what the hint says and goes on, 1 to 4 choose, J opens the list. True: they are not for driving now.</summary>
    public bool Keys(KeyboardState keys, KeyboardState last, GamePadState pad, GamePadState lastPad)
    {
        bool Pushed(Buttons b) => pad.IsButtonDown(b) && lastPad.IsButtonUp(b);
        bool Pressed(Key k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        if (Pressed(Key.J) && !Talks || Lists && Pressed(Key.Escape)) List(!Lists);
        bool up = Pressed(Key.W) || Pressed(Key.Up) || Pushed(Buttons.DPadUp), down = Pressed(Key.S) || Pressed(Key.Down) || Pushed(Buttons.DPadDown);
        bool enter = Pressed(Key.Enter) || Pushed(Buttons.A);
        if (Lists)
        {
            if (up || down) ListMove(down ? 1 : -1);
            if (enter) Follow();
            return true;
        }
        if (_story.Talk == null)
        {
            if (enter && _story.Enter() is { } spot) Entered?.Invoke(spot);
            return Talks;
        }
        for (int i = 0; i < 4; i++) if (Pressed(Key.D1 + i)) { Pick(i); return Talks; }
        if (Marks && (up || down)) Choose((_chosen + (down ? 1 : -1) + Math.Max(_story.Choices.Count, 1)) % Math.Max(_story.Choices.Count, 1));
        if (enter || Talks && Pressed(Key.Space)) Press();
        return Talks;
    }

    /// <summary>The whole line at once, then the next one, or the choice that is marked.</summary>
    internal void Press()
    {
        if (_story.Talk == null) return;
        if (!_asking) Now.Dialog.Visual.CallClick();
        else if (Marks) Pick(_chosen);
    }

    /// <summary>For pictures: everything that is typed is there.</summary>
    internal void Finish()
    {
        Refresh();
        if (_story.Talk != null && _typing) Press();
    }
    internal bool Asks => _asking;
    /// <summary>One of the choices is marked. In a call that is only so for the gamepad: the keys drive on, and the numbers answer.</summary>
    bool Marks => Talks || ButtonsLast();

    /// <summary>For tests: the wrap-up, for as long as it shows. Seen has it not, as it leaves by the clock.</summary>
    internal string? Over => _wrap.All.Visible ? $"[{_wrap.Title.Text} / Done!{string.Concat(_wrap.Rows.Where(r => r.Row.Visible).Select(r => $" / {((TextRuntime)r.Row.Children[0]).Text} {r.Yen.Text}"))}]" : null;

    /// <summary>For tests: what can be read on the screen.</summary>
    internal string Seen
    {
        get
        {
            var all = new List<string>();
            void See(ContainerRuntime part, string text) { if (part.Visible) all.Add(text); }
            See(_hint.All, $"hint {(_press ? $"[{_hintKey}] " : "")}{_hint.Text.Text}");
            See(_quest.All, $"quest [{_quest.Title.Text} / {_quest.Step.Text}{(_quest.Tip.Row.Visible ? $" / Tip {_quest.Tip.Yen.Text} {_quest.Tip.Time.Text}" : "")}]");
            foreach (var (box, name) in new[] { (_talk, "talk"), (_radio, "radio") })
            {
                var text = box.Text.Text ?? "";
                See((ContainerRuntime)box.Dialog.Visual, $"{name} {box.Name.Text}: {text[..Math.Min(box.Text.MaxLettersToShow ?? text.Length, text.Length)].Trim()}{(_typing ? "..." : "")}{(box.More.Visible ? " (more)" : "")}");
                if (box.Answers.Visible) all.Add(string.Join(' ', box.Rows.Where(r => r.Back.Visible).Select((r, i) => (i == _marked ? ">" : "") + $"[{r.Text.Text}]")));
            }
            if (Lists) all.Add("list " + string.Join(' ', _list.Rows.Where(r => r.Back.Visible).Select(r => $"[{r.Text.Text} / {r.Step.Text} / {r.State.Text}{(r.Shown.Visible ? " / shown" : "")}]")));
            return string.Join("; ", all).Replace('\n', ' ');
        }
    }

    /// <summary>Only when the choices are on screen.</summary>
    internal void Pick(int choice)
    {
        if (!_asking || choice >= _story.Choices.Count) return;
        _story.Pick(choice);
        Refresh();
    }

    void Choose(int choice)
    {
        if (!_asking) return;
        _chosen = choice;
        Mark();
    }

    void Mark()
    {
        _marked = Marks ? _chosen : -1;
        for (int i = 0; i < Now.Rows.Length; i++) Lit(Now.Rows[i], i == _marked);
    }

    // ------------------------------------------------------------ what is on screen
    Box Now => Talks ? _talk : _radio;

    /// <summary>Every frame that the dashboard is drawn.</summary>
    public void Show(float seconds)
    {
        if (_shown != _story.Changes) Refresh();
        if (_story.Talk is { Radio: true } && !_asking && _read > 0 && (_read -= seconds) <= 0) _radio.Dialog.Visual.CallClick();
        if (_tell > 0 && (_tell -= seconds) <= 0) ShowQuest();
        ShowTip(_quest.All.Visible && _tell <= 0 && _story.Doing is { Drives: true } ? _story.Tipped : null);
        if (_asking && _marked != (Marks ? _chosen : -1)) Mark();
        ShowHint();
        _wraps = _quest.All.Visible ? 0 : Math.Max(_wraps - seconds, 0);       // the next quest says what to do there
        bool wraps = _wraps > 0 && !Lists;
        if (_wrap.All.Visible != wraps) _wrap.All.Visible = wraps;
        bool any = _story.Talk != null || Lists, drives = _wrap.All.Visible || _quest.All.Visible || _hint.All.Visible;       // Gum makes garbage for every part that it goes through
        if (_root.Visible != any) _root.Visible = any;
        if (_driving.Visible != drives) _driving.Visible = drives;
    }

    void Refresh()
    {
        if (_shown == _story.Changes) return;
        _shown = _story.Changes;
        _asking = false;
        _read = 0;
        if (_story.Over != _over) (_over, _tell) = (_story.Over, _story.Over == null ? 0 : TellFor);
        ShowQuest();
        if (Lists) FillList();
        foreach (var box in new[] { _talk, _radio })
        {
            box.Answers.Visible = false;
            box.Fit?.Invoke();
            if (_story.Talk == null || box != Now) box.Dialog.IsVisible = false;
        }
        if (_story.Talk == null) return;
        Now.Name.Parent!.Visible = _story.Speaker != "";
        if (Now == _radio) ((GraphicalUiElement)_radio.Name.Parent!).Children[1].Visible = _story.Talk.Name != "";       // "on the radio": not for a line of a quest, which somebody in the car says on the way
        Write(Now.Name, _story.Speaker);
        Show(Now.Face, Now.Text, _story.Speaker, _story.Mood);
        Now.Dialog.TakingInput = true;
        SetFont(Now.Text, _story.Text);
        _typing = true;
        Now.Dialog.Show(_story.Text);
    }

    void Typed(Box box)
    {
        _typing = false;
        if (box.Dialog.PagesRemaining > 0 || _story.Choices.Count == 0)
        {
            _read = 1.2f + .045f * (box.Text.Text?.Length ?? 0);
            return;
        }
        box.Dialog.TakingInput = box.More.Visible = false;                      // the choices go on from here
        _asking = true;
        for (int i = 0; i < box.Rows.Length; i++)
        {
            bool there = i < _story.Choices.Count;
            box.Rows[i].Back.Visible = there;
            if (there) Write(box.Rows[i].Text, _story.Choices[i]);
        }
        box.Answers.Visible = true;
        Choose(0);
        box.Fit?.Invoke();
    }

    // ------------------------------------------------------------ quests
    void ShowQuest()
    {
        var quest = _tell > 0 ? _over : _story.Current;
        _quest.All.Visible = quest != null && !Lists && !_story.Stages;
        if (quest == null) return;
        Write(_quest.Title, quest.Title);
        bool failed = _story.State(quest.Name) == QuestState.Failed;
        Write(_quest.Step, _tell > 0 ? failed ? "Failed" : "Done!" : _story.Active(quest)!.Text);
        _quest.Step.Color = _tell <= 0 ? Color.White : failed ? Failed : Done;
    }

    internal void List(bool open)
    {
        _list.All.Visible = open;
        ShowQuest();
        if (!open) return;
        // what can be done first, and what is over last
        _list.Quests.Clear();
        foreach (var state in new[] { QuestState.Active, QuestState.Offered, QuestState.Done, QuestState.Failed }) _list.Quests.AddRange(_story.Book.Quests.Where(q => _story.State(q.Name) == state));
        _list.Chosen = Math.Max(_story.Current == null ? 0 : _list.Quests.IndexOf(_story.Current), 0);
        ListMove(0);
    }

    void ListMove(int by)
    {
        _list.Chosen = Math.Clamp(_list.Chosen + by, 0, Math.Max(_list.Quests.Count - 1, 0));
        _list.First = Math.Clamp(_list.First, Math.Max(_list.Chosen - _list.Rows.Length + 1, 0), _list.Chosen);
        FillList();
    }

    void Follow()
    {
        if (_list.Chosen < _list.Quests.Count) _story.Follow(_list.Quests[_list.Chosen]);
        FillList();
    }

    void FillList()
    {
        int count = _list.Quests.Count;
        for (int i = 0; i < _list.Rows.Length; i++)
        {
            var row = _list.Rows[i];
            row.Back.Visible = _list.First + i < count;
            if (!row.Back.Visible) continue;
            var quest = _list.Quests[_list.First + i];
            var state = _story.State(quest.Name);
            Write(row.Text, quest.Title);
            Write(row.Step, state switch { QuestState.Active => _story.Active(quest)!.Text, QuestState.Offered => quest.Steps[0].Text, _ => "" });
            row.State.Text = state.ToString().ToUpperInvariant();
            row.Badge.FillColor = state switch { QuestState.Active => Orange, QuestState.Offered => Yellow, QuestState.Done => Done, _ => Failed };
            row.Text.Color = state is QuestState.Active or QuestState.Offered ? Color.White : Pale;
            row.Shown.Visible = quest == _story.Current;
            row.Mark.Visible = _list.First + i == _list.Chosen;
        }
        _list.Foot.Text = count == 0 ? "No quests yet     J: close" : $"{(count > _list.Rows.Length ? $"{_list.First + 1} to {Math.Min(_list.First + _list.Rows.Length, count)} of {count}     " : "")}W, S: choose     Enter: show this one while driving     J: close";
    }

    /// <summary>Neither the list nor a wrap-up of before is left.</summary>
    internal void Clean()
    {
        List(false);
        _wraps = 0;
    }

    /// <summary>A quest is over: what it paid, what the player paid for repairs in it, and what they have now. It goes by itself, takes no key, and the next one takes its place.</summary>
    internal void WrapUp(string title, long paid, long repairs)
    {
        _wraps = TellFor + 1;
        Write(_wrap.Title, title);
        foreach (var ((row, yen), (sum, sign)) in _wrap.Rows.Zip([(paid, "+"), (repairs, "-")]))
        {
            row.Visible = sum > 0;                                              // a quest without money only says that it is done
            yen.Text = sign + Story.Money(sum);
        }
    }

    // ------------------------------------------------------------ what to do in a circle
    void ShowHint()
    {
        var spot = Lists ? null : _story.Inside;
        bool press = spot is { Asks: true } && _story.SlowEnough;
        string key = ButtonsLast() ? "A" : "Enter";
        bool closed = spot != null && !_story.IsOpen(spot);
        press &= !closed || _story.Closes(spot!);                               // somebody is still there and says that it is closed
        if (spot == _hinted && press == _press && key == _hintKey && closed == _closed) return;
        _closed = closed;
        (_hinted, _press, _hintKey) = (spot, press, key);
        _hint.All.Visible = spot != null;
        if (spot == null) return;
        _hint.Key.Visible = press;
        Write(_hint.Key.Children.OfType<TextRuntime>().Single(), key);
        var action = spot.Action;
        if (closed)
        {
            Write(_hint.Text, $"{spot.Called}: open {spot.Hours}");
            return;
        }
        string slower = spot.Asks ? "Stop" : "Slow down";
        Write(_hint.Text, press ? action! : spot.Named ?? (action == null ? slower : $"{slower} to {char.ToLowerInvariant(action[0])}{action[1..]}"));     // a place with a name says only that
    }
}
