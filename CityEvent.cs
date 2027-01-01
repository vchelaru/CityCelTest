using CarPhysics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Online;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// Events for all who play together, the demolition derby in the playground's bowl first: one player stands in the event's circle and starts it, all are put to their places and held while it
/// counts down, and the host keeps the round, see Online.Round. This is the part that every kind of event shares: the circle and the question, the placing, what is shown, and who tells whom.
/// A kind itself is a class in Online, like Derby.
/// </summary>
public sealed partial class CityGame
{
    static readonly RenderingLibrary.Graphics.Layer EventLayer = new();
    const float CircleFrom = 400;                                        // m from which the circle of an event is drawn
    const float SlowEnough = 6;                                          // m/s in the circle, and it can be started
    const double SaysEach = .2, SaysAnyway = 1;                          // s between two words of the host about a round that changed, and about one that didn't

    readonly Online.Event[] _events = [new Derby(Playground.InCity + Playground.Derby, Playground.DerbyWide, Playground.DerbyLong)];
    Stories.Spot[]? _eventSpots;
    readonly List<Stories.Spot> _circlesShown = [];
    (KeyHints Start, KeyHints Asked)[]? _eventKeys;
    Round? _round;
    (byte Serial, Online.Stage Stage)? _roundWas;
    byte _rounds;
    double _roundSaid;
    int _inCircle = -1;                                                  // the event in whose circle the car is
    bool _eventAsked;                                                    // whether to start it
    readonly (int Percent, string Text)[] _healthTexts = new (int, string)[Party.Players];

    /// <summary>For tests and the recording.</summary>
    internal Round? Round => _round;
    internal Online.Event[] Events => _events;

    internal string EventShown => _inCircle < 0 || _eventKeys == null ? "" : _eventAsked ? $"asked: {_eventKeys[_inCircle].Asked.Seen}" : $"start: {_eventKeys[_inCircle].Start.Seen}";
    /// <summary>The own car takes part in a round, until that is gone and the car stands at its place afterwards.</summary>
    bool InEvent => _round is { } r && r.In[Me];
    /// <summary>It is held: the round counts down, or the car is out.</summary>
    bool EventHolds => InEvent && (_round!.Stage == Online.Stage.Ready || _round.Out[Me]);
    Round? _roundBefore;                                                 // the last one that there was
    readonly float[] _barsSet = [-1, -1, -1];                            // what this last said of each player's bar and wreck
    readonly bool[] _wrecksSet = new bool[Party.Players];
    const float GateThick = 1, GateAhead = .3f;
    (Scene In, Batch Wall, float Long, float High)? _gate;               // the wall of the event that runs, in the scene that it was made for
    bool _gateStands;

    /// <summary>The wall across the way into the arena stands while the round says so: for the cars, and to see.</summary>
    void StandGate()
    {
        var gate = _round is { Closed: true } r ? r.Of.Gate : null;
        if (gate == null && !_gateStands) return;
        if (gate is not var (a, b, high))
        {
            _world.Wall = null;
            _gateStands = false;
            if (_gate is var (scene, wall, _, _) && scene == _scene) wall.Move(0, SceneRegion.Below(new(Vector4.Zero)), _origin);
            Session?.Note("event wall stands=0");
            return;
        }
        var middle = (a + b) / 2;
        float foot = _world.StreetAt(middle), length = Flat.Distance(a, b);
        // its inner side along the edge of the floor
        var outward = Flat.Normalize(new(b.Y - a.Y, a.X - b.X)) * (GateThick / 2);
        // what stops a car is a little before what is seen, or a nose would stand in it
        var stops = outward * (1 - GateAhead / (GateThick / 2));
        _world.Wall = (a + stops, b + stops, GateThick / 2, foot + high);
        if (!_gateStands) Session?.Note(FormattableString.Invariant($"event wall stands=1 from={a.X:F1},{a.Y:F1} to={b.X:F1},{b.Y:F1} foot={foot:F2} high={high:F2}"));
        _gateStands = true;
        if (_gate is not var (made, batch, was, tall) || made != _scene || was != length || tall != high)
        {
            batch = new Batch(ShopScenes.Gate(work => work(GraphicsDevice), _scene.Palette, length, high, GateThick), [SceneRegion.Below(new(Vector4.Zero))], true, moves: true);
            _gate = (_scene, batch, length, high);
            _scene.Standing = [batch];
            _scene.Areas = _scene.Areas;
        }
        batch.Move(0, new Copy(new Vector4(middle.X + outward.X - _origin.X, middle.Y + outward.Y - _origin.Y, foot, MathF.Atan2(b.Y - a.Y, b.X - a.X))), _origin);
    }
    readonly bool[] _outTold = new bool[Party.Players];

