using System.Numerics;

namespace PlanePhysics;

/// <summary>
/// Everything that belongs to one plane. The numbers given here are those of a Cessna 172P at its full weight. Where each is from:
/// [POH] the Pilot's Operating Handbook of the 172P. [JSB] the c172p model of JSBSim. [fit] calculated from figures of the POH, so that the
/// plane reaches them. [est] our own estimate. PLANE.md has the links and the sums. Angles are radians and coefficients are for the wing area.
/// </summary>
public sealed record PlaneValues
{
    public static PlaneValues Cessna172 => new();

    // ---- weight and size
    public float Mass = 1089;                                // kg, 2400 lb [POH]
    public Vector3 Inertia = new(1285, 1825, 2667);          // kg m2 around ahead, left and up: 948, 1346, 1967 slug ft2 [JSB]
    public float WingArea = 16.17f;                          // m2, 174 sq ft [POH]
    public float Span = 10.91f;                              // m, 35.8 ft without the lights at the tips [JSB]
    public float Chord = 1.494f;                             // m, 4.9 ft [JSB]
    public float WingHeight = .6f;                           // m above the center of mass, for the ground effect: the wing tips of [JSB]

    // ---- lift
    public float Lift = .25f;                                // at angle 0 [JSB]
    public float LiftSlope = 5.33f;                          // per radian of angle of attack [JSB]
    public float LiftPitching = 3.9f;                        // [JSB]
    public float LiftElevator = .43f;                        // per radian, edge down [JSB]
    public float StallAngle = .33f;                          // where half of the flow has left the wing. The most lift is some degrees before [fit: 51.5 knots flaps up]
    public float StallSharp = 40;                            // how suddenly it leaves, per radian [est]
    public float StalledLift = 1.1f;                         // of a wing like a flat plate, at 45 degrees [est]

    // ---- drag
    public float Drag = .034f;                               // without lift [fit: glides 9 to 1, and 123 knots with 78 % of the 160 HP as thrust]
    public float DragByLift = .0495f;                        // times lift squared [fit: glides best at 66 knots, 9 to 1]
    public float DragWindmill = .02f;                        // of the propeller that the air turns, throttle closed [fit: the same]
    public float DragAside = .17f;                           // per radian of sideslip [JSB]

    // ---- flaps, at 0, 10, 20 and 30 degrees
    public float[] FlapLift = [0, .24f, .36f, .46f];         // [fit: stalls at 48.5 and 46 knots with 10 and 30 degrees; JSB has .2, .3, .35]
    public float[] FlapDrag = [0, .007f, .022f, .045f];      // 10 degrees [JSB]. 30 [fit: 760 ft through the air from 50 ft height to the touchdown], 20 between them [est]
    public float[] FlapPitch = [0, -.0654f, -.0981f, -.114f];// [JSB]
    public float FlapTime = 4;                               // s from 0 to 30 degrees [JSB]

    // ---- moments nose up, and how fast they are damped
    public float Pitch = .1f;                                // [JSB], like all of these
    public float PitchSlope = -1.8f;
    public float PitchDamping = -12.4f;
    public float PitchLag = -7.27f;                          // by the change of the angle of attack: the tail feels the wing later
    public float PitchElevator = -1.122f;
    // ---- to the right
    public float SideSlip = -.393f, SideRolling = -.1f, SideYawing = .24f, SideRudder = .187f;
    public float RollSlip = -.0923f, RollDamping = -.484f, RollAileron = .229f, RollRudder = .0147f;
    public float RollYawing = .08f, RollYawingByAngle = 1.14f;
    public float YawSlip = .0587f, YawRolling = -.0278f, YawDamping = -.0937f, YawAileron = -.0053f, YawRudder = -.043f;
    public float StalledRoll = .2f;                          // what ailerons and roll damping keep in a full stall [est]

    // ---- controls
    public float ElevatorUp = .489f, ElevatorDown = .401f;    // 28 and 23 degrees [JSB]
    public float Aileron = .305f;                            // the mean of 20 up and 15 down [JSB]
    public float Rudder = .279f;                             // 16 degrees [JSB]
    public float ControlTime = .25f;                         // s from the middle to the stop [est]
    public float ThrottleTime = 1;                           // s from idle to full [est]

    // ---- thrust: Static - Falls x speed squared, in N at sea level
    public float ThrustStatic = 2180;                        // [fit: 123 knots, and climbs 700 ft/min at 75 knots]
    public float ThrustFalls = .178f;                        // [fit: the same]

    // ---- wheels: nose, left, right. Places from the center of mass, of a tire that carries nothing
    public Vector3[] Wheels = [new(1.214f, 0, -1.422f), new(-.437f, 1.092f, -1.321f), new(-.437f, -1.092f, -1.321f)];       // [JSB]; the wheelbase is the 65 in of [POH]
    public float[] Spring = [26270, 78800, 78800];           // N/m [JSB]
    public float[] Damping = [8760, 23350, 23350];           // N s/m [JSB]
    public float NoseSteer = .175f;                          // 10 degrees each side, with the rudder [POH]
    public float Rolling = .03f;                             // of the load: a hard runway [est, textbooks say .02 to .05]
    public float RollingGrass = .05f;                        // [fit: a start on grass is 15 % longer]
    public float Braking = .3f;                              // of the load on the main wheels, brakes full [est, textbooks say .3 to .5]
    public float BrakingGrass = .2f;                         // [fit: a landing on grass is 45 % longer]
    public float Grip = .8f;                                 // sideways [JSB]
    public float TireStiff = 100_000;                        // N/m sideways and along [est]
    public float TireLength = .3f;                           // m that it rolls until it has straightened [est]

    // ---- what else can touch the ground
    public (string Name, Vector3 At)[] Parts = [("nose", new(2, 0, -.25f)), ("tail", new(-3.73f, 0, -.55f)), ("left wing", new(-.06f, 5.45f, .58f)), ("right wing", new(-.06f, -5.45f, .58f)), ("roof", new(-.3f, 0, .9f))];     // [JSB]; the roof, and the height of the tail, which touches with the nose 13 degrees up [est]
    public float PartSpring = 292_000;                       // N/m [JSB]
    public float PartScrape = .4f;                           // of the load [est]
}
