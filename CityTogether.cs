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
/// A game with others that plays itself, for Tests/together.py: --together DIR COPY MINUTES CODE ADDRESS, where copy 0 hosts and 1 and 2 join it at that address, on this computer or others. All real: the sockets, the
/// physics. Every 30 s each copy writes what it needs and what it sees, all at the same moment, so that the three can be compared. --storm: they stand beside each other in changing
/// storms instead, and take pictures at the same moments. --two: for Tests/dropout.py, there is only copy 1 to wait for, they only drive, and write every second. They begin by the clock of the traffic, which is the host's for all.
/// </summary>
public sealed partial class CityGame
{
    sealed class TogetherRun(CityGame game, string folder, int copy, double minutes, string code, string address, bool storm, bool two)
    {
        readonly double Each = two ? 1 : 30;                             // s from one line to the next
        static readonly string[] Names = ["Host", "Ann", "Bob"];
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

        public string Code => code;
        string At(string name) => Path.Combine(folder, name);
        double Now => _start is { } start ? (DateTime.UtcNow - start).TotalSeconds : -1;
        static string F(FormattableString s) => FormattableString.Invariant(s);

        bool Once(string what, double at) => Now >= at && Now < at + 20 && _done.Add(what);

        /// <summary>In every frame, after the news of the others. What the driver does.</summary>
        public DriverInput Step(double seconds)
        {
            long now = Stopwatch.GetTimestamp();
            if (_last != 0) _frames.Add(Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds);
            _last = now;
            Meet(seconds);
            if (!_goes) return new(0, copy == 0 && _start != null && Now > -Turns ? 1 : 0, Stop: true);
            if (Now > minutes * 60 + 3) { _out.WriteLine("end"); _out.Dispose(); game.Done = true; game.Exit(); return default; }
            if (Math.Floor(Now / Each) is var n && n > _written) { _written = n; Write(); }
            if (storm) { Storm(); return new(0, 0, Stop: true); }
            if (two) Paints(); else Happens();
            return Drive(seconds);
        }

