using System.Diagnostics;
using System.Globalization;
using System.Text;
using CarPhysics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Online;
using Traffic;
using Region = CityGen.Region;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// A game with others that plays itself, for Tests/together.py: --together DIR COPY MINUTES CODE ADDRESS, where copy 0 hosts and 1 and 2 join it at that address, on this computer or others. --players N: copies up to N - 1 join, 3 without it.
/// --port P: the UDP port that they play at, so that two runs on one computer never meet; 47801 without it. All real: the sockets, the
/// physics. Every 30 s each copy writes what it needs and what it sees, all at the same moment, so that the three can be compared. --storm: they stand beside each other in changing
/// storms instead, and take pictures at the same moments. --two: for Tests/dropout.py, there is only copy 1 to wait for, they only drive, and write every second. --derby: for Tests/derby.py, as --two, but in the bowl of the playground, where the
/// host drives before the other one joins, and every 5 s with where the loose things lie. They begin by the clock of the traffic, which is the host's for all.
/// </summary>
public sealed partial class CityGame
{
    sealed class TogetherRun(CityGame game, string folder, int copy, double minutes, string code, string address, bool storm, bool two, bool derby, bool contest, string? watch = null, int players = 3, bool plane = false, bool rails = false)
    {
        /// <summary>The port that --port names, for a run beside another one on the same computer.</summary>
        public static int PortOf(string[] args) => Array.IndexOf(args, "--port") is >= 0 and var i && i + 1 < args.Length ? int.Parse(args[i + 1]) : Port;
        public const int Port = 47801;                                   // and not Party.Port, where somebody may want to host on the same computer. Tests/dropout.py has it too
        readonly double Each = two || contest || rails ? 1 : 30;                            // s from one line to the next
        static readonly string[] Names = ["Host", "Ann", "Bob", "Cy", "Dan", "Eve"];
        static readonly double[] Pictures = [15, 35, 55, 75, 95];
        const double Asks = 105;                                         // when the host asks for lightning
        const double Starts = 20, Turns = 8;                             // s of the traffic's clock: they begin at a multiple of this, and for so long before it the host turns its wheels
        static readonly string Computer = OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "Mac" : "Linux";

        readonly StreamWriter _out = new(Path.Combine(folder, $"copy{copy}.txt"), false) { AutoFlush = true };
        readonly List<double> _frames = new(40000);
        readonly HashSet<int> _bolts = [];
        readonly HashSet<string> _done = [];
        DateTime? _start;
        double? _begins;                                                 // by the traffic's clock
        bool _goes;
        double _written, _stuck, _back, _sinceHere, _joins;
        long _last, _sent;
        Flat _was;
        Tour? _tour;
        Region? _toured;
        string? _picture;
        int _look;                                                       // that it paints in the next frame
        Stories.LoadSize? _carries;                                      // the size of its package, whatever talks/ says
        double _stands;                                                  // until then
        bool _rams;                                                      // straight on until it is hit
        static readonly (int Side, double Minute)[] Walls = [(1, .8), (-1, 1.06)];
        int _side;
        int? _wall;                                                      // the side of the wall that it will be put before, as soon as no jump runs
        double _wallAt, _placed;                                         // when that was due, and when it was put there
        Func<bool>? _clear;                                              // until the way to the wall is free: whether it is
        /// <summary>A key that it holds down in the next frame, as if somebody pressed it.</summary>
        public Keys? Key { get; private set; }

        public string Code => code;
        string At(string name) => Path.Combine(folder, name);
        double Now => _start is { } start ? (DateTime.UtcNow - start).TotalSeconds : -1;
        static string F(FormattableString s) => FormattableString.Invariant(s);

        bool Once(string what, double at) => Now >= at && Now < at + 20 && _done.Add(what);

        int OwnHits() => game._hits.Count + (game._damage.TryGetValue(game._cars[game._driven].File, out var d) ? d.Events.Count(e => e.Repair == 0) : 0);
        int _hitsWere;
        double _hitAt = -99;                                             // when the number of hits of the own car changed last: the others hear of a hit a moment later

        /// <summary>In every frame, after the news of the others. What the driver does.</summary>
        public DriverInput Step(double seconds)
        {
            long now = Stopwatch.GetTimestamp();
            if (_last != 0) _frames.Add(Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds);
            _last = now;
            Meet(seconds);
            // that the other has another version, as the player reads it
            if (game.Noticed is { } said && said.Contains("another version") && _done.Add("note")) { _out.WriteLine($"note {said}"); _picture = "note"; }
            if (game._party != null && OwnHits() is var hits && hits != _hitsWere) (_hitsWere, _hitAt) = (hits, Now);
            if (derby && !_goes && _start == null) return copy == 0 ? Derby() : new(0, 0, Stop: true);
            if (contest && !_goes && _start == null) return copy == 0 && !Races ? InCircle() : new(0, 0, Stop: true);
            if (!_goes) return new(0, copy == 0 && _start != null && Now > -Turns ? 1 : 0, Stop: true);
            if (Now > minutes * 60 + 3) { if (contest && _overs < Rounds) Console.WriteLine(F($"event result: only {_overs} of {Rounds} rounds ended")); _out.WriteLine("end"); _out.Dispose(); game.Done = true; game.Exit(); return default; }
            if (Math.Floor(Now / Each) is var n && n > _written) { _written = n; Write(); }
            if (plane) return Planes();
            if (rails) { Rails(); return new(0, 0, Stop: true); }
            if (storm) { Storm(); return new(0, 0, Stop: true); }
            if (derby && watch != null) return copy == 1 ? Watch() : Through();
            if (derby) return Now < 25 ? Derby() : new(0, 0, Stop: true);
            if (contest) return Races ? Race() : Contest();
            if (two) Paints(); else Happens();
            return Drive(seconds);
        }

        void Meet(double seconds)
        {
            var me = (ITogether)game;
            me.Typed[PauseMenu.Name] = Names[copy];
            if (copy == 0)
            {
                if (game._party == null && _done.Add("hosts"))
                {
                    me.Host();
                    Console.WriteLine(game._party != null ? "hosting" : $"not hosting: {string.Join(' ', me.Lines)}");
                }
                if (_begins == null && game._traffic is { } traffic && game._party?.There.Count(p => p.Car.Any) == (two ? 1 : players - 1)) _begins = Math.Ceiling((traffic.Seconds + Turns + 1) / Starts) * Starts;
            }
            else if (!game.Together && (derby && _joins == 0 ? _joins = 12 : _joins -= seconds) <= 0)
            {
                _joins = 3;
                if (address == "list")
                {
                    // as a player does: the first game at home that can be joined, so that no address is written anywhere
                    me.Search(true);
                    if (me.Games.FirstOrDefault(g => g.Not == Why.None) is { } found) { me.Join(found); me.Search(false); }
                }
                else
                {
                    (me.Typed[PauseMenu.Address], me.Typed[PauseMenu.Code]) = (address, code);
                    me.Join();
                }
                _out.WriteLine(F($"joins {Now:F1} {string.Join(' ', game._why)}"));
            }
            else if (_begins == null && game._traffic is { } traffic && game._party?[0]?.Car is { Any: true } host && host.Newest.WheelAngle > .2f && (!derby || host.Newest.Velocity.Length() < .5f)) _begins = Math.Ceiling(traffic.Seconds / Starts) * Starts;       // in the derby the host also steers while it drives, before it knows when they begin: only wheels that turn in a car that stands are the sign
            if (_goes || _begins is not { } begins || game._traffic is not { } clock) return;
            _start = DateTime.UtcNow.AddSeconds(begins - clock.Seconds);         // again in every frame until then: the clock may still have to become right
            if (Now < 0) return;
            _goes = true;
            _out.WriteLine(F($"start {_start:O} {Computer}"));
        }

