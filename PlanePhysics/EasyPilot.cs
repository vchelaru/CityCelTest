using System.Numerics;
using CarPhysics;

namespace PlanePhysics;

/// <summary>What the player does. Climb: 1 pulls the stick back, which lifts. Turn: 1 left, as a car's Steer. Power and Slow: 0 to 1, as a car's gas and brake.</summary>
public readonly record struct Stick(float Climb, float Turn, float Power, float Slow);

/// <summary>
/// Flies for a player who only says where to. The stick sets the climb and the bank; without it the plane holds its height with level wings. It adds the rudder and the flaps, never pulls the wing into
/// a stall and climbs no steeper than its speed allows. The ground is the player's business: only a start is helped away from it, and a sink gets softer right above it. A struct: a copy of it and of the plane says what will happen, see PlaneAhead.
/// </summary>
public struct EasyPilot
{
    const float Degrees = MathF.PI / 180, Gravity = 9.81f;
    /// <summary>Radians that it climbs and sinks at most, and banks.</summary>
    public const float Steepest = 12 * Degrees, Bank = 45 * Degrees;
    /// <summary>m/s: no slower in the air.</summary>
    public const float Slowest = 32.5f;
    /// <summary>m/s from which on it leaves the ground by itself when the player gives gas.</summary>
    public const float LiftsOff = 28;
    const float Fastest = 78;                    // m/s, the end of the dial: in a dive the engine gives less from 5 m/s before on. The nose stays
    const float MostAttack = .235f;              // radians: the wing stalls from about .29 on
    const float Lands = 10;                      // m above the ground, below which it adds no power by itself
    const float Carries = 1.12f * 27.3f;         // m/s: from here on the wing carries it, with some to spare
    const float Banks = 8;                       // m above the ground, below which it banks less when it starts and lands
    const float GetsTo = 20;                     // m: gas alone takes it up to here. Then the help of the start is over
    const float Fades = 4;                       // s that the help of the start then takes to end, so that nothing jerks
    const float Down = .3f;                      // of the stick: pushed as far as this a start ends. A thumb that only steers moves it by .1
    const float Again = 15;                      // m/s: as slow as this on its wheels, the next start is helped again
    const float Helps = 1.5f;                    // m/s²: on the ground with full gas, and fading out above it. With the engine alone it needs 300 m, more than most places have
    /// <summary>m/s² more at full power while the stick is pulled: it climbs at 9 degrees instead of the 5 of the real plane. Level flight gets nothing of it.</summary>
    public const float ClimbHelps = .7f;
    const float Leans = 2.2f;                    // m/s² to the side in a turn on the ground: with more it falls onto a wing
    const float Touchdown = .7f, Rounds = .35f;  // m/s that it sinks at the ground at most, and more for each m above it
    const float Pushed = 1.5f, Pulls = 3, Soon = .5f;  // with the stick all the way down: m/s at the ground, m/s² with which it gets there as late as it can, s that the nose needs to follow. A firm landing; PlaneAhead.Hard is a crash

    /// <summary>Of the engine, 0 to 1. On the ground it follows the gas, as in a car. In the air it stays where it is, and gas and brake move it.</summary>
    public float Lever;
    float _holds, _more;                         // the height to hold; radians of attack that it takes more than calculated
    float _heads;                                // on the ground: where it looks without the stick
    bool _hold, _back;
    bool _flew;                                  // it was well above the ground since it last rolled
    /// <summary>1: a start, which is helped off the ground. Once it is 20 m above the ground it fades out within 4 s, and it is over at once when the stick is pushed in the air. Only slow on the ground, or pulled there, does it come back.</summary>
    public float Starts { get; private set; }
    /// <summary>In the last step, for the recording. Radians: the bank that it goes for, left above 0, and the most that speed and ground allow.</summary>
    public float Asks { get; private set; }
    public float Most { get; private set; }
    /// <summary>In the last step, for the recording. Climbs: how steep it goes for, radians. Floor: the least that the ground below allows, which is what keeps it off the ground. By: what set Climbs: "stick",
    /// "holds" (the height, with the stick at rest), "gas" (takes off by itself), "rolls", "slow" (no steeper at this speed), "skips" (back onto its wheels after a landing), or "ground" (Floor).</summary>
    public float Climbs { get; private set; }
    public float Floor { get; private set; }
    public string? By { get; private set; }