    /// <summary>The recording says of everybody who is out why, and where that car was here, so that a round which ended wrongly can be read from it. At the host and at the others.</summary>
    void TellDrops()
    {
        for (int n = 0; n < Party.Players; n++)
        {
            bool isOut = _round is { } r && r.In[n] && r.Out[n];
            if (isOut == _outTold[n]) continue;
            _outTold[n] = isOut;
            if (!isOut || Session == null) continue;
            var round = _round!;
            (Flat At, float Height, Flat Speed, string Seen)? car = n == Me ? (_car.State.InWorld, _car.State.Height, _car.Motion.Velocity, "own")
                : _party?[n]?.Car is { Any: true } told ? (new((float)told.Newest.X, (float)told.Newest.Y), told.Newest.Height, new(told.Newest.Velocity.X, told.Newest.Velocity.Y), "told") : null;
            string where = car is var (at, height, speed, seen) ? FormattableString.Invariant($"at={at.X:F1},{at.Y:F1} height={height:F2} speed={speed.Length():F1} far={round.Of.Far(at):F4} car={seen}") : "car=unknown";
            Session.Note(FormattableString.Invariant($"event drop player={n} why={round.Why[n]} by={(round.By[n] == Knock.Solid ? "-" : round.By[n].ToString())} clock={round.Clock:F1} stage={round.Stage} {where}"));
        }
    }

    /// <summary>For tests: whether the wall of an event stands.</summary>
    internal bool GateStands => _gateStands;

    /// <summary>Something that the event which runs holds off for those in it. tried: the player just did, and is told.</summary>
    bool EventOff(Held what, bool tried = true)
    {
        if (!InEvent || (_round!.Of.Holds & what) == 0) return false;
        if (tried) Notify($"Not during the {_round.Of.Name.ToLowerInvariant()}", $"event off what={what}", 2);
        return true;
    }

    void MakeEventKeys(Palette palette)
    {
        if (_eventKeys != null) return;
        _eventKeys = [.. _events.Select(e => (Make(KeyHints.Event(e.Name), KeyHints.EventButtons(e.Name)), Make(KeyHints.EventAsked, KeyHints.EventAskedButtons)))];

        KeyHints Make((string, string)[] keys, (string, string)[] buttons)
        {
            var hints = new KeyHints(0, 14, palette, keys, buttons);
            hints.All.Anchor(Gum.Wireframe.Anchor.Bottom);
            hints.All.Y = -14;                                         // between the round map and the dials, under the car
            hints.All.Visible = false;
            Hud.Add(hints.All, EventLayer);
            return hints;
        }
    }

    /// <summary>The circles that are drawn: those of the quests, and those of the events while none runs and the car is near.</summary>
    List<Stories.Spot> CirclesShown()
    {
        _eventSpots ??= [.. _events.Select(e => new Stories.Spot(e.Name, e.Circle, e.Radius, false, null))];
        _circlesShown.Clear();
        _circlesShown.AddRange(_story.Shown);
        if (_round == null) foreach (var spot in _eventSpots) if (Flat.Distance(spot.Place, _car.State.InWorld) < CircleFrom) _circlesShown.Add(spot);
        return _circlesShown;
    }