        // ------------------------------------------------------------ what happens, in every 10 minutes
        void Happens()
        {
            double of = Math.Floor(Now / 600) * 600;
            int k = (int)(of / 600);
            void At(string what, int who, double minute, Action action)
            {
                if (copy != who || !Once($"{what} {k}", of + minute * 60)) return;
                _out.WriteLine(F($"does {Now:F1} {what}"));
                action();
            }
            At("paints", 1, .2, () => Paint(k + 1));
            At("another car", 2, .3, () => game.ChangeTo("van"));
            At("paints", 2, .35, () => Paint(k + 2));
            At("paints", 0, .7, () => Paint(k + 3));
            At("takes a parcel", 1, .4, () => Talk("genzo"));
            At("medium", 1, .75, () => _carries = Stories.LoadSize.Medium);
            At("hands it over", 1, 2.2, () => Talk("delivered"));
            At("takes a parcel", 0, 1.35, () => Talk("genzo"));
            At("large", 0, 1.55, () => _carries = Stories.LoadSize.Large);
            At("hands it over", 0, 3.7, () => Talk("delivered"));
            At("takes a large one", 2, 1.35, () => { _carries = Stories.LoadSize.Large; Talk("genzo"); });
            At("hands it over", 2, 3.7, () => Talk("delivered"));
            At("H with a package", 2, 2.6, game.LoadFiles);
            At("H with a package", 0, 3.3, game.LoadFiles);
            Resize();
            // the end of a wall, first with the left half of the front and then with the right
            foreach (var (side, at) in Walls)
            {
                At($"wall {side}", copy, at, () => (_wall, _wallAt) = (side, Now));
                At($"dents {side}", copy, at + .2, () => Dents(side));
            }
            // beside each other, with a picture of each car by all of them
            At("beside, with packages", 1, 1.6, Beside);
            At("beside, with packages", 2, 1.65, Beside);
            if (copy > 2) At("beside", copy, 1.63 + copy * .015, Beside);
            At("stands", copy, 1.58, () => _stands = Now + 34);
            if (players > 3)
            {
                // all of them from the seat of each as they drive off, with a bar over every car as in an event
                At("bars", copy, .05, () => { for (int n = 0; n < Party.Players; n++) game.TryHealth(n, 1 - n * .15f); });
                At("picture of all", copy, .1, () => _picture = $"all_{k}");
                At("picture of all, later", copy, .16, () => _picture = $"allb_{k}");
                At("no bars", copy, .19, () => { for (int n = 0; n < Party.Players; n++) game.TryHealth(n, -1); });
            }
            double each = .21 / players;                                 // all pictures in the time that three had
            for (int i = 0; i < players; i++)
            {
                int who = i;
                At($"looks at {who}", copy, 1.9 + who * each, () => LookAt(who));
                At($"picture of {who}", copy, 1.9 + (who + 4 / 7.0) * each, () => _picture = $"car{who}_{k}");
            }
            At("looks at the road", copy, 2.13, () => game.Look(null, default));
            At("cloudy", 0, .5, () => Sky(.9f, 8, .3f, false));
            At("storm", 0, 2.25, () => Sky(1, 45, 1, false));
            At("far", 1, 3.1, () => Jump(.35));
            At("far", 2, 3.6, () => Jump(.7));
            At("hail", 0, 4.25, () => Sky(1, 20, 1, true));
            At("fair", 0, 5.25, () => Sky(.3f, 4, 0, false));
            At("beside", 1, 6.1, Beside);
            At("beside", 2, 6.2, Beside);
            if (copy > 2) At("beside", copy, 6.15 + copy * .03, Beside);
            At("leaves", 1, 7.1, () => { ((ITogether)game).Leave(); _joins = 4; });
            At("H", 2, 8.1, game.LoadFiles);
            At("R", 0, 8.6, () => game.Begin("R"));
            At("R", 2, 9.1, () => game.Begin("R"));
            At("mends", 1, 9.3, game.Repair);
        }

        /// <summary>Before the first failure, between two, and the host while the guest is gone. The car is hit a frame before, so that the other computer still works on that dent when the look comes.</summary>
        void Paints()
        {
            if (_look > 0) Paint(_look);
            _look = 0;
            foreach (var (who, at, look) in new[] { (1, 4, 3), (0, 6, 1), (1, 46, 5), (0, 90, 2) })
                if (copy == who && Once($"paints {at}", at))
                {
                    _look = look;
                    game.Struck(new(new(0, game._car.Values.Width / 2, .6f), -System.Numerics.Vector3.UnitY, 12, 1, .8f, default));
                }
        }

        /// <summary>All of it at once, with the first of the answers.</summary>
        void Talk(string name)
        {
            game.Story.Start(name);
            while (game.Story.Talk != null) if (game.Story.Choices.Count > 0) game.Story.Pick(0); else game.Story.Next();
        }

        /// <summary>In every frame, because H reads talks/ again.</summary>
        void Resize()
        {
            if (_carries is not { } size) return;
            foreach (var quest in game.Story.Book.Quests)
                if (game.Story.Active(quest) is { Carries: { } now } step && now != size) quest.Steps[Array.IndexOf(quest.Steps, step)] = step with { Carries = size };
        }

        /// <summary>Puts the whole car before the end of a wall in town that only covers one side of its front, 1 for left, and drives into it. The place is looked for in the frames
        /// that follow, a few ms in each, see Look: a search that holds the game for seconds makes a gap in the line of all who play with it, and finds less on a busy computer.</summary>
        void Wall(int side)
        {
            var town = game.Story.Book.Spots.First(s => s.Opens == Stories.StoryBook.Opened[copy % Stories.StoryBook.Opened.Length]).Place;
            _rams = false;
            game.Restart(town, 0, "jump");
            var origin = game._origin;                                   // the next Restart may move it
            town = game._car.State.InWorld;                              // beside it when another player stands there
            game.Repair();
            // a car of the traffic that turns in comes where nothing was to be seen: first the walls with no lane before them
            List<Flat> lanes = [];
            var map = game._traffic!.Map;
            foreach (var l in (map.There(map.RegionAt(town.X, town.Y)) ?? []).SelectMany(n => n.Links))
            {
                var off = new Flat((float)(l.X - origin.X), (float)(l.Y - origin.Y));
                if (Flat.Distance(off, game._car.State.Position) < l.Length + 200)
                    for (float s = 0; s < l.Length; s++) if (l.At(s) is var at && off + new Flat(at.X, at.Y) is var here && Flat.Distance(here, game._car.State.Position) < 80) lanes.Add(here);
            }
            // parked cars of the scenery and the like, which are no things until something hits them
            List<Standing> stand = [];
            game._world.Standing(town, 80, stand);
            _looks = new(side, town, origin, game._car.State.Position, lanes, stand, Now);
        }