        void Meet(double seconds)
        {
            var me = (ITogether)game;
            me.Typed[PauseMenu.Name] = Names[copy];
            if (copy == 0)
            {
                if (game._party == null && _done.Add("hosts")) me.Host();
                if (_begins == null && game._traffic is { } traffic && game._party?.There.Count(p => p.Car.Any) == (two ? 1 : 2)) _begins = Math.Ceiling((traffic.Seconds + Turns + 1) / Starts) * Starts;
            }
            else if (!game.Together && (_joins -= seconds) <= 0)
            {
                _joins = 3;
                (me.Typed[PauseMenu.Address], me.Typed[PauseMenu.Code]) = (address, code);
                me.Join();
                _out.WriteLine(F($"joins {Now:F1} {string.Join(' ', game._why)}"));
            }
            else if (_begins == null && game._traffic is { } traffic && game._party?[0]?.Car is { Any: true } host && host.Newest.WheelAngle > .2f) _begins = Math.Ceiling(traffic.Seconds / Starts) * Starts;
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
            At("hands it over", 1, 1.4, () => Talk("delivered"));
            At("takes a parcel", 0, 1.1, () => Talk("genzo"));
            At("cloudy", 0, .5, () => Sky(.9f, 8, .3f, false));
            At("storm", 0, 2.25, () => Sky(1, 45, 1, false));
            At("far", 1, 3.1, () => Jump(.35));
            At("far", 2, 3.6, () => Jump(.7));
            At("hail", 0, 4.25, () => Sky(1, 20, 1, true));
            At("fair", 0, 5.25, () => Sky(.3f, 4, 0, false));
            At("beside", 1, 6.1, Beside);
            At("beside", 2, 6.2, Beside);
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
        static string Painted((string? Body, string? Roof) paint, Stories.LoadSize? load, bool old = false) => $"{paint.Body ?? "-"}/{paint.Roof ?? "-"}/{load?.ToString() ?? "-"}{(old ? "/old" : "")}";

        void Sky(float much, float wind, float rain, bool hail) => game.Sky.Set((game.Sky.Now with { Much = much, Rain = rain, Hail = hail }).Blowing(game._cloudPlan!.Over(wind)));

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
            var car = game._car.Latest;
            var tour = TheTour();
            _sinceHere += seconds;
            if (_sinceHere < 1) return default;
            // it stands: back for a moment, and then onto the road ahead
            if (Flat.Distance(car.InWorld, _was) > 3) (_was, _stuck) = (car.InWorld, 0);
            else _stuck += seconds;
            if (_stuck > 9 || Flat.Distance(tour.Path[tour.At], car.InWorld) > 60)
            {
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
                        int hits = game._hits.Count + (game._damage.TryGetValue(file, out var d) ? d.Events.Count(e => e.Repair == 0) : 0);
                        var at = game._car.Latest;
                        all.AppendLine(F($"player {p.Number} {p.Name} {file} {Painted(game.OwnPaint(game._driven, game._paintJobs.On(file)), game.Carries(game._driven))} hits {hits} at {at.InWorld.X:F2} {at.InWorld.Y:F2} speed {at.Speed:F1} own"));
                    }
                    else if (game._others.TryGetValue(p.Number, out var o) && o.Pose != null)
                        all.AppendLine(F($"player {p.Number} {p.Name} {game._cars[o.Type].File} {Painted(game.PaintOf(p.Number, o), o.Load, o.Look != null && (o.Coat != game.CoatOf(p.Number, o) || o.Look.Load != o.Load))} hits {o.All.Count} at {o.Now.X:F2} {o.Now.Y:F2} speed {o.Now.Velocity.Length():F1} seen"));
                }
            }
            var w = game.TheWeather();
            all.AppendLine(F($"weather hour {w.Hour:F3} much {w.Much:F3} foot {w.Foot:F0} wind {w.Wind.X:F2} {w.Wind.Y:F2} rain {w.Rain:F3} hail {w.Hail} drifted {w.Drifted.X:F1} {w.Drifted.Y:F1} haze {w.Begins:F0} {w.Deep:F0} {w.Most:F3} damp {w.Damp:F3} washed {w.Washed:F3} falls {game.Falls:F3} blows {game._car.Wind.Length():F2}"));
            if (game._traffic is { } traffic)
            {
                all.AppendLine(F($"traffic {traffic.All.Count} clock {traffic.Seconds:F2} away {traffic.TakenAway}"));
                foreach (var c in traffic.All)
                    if (c.Doing != Doing.Away && (game._shared?.Came(c) ?? c.Came) is var came)
                        all.AppendLine(F($"car {c.Number} {c.Doing} came {came & 3} by {c.By} at {c.X:F2} {c.Y:F2} {c.Height:F2} speed {c.Speed:F1} dents {game._dents.Of(c.Number, came).Count}"));
            }
            _out.Write(all);
        }

        /// <summary>Over the finished picture, before it is shown.</summary>
        public void Drawn()
        {
            if (_picture is not { } name) return;
            _picture = null;
            var w = game.TheWeather();
            game.Label(F($"{Names[copy]} on {Computer}, {name} s: wind {game._car.Wind.Length():F0} m/s, {(w.Hail ? "hail" : "rain")} {w.Rain:P0}, {Dashboard.Clock(w.Hour)}"), 1.5f);
            Capture.Save(game.GraphicsDevice, At($"{name}_{copy}.png"));
            _out.WriteLine(F($"picture {name} {Now:F3}"));
        }
    }

    readonly TogetherRun? _robot;

    TogetherRun? RobotFrom(string[] args) => Array.IndexOf(args, "--together") is >= 0 and var i ? new(this, args[i + 1], int.Parse(args[i + 2]), double.Parse(args[i + 3], CultureInfo.InvariantCulture), args[i + 4], args[i + 5], args.Contains("--storm"), args.Contains("--two")) : null;
}