    /// <summary>The keys and buttons in the circle of an event. True: Esc was for the question, and not for the menu.</summary>
    bool EventKeys(KeyboardState keys, KeyboardState last)
    {
        bool Pressed(Keys k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        int at = -1;
        bool free = IsActive && !_pause.Open && !Waits && !_free && _story.Talk == null && _story.Playing == null && _round == null && _jump == null;
        for (int i = 0; free && i < _events.Length; i++)
            if (Flat.Distance(_events[i].Circle, _car.State.InWorld) < _events[i].Radius && MathF.Abs(_car.State.Speed) < SlowEnough && _circles.Holds(_eventSpots![i], _car.State.InWorld, _car.State.Height)) at = i;
        if (at != _inCircle) (_inCircle, _eventAsked) = (at, false);
        if (at < 0) return false;
        bool yes = Pressed(Keys.Enter) || _push.A;
        if (!_eventAsked)
        {
            if (!yes) return false;
            if ((_party?.There.Count() ?? 1) < _events[at].Least) Notify($"The {_events[at].Name.ToLowerInvariant()} needs {_events[at].Least} players. Esc: play together", "event refused why=alone");
            else _eventAsked = true;
            return false;
        }
        bool no = Pressed(Keys.Escape) || Pressed(Keys.Back) || _push.B;
        if (yes) StartEvent(_events[at]);
        if (yes || no) _eventAsked = false;
        return no;
    }

    /// <summary>The player at this computer wants it to begin: the host does it, and anybody else asks the host.</summary>
    void StartEvent(Online.Event e)
    {
        Session?.Note($"event asked kind={e.Number} by={Me}");
        if (_party is Host) BeginRound(e);
        else _party?.Say(Kind.Event, [e.Number]);
    }

    /// <summary>At the host.</summary>
    void BeginRound(Online.Event e)
    {
        if (_party is not Host host || _round != null) return;
        Span<bool> there = stackalloc bool[Party.Players];
        for (int i = 0; i < Party.Players; i++) there[i] = host[i] != null;
        if (Online.Round.Begin(e, there, ++_rounds) is not { } round) { Session?.Note("event refused why=alone"); return; }
        _round = round;
        SayRound();
    }

    void SayRound()
    {
        if (_party is not Host host || _round is not { } r) return;
        host.Say(Kind.Event, r.Bytes());
        (r.Changed, _roundSaid) = (false, _partyTime);
    }

    /// <summary>What the others say about an event: the host its round, somebody else a wish to start one, or what hit their car.</summary>
    void EventSaid(in Happening h)
    {
        if (_party is Host)
        {
            if (h.From == Me) return;
            if (h.Kind == Kind.Knock) { if (Knock.Read(h.Data) is { } k) Knocked(h.From, k); }
            else if (h.Data.Length == 1 && h.Data[0] is var number && Array.Find(_events, e => e.Number == number) is { } wished && _party[h.From]?.Car is { Any: true } car
                && Flat.Distance(new((float)car.Newest.X, (float)car.Newest.Y), wished.Circle) < wished.Radius + 5) BeginRound(wished);
            return;
        }
        if (h.From != 0 || h.Kind != Kind.Event) return;
        _round = Online.Round.Read(h.Data, _events);
        if (_round == null && h.Data.Length > 0) Session?.Note($"event unread bytes={h.Data.Length}");
    }

    void Knocked(int player, in Knock k)
    {
        if (_round is not { } r) return;
        float before = r.Health[player];
        r.Knocked(player, k);
        Session?.Note(FormattableString.Invariant($"event knock player={player} by={k.By} way={k.Way.X:F2},{k.Way.Y:F2} theirs={k.Theirs.X:F2},{k.Theirs.Y:F2} speed={k.Speed:F1} health={before:F3}>{r.Health[player]:F3}"));
    }

    /// <summary>The own car was hit: during an event the host hears by what.</summary>
    void KnockOf(in Blow b)
    {
        if (_party == null || _round is not { Stage: Online.Stage.On } r || !r.Plays(Me)) return;
        var way = new Flat(b.Way.X, b.Way.Y);
        way = way.Length() > .1f ? Flat.Normalize(way) : new(0, 1);                          // a fall on the roof
        // two that lean on each other hit again and again, each time with little: no more than the blow itself can have been
        var k = _otherCars?.Touched() is var (by, theirs, speed) && r.In[by] ? new Knock(way, by, theirs, Math.Min(speed, 2.5f * b.Speed)) : new(way, Knock.Solid, default, b.Speed);
        k = k with { Speed = Math.Clamp(k.Speed, 0, Knock.Fastest) };
        if (_party is Host) Knocked(Me, k); else _party.Say(Kind.Knock, k.Bytes());
    }

    /// <summary>In every frame, after the news of the others.</summary>
    void StepEvent(float seconds)
    {
        if (_party == null) _round = null;
        else if (_party is Host host && _round is { } r)
        {
            for (int n = 0; n < Party.Players; n++)
                if (host[n] == null) r.Gone(n);
                else if (n == Me) r.Drives(n, _car.State.InWorld);
                else if (host[n]!.Car is { Any: true } car) r.Drives(n, new((float)car.Newest.X, (float)car.Newest.Y));
            var stage = r.Stage;
            if (!r.Step(seconds))
            {
                _round = null;
                host.Say(Kind.Event, []);
            }
            else if (r.Stage != stage || _partyTime - _roundSaid > (r.Changed ? SaysEach : SaysAnyway)) SayRound();
        }
        else _round?.Passes(seconds);
        TellDrops();
        (byte, Online.Stage)? now = _round is { } round ? (round.Serial, round.Stage) : null;
        if (now != _roundWas) RoundChanged(_roundWas, _round);
        else if (_round != null) _roundBefore = _round;
        _roundWas = now;
        // only what the round says, and only when that changes: bars and wrecks may be somebody else's when no round runs
        for (int n = 0; n < Party.Players; n++)
        {
            float bar = _round?.Shown(n) ?? -1;
            bool wreck = _round?.Wreck(n) ?? false;
            if (bar != _barsSet[n]) ShowHealth(n, _barsSet[n] = bar);
            if (wreck != _wrecksSet[n]) SetWreck(n, _wrecksSet[n] = wreck);
        }
        StandGate();
    }

    void RoundChanged((byte Serial, Online.Stage Stage)? was, Round? r)
    {
        Session?.Note(r == null ? "event none" : FormattableString.Invariant($"event kind={r.Of.Number} round={r.Serial} stage={r.Stage} clock={r.Clock:F1} in={string.Join("", r.In.Select(i => i ? 1 : 0))} out={string.Join("", r.Out.Select(i => i ? 1 : 0))} health={string.Join(',', r.Health.Select(h => h.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)))} winner={r.Winner}"));
        if (r == null)
        {
            // the result has been shown: those who took part stand at their places, whole
            if (_roundBefore is { Stage: Online.Stage.Over } over && over.In[Me] && _party != null) ToEvent(over.After(Me));
            _roundBefore = null;
            return;
        }
        _roundBefore = r;
        bool began = was?.Serial != r.Serial;
        if (began && r.Stage != Online.Stage.Over && r.In[Me]) ToEvent(r.Begins(Me));
        if (r.Stage == Online.Stage.On) Notify("Go!", "event go");
        if (r.Stage != Online.Stage.Over) return;
        string name = r.Of.Name.ToLowerInvariant();
        Notify(r.Winner == Online.Round.Tie ? $"The {name} is a tie" : r.Winner == Me ? $"You win the {name}" : $"{_party?[r.Winner]?.Name ?? "Nobody"} wins the {name}", $"event over winner={r.Winner}", r.Of.Shows);
    }

    /// <summary>The car is whole and stands at a place of an event, once the ground there is ready and the picture is covered.</summary>
    void ToEvent(Place place)
    {
        LeaveShop();
        ShowCars(false);
        _storyView.List(false);
        _free = _worldMap.Open = false;
        BeginJump(Way());

        IEnumerable<(Flat Position, float Heading, float? Height)?> Way()
        {
            while (!Comes(place.At) || Cover < 1) yield return null;
            Repair();
            FillTank();
            yield return (place.At, place.Heading, null);
        }
    }

    /// <summary>The clock of a round at the top, and for those who take part how they stand.</summary>
    void DrawEvent(Matrix fromWindow)
    {
        if (_round is not { Stage: not Online.Stage.Over } r || _loading != null || Waits) return;
        int left = (int)MathF.Ceiling(r.Clock);
        string text = r.Stage == Online.Stage.Ready ? $"{r.Of.Name} in {left}" : r.In[Me] && r.Out[Me] ? $"You are out   {left / 60}:{left % 60:00}" : $"{r.Of.Name}   {left / 60}:{left % 60:00}";
        float unit = WindowSize.Y / 720f * (r.Stage == Online.Stage.Ready ? 1.8f : 1.2f);
        var size = _font.MeasureString(text) * unit;
        var at = new Vector2((WindowSize.X - size.X) / 2, 192 * WindowSize.Y / 720f);                 // below the rear view mirror
        _sprites.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: fromWindow);
        _sprites.Draw(_dot, new Rectangle((int)(at.X - 12 * unit), (int)(at.Y - 5 * unit), (int)(size.X + 24 * unit), (int)(size.Y + 10 * unit)), WorldMap.Ink);
        _sprites.DrawString(_font, text, at, Color.White, 0, Vector2.Zero, unit, SpriteEffects.None, 0);
        _sprites.End();
    }

    /// <summary>What can be done in the circle of an event, over the picture of the world.</summary>
    void DrawEventKeys(Point picture)
    {
        if (_eventKeys == null) return;
        bool any = false;
        for (int i = 0; i < _eventKeys.Length; i++)
        {
            var (start, asked) = _eventKeys[i];
            (start.All.Visible, asked.All.Visible) = (i == _inCircle && !_eventAsked, i == _inCircle && _eventAsked);
            start.Buttons = asked.Buttons = ButtonsLast;
            start.Kind = asked.Kind = PadKind;
            any |= i == _inCircle;
        }
        if (any) Hud.Draw(EventLayer, picture);
    }
}