        /// <summary>A search for the end of a wall that goes on: where the car stood when it began, and why the places so far were none.</summary>
        sealed class Looking(int side, Flat town, Flat origin, Flat home, List<Flat> lanes, List<Standing> stand, double began)
        {
            public readonly int Side = side;
            public readonly Flat Town = town, Origin = origin, Home = home;
            public readonly List<Flat> Lanes = lanes;
            public readonly List<Standing> Stand = stand;
            public readonly double Began = began;
            public readonly Random Luck = new(2);
            public int Tries, NoWall, NoEnd, Comes, Lane;
            public (Flat By, float Turn, float Far, Func<Flat, bool> Before, int Try)? AcrossLane;     // the first wall that was only left out for the lane before it
        }
        Looking? _looks;
        const double LooksFor = 6, NoLanes = 4, LooksEach = .008;      // s that a search takes at most, in which it takes no wall across a lane, and s of it in one frame

        /// <summary>In every frame while a wall is looked for. The car stands.</summary>
        void Look()
        {
            var l = _looks!;
            int side = l.Side;
            var (town, origin) = (l.Town, l.Origin);
            bool Take(Flat by, float turn, float far, Func<Flat, bool> before, int tried)
            {
                if (Comes(before, origin)) return false;
                game.Restart(town + by, turn, "jump");
                (_rams, _stands, _placed, _looks) = (true, _wallAt + 14, Now, null);
                _clear = () => !Comes(before, origin);
                _out.WriteLine(F($"wall {side} at {town.X + by.X:F1} {town.Y + by.Y:F1} heading {turn:F2} after {far:F1} m{(l.Lanes.Exists(p => before(p)) ? ", across a lane" : "")}, try {tried} in {Now - l.Began:F2} s"));
                return true;
            }
            // when no wall without a lane was found in its time, the first one with a lane, as soon as nobody comes: not whichever the search happens to pass then
            if (Now - l.Began >= NoLanes && l.AcrossLane is var (keptBy, keptTurn, keptFar, keptBefore, keptTry) && Take(keptBy, keptTurn, keptFar, keptBefore, keptTry)) return;
            for (var since = Stopwatch.StartNew(); since.Elapsed.TotalSeconds < LooksEach;)
            {
                l.Tries++;
                float turn = l.Luck.Next(24) * MathF.PI / 12;
                Flat ahead = new(MathF.Cos(turn), MathF.Sin(turn)), left = new(-ahead.Y, ahead.X), by = new(l.Luck.NextSingle() * 80 - 40, l.Luck.NextSingle() * 80 - 40);
                var from = l.Home + by;
                float height = game._near.StreetAt(from), far = 0;
                bool Solid(float along, float aside, float round = .05f) => game._near.PushOut(from + ahead * along + left * (aside * side), round, height) != Flat.Zero;
                bool Free(float along) { for (float aside = -1.2f; aside < 1.3f; aside += .4f) if (Solid(along, aside, .3f)) return false; return true; }        // no gap for a pole
                // most places have nothing at all where the wall must be, and one circle over all of it says so: the end of a wall 7.5 to 11.5 m ahead, on that side
                if (!Solid(9.25f, .9f, 2.5f)) { l.NoWall++; continue; }
                while (far < 11 && Free(far)) far += .25f;
                if (far is < 7 or >= 11 || MathF.Abs(game._near.StreetAt(from + ahead * (far - 1)) - height) > .3f) { l.NoWall++; continue; }
                far += .5f;                                              // into the wall, whose front is less than that away
                bool ends = true;
                for (float aside = .1f; aside < 1.7f; aside += .2f) ends &= Solid(far, aside) && !Solid(far - .8f, aside);
                for (float aside = -1.6f; aside < -.15f; aside += .2f) for (float along = far - .8f; along < far + 2; along += .2f) ends &= !Solid(along, aside);
                // nor anything that stands or drives there
                bool Before(Flat at) => Flat.Dot(at - from, ahead) is > -3 and < 13 && MathF.Abs(Flat.Dot(at - from, left)) < 3;
                var things = game._car.Things!;
                for (int i = 0; ends && i < things.Count + things.PushedCount; i++) ends = things.Place(i < things.Count ? i : things.Pushed(i - things.Count), origin).At is var at && !Before(new(at.X, at.Y));
                ends &= !l.Stand.Exists(t => Before(new((float)(t.X - origin.X), (float)(t.Y - origin.Y))));
                if (!ends) { l.NoEnd++; continue; }
                if (Now - l.Began < NoLanes && l.Lanes.Exists(p => Before(p))) { l.Lane++; l.AcrossLane ??= (by, turn, far, Before, l.Tries); continue; }
                if (Take(by, turn, far, Before, l.Tries)) return;
                l.Comes++;
            }
            if (Now - l.Began < LooksFor && Now < _wallAt + 8) return;
            _looks = null;
            _out.WriteLine(F($"wall {side}: none in {l.Tries} tries: {l.NoWall} no wall ahead, {l.NoEnd} not its end or something stands there, {l.Comes} somebody comes, {l.Lane} across a lane"));
        }

        /// <summary>Whether a car of the traffic or another player is there now, or will be in the seconds that the way to the wall takes if it goes straight on.</summary>
        bool Comes(Func<Flat, bool> there, Flat origin)
        {
            bool Will(double x, double y, Flat speed)
            {
                var at = new Flat((float)(x - origin.X), (float)(y - origin.Y));
                for (float s = 0; s <= 4; s += .2f) if (there(at + speed * s)) return true;
                return false;
            }
            return game._traffic!.All.Any(c => c.Doing != Doing.Away && Will(c.X, c.Y, new Flat(MathF.Cos(c.Heading), MathF.Sin(c.Heading)) * c.Speed))
                || game._party!.There.Any(p => p.Number != game.Me && p.Car is { Any: true } car && Will(car.Newest.X, car.Newest.Y, new(car.Newest.Velocity.X, car.Newest.Velocity.Y)));
        }

        /// <summary>The hits that each car has here, in its own directions: x ahead, y to the left. And how far the left and the right half of its front are bent.</summary>
        void Dents(int side)
        {
            game.Finish();
            foreach (var p in game._party!.There)
            {
                var other = p.Number == game.Me ? null : game._others.GetValueOrDefault(p.Number);
                var damage = p.Number == game.Me ? game._damage.GetValueOrDefault(game.DrivenFile) : other is { Work: null } ? other.Damage[0] : null;
                var hits = other?.All ?? damage?.Events.Where(e => e.Repair == 0).Select(e => e.Hit).ToList() ?? [];
                float Bent(int half) => damage == null ? 0 : Enumerable.Range(0, damage.Now.Length).Where(i => damage.Body.Rest[i] is { X: > .5f } rest && rest.Y * half > .1f).Sum(i => System.Numerics.Vector3.Distance(damage.Now[i], damage.Body.Rest[i]));
                _out.WriteLine(F($"dents {side} player {p.Number} {(other == null ? "own" : "seen")} left {Bent(1):F2} right {Bent(-1):F2} hits {string.Join(" / ", hits.Select(h => F($"at {h.At.X:F2} {h.At.Y:F2} way {h.Way.X:F2} {h.Way.Y:F2} speed {h.Speed:F1} wide {h.Wide:F1}")))}"));
            }
        }

        /// <summary>From behind, over the car of this player.</summary>
        void LookAt(int who)
        {
            if (game._party!.There.FirstOrDefault(p => p.Name == Names[who]) is not { } p) return;
            var o = game._others.GetValueOrDefault(p.Number);
            if (p.Number != game.Me && o?.Pose == null) return;
            var (at, height, turn) = p.Number == game.Me ? (game._car.State.InWorld, game._car.State.Height, game._car.State.Heading) : (new Flat((float)o!.Now.X, (float)o.Now.Y), o.Now.Height, o.Now.Heading);
            Flat ahead = new(MathF.Cos(turn), MathF.Sin(turn)), eye = at - ahead * 5.5f + new Flat(-ahead.Y, ahead.X) * 2.5f;
            game.Look(new(eye.X, eye.Y, height + 3), new(at.X, at.Y, height + .9f));
        }

