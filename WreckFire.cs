using Damage;
using Effects;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace CityCelTest;

/// <summary>
/// The fire and the black smoke of a car that can't drive any more, one of the traffic (HitCars) or a player's (CityWrecks). A cabin never burns: the fire stays on
/// what is left of the hood, in front of the windshield, and a car without a hood only smokes, from a bent front corner. No graphics.
/// </summary>
static class WreckFire
{
    /// <summary>What of a wreck's shape the fire needs. Corners: of one without a hood, right and left, see CarDamage.FrontCorner.</summary>
    public readonly record struct Shape(CarForm Form, (float Back, float Front) Hood, (Flat3 At, Flat3 Out, Flat3 Cab, Flat3 Foot, Flat3 Under)[] Corners)
    {
        /// <summary>It has a hood with room for a fire. One without has Corners.</summary>
        public bool Hooded => Corners.Length == 0;

        /// <summary>
        /// Of a car that somebody drives. Its form only guesses where its hood and the lower edge of its panes are, so the hood is measured on the whole body,
        /// and it ends at the foremost point of any pane, bent or as it was: the windshield of a low car begins below what its form says.
        /// </summary>
        public static Shape Of(CarDamage car)
        {
            var (b, glass) = (car.Body, float.MinValue);
            for (int t = 0; t < b.Triangles; t++)
                if (b.StuffOf[t] is Stuff.Glass or Stuff.Glint && !car.Gone(t))
                    for (int k = 0; k < 3; k++) glass = Math.Max(glass, Math.Max(car.Now[b.Corners[t * 3 + k]].X, b.Rest[b.Corners[t * 3 + k]].X));
            var hood = car.Hood;
            return new(b.Form, (Math.Max(hood.Back, glass), hood.Front), Hoods.GetValue(b, b => (object)HasHood(new CarDamage(b).Hood)) is true ? [] : [car.FrontCorner(-1), car.FrontCorner(1)]);
        }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CarBody, object> Hoods = [];
    }

    /// <summary>The same for a hood that was measured, see CarDamage.Hood.</summary>
    public static bool HasHood((float Back, float Front) hood) => hood.Front - hood.Back > .4f;

    /// <summary>A car without one that has room for a fire never burns: that would be in its cabin.</summary>
    public static bool HasHood(CarForm f) => f.HoodFront - f.HoodBack > .4f;

    /// <summary>
    /// The middle of the fire, ahead on what is left of the hood, and half as wide as it is: smaller where little is left. A cabin never burns: a car without a hood has none,
    /// and no other one while it moves or stands on its nose. What burns already stays in front of the windshield, see Puffs.Guard.
    /// </summary>
    public static (float Ahead, float Half)? Flames(in Shape shape, Flat3 velocity, Quaternion turn)
    {
        const float still = .5f, steep = .25f;                           // m/s, and how far down the nose points, 1 being straight
        var f = shape.Form;
        if (!shape.Hooded || velocity.Length() > still || Flat3.Transform(Flat3.UnitX, turn).Z < -steep) return null;
        var (back, front) = shape.Hood;
        float half = f.Width * Math.Clamp((front - back) * .6f, .16f, .3f);
        return (back + half * .8f, half);
    }

    /// <summary>One step of the fire at its front, and of its smoke.</summary>
    /// <param name="place">Its number among all that can burn, see CarEffects.Burn.</param>
    /// <param name="at">The middle of the car on the ground, as it is drawn, and turn: how it is turned there.</param>
    /// <param name="stands">How it is turned without what hangs, which says whether it stands on its nose.</param>
    /// <param name="due">Share of the next ball.</param>
    /// <param name="side">Where it smokes if it has no hood: 1 for its left. 0 at first.</param>
    public static void Burn(CarEffects effects, int place, in Shape shape, Flat3 at, Quaternion turn, Quaternion stands, Flat3 velocity, ref float due, ref int side)
    {
        var f = shape.Form;
        Flat3 ahead = Flat3.Transform(Flat3.UnitX, turn), left = Flat3.Transform(Flat3.UnitY, turn), up = Flat3.Transform(Flat3.UnitZ, turn);
        float top = at.Z + (up.Z * f.Roof + MathF.Abs(ahead.Z) * f.Length + MathF.Abs(left.Z) * f.Width + MathF.Abs(up.Z) * f.Roof) / 2;
        if (shape.Hooded)
        {
            var flames = Flames(shape, velocity, stands);
            var (x, half) = flames ?? (shape.Hood.Back + f.Width * .24f, f.Width * .3f);
            effects.Puffs.Fires!.Guard(place, at + ahead * shape.Hood.Back, ahead, top);
            effects.Burn(place, at + ahead * x + up * (f.Belt - .04f - half * .3f), ahead * (half * .4f), left * half, f.Width * .3f, velocity, flames != null, ref due);
            return;
        }
        // at the front corner that the wind blows away from, or the upper one if it lies on its side: from ahead of the windshield the smoke would go through the cabin.
        // A little wind the other way doesn't change that, because what is in the air goes along
        float to = MathF.Abs(left.Z) > .5f ? left.Z * 9 : Flat.Dot(effects.Puffs.Wind, new(left.X, left.Y));
        if (side == 0 || to * side < -2) side = to < 0 ? -1 : 1;
        // from the bent bodywork itself, low at that corner, and from there up outside of both the windshield and the window
        var corner = shape.Corners[side > 0 ? 1 : 0];
        Flat3 way = Flat3.Transform(corner.Out, turn), along = Flat3.Transform(new(corner.Out.Y, -corner.Out.X, 0), turn);
        effects.Puffs.Fires!.Guard(place, On(corner.Cab), way, top, On(corner.Foot), Flat3.Transform(corner.Under, turn));
        effects.Burn(place, On(corner.At), way * .1f, along * .3f, .4f, velocity, false, ref due);
        Flat3 On(Flat3 p) => at + Flat3.Transform(p, turn);
    }
}