    /// <summary>In the air already, with this much power.</summary>
    public static EasyPilot Flying(float lever) => new() { Lever = lever, _flew = true };

    /// <summary>The next step of dt. ground: below the plane.</summary>
    public PilotInput Fly(Airplane plane, Stick stick, in GroundPoint ground, float dt)
    {
        var s = plane.Latest;
        var v = plane.Values;
        float climb = Math.Clamp(stick.Climb, -1, 1), turn = Math.Clamp(stick.Turn, -1, 1), power = Math.Clamp(stick.Power, 0, 1), slow = Math.Clamp(stick.Slow, 0, 1);
        bool rolls = plane.Wheels[1].Load + plane.Wheels[2].Load > 0 || slow > .02f && power == 0 && plane.Rolls;
        var through = s.Velocity - new Vector3(plane.Wind, 0);
        float speed = through.Length(), over = new Vector2(s.Velocity.X, s.Velocity.Y).Length();
        Lever = Math.Clamp(rolls ? power > Lever ? Math.Min(Lever + dt * 1.5f, power) : Math.Max(Lever - dt * 1.5f, power) : Lever + (power - slow) * dt * .6f, 0, 1);

        // ---- to the sides
        float carries = speed / Carries, most = Math.Clamp(MathF.Acos(Math.Min(1 / Math.Max(carries * carries, 1), 1)), 15 * Degrees, Bank);
        float clear = Clear(plane, ground);
        _flew = !rolls && plane.Wheels[0].Load == 0 && (_flew || clear > Banks);
        if (rolls ? over < Again || climb > .1f : !_flew && climb > .1f) Starts = 1;
        else if (!rolls) Starts = climb < -Down && clear > 1 ? 0 : clear > GetsTo || Starts < 1 ? Math.Max(Starts - dt / Fades, 0) : 1;
        // a start and a landing keep the wing tips off the ground. Else the bank is the player's
        if (clear < Banks && (!_flew || slow > 0 || Lever < .02f)) most = Math.Min(most, (6 + 4 * Math.Max(clear, 0)) * Degrees);
        (Asks, Most) = (rolls ? 0 : turn * most, most);
        float bank = s.BankLeft, rollsLeft = (Asks - bank) * 2.2f;
        float fastest = Math.Max(.144f * 2 * speed / v.Span, .1f), roll = rollsLeft / fastest + (rollsLeft + s.Turning.X) * .5f;
        float yaw = Math.Clamp(-plane.Air.Slip * 4, -1, 1);
        if (rolls)
        {
            // straight on without the stick, whatever the wind and the slope do
            float wheel = plane.Values.Wheels[0].X - plane.Values.Wheels[1].X;
            if (turn != 0 || over < 1 || _back) _heads = s.Heading;
            float turns = MathF.IEEERemainder(_heads - s.Heading, MathF.Tau);
            yaw = turn != 0 ? turn * Math.Min(1, Leans * wheel / Math.Max(over * over, 1) / plane.Values.NoseSteer) : Math.Clamp((turns * 1.5f - s.Turning.Z * .5f) * wheel / Math.Max(over, 3) / plane.Values.NoseSteer * 2, -1, 1);
        }

        if (!rolls) _heads = s.Heading;
        float help = power > .5f ? Helps * Starts : rolls && slow > 0 && power == 0 ? -5 * slow : 0;      // a fast touchdown leaves little weight for the brakes
        if (!rolls && climb > 0) help = Math.Max(help, ClimbHelps * climb * Math.Clamp(Lever * 2 - 1, 0, 1));
        bool leaves = speed > LiftsOff && (climb > .1f || power > .5f && Starts == 1 && climb >= -Down);
        float flaps = rolls || speed < 38 && (Lever < .7f || clear < GetsTo) ? 1 / 3f : 0;
        if (!rolls && Lever < .02f && slow > 0) flaps = 1;                                          // the brake in the air, when there is no more power to take
        if (rolls && !leaves)
        {
            (_hold, _more) = (false, 0);
            // as a car: the brake, and once it stands it rolls back
            float ahead = Vector3.Dot(s.Velocity, s.Ahead);
            _back = slow > 0 && power == 0 && (_back || ahead < .2f) && ahead < 1;
            if (_back) return new(0, roll, yaw, 0, flaps, 0, Back: slow);
            bool parks = power == 0 && over < 1.5f;
            bool presses = (slow > 0 || power > 0) && speed > LiftsOff;                             // onto its wheels, as long as it could fly off again
            return new(presses ? -.15f : speed > 15 && power == 0 ? .25f : 0, roll, yaw, Lever, presses ? 0 : flaps, parks ? 1 : Math.Max(slow, power == 0 ? .12f : 0), Help: help);
        }

        // ---- up and down
        float up = MathF.Asin(Math.Clamp(through.Z / Math.Max(speed, 1), -1, 1));
        float gains = plane.Gains(s, speed) + Math.Max(help, 0) * s.Throttle / Gravity;                                                        // how steep it climbs at a speed that stays
        float slowest = Math.Max(Slowest, Carries / MathF.Sqrt(MathF.Cos(turn * Bank)) + .3f);       // in a turn it stays as fast as the bank needs: pulling doesn't take the turn back
        float limit = Math.Min(Steepest, gains + (speed - (power > .5f ? float.Lerp(slowest, LiftsOff + .5f, Starts) : slowest)) * .03f);      // away from the ground first, then faster
        float wants;
        string by = "stick";
        if (MathF.Abs(climb) > .05f) (wants, _hold) = (climb * Steepest, false);
        else
        {
            if (!_hold) (_holds, _hold) = (s.Height + s.Velocity.Z * .8f, true);
            wants = Math.Clamp((_holds - s.Height) * .012f, -.12f, .12f);
            by = "holds";
        }
        if (power > .5f && climb >= -Down && .09f * (2 * Starts - 1) is var least and > 0 && wants < least) (wants, _hold, by) = (least, false, "gas");      // gas alone takes it off, up to this height
        if (!_flew && Starts == 0 && climb < .05f) (wants, _hold, by) = (-Steepest, false, "skips");              // it skips after a landing: back onto its wheels
        if (_hold && !rolls && slow == 0 && clear > Lands && speed < Slowest + 5) Lever = Math.Min(Lever + Math.Min(Slowest + 5 - speed, 2) * dt * .2f, 1);      // what holding the height takes
        if (rolls && wants < .08f) (wants, by) = (.08f, "rolls");
        if (wants > limit) { (wants, by) = (limit, "slow"); if (s.Height < _holds - 3) _holds = s.Height + 3; }     // it doesn't climb back alone to where it was too slow to stay
        // softer onto the ground, by the stick. This only takes from a sink and never climbs, except in a start: ahead of a hill the nose stays where it is
        float rises = Vector2.Dot(ground.Slope, new(s.Velocity.X, s.Velocity.Y)), pushed = Math.Max(-climb, 0);
        float sinks = float.Lerp(Touchdown + Rounds * Math.Max(clear, 0), Pushed + MathF.Sqrt(2 * Pulls * Math.Max(clear + (s.Velocity.Z - Math.Clamp(rises, 0, 3)) * Soon, 0)), pushed);
        Floor = ((Starts == 1 ? rises : Math.Min(rises, 0)) - sinks) / Math.Max(speed, 20);
        if (Floor > wants) by = "ground";
        wants = Math.Clamp(Math.Max(wants, Floor), -.35f, .3f);
        (Climbs, By) = (wants, by);

        float bends = Math.Clamp((wants - up) * 1.6f, -.25f, .25f);
        float load = Math.Clamp((MathF.Cos(up) + speed * bends / Gravity) / Math.Max(MathF.Cos(bank), .5f), .15f, 2.2f);
        _more = Math.Clamp(_more + (wants - up) * .25f * dt, -.05f, .05f);
        float attack = Math.Clamp(plane.AttackFor(load, s, speed) + _more, -.12f, MostAttack);
        float pitches = Gravity / Math.Max(speed, 20) * (load - MathF.Cos(bank) * MathF.Cos(up));
        float edge = plane.ElevatorFor(attack, pitches, s, speed) - (attack - plane.Air.Attack) * .9f + (-s.Turning.Y - pitches) * .12f;
        return new(edge < 0 ? -edge / v.ElevatorUp : -edge / v.ElevatorDown, roll, yaw, Lever * Math.Clamp((Fastest - speed) / 5, 0, 1), flaps, rolls ? slow : 0, Help: help);
    }

    /// <summary>m between the wheels and the ground.</summary>
    public static float Clear(Airplane plane, in GroundPoint ground) => plane.Latest.Height - plane.Stands - ground.Height;
}