        /// <summary>With the keys of the shop, but from where the car is.</summary>
        void Paint(int look)
        {
            game._paintPlan = game._paintPlan with { Limit = 101 };       // dented cars too, for the test
            game.Enter(game.Story.Book.Spots.First(s => s.Opens == "paint_shop"));
            while (game._paintMenu.Marked != look) game.InPaintShop(new(Keys.Right), default);
            game.InPaintShop(new(Keys.Enter), default);
            game.InPaintShop(new(Keys.Escape), default);
        }

        /// <summary>old: its bent model still has other colors, or something else on it.</summary>
        static string Painted((string? Body, string? Roof) paint, Extras on, bool old = false) => $"{paint.Body ?? "-"}/{paint.Roof ?? "-"}/{on.Load?.ToString() ?? "-"}{(on.Bar ? "/bar" : "")}{(old ? "/old" : "")}";

        void Sky(float much, float wind, float rain, bool hail) => game.Sky.Set((game.Sky.Now with { Much = much, Rain = rain, Hail = hail }).Blowing(game._cloudPlan!.Over(wind)));

        // ------------------------------------------------------------ trains over the land, in a minute
        const double Passes = 12;                                        // s after a jump to the line until the train comes

        /// <summary>All stand beside the line while a train comes by. Then one leaves and joins again, and one is far away for a while: back beside the host both must find the trains where the others have them. Last the host begins anew, and with it the clock.</summary>
        void Rails()
        {
            game._problem = null;                                        // the talks and quests look for the towns of the city
            if (game.Region?.Rails.FirstOrDefault(r => r.Times != null) is not { } line || _begins is not { } begins) return;
            var times = line.Times!;
            bool Open(int train, double when) => times.At(train, when) is var t && Math.Abs(t.Speed) > 10 && !line.Towns.Exists(w => t.S > w.From - 60 && t.S < w.To + 60) && line.Over.Kind(line.Within(t.S)) == "";
            if (Once("beside the line", 1))
            {
                // the first place from then on where a train runs fast outside of the towns. By the shared clock, so each finds it alone
                double when = begins + 1 + Passes;
                int train = -1;
                while ((train = Enumerable.Range(0, times.Trains.Count).FirstOrDefault(n => Open(n, when), -1)) < 0) when += .5;
                double s = times.At(train, when).S;
                var (x, y, _) = line.At(s + 8 * (copy - 1), 0);
                var way = line.Line.Way(line.Within(s));
                Flat stands = new((float)(x - way.Y * 11), (float)(y + way.X * 11));
                (_lookFrom, _pictureAt) = ((stands, new Flat((float)way.X, (float)way.Y)), when - begins);
                _out.WriteLine(F($"does {Now:F1} stands beside the line, train {train} passes {_pictureAt:F1}"));
                game.BeginJump([(stands, MathF.Atan2(-(float)way.X, (float)way.Y), null)]);
            }
            if (copy > 0 && Once("beside the host", 32)) Beside();
            if (_lookFrom is { } look && game._jump == null && Now > _pictureAt - 5)
            {
                float height = game._car.State.Height;
                Flat eye = look.At + new Flat(-look.Way.Y, look.Way.X) * 9 - look.Way * 4, to = look.At - new Flat(-look.Way.Y, look.Way.X) * 11;
                game.Look(new(eye.X, eye.Y, height + 4), new(to.X, to.Y, height + 1.5f));
                _lookFrom = null;
            }
            if (_pictureAt is { } shows && Now >= shows) { _picture = F($"train{Math.Round(shows):000}"); _pictureAt = null; }
            if (copy == 1 && Once("leaves", 18)) { _out.WriteLine(F($"does {Now:F1} leaves")); ((ITogether)game).Leave(); _joins = 4; }
            if (copy == 2 && Once("far", 19)) { _out.WriteLine(F($"does {Now:F1} far")); game.Look(null, default); game.BeginJump(game.Jump(new(900, 2100))); }
            if (copy == 0 && Once("R", 50)) { _out.WriteLine(F($"does {Now:F1} R")); game.Begin("R"); }
            if (!game.Together) _joined = double.NaN; else if (double.IsNaN(_joined)) _joined = Now;
        }
        (Flat At, Flat Way)? _lookFrom;
        double? _pictureAt;
        double _joined = double.NaN;                                     // since when it has been in the game

        /// <summary>Each car of each train, where it is drawn and how fast it goes there, the bodies that stand in for those near the car, and the crossings.</summary>
        void Trains(StringBuilder all)
        {
            var (seconds, cars, crossings) = game._trains!.Drawn;
            all.AppendLine(F($"trains drawn {seconds:F4} clock {game.Clock:F4} utc {(DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds:F4} together {(game.Together ? Now - _joined : -1):F2}"));
            foreach (var c in cars)
            {
                var is_ = c.Line.Car(c.Train, c.Number, seconds);
                all.AppendLine(F($"train {c.Train} {c.Number} {c.X:F3} {c.Y:F3} {c.Z:F3} {is_.WayX * is_.Speed:F3} {is_.WayY * is_.Speed:F3}"));
            }
            for (int i = 0; i < crossings.Length; i++) all.AppendLine(F($"crossing {i} {crossings[i].Down:F3}"));
            if (game._car.Things is { } things)
                for (int i = 0; i < things.Count; i++)
                    if (Traffic.TrainBodies.Kinds.Contains(things.Kind(i)) && things.Kind(i) != Traffic.TrainBodies.Barrier && things.Place(i, default).At is { Z: > -100 } at) all.AppendLine(F($"solid {at.X:F3} {at.Y:F3} {at.Z:F3}"));
        }

        void Storm()
        {
            foreach (var (at, wind, rain, hail) in new[] { (0.0, 18f, 1f, false), (20, 22, 1, true), (40, 45, 1, false), (60, 60, .8f, true), (80, 20, .6f, false) })
                if (copy == 0 && Once($"sky {at}", at)) Sky(1, wind, rain, hail);
            if (_picture != null) return;
            foreach (double at in Pictures) if (Once($"picture {at}", at)) _picture = F($"{at:000}");
            if (Now < Asks) return;
            if (copy == 0 && Once($"asks {Math.Floor(Now / 4)}", Now)) game.Strikes(game._lightning.Ask(0));
            if (game._lightning.Now.LastOrDefault() is { } bolt && _bolts.Count < 4 && _bolts.Add(bolt.Seed)) _picture = $"bolt{bolt.Seed}";
        }

