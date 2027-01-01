using System.Globalization;
using System.Numerics;
using CarPhysics;

namespace CityCelTest;

/// <summary>Finds the moments of a drive at which the car did what its own speeds, its engine and the slopes don't explain. No graphics.</summary>
public static class SessionMoments
{
    /// <summary>One thing at one step. Size: 1 is just worth a mention. Lasting: a state that went on from that step, instead of something sudden.</summary>
    public sealed record Finding(SessionStep Step, float Size, string Text, bool Lasting = false);

    const float Dt = (float)Car.Step, Gravity = 9.81f;
    const int Together = 60, Window = 30;                        // steps: findings this close are one moment; the time over which energy is compared
    // What just gets a mention. An ordinary drive over curbs, ramps and against walls stays below.
    const float Meters = .1f, Turned = .05f, Speed = 1, Stopped = 3, Turning = 2, Spin = 3, Energy = 8, Tipped = 1, TippedFor = 2, StuckFor = 3, StuckIn = .5f, Popped = .08f, Deep = .25f, Leaning = .5f;
    const float Sunk = .3f, Roof = 1.5f;                         // m: ground this far above the underside of the car, and no further than a low roof, is ground that it went into

    static string Text(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    /// <summary>The moments, worst first, each with its findings in the order they came. world: to notice also a car that tipped over into something solid.</summary>
    public static List<Finding[]> Find(IReadOnlyList<SessionStep> steps, IEnumerable<Session.Event> events, IWorld? world = null)
    {
        var placed = events.Where(e => e.Kind == "placed").Select(e => e.Step).ToHashSet();
        var cars = events.Where(e => e.Kind == "car").Select(e => (e.Step, Values: CarValues.Parse(e.Files[1].Text))).ToArray();
        var found = new List<Finding>();
        var (near, from) = (world, Vector2.Zero);
        int begin = 0;                                           // of the drive since the car was last put somewhere
        for (int i = 0; i < steps.Count; i++)
        {
            if (i == 0 || placed.Contains(steps[i].Number)) begin = i;
            var car = cars.Last(c => c.Step <= steps[i].Number).Values;
            if (!Finite(steps[i]))
            {
                if (i == 0 || Finite(steps[i - 1])) found.Add(new(steps[i], float.PositiveInfinity, "a value is not finite from here on"));
            }
            else if (i > begin && Finite(steps[i - 1])) Compare(steps, i, begin, car, found);
            if (world == null || !Finite(steps[i])) continue;
            if (steps[i].Origin != from) (near, from) = (world.From(steps[i].Origin), steps[i].Origin);
            float over = near!.GroundAt(steps[i].Position, steps[i].Height + Roof).Height - steps[i].Height;
            if (over >= Sunk) found.Add(new(steps[i], over / Sunk, Text($"below the ground: it is {over:F2} m above the middle of the car's underside")));
            if (Math.Max(MathF.Abs(steps[i].Pitch), MathF.Abs(steps[i].Roll)) < Leaning) continue;
            float deep = Inside(near!, steps[i], car);
            if (deep >= Deep) found.Add(new(steps[i], deep / Deep, Text($"body is {deep:F2} m inside something solid")));
        }
        Last(s => MathF.Abs(s.Pitch) > Tipped || MathF.Abs(s.Roll) > Tipped, TippedFor, "tipped over by more than 57 degrees");
        Stay();

        var moments = found.Where(f => f.Lasting).Select(f => new[] { f }).ToList();
        var sudden = new List<Finding>();
        foreach (var f in found.Where(f => !f.Lasting))
        {
            if (sudden.Count > 0 && f.Step.Number - sudden[^1].Step.Number > Together) End();
            sudden.Add(f);
        }
        End();
        return moments.OrderByDescending(m => m.Max(f => f.Size)).ToList();

        // of each kind of finding only the worst
        void End()
        {
            if (sudden.Count > 0) moments.Add(sudden.GroupBy(f => f.Text.Split(' ')[0]).Select(g => g.MaxBy(f => f.Size)!).OrderBy(f => f.Step.Number).ToArray());
            sudden.Clear();
        }

        // a state that holds for some seconds without a break
        void Last(Func<SessionStep, bool> holds, float seconds, string text)
        {
            int from = 0;
            for (int i = 0; i <= steps.Count; i++)
            {
                if (i < steps.Count && holds(steps[i]) && !(i > from && placed.Contains(steps[i].Number))) continue;
                float time = (i - from) * Dt;
                if (time >= seconds) found.Add(new(steps[from], time / seconds, Text($"{text}, for {time:F1} s"), true));
                from = i < steps.Count && holds(steps[i]) ? i : i + 1;
            }
        }

        // the driver of a car that is stuck lets go and tries again, so all the time with gas counts while it stays in a place
        void Stay()
        {
            int from = -1, gas = 0;
            for (int i = 0; i <= steps.Count; i++)
            {
                if (from >= 0 && (i == steps.Count || placed.Contains(steps[i].Number) || !(steps[from].To(steps[i]).Length() <= StuckIn)))
                {
                    if (gas * Dt >= StuckFor) found.Add(new(steps[from], gas * Dt / StuckFor, Text($"gas or brake held, and the car stays within half a meter, for {gas * Dt:F1} s"), true));
                    (from, gas) = (-1, 0);
                }
                if (i == steps.Count || steps[i].Input.Throttle == 0) continue;
                if (from < 0) from = i;
                gas++;
            }
        }
    }

    static void Compare(IReadOnlyList<SessionStep> steps, int i, int begin, CarValues car, List<Finding> found)
    {
        SessionStep a = steps[i - 1], b = steps[i];
        // a car that goes over its nose or tail is said to head the other way from then on, rolled over: the same pose in other angles
        if (MathF.Abs(MathF.IEEERemainder(b.Heading - a.Heading, MathF.Tau)) > 2 && MathF.Abs(a.Pitch) > MathF.PI / 2)
            a = a with { Heading = a.Heading + MathF.PI, Pitch = MathF.CopySign(MathF.PI, a.Pitch) - a.Pitch, Roll = a.Roll + MathF.PI };
        CarMotion m = a.Motion, n = b.Motion;
        void Add(float value, float least, string text) { if (value >= least) found.Add(new(b, value / least, text)); }
        float Most(Func<CarMotion, float> of) => Math.Max(MathF.Abs(of(m)), MathF.Abs(of(n)));

        // the middle of the car swings around its center of mass, which is less than half a meter away
        float moved = a.To(b).Length(), explained = (Most(v => v.Velocity.Length()) + Most(v => v.Turning) * .5f) * Dt;
        Add(moved - explained, Meters, Text($"position changed by {moved:F3} m in one step, its speed explains {explained:F3}"));
        float rose = b.Height - a.Height, rises = (Most(v => v.Rising) + (Most(v => v.Pitching) + Most(v => v.Rolling)) * .5f) * Dt;
        Add(MathF.Abs(rose) - rises, Meters, Text($"height changed by {rose:F3} m in one step, its speed explains {rises:F3}"));
        Turn("heading", a.Heading, b.Heading, Most(v => v.Turning));
        Turn("pitch", a.Pitch, b.Pitch, Most(v => v.Pitching));
        Turn("roll", a.Roll, b.Roll, Most(v => v.Rolling));
        void Turn(string name, float from, float to, float speed)
        {
            float by = MathF.IEEERemainder(to - from, MathF.Tau);
            Add(MathF.Abs(by) - speed * Dt, Turned, Text($"{name} changed by {Degrees(by):F1} degrees in one step, its speed explains {Degrees(speed * Dt):F1}"));
        }

        // the wheels as they are drawn, seen from the car. Up and down they follow their springs, over an edge a long way in one step
        for (int w = 0; w < 4; w++)
        {
            float popped = Vector2.Distance(OnCar(a, w, car), OnCar(b, w, car));
            Add(popped, Popped, Text($"wheel {Wheels[w]} is drawn {popped:F3} m along or across the car from where it was one step before"));
        }

        float before = Fast(a), after = Fast(b);
        Add(after - before, Speed, Text($"speed went from {before:F2} to {after:F2} m/s in one step"));
        // only along the ground: a landing stops the fall in one step too
        float fast = m.Velocity.Length(), slow = n.Velocity.Length();
        Add(fast - slow, Stopped, Text($"stopped by something: from {fast * 3.6f:F0} to {slow * 3.6f:F0} km/h in one step"));
        Gain("turning", m.Turning, n.Turning, Turning);
        Gain("pitching", m.Pitching, n.Pitching, Spin);
        Gain("rolling", m.Rolling, n.Rolling, Spin);
        void Gain(string name, float from, float to, float least) => Add(MathF.Abs(to) - MathF.Abs(from), least, Text($"{name} went from {Degrees(from):F0} to {Degrees(to):F0} degrees per second in one step"));

        // speed and height together, so that a slope explains itself, and no more than the engine can give on the way
        var old = steps[Math.Max(i - Window, begin)];
        if (!Finite(old)) return;
        float gained = Has(b) - Has(old), engine = 0;
        for (int k = Math.Max(i - Window, begin) + 1; k <= i; k++) engine += steps[k - 1].To(steps[k]).Length() * Pull(car, steps[k].Gear) * MathF.Abs(steps[k].Input.Throttle);
        Add(gained - engine, Energy, Text($"energy of speed and height grew by {gained:F1} J/kg in {(b.Number - old.Number) * Dt:F2} s, the engine explains at most {engine:F1}; speed {Fast(old):F1} to {after:F1} m/s, height {old.Height:F2} to {b.Height:F2} m"));
    }

    /// <summary>Meters that the deepest corner of the body is inside the ground or an obstacle.</summary>
    static float Inside(IWorld near, SessionStep s, CarValues car)
    {
        var body = Body(s) * Matrix4x4.CreateTranslation(new(s.Position, s.Height));
        return car.Corners.Max(c => near.Inside(Vector3.Transform(new(c.X * car.Length / 2, c.Y * car.Width / 2, c.Z), body)).Deep);
    }

    static Matrix4x4 Body(SessionStep s) => Matrix4x4.CreateRotationX(s.Roll) * Matrix4x4.CreateRotationY(s.Pitch) * Matrix4x4.CreateRotationZ(s.Heading);

    static readonly string[] Wheels = { "front left", "front right", "rear left", "rear right" };

    /// <summary>Where a wheel is drawn, counted from the car: ahead and to the left, in its own directions.</summary>
    static Vector2 OnCar(SessionStep s, int wheel, CarValues car)
    {
        var state = new CarState(s.Position, s.Heading, 0, 0, 0, 0, s.Gear, s.Height, s.Pitch, s.Roll, s.Wheels, 0, s.Stands, 0, s.Origin, s.Held);
        var drawn = state.Drawn(car);
        var body = Matrix4x4.CreateRotationX(drawn.Roll) * Matrix4x4.CreateRotationY(drawn.Pitch) * Matrix4x4.CreateRotationZ(s.Heading);
        var at = Vector3.Transform(state.Wheel(wheel, car).Center - new Vector3(s.Position, drawn.Height), Matrix4x4.Transpose(body));
        return new(at.X, at.Y);
    }

    /// <summary>The most that the engine pulls in a gear, m/s2.</summary>
    static float Pull(CarValues car, int gear) => car.Acceleration * Math.Max((gear < 0 ? car.ReverseGear : car.Gears[gear - 1]) / car.Gears[0], car.LeastPull);
    static float Degrees(float radians) => radians * 180 / MathF.PI;
    static float Fast(SessionStep s) => new Vector3(s.Motion.Velocity, s.Motion.Rising).Length();
    static float Has(SessionStep s) => Fast(s) * Fast(s) / 2 + Gravity * s.Height;
    static bool Finite(SessionStep s) => float.IsFinite(s.Position.X + s.Position.Y + s.Height + s.Heading + s.Pitch + s.Roll + s.Motion.Velocity.X + s.Motion.Velocity.Y + s.Motion.Rising
        + s.Motion.Turning + s.Motion.Pitching + s.Motion.Rolling + Vector4.Dot(s.Loads, Vector4.One) + Vector4.Dot(s.Wheels, Vector4.One));
}