        // ------------------------------------------------------------ a flight
        /// <summary>The second player flies: into the plane, a circle, into a house, back on the ground, and a car again. The others stand and write how they see it.</summary>
        DriverInput Planes()
        {
            if (copy == 1)
            {
                if (Once("plane on", 3)) { game.Choose(game.PlaneCard); _out.WriteLine(F($"plane on {game.Flies} {Now:F2}")); }
                if (game._flight is { } f) f.Keys = new() { Engine = Now < 41 ? PlanePhysics.EngineStep.Full : PlanePhysics.EngineStep.Off, Nose = Now is > 20 and < 30 ? 1 : 0, Turn = Now is > 24 and < 40 ? .5f : 0 };
                if (Once("plane crash", 40) && game.Flies) _out.WriteLine(F($"plane crash {Now:F2} {(IntoAHouse() ? "house" : "no house here")}"));
                if (game.PlaneStoodAgain is { } stands && stands != _planeStood) _out.WriteLine(F($"plane again {Now:F2} {_planeStood = stands}"));
                if (Once("plane off", 50)) { game.Choose(game.Driven); _out.WriteLine(F($"plane off {game.Flies} {Now:F2}")); }
            }
            if (_picture == null) foreach (double at in new[] { 8.0, 18, 23, 28, 41, 48, 55 }) if (Once($"picture {at}", at)) _picture = F($"{at:000}");
            if (Math.Floor(Now * 4) is var n && n > _flown)
            {
                _flown = n;
                foreach (var p in game._party!.There)
                    if (p.Number == game.Me) { if (game.Flies) _out.WriteLine(F($"flight own {p.Number} {Now:F2} {game.PlaneTold()}")); }
                    else if (p.Name == Names[1]) _out.WriteLine(F($"flight seen {p.Number} {Now:F2} {(game._others.GetValueOrDefault(p.Number) is { Pose: not null } o ? o.Now.ToString() : "nobody")}"));
            }
            // every frame around the crash: nobody may see it touch the house, nor on its way to the new place
            if (copy != 1 && Now is > 39 and < 50 && game._others.Values.FirstOrDefault(o => o.Pose != null && o.Now.Flies) is { } plane)
            {
                var p = plane.Now;
                var turn = System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitZ, p.Heading) * System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY, p.Pitch) * System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitX, p.Roll);
                var origin = CarPhysics.Car.Near(new((float)p.X, (float)p.Y));
                var into = _touch.Hit(new(new((float)(p.X - origin.X), (float)(p.Y - origin.Y)), p.Height + PlaneStands, turn, p.Velocity, default, Origin: origin), game._car.World.From(origin), out _);
                _planeFrames++;
                if (into > PlanePhysics.PlaneAhead.Hard) _out.WriteLine(F($"flight touches {_touch.What} {Now:F2} {p}"));
                if (_seenAt is { } was && p.Put == was.Put && Math.Abs(p.X - was.X) + Math.Abs(p.Y - was.Y) > 30) _out.WriteLine(F($"flight leaps {Now:F2} {was.X:F0},{was.Y:F0} > {p.X:F0},{p.Y:F0}"));
                if (_seenAt is { } last && p.Put != last.Put) _out.WriteLine(F($"flight again {Now:F2} {last.X:F0},{last.Y:F0} > {p.X:F0},{p.Y:F0} after {_planeFrames} frames"));
                _seenAt = p;
            }
            if (copy != 1 && game._party!.There.FirstOrDefault(p => p.Name == Names[1]) is { } pilot && game._others.GetValueOrDefault(pilot.Number) is { Pose: not null } seen)
            {
                Flat at = new((float)seen.Now.X, (float)seen.Now.Y), ahead = new(MathF.Cos(seen.Now.Heading), MathF.Sin(seen.Now.Heading)), eye = at - ahead * 12 + new Flat(-ahead.Y, ahead.X) * 9;
                game.Look(new(eye.X, eye.Y, seen.Now.Height + 4), new(at.X, at.Y, seen.Now.Height + 1));
            }
            return new(0, 0, Stop: true);
        }
        double _flown;
        int _planeFrames;
        string? _planeStood;
        Online.Pose? _seenAt;
        readonly PlanePhysics.PlaneAhead _touch = new(PlanePhysics.PlaneValues.Cessna172);

        /// <summary>Puts the plane in the air before the closest house with a free way to it, flying at its wall.</summary>
        bool IntoAHouse()
        {
            var (left, near) = (game._flight!.CarLeft, game._near);
            var from = left.Position - game._origin;
            const float runs = 90, over = 8, higher = 16;      // higher: it would get over a low house
            foreach (float far in Enumerable.Range(4, 90).Select(i => i * 10f))
                for (int k = 0; k < 24; k++)
                {
                    float way = k * MathF.Tau / 24;
                    Flat on = new(MathF.Cos(way), MathF.Sin(way)), wall = from + on * far, start = wall - on * runs;
                    float height = near.GroundAt(wall, float.MaxValue).Height + over;
                    if (near.Sees(wall - on * 5, wall + on * 5) || near.PushOutFlying(wall + on * 2, .5f, height + higher) == Flat.Zero) continue;
                    if (!Enumerable.Range(0, 17).All(i => near.PushOutFlying(start + on * (i * 5), 1.45f, height) == Flat.Zero && near.GroundAt(start + on * (i * 5), float.MaxValue).Height < height - 3)) continue;
                    game._flight.Plane.Place(new(start, height + 2, PlanePhysics.PlaneState.Facing(way), new(45 * on.X, 45 * on.Y, 0), default, Origin: game._origin));
                    game._put++;
                    return true;
                }
            return false;
        }

        // ------------------------------------------------------------ driving
        Tour TheTour()
        {
            if (_tour != null && _toured == game.Region) return _tour;
            (_toured, _tour) = (game.Region, new Tour(game.Region, true, 1));
            Nearest();
            return _tour;
        }

        float Nearest()
        {
            var at = game._car.Latest.InWorld;
            int best = Enumerable.Range(0, _tour!.Path.Count).MinBy(i => Flat.DistanceSquared(_tour.Path[i], at));
            _tour.Begin(best);
            return Flat.Distance(_tour.Path[best], at);
        }

        void Jump(double share) => game.BeginJump(game.Jump(TheTour().Path[(int)(TheTour().Path.Count * share)]));
        void Beside() { if (game._party?[0]?.Car is { Any: true } host) game.BeginJump(game.ToHost(host.Newest)); }

        DriverInput Drive(double seconds)
        {
            if (game._jump != null) { (_stuck, _sinceHere) = (0, 0); return default; }
            if (_wall is { } side) { (_wall, _side) = (null, side); Wall(side); }
            if (_looks != null) Look();
            if (_looks != null) return new(0, 0, Stop: true);
            if (_rams && _clear != null)
            {
                if (_clear() || Now > _wallAt + 7) _clear = null;
                else if (Now > _placed + 2) { _clear = null; Wall(_side); }              // somebody stands there: before another wall
                if (_clear != null) return new(0, 0, Stop: true);
            }
            if (_rams && (game._hits.Count > 0 || game._damage.ContainsKey(game.DrivenFile) || Now > _stands - 3)) _rams = false;
            if (_rams) return new(1, 0);
            if (Now < _stands) return new(0, 0, Stop: true);
            var car = game._car.Latest;
            var tour = TheTour();
            _sinceHere += seconds;
            if (_sinceHere < 1) return default;
            // it stands: back for a moment, and then onto the road ahead
            if (Flat.Distance(car.InWorld, _was) > 3) (_was, _stuck) = (car.InWorld, 0);
            else _stuck += seconds;
            if (_stuck > 9 || Flat.Distance(tour.Path[tour.At], car.InWorld) > 60)
            {
                if (Walls.Any(w => w.Minute * 60 - Now % 600 is > 0 and < 8)) return new(0, 0, Stop: true);      // the jump would end after it stands before the wall, and take it away
                Nearest();
                game.BeginJump(game.Jump(tour.Path[(tour.At + 15) % tour.Path.Count]));
                (_stuck, _back) = (0, 0);
                return default;
            }
            if (_stuck > 4 && _back <= 0) _back = 1.5;
            if (_back > 0) { _back -= seconds; return new(-.7f, .5f); }
            if (Flat.Distance(tour.Path[tour.At], car.InWorld) > 12) Nearest();
            return tour.Follow(car, tour.Fast(15 + copy * 2));
        }

        /// <summary>Around the bowl through its piles, the two in opposite directions.</summary>
        DriverInput Derby()
        {
            Flat On(float angle) => Playground.InCity + Playground.OnDerby(angle, .55f);
            int way = copy == 0 ? 1 : -1;
            if (_done.Add("in the bowl"))
            {
                float from = copy == 0 ? MathF.PI : 0;
                game.Restart(On(from), -MathF.PI / 2, "jump");
                return default;
            }
            var car = game._car.Latest;
            var by = car.InWorld - Playground.InCity - Playground.Derby;
            var to = On(MathF.Atan2(by.Y / Playground.DerbyLong, by.X / Playground.DerbyWide) + way * .3f) - car.InWorld;
            float off = MathF.IEEERemainder(MathF.Atan2(to.Y, to.X) - car.Heading, MathF.Tau);
            if (Flat.Distance(car.InWorld, _was) > 2) (_was, _stuck) = (car.InWorld, 0);
            else _stuck += game.TargetElapsedTime.TotalSeconds;
            if (_stuck > 2) (_back, _stuck) = (1.5, 0);
            if (_back > 0) { _back -= game.TargetElapsedTime.TotalSeconds; return new(-.7f, .5f); }
            return new(car.Speed < 12 ? .8f : 0, Math.Clamp(off * 2, -1, 1));
        }

        static readonly Flat Pile = new(6, -10);                         // a pyramid of crates in the bowl, from its middle: side by side from north to south

        /// <summary>--watch LABEL: the one who joined stands east of that pile and looks at it, with a picture before the host comes, and two after it drove through, each with the label in it.</summary>
        DriverInput Watch()
        {
            if (_done.Add("in the bowl")) game.Restart(Playground.InCity + Playground.Derby + Pile + new Flat(16, -5), MathF.PI, "jump");
            else if (_picture == null)
                foreach (double at in (ReadOnlySpan<double>)[1, 12, 18]) if (Once($"watch {at}", at)) _picture = F($"watch{at:00}");
            return new(0, 0, Stop: true);
        }

        /// <summary>And the host drives through it from the north, after 3 s.</summary>
        DriverInput Through()
        {
            var pile = Playground.InCity + Playground.Derby + Pile;
            if (Now < 3) return new(0, 0, Stop: true);
            if (_done.Add("before the pile")) { game.Restart(pile + new Flat(0, 24), -MathF.PI / 2, "jump"); return default; }
            var car = game._car.Latest;
            return car.InWorld.Y < pile.Y - 20 ? new(0, 0, Stop: true) : new(car.Speed < 12 ? .8f : 0, Math.Clamp(MathF.IEEERemainder(-MathF.PI / 2 - car.Heading, MathF.Tau) * 2, -1, 1));
        }

        /// <summary>The host waits in the circle of the derby.</summary>
        DriverInput InCircle()
        {
            if (_done.Add("in the circle")) game.Restart(game._events[0].Circle, 0, "jump");
            return new(0, 0, Stop: true);
        }

        /// <summary>
        /// The event of the derby: the host presses Enter in the circle, and again to the question. Then the host drives around the oval and the others always at the host's car. After a while
        /// each of the others drives at the way out, where the wall stands, until its car is a wreck. With --two that is one round of two players. Without it three play two rounds in a row,
        /// the second of which the one in the middle starts, who stands in the circle afterwards. --straight: the last one only holds the gas from its place, as somebody who doesn't steer, to see when and why that one is out.
        /// </summary>
        DriverInput Contest()
        {
            Key = null;
            var r = game._round;
            if (r is { Stage: Online.Stage.Over } && _done.Add($"over {r.Serial}"))
            {
                _overs++;
                string result = F($"event result: round {_overs} winner {r.Winner}, health {r.Health[0]:F2} {r.Health[1]:F2} {r.Health[2]:F2}, out {string.Join("", r.Out.Select(o => o ? 1 : 0))}, why {string.Join(' ', r.Why)}");
                _out.WriteLine(result);
                Console.WriteLine(result);
            }
            if (r != null) _idle = null;
            else if (copy == (_overs == 0 ? 0 : 1) && _overs < Rounds)
            {
                _idle ??= Now;
                // the first time the host stands in the circle already. Later the second of three does, who was put into its middle when the round before was gone, and asks the host
                double since = _overs == 0 ? Now : Now - _idle.Value - 3;
                if (since > 2 && _done.Add($"asks {_overs}") || since > 3 && game._eventAsked && _done.Add($"confirms {_overs}")) Key = Keys.Enter;
                if (Key != null) _out.WriteLine(F($"does {Now:F1} presses Enter, shown {game.EventShown}"));
            }
            if (r is not { Stage: Online.Stage.On }) _ran = null;
            if (r is not { Stage: Online.Stage.On } || game._jump != null) return new(0, 0, Stop: true);
            _ran ??= Now;
            if (Straight && copy == 2) return new(1, 0);
            if (Rams) return Ram(r);
            // to the wall: from the middle straight at the way out, as somebody who wants to leave
            double leaves = two ? 45 : 12 + 8 * copy;
            // with three each in its own lane, and again from the middle after every hit, so that a round is short
            var lane = new Flat(0, two ? 0 : copy == 1 ? -5 : 5);
            bool goes = copy > 0 && Now - _ran > leaves;
            if (goes && (_done.Add($"to the wall {r.Serial}") || !two && _stuck > .7)) { game.Restart(_was = Playground.InCity + Playground.Derby + new Flat(8, 0) + lane, 0, "jump"); _stuck = -1.5; }
            var car = game._car.Latest;
            var by = car.InWorld - Playground.InCity - Playground.Derby;
            var to = copy == 0 ? Playground.InCity + Playground.OnDerby(MathF.Atan2(by.Y / Playground.DerbyLong, by.X / Playground.DerbyWide) + .3f, .55f)
                : goes ? Playground.InCity + Playground.Derby + new Flat(140, 0) + lane
                : game._party?[0]?.Car is { Any: true } host ? new Flat((float)host.Newest.X, (float)host.Newest.Y) + new Flat(host.Newest.Velocity.X, host.Newest.Velocity.Y) * (Flat.Distance(new((float)host.Newest.X, (float)host.Newest.Y), car.InWorld) / 16) : car.InWorld;
            // not up the bank and over its rim while it chases
            var aim = (to - Playground.InCity - Playground.Derby) / new Flat(Playground.DerbyWide, Playground.DerbyLong);
            if (copy > 0 && !goes && aim.Length() > .8f) to = Playground.InCity + Playground.Derby + aim / aim.Length() * .8f * new Flat(Playground.DerbyWide, Playground.DerbyLong);
            float off = MathF.IEEERemainder(MathF.Atan2(to.Y - car.InWorld.Y, to.X - car.InWorld.X) - car.Heading, MathF.Tau);
            double step = game.TargetElapsedTime.TotalSeconds;
            if (Flat.Distance(car.InWorld, _was) > 2) (_was, _stuck) = (car.InWorld, 0);
            else _stuck += step;
            if (_stuck > 2) (_back, _stuck) = (1.5, 0);
            if (_back > 0) { _back -= step; return new(-.7f, .5f); }
            return new(car.Speed < (copy == 0 ? 9 : goes && !two ? 40 : 16) ? .9f : 0, Math.Clamp(off * 2, -1, 1));
        }
        /// <summary>
        /// --ram, with --two: the host stands at its place, and the other one drives from its own place straight into the host's side, at 15 m/s, again and again from there, until the host
        /// is out. Before each the host is put back. Each crash is alone, so that what it costs can be read on both computers: by the rules (15 - 2) * 0.018 of the health each.
        /// </summary>
        DriverInput Ram(Round r)
        {
            var car = game._car.Latest;
            if (game._party?[1 - copy]?.Car is not { Any: true } met) return new(0, 0, Stop: true);
            var to = new Flat((float)met.Newest.X, (float)met.Newest.Y);
            // for both the guest comes from far away, or is at the host. While it is far the host goes back once, or the next crash meets its front or the pillar behind it. It may stand beside
            // its place then, where something loose lies on that, so a crash has pushed it when it isn't where it stood last
            var (place, hosts) = (r.Begins(0), copy == 0 ? car.InWorld : to);
            bool far = Flat.Distance(copy == 0 ? to : car.InWorld, place.At) > 50;
            if (copy == 0)
            {
                if (far && _met) game.Restart(place.At, place.Heading, "jump");
                _met = !far;
                return new(0, 0, Stop: true);
            }
            if (far) _stood = hosts;
            double step = game.TargetElapsedTime.TotalSeconds;
            if (Flat.Distance(car.InWorld, _was) > 1) (_was, _stuck) = (car.InWorld, Math.Min(_stuck, 0));
            else _stuck += step;
            _pushed = Flat.Distance(hosts, _stood) > .5f ? _pushed + step : 0;       // back before it pushes the host around, or chases it between the pillars
            if (_stuck > 1.2 || _pushed > 1)
            {
                var from = r.Begins(copy);
                game.Restart(_was = from.At, from.Heading, "jump");
                (_stuck, _pushed) = (-1.5, 0);
                _out.WriteLine(F($"does {Now:F1} rams again, health {r.Health[0]:F3} {r.Health[1]:F3}"));
            }
            float off = MathF.IEEERemainder(MathF.Atan2(to.Y - car.InWorld.Y, to.X - car.InWorld.X) - car.Heading, MathF.Tau);
            return new(car.Speed < 15 ? .9f : 0, Math.Clamp(off * 2, -1, 1));
        }
        /// <summary>
        /// --race, with --event: the host makes up a race from where it stands to a road some hundred meters away, as the window of Esc and the map do, and presses Enter on the page that
        /// asks. Then every copy drives along the line to the end, each at a speed of its own, so that they arrive one after the other. One race.
        /// </summary>
        DriverInput Race()
        {
            Key = null;
            var r = game._round;
            if (r is { Stage: Online.Stage.Over } && _done.Add($"over {r.Serial}"))
            {
                _overs++;
                string result = F($"event result: round {_overs} winner {r.Winner}, times {string.Join(' ', r.Time.Select(t => t.ToString("F1", CultureInfo.InvariantCulture)))}, out {string.Join("", r.Out.Select(o => o ? 1 : 0))}");
                _out.WriteLine(result);
                Console.WriteLine(result);
            }
            if (r == null && copy == 0 && _overs == 0 && Now > 2 && game._jump == null) MakeUpRace();
            // when each copy is let go, by the clock that all share, and where it stands then
            if (r is { Stage: Online.Stage.On } && _done.Add($"go {r.Serial}"))
            {
                var at = game._car.Latest;
                var place = r.Begins(game.Me);
                _out.WriteLine(F($"does {Now:F1} go utc {DateTime.UtcNow.TimeOfDay.TotalSeconds:F2} clock {game._traffic?.Seconds ?? 0:F2} ran {r.Ran:F2} off {Flat.Distance(at.InWorld, place.At):F1} turned {MathF.Abs(MathF.IEEERemainder(at.Heading - place.Heading, MathF.Tau)) * 180 / MathF.PI:F0} traffic {game._traffic?.All.Count(c => c.Doing != Doing.Away) ?? 0}"));
            }
            if (r is not { Stage: Online.Stage.On } || game._jump != null || r.Time[game.Me] > 0 || game.Line is not { Leads: true } line) return new(0, 0, Stop: true);
            // at a point of the line some meters ahead
            var car = game._car.Latest;
            var to = line.Start;
            float ahead = 12;
            for (int i = line.First; i < line.Points.Count && ahead > 0; i++)
            {
                float far = Flat.Distance(to, line.Points[i]);
                to = far <= ahead ? line.Points[i] : to + (line.Points[i] - to) * (ahead / far);
                ahead -= far;
            }
            if (ahead > 0) to = line.Goal;
            float off = MathF.IEEERemainder(MathF.Atan2(to.Y - car.InWorld.Y, to.X - car.InWorld.X) - car.Heading, MathF.Tau);
            return new(car.Speed < 14 - 3 * copy ? .9f : 0, Math.Clamp(off * 2, -1, 1));
        }

        static readonly Flat[] RaceWays = [new(400, 0), new(0, 400), new(-400, 0), new(0, -400), new(300, 300), new(-300, -300)];
        int _raceTry, _raceFrames;
        double _racePicked;

        void MakeUpRace()
        {
            var from = game._car.Latest.InWorld;
            if (game._raceSetup is not { } s)
            {
                if (game._pause.Open || !_done.Add($"setup {_raceTry}")) return;
                game.BeginRaceSetup();
                game.PickRace(from + RaceWays[_raceTry % RaceWays.Length] * .05f * (_raceTry / RaceWays.Length));
                _racePicked = Now;
                return;
            }
            if (s.Finds != null || s.Step == RaceStep.Way) { _racePicked = Now; return; }
            if (s.Step == RaceStep.Sure)
            {
                if (_done.Add($"made {_raceTry}")) _out.WriteLine(F($"does {Now:F1} race made from {s.Grid[0].At.X:F1} {s.Grid[0].At.Y:F1} to {s.End.X:F1} {s.End.Y:F1} meters {s.Meters:F0}"));
                if (_raceFrames++ % 30 == 10) Key = Keys.Enter;                 // on the page that asks, where Start is marked
                return;
            }
            if (Now - _racePicked < .5) return;
            // the step asks again: what was chosen was refused
            if (s.Step == RaceStep.End && _done.Add($"end {_raceTry}")) game.PickRace(s.Start.At + RaceWays[_raceTry % RaceWays.Length]);
            else
            {
                _out.WriteLine(F($"does {Now:F1} race refused {game.Noticed}"));
                _raceTry++;
                if (s.Step == RaceStep.Start) game.PickRace(from + RaceWays[_raceTry % RaceWays.Length] * .1f);
            }
            _racePicked = Now;
        }
        static readonly bool Races = Environment.GetCommandLineArgs().Contains("--race");

        double _pushed;                                                  // s since a crash moved the host
        Flat _stood;                                                     // where the host stood before it
        bool _met;                                                       // the guest has been near since the host was put back
        static readonly bool Rams = Environment.GetCommandLineArgs().Contains("--ram");
        double? _ran, _idle;                                             // when the round let them drive, and since when none runs
        int _overs;                                                      // rounds that ended
        int Rounds => two || Straight ? 1 : 2;
        static readonly bool Straight = Environment.GetCommandLineArgs().Contains("--straight");

        /// <summary>Each loose thing in the bowl: its number, its kind, where it lies and where it began.</summary>
        void Lie(StringBuilder all)
        {
            var things = game._car.Things!;
            for (int i = 0; i < things.Count; i++)
            {
                var began = things.Begins(i);
                if (began.Kind is not ("crate" or "carton" or "barrel" or "cone") || Flat.Distance(began.Position, Playground.InCity + Playground.Derby) > Playground.DerbyLong) continue;
                var (at, _) = things.Place(i, default);
                all.AppendLine(F($"thing {i} {began.Kind} {at.X:F2} {at.Y:F2} {at.Z:F2} from {began.Position.X:F2} {began.Position.Y:F2}"));
            }
        }

        // ------------------------------------------------------------ what is written
        void Write()
        {
            var party = game._party;
            _frames.Sort();
            double Share(double s) => _frames.Count == 0 ? 0 : _frames[(int)(s * (_frames.Count - 1))];
            long sent = party?.Sent ?? 0;
            var all = new StringBuilder();
            all.AppendLine(F($"at {_written * Each} here {Now:F3} working {Environment.WorkingSet / 1048576} managed {GC.GetTotalMemory(false) / 1048576} gc {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)} frames {_frames.Count} median {Share(.5):F2} p99 {Share(.99):F2} worst {Share(1):F1} sent {(sent >= _sent ? sent - _sent : sent)} late {game._late.Count} delay {(party?.There.Select(p => p.Car.Delay).DefaultIfEmpty().Max() ?? 0) * 1000:F1}"));
            _frames.Clear();
            _sent = sent;
            if (party != null)
            {
                game.Finish();
                foreach (var p in party.There)
                {
                    if (p.Number == game.Me)
                    {
                        string file = game._cars[game._driven].File;
                        int hits = OwnHits();
                        var at = game._car.Latest;
                        all.AppendLine(F($"player {p.Number} {p.Name} {file} {Painted(game.OwnPaint(game._driven, game._paintJobs.On(file)), game.Shows(game._driven))} hits {hits} at {at.InWorld.X:F2} {at.InWorld.Y:F2} speed {at.Speed:F1} own hit {Math.Min(Now - _hitAt, 99):F2}"));
                    }
                    else if (game._others.TryGetValue(p.Number, out var o) && o.Pose != null)
                        all.AppendLine(F($"player {p.Number} {p.Name} {game._cars[o.Type].File} {Painted(game.PaintOf(p.Number, o), game.Shows(p.Number, o), o.Look != null && (o.Coat != game.CoatOf(p.Number, o) || o.Look.On != game.Shows(p.Number, o)))} hits {o.All.Count} at {o.Now.X:F2} {o.Now.Y:F2} speed {o.Now.Velocity.Length():F1} seen"));
                }
            }
            var w = game.TheWeather();
            all.AppendLine(F($"weather hour {w.Hour:F3} much {w.Much:F3} foot {w.Foot:F0} wind {w.Wind.X:F2} {w.Wind.Y:F2} rain {w.Rain:F3} hail {w.Hail} drifted {w.Drifted.X:F1} {w.Drifted.Y:F1} haze {w.Begins:F0} {w.Deep:F0} {w.Most:F3} damp {w.Damp:F3} washed {w.Washed:F3} falls {game.Falls:F3} blows {game._car.Wind.Length():F2}"));
            if (game._traffic is { } traffic)
            {
                all.AppendLine(F($"traffic {traffic.All.Count} clock {traffic.Seconds:F2} away {traffic.TakenAway}"));
                // since: s that it has been here. went: one that isn't here any more, and for how many s. A car that has just come or gone at one computer is still on its way to the others
                foreach (var c in traffic.All)
                    if (c.Doing != Doing.Away && (game._shared?.Came(c) ?? c.Came) is var came)
                        all.AppendLine(F($"car {c.Number} {c.Doing} came {came & 3} by {c.By} at {c.X:F2} {c.Y:F2} {c.Height:F2} speed {c.Speed:F1} dents {game._dents.Of(c.Number, came).Count} since {game._shared?.About(c).Here ?? 99:F2}"));
                    else if (game._shared?.About(c) is { Gone: < 5 } was) all.AppendLine(F($"went {c.Number} {was.Gone:F2} {(was.Why == "" ? "-" : was.Why)}"));
            }
            if (derby && _written % 5 == 0) Lie(all);
            if (rails) Trains(all);
            if (contest && Races) all.AppendLine(game._round is { } race ? F($"event round {race.Serial} {race.Stage} clock {race.Clock:F0} ran {race.Ran:F1} in {string.Join("", race.In.Select(i => i ? 1 : 0))} times {string.Join(' ', race.Time.Select(t => t.ToString("F1", CultureInfo.InvariantCulture)))} winner {race.Winner} holds {(game.EventHolds ? 1 : 0)} quiet {(game._traffic?.Quiet == true ? 1 : 0)} left {game.Line?.Left ?? 0:F0} height {game._car.Latest.Height:F1} cars {game._traffic?.All.Count(c => c.Doing != Doing.Away) ?? 0} says {game.EventSays}") : "event none");
            else if (contest) all.AppendLine(game._round is { } r ? F($"event round {r.Serial} {r.Stage} clock {r.Clock:F0} in {string.Join("", r.In.Take(3).Select(i => i ? 1 : 0))} out {string.Join("", r.Out.Take(3).Select(i => i ? 1 : 0))} health {string.Join(" ", r.Health.Take(3).Select(h => F($"{h:F3}")))} winner {r.Winner} far {r.Of.Far(game._car.Latest.InWorld):F2} holds {(game.EventHolds ? 1 : 0)} bars {game.HealthShown}") : "event none");
            _out.Write(all);
        }

        /// <summary>Over the finished picture, before it is shown.</summary>
        public void Drawn()
        {
            if (_picture is not { } name) return;
            _picture = null;
            var w = game.TheWeather();
            string what = name.StartsWith("train") ? "a train over the land" : name.StartsWith("car") ? $"the car of {Names[name[3] - '0']}" : name.StartsWith("all") ? $"{players} players with names, health bars and arrows on the map" : $"{name} s";
            if (name == "note") { }                                        // a label would lie over the note
            else if (name.StartsWith("watch")) game.Label(F($"{watch}: seen by {Names[copy]}, at {name[5..]} s. {Names[0]} drives through the crates at 8 s"), 1);
            else game.Label(F($"Seen by {Names[copy]} on {Computer}, {what}: wind {game._car.Wind.Length():F0} m/s, {(w.Hail ? "hail" : "rain")} {w.Rain:P0}, {Dashboard.Clock(w.Hour)}"), 1.5f);
            Capture.Save(game.GraphicsDevice, At($"{name}_{copy}.png"));
            _out.WriteLine(F($"picture {name} {Now:F3}"));
        }
    }

    readonly TogetherRun? _robot;

    TogetherRun? RobotFrom(string[] args) => Array.IndexOf(args, "--together") is >= 0 and var i ? new(this, args[i + 1], int.Parse(args[i + 2]), double.Parse(args[i + 3], CultureInfo.InvariantCulture), args[i + 4], args[i + 5], args.Contains("--storm"), args.Contains("--two"), args.Contains("--derby"), args.Contains("--event"), Array.IndexOf(args, "--watch") is >= 0 and var w ? args[w + 1] : null, Array.IndexOf(args, "--players") is >= 0 and var n ? int.Parse(args[n + 1]) : 3, args.Contains("--plane"), args.Contains("--rails")) : null;
}
