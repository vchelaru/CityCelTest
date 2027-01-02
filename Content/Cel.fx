// Cel shading, geometric outlines and cascaded hard shadows. World space is Blender's: meters, +Z up.
#define CASCADES 4
// For a pixel shader that takes one value of a vertex shader which returns the place in the picture: DirectX hands the place over first and wants it taken, OpenGL goes by the names.
#ifdef DX
#define PLACE float4 place : SV_POSITION,
#else
#define PLACE
#endif
#define DepthRange 1200.0            // meters along the sunbeams, as in CelRenderer
#define TreeInk 173.0                // meters where the outlines of trees end, before the first of them changes its model, see Batch.Spread
#define CarInside .8                 // width of the lines on a car, in pixels at 7 m in a picture 720 high. Those of everything else are in its model
#define CarContour 5.6               // and of the line around it, against what is behind the car. Half of it lies outside of the car, and only that is drawn
#define FarModels 250.0              // meters from which on far models are drawn, as LineBands and FarBand in CelRenderer

float4x4 ViewProjection;            // as if the camera stood at 0, 0, 0: see ToClip
float4x4 LightView;                 // shared by all cascades: xy in meters, z in 0..1
float4 Cascades[CASCADES];          // xy: center in light space, z: 1 / width, w: texel size in meters
float4 CascadeClip;                 // the cascade being drawn: center xy, 2 / width
float3 Eye;
float Near;                         // near plane
float2 Depths;                      // clip depth for each meter ahead, and at the camera
float3 Sun;                         // toward the light
float SunStrength;                  // 0 to 1
float2 ShadeAt;                     // a surface that faces the sun less than this is in shade. x: walls, y: level ground, so a low sun still lights it
float Fade;                         // see Cut
float4 TintLight, TintMid, TintShade;   // see Tint
float3 Glint;                       // sky reflections on tower glass
float GlintFrom;                    // where in its pattern of reflections on tower glass 0,0 is
float GlintStrength;                // of all reflections on the glass of a model, 0 to 1. The glass shows through the rest
float3 Ink, LeafInk;
float3 SunDisc, SunColor;           // where the disc stands
float SunSize;                      // cosine of its radius
float2 RingSize;                    // the same of the two rings around it, the outer one first
float4 RingOuter, RingInner;        // a: how much of the sky they cover
float Riding;                       // 1: what is drawn now can move, such as a car. In the shadow maps that take turns, see FarMaps.cs, its depth is written 2 higher
float ShadowSize;                   // texels along one cascade
float Sunk;                         // so many meters down the beam the sunny side of the land lies in the shadow maps, see Batch.SetLand
float PixelsPerMeter;               // at a distance of 1 m
float2 HalfViewport;
float Contour;                      // 1: only the lines around cars, 0: all others
float Behind;                       // meters that they are drawn farther away than they are
float Solid;                        // lines leave out the pixels that are ink by less than this: .5 where they write depth and no color, see CelRenderer
float LineScale;                    // viewport height / 720
float Super;                        // rendered pixels per screen pixel
float3 Sky[8];                      // bands from the horizon up
float3 RayRight, RayUp, RayForward;
float Time;                         // seconds of driving
float MarkRoom;                     // the most that tire marks darken the ground; solids leave it in alpha
float MarkLife;                     // seconds
float MarksLaid, MarksKept;
float4 Paints[72];                  // the light, mid and shadow color of each palette entry that a copy can have as its own paint, each as red + 256 green + 65536 blue, see Painted.
                                    // Every draw sends all uniforms of this file again in the browser, so three colors share a vector

float3 SpotAt, SpotColor;
float SpotRadius;

texture ShadowMap;
sampler2D ShadowSampler = sampler_state
{
    Texture = <ShadowMap>; MinFilter = Point; MagFilter = Point; MipFilter = None; AddressU = Clamp; AddressV = Clamp;
};

texture HillMap;                    // see HillMap.cs
sampler2D HillSampler = sampler_state
{
    Texture = <HillMap>; MinFilter = Point; MagFilter = Point; MipFilter = None; AddressU = Clamp; AddressV = Clamp;
};
float2 HillAt, HillSize;            // its corner, and 1 / its size in points
float HillStep;                     // meters between them
float HillBlend;                    // 0 to 1, from the one time to the other
float Aloft;                        // meters more over the shade
float3 Air;                         // see Aired: meters from the eye where it begins, 1 / meters until it is thick, and the most of it
float3 AirColor;                    // the sky at the horizon
float3 AirFar;                      // a second haze over that of Air, for the far land: meters from the eye where it begins, 1 / meters until it is thick, and the most of it. 0: none
float2 AirLow;                      // how much thicker it is at height 0, and 1 / meters up to where that is gone
float3 LightAir;                    // as Air, for what shines, which gets farther through it, see FarAir.Lights
float4 ClearAir;                    // the default Air, and x of its AirLow

// place: xyz position, w heading. paint: xyz palette number + 1 for each paint slot, or 0; w how far it has rolled (wheels)
// or tipped forward (car body). lean: left side up.
float3 Turn(float3 v, float a, float roll, float lean)
{
    float s, c;
    sincos(lean, s, c);
    v = float3(v.x, v.y * c - v.z * s, v.z * c + v.y * s);
    sincos(roll, s, c);
    v = float3(v.x * c + v.z * s, v.y, v.z * c - v.x * s);
    sincos(a, s, c);
    return float3(v.x * c - v.y * s, v.x * s + v.y * c, v.z);
}

// The same for any copy. A tree has -1 in paint.x, and in paint.yz how much higher the ground is a meter to the east and to the north: it stands on a slope, upright.
#define IsTree(paint) ((paint).x < -.5)

// Chance is the same on every graphics card and backend (issue 105): only whole numbers below 2^21, which floats add, multiply and floor exactly, and no sin,
// whose result for a large number is each driver's own. The .5 keeps the division away from a whole number, however a card rounds it
float Rest(float x)
{
    return x - 1019 * floor((x + .5) / 1019);
}

// Every number from 0 to 1018 once: 1019 is a prime, and 3 does not divide 1018
float Cubed(float x)
{
    return Rest(Rest(x * x) * x);
}

// 0 to 1018 from two whole numbers of up to a million either way, as if by chance
float Draw(float2 p)
{
    p = float2(Rest(p.x), Rest(p.y));
    return Cubed(Rest(Cubed(Rest(p.x * 419 + p.y * 577 + 1)) + p.x));
}

// 0 to 1 from two whole numbers. Whoever calls it makes them whole first (Whole, floor): of anything else a card may make a number of its own
float Chance(float2 p)
{
    return Draw(p) / 1024;
}

// paint.w of a tree has the size of each of the up to five trees of a piece, 4 bits for each, and 4 for its color, see LandTrees.Sizes. 0: all as they were made.
// part: what the height of a corner tells, see HandOver in CelModel. Out: how wide and high the tree is, and w: its color, -1 to 1
float3 Grown(float part, float sizes)
{
    float tree = part < .5 ? 0 : floor((part - .5) / 225), size = fmod(floor(sizes * exp2(tree * -4)), 16), high = floor((size - .5) / 3);
    float hue = floor(sizes / 1048576) / 15 * 1.5 - .75 + (frac((tree * 7 + size * 3) / 16) - .47) * .5;
    high = .4 + .27 * high;
    return sizes < .5 ? float3(1, 1, 0) : size < .5 ? 0 : float3((.45 + .6 * high) * (.9 + .16 * (size - 1 - 3 * floor((size - .5) / 3))), high, hue);
}

float Part(float z) { return floor((z + 8) / 32); }

// lean of a tree: 4 * how far each of its up to five trees has burnt, 3 bits for each, and on top of that a number below 3.5 for whoever draws it, see Copy.Burnt
float Burns(float lean) { return floor((lean + .5) / 4); }
// part: as in Grown. 0 to 1
float Burnt(float part, float lean)
{
    float all = Burns(lean);
    if (all < .5) return 0;
    float tree = part < .5 ? 0 : floor((part - .5) / 225);
    return fmod(floor(all * exp2(tree * -3) + .001), 8) / 7;
}

// The rhythms of the water, see GroundPaint.Tides: how far a river has moved, and three angles that only grow
float4 Tides;

// What floats goes up and down a little, and leans to and fro, each in its own time. v: from its middle, turned as it lies
float3 Afloat(float3 v, float turn)
{
    float2 lean = float2(sin(Tides.y + turn * 5), sin(Tides.z + turn * 9)) * .04;
    return float3(v.xy + lean * v.z, v.z - dot(v.xy, lean) + .07 * sin(Tides.w * 2 + turn * 7));
}

// The wind in what grows, see Sway.cs. xy: how far a tree leans, for each meter that it is high, z: how much of that it swings, w: how much more low plants bend
float4 Breeze;
float3 Rhythm;                      // angles that only grow: two of the swinging, and the gusts
float2 SwayEnds;                    // 1 / meters over which it fades out, and the meters from the eye where all is still

// up: how high above the foot of its own trunk a point is, which stands at foot. How far the wind moves it. closer: it counts as so many times farther away, see Copy.Leaning.
float3 Swayed(float up, float3 foot, float closer)
{
    float much = saturate((SwayEnds.y - distance(foot, Eye) * max(closer, 1)) * SwayEnds.x);
    if (much <= 0 || up <= 0) return 0;
    // Each has times of its own, from where it stands. Whole numbers over 1024 m, so that they stay when the origin moves, see Car.Near
    float2 own = frac(float2(dot(foot.xy, float2(137, 211)), dot(foot.xy, float2(-157, 89))) / 1024) * 6.2831853;
    float gust = 1 + .35 * sin(Rhythm.z - dot(foot.xy, float2(11, 7)) * 6.2831853 / 1024);                      // they run over the land
    // a trunk is stiff at its foot, and grass bends all along
    float low = closer > 1.05, bends = up * up / (up + lerp(2, .2, low)) * lerp(1, Breeze.w, low) * gust * much;
    float2 aside = Breeze.xy * (1 + Breeze.z * (.65 * sin(Rhythm.x + own.x) + .35 * sin(Rhythm.y + own.y))) + float2(-Breeze.y, Breeze.x) * (Breeze.z * .4 * sin(Rhythm.y + own.x));
    float3 bent = float3(aside * bends, up);
    return bent * (up / length(bent)) - float3(0, 0, up);             // it gets no longer
}

float4 WireWind;                    // to the east and to the north in m/s, from how much across a wire on it swings, and radians for each more

// Where the wind takes a point of a wire, from where it hangs. It swings around the straight line between its two ends. across: to its left. hangs: how far below that line, in meters
float3 Swung(float2 across, float hangs, float own, float3 at)
{
    float much = saturate((SwayEnds.y - distance(at, Eye)) * SwayEnds.x), blows = dot(WireWind.xy, across), more = max(abs(blows) - WireWind.z, 0) * WireWind.w;
    float turn = sign(blows) * .9 * more / (1 + more) * much * (1 + .4 * sin(Rhythm.y + own * 6.2831853) + .2 * sin(Rhythm.x * 2 + own * 12.566371)), s, c;
    sincos(turn, s, c);
    float pulled = hangs * (1 + 2 * abs(turn));                       // more than a real one, which moves too little to be seen from a car
    return float3(across * pulled * s, hangs - pulled * c);
}

float4 Fronts, Gusts;               // of two waves that run over the fields: radians for each m to the east and to the north; and how far they have come, and how strong each is

// How hard it blows at a point just now, 0 to 1, and in y a phase for small swings. The fronts are no straight lines: how they curve doesn't follow the wind, or it would jump when the wind turns. All of it fits 1024 m
float2 Gust(float2 at)
{
    float curve = sin(dot(at, float2(23, -14) * 6.2831853 / 1024)), g = .5 + .5 * dot(sin(float2(dot(at, Fronts.xy), dot(at, Fronts.zw)) - Gusts.xy + curve), Gusts.zw);
    return float2(g * g * (3 - 2 * g), dot(at, float2(170, 140) * 6.2831853 / 1024));
}

// How much of the wind there still is so far away, as for the trees
float Blows(float3 at) { return saturate((SwayEnds.y - distance(at, Eye)) * SwayEnds.x); }

// What grows on a field bends where a gust passes, each corner by itself, so that a field stays whole. v: in the model, turned: from its place. bends, hangs: see Copy.Waving
float3 Waved(float3 v, float3 turned, float4 place, float bends, float hangs)
{
    float3 at = place.xyz + turned;
    float2 gust = Gust(at.xy), aside = Breeze.xy * (Blows(at) * bends * (.3 + 1.1 * gust.x + .12 * sin(Rhythm.y * 2 + gust.y)));
    if (hangs > 0)
    {
        if (v.z < .3 || v.z > hangs) return 0;                         // the legs of the rack, and its bar
        float s, c;
        sincos(place.w, s, c);
        return float3(float2(-s, c) * (dot(aside, float2(-s, c)) * (hangs - v.z)), 0);
    }
    if (v.z <= 0) return 0;
    float3 bent = float3(aside * (v.z * v.z / (v.z + .2)), v.z);
    return bent * (v.z / length(bent)) - float3(0, 0, v.z);
}

// Shop fronts of all kinds and widths share a model, see Fronts.cs. paint.x of a copy has its kind and width in thousands, and lean the width in meters. The height of a corner tells
// whose it is: 0 or the number of a kind + 9 * (0 or that of a width + 4 * how it moves with the width). What isn't of this copy folds into a point, and then this is false.
// After it everything is as in a model of its own.
#define IsFront(paint) ((paint).x > 500)

bool OfFront(inout float3 v, inout float4 paint, inout float lean)
{
    float own = floor(paint.x / 1000), wide = floor((own + .5) / 9), part = floor((v.z + .25) / 4), rest = floor((part + .5) / 9), moves = floor((rest + .5) / 4);
    float kind = part - rest * 9, width = rest - moves * 4;
    bool has = (kind < .5 || abs(kind - (own - wide * 9)) < .5) && (width < .5 || abs(width - wide) < .5);
    v = has ? float3(v.x + (moves < .5 ? 0 : moves < 1.5 ? -.2 : -.42) * lean, v.y, v.z - part * 4) : 0;
    paint.x -= own * 1000;
    lean = 0;
    return has;
}

// A building that is lower than its model, see Tall.cs. Where the roof begins there, and how much lower it is, in meters
float2 Lower(float4 paint)
{
    float both = IsTree(paint) ? 0 : max(-paint.z, 0), top = floor(both / 1000);
    return float2(top * .1 - .06, (both - top * 1000) * .1);
}

// The roof comes down, and the floors above it shrink to a point
float3 Lowered(float3 v, float4 paint)
{
    float2 low = Lower(paint);
    if (low.y <= 0 || v.z <= low.x - low.y) return v;
    return v.z > low.x ? v - float3(0, 0, low.y) : 0;
}

float3 Stand(float3 v, float4 place, float4 paint, float lean, float3 grown)
{
    if (!IsTree(paint))
    {
        v = Lowered(v, paint);
        float3 on = Turn(v, place.w, paint.w, lean);
        return paint.y < -.5 ? on + Waved(v, on, place, -paint.y, paint.z) : on;
    }
    // a piece of several trees has the number and the middle of each one, in half meters, in the height of its corners, see HandOver in CelModel. Each stays as round as it is
    float part = Part(v.z), s, c;
    v.z -= part * 32;
    float at = part < .5 ? 0 : fmod(part - 1, 225), row = floor((at + .5) / 15);
    float2 middle = part < .5 ? 0 : float2(at - row * 15, row) * .5 - 3.5;
    float burnt = Burnt(part, lean);
    if (burnt > 0)
    {
        // the leaves are gone: some corners of the crown stay out as bare branches, and the others go back to the trunk
        float2 out2 = v.xy - middle;
        // whole numbers over 16384, which every card adds up to the same: corners close to each other keep close numbers, so whole branches stay
        float wide = length(out2), own = frac(dot(floor(v * 16 + .5), float3(6093, 10114, 4681)) / 16384);
        float crown = saturate((wide - .3) * 4), keeps = own < .16 ? .9 : .04 + .1 * own;
        v.xy = middle + out2 * lerp(1, keeps, crown * burnt);
        v.z += crown * burnt * (own < .16 ? .3 : -.1) * wide;
    }
    v.xy = middle + (v.xy - middle) * grown.x;
    if (v.z > 0) v.z *= grown.y;                           // what is in the ground stays as deep
    else if (grown.y < .1) v.z = 0;
    sincos(place.w, s, c);
    float3 turned = float3(v.x * c - v.y * s, v.x * s + v.y * c, v.z);
    if (paint.y > 15) return paint.y > 31 ? turned : Afloat(turned, place.w);
    middle = float2(middle.x * c - middle.y * s, middle.x * s + middle.y * c);
    turned += Swayed(v.z, place.xyz + float3(middle, 0), -paint.x);
    turned.z += dot(middle, paint.yz);
    return turned;
}

// The normal of a copy
float3 Way(float3 n, float4 place, float4 paint, float lean, float3 grown)
{
    if (!IsTree(paint)) return Turn(n, place.w, paint.w, lean);
    grown = max(grown, .1);
    return Turn(normalize(float3(n.xy / grown.x, n.z / grown.y)), place.w, 0, 0);
}

// The time of day turns a painted color c toward another one of the same brightness contrast. 0, 0, 0, 0 leaves it alone.
float3 Tint(float3 c, float4 t)
{
    return saturate(c * (1 - t.w) + dot(c, float3(.299, .587, .114)) * t.xyz);
}

float Hazy(float3 air, float low, float far, float height)
{
    return (1 - exp(min(air.x - far, 0) * air.y)) * air.z * (1 + low * exp(-max(height, 0) * AirLow.y));
}

// Far things turn a little toward the color of the sky at the horizon, more of it low in the valleys. Right by the eye almost nothing changes.
float Thick(float far, float height)
{
    float near = Hazy(Air, AirLow.x, far, height);
    // the far one lies over the near one: what the near one leaves, it takes its share of
    return 1 - (1 - near) * (1 - (1 - exp(min(AirFar.x - far, 0) * AirFar.y)) * AirFar.z);
}

float3 Aired(float3 c, float3 world)
{
    return lerp(c, AirColor, Thick(distance(world, Eye), world.z));
}

// How much of a light gets through the haze, 0 to 1. The default haze takes nothing from it. FarAir.Through is the same in C#
float Through(float far, float height)
{
    return saturate((1 - Hazy(LightAir, AirLow.x, far, height)) / (1 - Hazy(ClearAir, ClearAir.w, far, height)));
}

// p: from the eye. World coordinates of a kilometer or more leave so few digits that depth 150 m away would be off by centimeters,
// and faces close together would flicker. So the eye is taken off first, and depth comes from the same number as the distance.
float4 ToClip(float3 p)
{
    float4 c = mul(float4(p, 1), ViewProjection);
    c.z = c.w * Depths.x + Depths.y;
    return c;
}

// The painted reflections, see Glint in Palette.cs.
bool IsGlint(float4 shade)
{
    return shade.a < .55;
}

// The windows of the driven car mirror a world that stands still: pairs of stripes all around the car, the same number of meters apart on
// every pane. As the car turns left, what a pane mirrors moves to the left, for one who looks at it from outside.
#define PAIRS 7                     // in a full turn. Whole, so that it closes, and odd, so that the four ways of a street all look different
#define PAIR_WIDTH 1.3              // meters from one to the next, on the glass
#define PAIR_LEAN .6                // meters to the side for each one up

float Mirrored(float3 p, float3 n, float heading)
{
    float2 out2 = normalize(n.xy);
    return (dot(p.xy, float2(-out2.y, out2.x)) - p.z * PAIR_LEAN) / PAIR_WIDTH + (heading + atan2(out2.y, out2.x)) * PAIRS / 6.2831853;
}

// ------------------------------------------------------------ solid surfaces
struct SolidIn
{
    float3 Position : POSITION0;
    float4 Normal : NORMAL0;        // w: how far a decal floats, / 0.05 m
    float4 Light : COLOR0;          // a = 0: tower glass
    float4 Mid : COLOR1;            // a = 1 to 3 (of 255): paint slot
    float4 Shade : COLOR2;         // a, of 255. 0: a reflection with stripes that move, see Mirrored. 130: one that stands still. More: see NightPaint.cs
    float4 Place : TEXCOORD1;
    float4 Paint : TEXCOORD2;
    float Lean : TEXCOORD3;
};

struct SolidOut
{
    float4 Clip : POSITION0;
    float4 World : TEXCOORD0;       // w: glass
    float3 Normal : TEXCOORD1;
    float4 Light : TEXCOORD2;       // w: opacity
    float3 Mid : TEXCOORD3;
    float3 Shade : TEXCOORD4;
    float2 Mirror : TEXCOORD5;      // number of the pair that a point mirrors, and 1 where only the stripes show
};

// A color of Paints
float3 Painted(float packed)
{
    float blue = floor(packed / 65536), green = floor((packed - blue * 65536) / 256);
    return float3(packed - blue * 65536 - green * 256, green, blue) / 255;
}

SolidOut SolidVSMade(SolidIn i)
{
    SolidOut o;
    if (IsFront(i.Paint)) OfFront(i.Position, i.Paint, i.Lean);
    float3 grown = Grown(Part(i.Position.z), i.Paint.w);
    float3 n = Way(i.Normal.xyz, i.Place, i.Paint, i.Lean, grown);
    float3 turned = Stand(i.Position, i.Place, i.Paint, i.Lean, grown);
    o.Clip = ToClip(turned + (i.Place.xyz - Eye));
    // Decals move toward the camera in depth only, by 6% of their lift per meter of distance, so the surface
    // below never shows through. In clip space that is a constant.
    o.Clip.z -= Near * i.Normal.w * .05 * .06;
    o.World = float4(turned + i.Place.xyz, 1 - i.Light.a);
    o.Normal = n;
    o.Light = float4(i.Light.rgb, IsGlint(i.Shade) ? GlintStrength : 1);
    o.Mid = i.Mid.rgb;
    o.Shade = i.Shade.rgb;
    bool moves = i.Shade.a < .5;
    o.Mirror = moves ? float2(Mirrored(i.Position, i.Normal.xyz, i.Place.w), 1) : 0;
    float slot = i.Mid.a * 255;
    float paint = slot > 3.5 ? 0 : slot > 2.5 ? i.Paint.z : slot > 1.5 ? i.Paint.y : i.Paint.x;
    if (paint > .5)
    {
        int k = (int)(paint - .5);
        float4 own = Paints[k];
        o.Light.rgb = Painted(own.x);
        o.Mid = Painted(own.y);
        o.Shade = Painted(own.z);
    }
    if (IsTree(i.Paint))
    {
        // no two trees are of quite the same green: some yellower and lighter, some bluer and darker
        float3 hue = 1 + grown.z * (i.Mid.r > i.Mid.g ? .06 : float3(.20, .08, -.08));      // blossoms stay pink
        o.Light.rgb *= hue;
        o.Mid *= hue;
        o.Shade *= hue;
        float burnt = Burnt(Part(i.Position.z), i.Lean);
        o.Light.rgb = lerp(o.Light.rgb, float3(.36, .31, .31), burnt);
        o.Mid = lerp(o.Mid, float3(.23, .20, .22), burnt);
        o.Shade = lerp(o.Shade, float3(.13, .11, .15), burnt);
    }
    // a gust shows as a darker band that runs over the field, as what is bent turns its side to the sky
    if (i.Paint.y < -.5 && !IsTree(i.Paint) && i.Paint.z == 0)
        o.Light.rgb = lerp(o.Light.rgb, o.Mid, smoothstep(.35, .65, Gust(o.World.xy).x) * saturate(length(Breeze.xy) * 4) * Blows(o.World.xyz) * .85);
    o.Light.rgb = Tint(o.Light.rgb, TintLight);
    o.Mid = Tint(o.Mid, TintMid);
    o.Shade = Tint(o.Shade, TintShade);
    return o;
}

// Compares one texel with the depth the receiving surface has at that texel, so slopes don't shadow themselves.
// plane: depth where the surface point is, then its change per texel in x and y.
// puff: it isn't darkened by tire smoke, whose depth is below 0, see SmokeCasterVS.
// rides: 1 if it isn't darkened by what can move. In a map from the frame before, a car that drives away from the sun would stand in its own shadow.
float Tap(float2 cell, float2 t, float corner, float3 plane, bool puff, float rides)
{
    float depth = min(plane.x + dot(plane.yz, cell - t), 1);      // nothing stands beyond the end of the map
    float caster = tex2D(ShadowSampler, (cell + .5) * float2(1.0 / (CASCADES * ShadowSize), 1.0 / ShadowSize) + float2(corner, 0)).r;
    float moves = step(1.5, caster);                               // no branch: this runs 16 times for a pixel
    return step(depth * (1 - moves * rides), puff && caster < 0 ? 1 : abs(caster - 2 * moves));
}

float Row(float2 b, float y, float2 t, float corner, float3 plane, float4 wx, bool puff, float rides)
{
    return dot(float4(Tap(b + float2(-1, y), t, corner, plane, puff, rides), Tap(b + float2(0, y), t, corner, plane, puff, rides),
                      Tap(b + float2(1, y), t, corner, plane, puff, rides), Tap(b + float2(2, y), t, corner, plane, puff, rides)), wx);
}

// Takes cascade k when the point lies inside it. Called from the widest to the sharpest.
void Prefer(float2 p, float4 cascade, float k, inout float pick, inout float4 c)
{
    float2 d = abs(p - cascade.xy) * cascade.z;
    float inside = step(max(d.x, d.y), .49);
    pick = lerp(pick, k, inside);
    c = lerp(c, cascade, inside);
}

// 1 in the sun, 0 in shadow. A 3x3 filtered comparison gives a smooth field, and cutting it at one half
// gives an edge that is hard but not stair-stepped.
// curved: the surface is made of flat faces but shaded as if it was round. Where the sun only grazes such a face, it shadows itself in
// stripes as wide as the texels, although its shading says light. So the point that is looked up stands out of it by two texels.
// faces: false where the surface is dark by itself. There, and beyond all maps, nothing is looked up.
float Sunlight(float3 world, float3 n, float nl, bool curved, bool puff, bool faces)
{
    float3 p = mul(float4(world, 1), LightView).xyz;
    float3 up = mul(float4(n, 0), LightView).xyz;
    float2 tilt = up.xy / max(nl, .15);                                // depth gained per meter sideways
    float pick = CASCADES;
    float4 c = Cascades[CASCADES - 1];
    Prefer(p.xy, Cascades[3], 3, pick, c);
    if (distance(world, Eye) < FarModels) Prefer(p.xy, Cascades[2], 2, pick, c);     // farther away only the last one has the shadows of far models
    Prefer(p.xy, Cascades[1], 1, pick, c);
    Prefer(p.xy, Cascades[0], 0, pick, c);
    if (curved) p += up * c.w * 2;
    float2 t = ((p.xy - c.xy) * c.z * float2(1, -1) + .5) * ShadowSize - .5;
    float2 b = floor(t);
    float2 f = t - b;
    float corner = min(pick, CASCADES - 1) / CASCADES, rides = Riding * step(1.5, pick);
    float3 plane = float3(p.z - (.004 + c.w * .7) / DepthRange, tilt * float2(1, -1) * c.w / DepthRange);
    float4 wx = float4(1 - f.x, 1, 1, f.x) / 3;
    float4 wy = float4(1 - f.y, 1, 1, f.y) / 3;
    float sum = 1;
    if (faces && pick < CASCADES - .5)
        sum = Row(b, -1, t, corner, plane, wx, puff, rides) * wy.x + Row(b, 0, t, corner, plane, wx, puff, rides) * wy.y
            + Row(b, 1, t, corner, plane, wx, puff, rides) * wy.z + Row(b, 2, t, corner, plane, wx, puff, rides) * wy.w;
    // Close to the eye the texels show: under a low sun each is many times as long on the ground, and a border that runs nearly along them has teeth.
    // There it is a filter of 7x7, but only at a border. Farther away thin things would lose their shadow in it.
    float3 across = float3(fwidth(t), 9);
    if (pick < .5 && sum > .001 && sum < .999)
    {
        sum = 0;
        across.z = (across.x + across.y) / 7;                         // no faster than this does it change from pixel to pixel. Where it begins there is a jump
        for (int y = -3; y <= 4; y++)
            for (int x = -3; x <= 4; x++)
                sum += Tap(b + float2(x, y), t, corner, plane, puff, rides) * (x == -3 ? 1 - f.x : x == 4 ? f.x : 1) * (y == -3 ? 1 - f.y : y == 4 ? f.y : 1);
        sum /= 49;
    }
    float lit = saturate((sum - .5) / max(min(fwidth(sum), across.z), .02) + .5);
    return pick > CASCADES - .5 ? 1 : lit;
}

// 1 where the sun is seen over the mountains, 0 in their shade. The map has the height that the shade reaches up to, at one time and a little later.
// Between its points that follows a smooth curve (a quadratic B-spline), so that no border has corners. The points are read as they are and weighed here:
// the graphics card's own filter goes in 256 steps from one to the next, which are teeth of 12 cm on a road.
float2 HillRow(float2 at, float3 w)
{
    return tex2D(HillSampler, at - float2(HillSize.x, 0)).rg * w.x + tex2D(HillSampler, at).rg * w.y + tex2D(HillSampler, at + float2(HillSize.x, 0)).rg * w.z;
}

// The shade of clouds, see Clouds.cs. The map is the whole field, seen along the sunbeams at one height. r: how far inside of a cloud, g: how high that is / 2550
float4 CloudFrom;                   // xy: where the renderer's point is in the field, z: 1 / its size in meters, w: that height
float4 CloudWay;                    // xy: meters to the side for each one that something is lower, z: how dark it is, 0 to 1
texture CloudMap;
sampler2D CloudSampler = sampler_state
{
    Texture = <CloudMap>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Wrap; AddressV = Wrap;
};

// 1 in the sun
float UnderClouds(float3 world)
{
    float2 c = tex2D(CloudSampler, (world.xy + CloudWay.xy * (CloudFrom.w - world.z)) * CloudFrom.z + CloudFrom.xy).rg;
    // The border is some decimeters wide at the least. Any sharper, the steps of the graphics card's filter would show as teeth in it
    return 1 - saturate((c.r - .3) / max(fwidth(c.r), .012) + .5) * step(world.z, c.g * 2550) * CloudWay.z;
}

float OverMountains(float3 world);

float OverHills(float3 world)
{
    return min(OverMountains(world), Aloft > 1 ? 1 : UnderClouds(world));
}

float OverMountains(float3 world)
{
    float2 at = (world.xy - HillAt) / HillStep, i = floor(at), t = at - i, u = 1 - t;
    float2 a = u * u / 2, d = t * t / 2, b = 1 - a - d, mid = (i + .5) * HillSize;
    float3 x = float3(a.x, b.x, d.x);
    // Most places are far above all shade around them, which one lookup tells. Both ways end at the same number there, so that the change from pixel to pixel stays 0
    float high = world.z + Aloft, clear = 2 + distance(world, Eye) * .01, over = clear;
    if (high - tex2D(HillSampler, mid).b < clear)
    {
        float2 top = HillRow(mid - float2(0, HillSize.y), x) * a.y + HillRow(mid, x) * b.y + HillRow(mid + float2(0, HillSize.y), x) * d.y;
        over = min(high - lerp(top.x, top.y, HillBlend), clear);
    }
    return saturate(over / max(fwidth(over), .02) + .5);
}

// A hard edge where x passes at. A flat face has the same x all over, so it would switch in one frame as the sun moves: it fades.
float Cut(float x, float at, float bend)
{
    return saturate((x - at) / (bend < .0001 ? Fade : max(fwidth(x), .0005)) + .5);
}

float3 Shaded(SolidOut i)
{
    float3 n = normalize(i.Normal);
    float nl = dot(n, Sun);
    float3 bends = fwidth(n);
    float bend = bends.x + bends.y + bends.z;
    float faces = Cut(nl, lerp(ShadeAt.x, ShadeAt.y, saturate(n.z)), bend), lit = min(faces, min(Sunlight(i.World.xyz, n, nl, bend >= .0001, false, faces > 0), OverHills(i.World.xyz))) * SunStrength;
    float3 color = lerp(i.Shade, lerp(i.Mid, i.Light.rgb, Cut(nl, .62, bend)), lit);
    // hard diagonal sky reflections on tower glass
    float d = dot(i.World.xyz, float3(.055, .055, .04)) + GlintFrom;
    float e = max(fwidth(d), .0001);
    float r = frac(d);
    float stripe = saturate((r - .72) / e + .5) * saturate((1 - r) / e + .5);
    return lerp(color, Glint, stripe * i.World.w * GlintStrength);
}

// A tree that changes its model: for some meters both are drawn, and each has a share of the pixels, which are four for one in the window. So the two mix evenly and
// no pattern shows. Keep: 1 for the model that goes, -1 for the one that comes. share: how much of the new one there is.
float Keep;
struct FadeOut { SolidOut Of; float4 At : TEXCOORD6; };      // on the screen, z: below 0 for a building, and w: the share

FadeOut FadeVS(SolidIn i)
{
    FadeOut o;
    float tree = IsTree(i.Paint) ? 1 : -1, share = i.Lean - (tree < 0 ? 0 : 4 * Burns(i.Lean));
    if (tree < 0) i.Lean = 0;                         // a building stands upright
    o.Of = SolidVSMade(i);
    o.At = float4(o.Of.Clip.xy, o.Of.Clip.w * tree, share);
    return o;
}

void Fades(float4 at)
{
    float2 pixel = floor((at.xy / abs(at.z) * .5 + .5) * HalfViewport * 2), p = frac(pixel / 2) * 2;                 // 0 or 1
    float turn = p.x * .5 + abs(p.x - p.y) * .25 + .125;
    // the lit windows of a building are bright, and it is alone: four pixels of the window take turns too, so that it changes in 16 steps instead of 4
    float2 w = frac(floor(pixel / 2) / 2) * 2;
    if (at.z < 0) turn += (w.x * .5 + abs(w.x - w.y) * .25 - .375) * .25;
    clip((turn - at.w) * Keep);
}

float4 FadePS(FadeOut i) : COLOR0
{
    Fades(i.At);
    return float4(Aired(Shaded(i.Of), i.Of.World.xyz), MarkRoom);
}

// Without blending, so that the graphics card colors only what is in front.
float4 SolidPS(SolidOut i) : COLOR0
{
    return float4(Aired(Shaded(i), i.World.xyz), MarkRoom);
}

// The painted reflections, which let the glass below show through.
float4 GlassPS(SolidOut i) : COLOR0
{
    // the two stripes of a pair
    float m = frac(i.Mirror.x), soft = max(fwidth(i.Mirror.x), .0001);
    float2 pair = saturate((m - float2(.40, .565)) / soft + .5) * saturate((float2(.515, .61) - m) / soft + .5);
    float opacity = i.Light.w * lerp(1, pair.x + pair.y, i.Mirror.y);
    return float4(Aired(Shaded(i), i.World.xyz), opacity);          // the blend state writes MarkRoom to alpha
}

// ------------------------------------------------------------ shadow casters
struct CasterOut
{
    float4 Clip : POSITION0;
    float Depth : TEXCOORD0;
};

CasterOut CasterVS(float3 position : POSITION0, float4 normal : NORMAL0, float4 mid : COLOR1, float4 shade : COLOR2, float4 place : TEXCOORD1, float4 paint : TEXCOORD2, float lean : TEXCOORD3)
{
    CasterOut o;
    if (IsFront(paint)) OfFront(position, paint, lean);
    float3 p = mul(float4(Stand(position, place, paint, lean, Grown(Part(position.z), paint.w)) + place.xyz, 1), LightView).xyz;
    if (IsTree(paint)) p.z += (lean - 4 * Burns(lean)) / DepthRange;           // a light model lies farther down the beam, so that it doesn't shade the full one that it stands for
    // A side of the land that is in shade anyway stays, or its shadow would begin a meter behind its foot. It even comes two texels closer, as Sunlight leaves
    // out what is closer to the ground than that. Rock (150, see NightPaint.Flat) has made-up normals, and water has its current there (see GroundKind): all of them sink
    float sunny = saturate((dot(normal.xyz, Sun) - lerp(ShadeAt.x, ShadeAt.y, saturate(normal.z))) * 10 + 1);
    if (Sunk > 0) p.z += lerp(-4 / (CascadeClip.z * ShadowSize), Sunk, abs(shade.a * 255 - 150) < .5 || abs(mid.a * 255 - 127.5) < 22 ? 1 : sunny) / DepthRange;
    o.Clip = float4((p.xy - CascadeClip.xy) * CascadeClip.z, p.z, 1);
    // A reflection would darken the glass that shows through it. A decal, such as a wiper or a pane, floats so closely above its surface that
    // its shadow there would be thinner than the texels, and break up into bits. What it lies on casts the same shadow elsewhere.
    // Sand and water of the land have the meters to the shore there (see GroundKind) and are no decals: sand from 6.4 m inland on
    // would go to that point too, and each triangle across that line would reach from the beach to the middle of the map as a shadow.
    float kind = floor(mid.a * 255 - 100 + .5);
    bool shore = Sunk > 0 && kind > 4.5 && kind < 50;
    if (IsGlint(shade) || normal.w > .1 && !shore) o.Clip = float4(0, 0, -2, 1);
    o.Depth = p.z;
    return o;
}

float4 CasterPS(CasterOut i) : COLOR0
{
    return float4(min(i.Depth, 1) + Riding * 2, 0, 0, 1);         // what stands beyond the end of the map is drawn too, and from 1.5 on it would count as what moves
}

// The shadow of a ball is that of a disc through its middle that faces the sun. Its depth is written below 0, so that puffs can tell it from other shadows.
CasterOut SmokeCasterVS(float3 rim : POSITION0, float4 place : TEXCOORD1)
{
    CasterOut o;
    float3 p = mul(float4(place.xyz, 1), LightView).xyz + rim * place.w;
    o.Clip = float4((p.xy - CascadeClip.xy) * CascadeClip.z, p.z, 1);
    o.Depth = -p.z;
    return o;
}

// ------------------------------------------------------------ outlines
// Each edge is a quad. It opens when the edge is a crease, or a silhouette from here; otherwise it collapses.
struct LineIn
{
    float3 A : POSITION0;
    float3 B : POSITION1;
    float4 N0 : NORMAL0;            // w: always drawn
    float4 N1 : NORMAL1;            // w: lift / 0.05 m
    float4 Info : TEXCOORD0;        // end (0, 1), side (-1, 1), width (below 0: leaf-colored ink, 0: a car, see CarInside), feature size in meters
    float4 Place : TEXCOORD1;
    float4 Paint : TEXCOORD2;
    float Lean : TEXCOORD3;
};

struct LineOut
{
    float4 Clip : POSITION0;
    float4 Edge : TEXCOORD0;        // signed pixels from the middle, half width, opacity, leaf ink
    float4 Air : TEXCOORD1;         // air, then for the round ends: pixels along from the middle times w, w, half the length in pixels
};

float4 LineClip(float3 p, float bias)
{
    return ToClip(p - p / length(p) * bias);
}

float Leaving;                      // 1: these copies are buildings that turn into boxes, which have no lines, and Lean is how far, see Batch.Boxed

LineOut LineVS(LineIn i)
{
    LineOut o;
    if (IsFront(i.Paint))
    {
        float4 paint = i.Paint;
        float lean = i.Lean;
        OfFront(i.A, paint, lean);
        if (!OfFront(i.B, i.Paint, i.Lean)) i.Info.w = 0;              // too small to be seen
    }
    float left = 1 - Leaving * i.Lean;
    i.Lean *= 1 - Leaving;
    float3 grown = Grown(Part(i.A.z), i.Paint.w);                      // both ends are of the same tree
    float3 n0 = Way(i.N0.xyz, i.Place, i.Paint, i.Lean, grown), n1 = Way(i.N1.xyz, i.Place, i.Paint, i.Lean, grown);
    float3 a = Stand(i.A, i.Place, i.Paint, i.Lean, grown) + (i.Place.xyz - Eye), b = Stand(i.B, i.Place, i.Paint, i.Lean, grown) + (i.Place.xyz - Eye);     // from the eye
    if (i.N0.w > .6 && i.N0.w < .9)                                    // a wire, see Edge.Hang
    {
        a += Swung(i.N0.xy, i.N0.z * i.N1.z, i.N1.y, a + Eye);
        b += Swung(i.N0.xy, i.N1.x * i.N1.z, i.N1.y, b + Eye);
    }
    float3 v = (a + b) * -.5;
    float dist = length(v);
    float shown = max(i.N0.w > .5 && Contour < .5, dot(n0, v) * dot(n1, v) < 0);

    float ppm = PixelsPerMeter / dist;
    float2 low = Lower(i.Paint);
    if (low.y > 0 && i.Info.w * i.Info.w > low.x * 8) i.Info.w *= sqrt(1 - low.y / low.x);       // the edges of its walls count as shorter, too
    // Lines grow close up and thin out far away, but slower than the objects do.
    float width = (i.Info.z == 0 ? lerp(CarInside, CarContour, Contour) : abs(i.Info.z)) * LineScale * clamp(pow(7 / dist, .5), .35, 1.7) * (Contour > .5 ? min(57 / dist, 1) : 1);      // the .35 begins at 57 m. From there the line around a car shrinks as the car does
    float fade = saturate(width) * saturate((i.Info.w * ppm / Super - 5) / 12);
    if (IsTree(i.Paint)) fade *= saturate((TreeInk + dist * i.Paint.x) / 80);      // their far models have none
    fade *= left;
    width = max(width, 1);
    float bias = .004 + .8 * width / ppm + dist * (.0004 + i.N1.w * .05 * .06) - Behind;

    float4 ca = LineClip(a, bias), cb = LineClip(b, bias);
    // keep both ends in front of the camera, so the direction on screen stays valid
    float near = .05;
    float4 da = ca.w < near ? lerp(ca, cb, saturate((near - ca.w) / max(cb.w - ca.w, 1e-5))) : ca;
    float4 db = cb.w < near ? lerp(cb, ca, saturate((near - cb.w) / max(ca.w - cb.w, 1e-5))) : cb;
    float2 dir = (db.xy / db.w - da.xy / da.w) * HalfViewport;
    float len = length(dir);
    dir = len > .0001 ? dir / len : float2(1, 0);
    float half0 = width * .5 + .5;                         // half a pixel more for the soft edge
    // Both ends reach half a width past the corner, and LinePS rounds them there: square ends stuck out at every corner where lines meet
    float along = (i.Info.x * 2 - 1) * half0;
    float2 px = float2(-dir.y, dir.x) * i.Info.y * half0 + dir * along;
    float4 c = i.Info.x < .5 ? da : db;
    c.xy += px / HalfViewport * c.w;
    float open = shown * step(near, max(ca.w, cb.w)) * step(.02, fade) * (dot(abs(a - b), 1) > 0);       // the last: not on a floor that is left out
    o.Clip = open > .5 ? c : float4(0, 0, -2, 1);
    o.Edge = float4(i.Info.y * half0, width * .5, fade, i.Info.z < 0);
    // times w and with w, so that the pixel gets it straight on the screen, not in depth
    o.Air = float4(Thick(dist, Eye.z - v.z), (along + (i.Info.x - .5) * len) * c.w, c.w, len * .5);
    return o;
}

float4 LinePS(LineOut i) : COLOR0
{
    float past = max(abs(i.Air.y / i.Air.z) - i.Air.w, 0);             // pixels past the end of the edge
    float a = saturate(i.Edge.y + .5 - length(float2(past, i.Edge.x))) * i.Edge.z;
    clip(a - Solid);
    return float4(lerp(lerp(Ink, LeafInk, i.Edge.w), AirColor, i.Air.x) * a, a);
}

// ------------------------------------------------------------ banded sky
struct SkyOut
{
    float4 Clip : POSITION0;
    float3 Ray : TEXCOORD0;
};

SkyOut SkyVS(float3 position : POSITION0)
{
    SkyOut o;
    o.Clip = float4(position.xy, 1, 1);
    o.Ray = RayForward + RayRight * position.x + RayUp * position.y;
    return o;
}

float3 SkyBands(float3 ray)
{
    float v = saturate(ray.z * 600.0 / 210.0) * 7;
    float k = floor(v);
    float edge = saturate((v - k) / max(fwidth(v), .0001));
    return lerp(Sky[(int)max(k - 1, 0)], Sky[(int)k], edge);
}

float2 SkyWet;                      // how much of the haze of the rain lies on the open sky at the horizon, 0 without rain, and the share of that high up

// What is behind all land is at least as hazy as that
float SkyVeil(float up)
{
    return SkyWet.x * lerp(1, SkyWet.y, smoothstep(.15, .8, up));
}

float3 SkyHazed(float3 c, float up)
{
    return lerp(c, AirColor, SkyVeil(up));
}

float4 SkyPSMade(SkyOut i) : COLOR0
{
    float3 ray = normalize(i.Ray);
    float3 color = SkyBands(ray);
    float d = dot(ray, SunDisc);
    float3 on = saturate((d - float3(RingSize, SunSize)) / max(fwidth(d), .000001) + .5);
    color = lerp(color, RingOuter.rgb, RingOuter.a * on.x);
    color = lerp(color, RingInner.rgb, RingInner.a * on.y);
    return float4(SkyHazed(lerp(color, SunColor, on.z), ray.z), 1);
}

// ------------------------------------------------------------ tire marks
struct MarkOut
{
    float4 Clip : POSITION0;
    float Dark : TEXCOORD0;
};

// info: strength, when it was laid, number of its piece
MarkOut MarkVS(float3 position : POSITION0, float3 info : TEXCOORD0)
{
    MarkOut o;
    o.Clip = ToClip(position + float3(0, 0, .015) - Eye);
    o.Clip.z -= Near * .15 * .06;                          // as decals do, and above road paint and curbs
    float left = saturate((MarkLife - (Time - info.x)) / (MarkLife * .4));
    float next = saturate((info.z - (MarksLaid - MarksKept)) / (MarksKept * .1));     // the ones to be replaced next are gone by then
    o.Dark = info.x * left * next;
    return o;
}

float4 MarkPS(MarkOut i) : COLOR0
{
    return float4(0, 0, 0, i.Dark * .6 * MarkRoom);
}

float4 DarkenVS(float3 position : POSITION0) : POSITION0
{
    return float4(position.xy, 0, 1);
}

float4 DarkenPS() : COLOR0
{
    return float4((1 - MarkRoom).xxx, 1);
}

// ------------------------------------------------------------ steam, smoke and exhaust: instanced balls, see DrawPuffs
struct BallOut
{
    float4 Clip : POSITION0;
    float3 Normal : TEXCOORD0;
    float3 Light : TEXCOORD1;       // exhaust is a little gray
    float4 World : TEXCOORD2;       // w: 1 for steam, which is above the shadows, and 2 for that of a hood, whose shaded side is pale
    float4 Shade : TEXCOORD3;       // w: how hot a fire is there, less the higher up. Far below 0 for all else
};

float3 BallAt(float3 n, float4 place, float kind, float radius)
{
    return place.xyz - Eye + n * float3(1, 1, abs(kind - 3) < .5 ? .75 : 1) * radius;
}

// info: kind, and for a fire the height that it burns from. light, shade: of dust, which has the colors of its ground. Without alpha: those of the kind
BallOut BallVS(float3 n : POSITION0, float4 place : TEXCOORD1, float2 info : TEXCOORD2, float4 light : COLOR0, float4 shade : COLOR1)
{
    BallOut o;
    o.Clip = ToClip(BallAt(n, place, info.x, place.w));
    o.Normal = n;
    bool fire = info.x > 4.5;       // and its smoke
    o.Light = fire ? float3(.27, .26, .30) : abs(info.x - 1) < .5 ? float3(.88, .90, .93) : float3(1, 1, .99);
    o.Shade = float4(fire ? float3(.15, .14, .18) : float3(.80, .84, .91), -9);
    if (light.a > .5) { o.Light = light.rgb; o.Shade.rgb = shade.rgb; }
    o.World = float4(BallAt(n, place, info.x, place.w) + Eye, (info.x > 1.5) + (abs(info.x - 4) < .5));
    if (fire) o.Shade.w = .9 - .75 * (o.World.z - info.y) / (info.x - 4);     // 5: of a wreck. That of a tree is so much higher as its number is above that
    return o;
}

// The rim is as wide as the outlines of buildings, and thinner around a puff that is nearly gone.
float4 BallInkVS(float3 n : POSITION0, float4 place : TEXCOORD1, float2 info : TEXCOORD2, out float air : TEXCOORD0) : POSITION0
{
    float dist = max(length(place.xyz - Eye), .1);
    air = Thick(dist, place.z);
    float width = 1.3 * LineScale * clamp(pow(7 / dist, .5), .35, 1.7) * dist / PixelsPerMeter;
    if (abs(info.x - 4) < .5) width *= .25;
    return ToClip(BallAt(n, place, info.x, place.w + min(width, place.w * .3)));
}

float4 BallPS(BallOut i) : COLOR0
{
    float3 n = normalize(i.Normal);
    float nl = dot(n, Sun);
    float lit = min(saturate((nl - .3) / max(fwidth(nl), .001) + .5), max(Sunlight(i.World.xyz, n, nl, true, true, true), min(i.World.w, 1))) * OverHills(i.World.xyz) * SunStrength;
    if (i.World.w > 1.5) lit = lerp(lit, 1, .6);
    float3 color = lerp(Tint(i.Shade.rgb, TintShade), Tint(i.Light, TintLight), lit);
    // a fire shines on the underside of each of its balls, in a crescent whose hollow side is up
    float heat = i.Shade.w - .43 * n.z - .24 * dot(n, normalize(Eye - i.World.xyz));
    float3 bands = saturate((heat - float3(.16, .33, .62)) / max(fwidth(heat), .001) + .5);
    color = lerp(lerp(lerp(color, float3(.43, .14, .16), bands.x), float3(.78, .26, .12), bands.y), float3(.94, .54, .16), bands.z);
    return float4(Aired(color, i.World.xyz), 1);
}

float4 BallInkPS(PLACE float air : TEXCOORD0) : COLOR0
{
    return float4(lerp(Ink, AirColor, air), 1);
}

// ------------------------------------------------------------ leaves, petals, needles, twigs, paper and dust in the wind, see Leaves.cs
// kinds: 0 leaf, 1 petal, 2 needle, 3 twig, 4 paper, 5 dust
struct BitOut
{
    float4 Clip : POSITION0;
    float3 World : TEXCOORD0;
    float4 At : TEXCOORD1;          // along and across, -1 to 1; pixels from the middle to the side; 1 where the ends are straight
    float3 Light : TEXCOORD2;
    float3 Shade : TEXCOORD3;
};

float3 Turned(float3 v, float4 q) { return v + 2 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }

BitOut BitVS(float3 corner : POSITION0, float4 place : TEXCOORD1, float4 turn : TEXCOORD2, float4 light : COLOR0, float4 shade : COLOR1)
{
    BitOut o;
    float kind = floor(light.a * 255 + .5), u = corner.x, side = corner.y;
    float leaf = kind < .5, petal = kind > .5 && kind < 1.5, thin = kind > 1.5 && kind < 3.5, paper = kind > 3.5;
    // a leaf is widest before its middle and pointed at its tip, a petal is round and wide at its tip
    float wide = leaf * .62 * (1 - u * u) * (1 - .3 * u) + petal * .75 * sqrt(saturate(1 - u * u)) * (1 + .35 * u) + thin * .09 * (1.2 - u * .5) + paper * .72;
    // folded along its middle and bent, so that its sides have different light
    float3 v = float3(u, side * wide, (leaf * .45 + petal * .5) * abs(side) * wide - (1 - thin) * .22 * u * u + paper * .16 * sin(u * 3 + side)) * place.w;
    float3 at = place.xyz + Turned(v, turn);
    o.World = at;
    o.Clip = ToClip(at - Eye);
    o.At = float4(u, side, max(wide, .001) * place.w * PixelsPerMeter / max(length(at - Eye), .1), paper);
    o.Light = light.rgb;
    o.Shade = shade.rgb;
    return o;
}

float4 BitPS(BitOut i) : COLOR0
{
    float3 n = normalize(cross(ddx(i.World), ddy(i.World)) + float3(0, 0, 1e-9));
    n *= dot(n, Eye - i.World) < 0 ? -1 : 1;
    float nl = dot(n, Sun);
    // light comes through a leaf, so only a side that is turned far away is dark
    float lit = (nl > -.25) * Sunlight(i.World, Sun, 1, false, true, true) * OverHills(i.World) * SunStrength;
    float3 color = lerp(Tint(i.Shade, TintShade), Tint(i.Light, TintLight), lit);
    // the line around it, where it is large enough to read
    float line_ = LineScale * 2, edge = (1 - abs(i.At.y)) * i.At.z;
    edge = min(edge, i.At.w > .5 ? (1 - abs(i.At.x)) * i.At.z * 1.4 : edge);
    color = lerp(color, Ink, saturate(line_ * 1.1 - edge + .5) * saturate(i.At.z / line_ / 5 - 1));
    return float4(Aired(color, i.World), 1);
}

// ------------------------------------------------------------ the small bits of a crash, see Shards.cs
// kinds: 0 glass, 1 paint, 2 plastic, 3 spark. The corners are those of a cube from -1 to 1
struct ShardOut
{
    float4 Clip : POSITION0;
    float3 World : TEXCOORD0;
    float4 Light : TEXCOORD1;       // and 1 for what glows
    float3 Shade : TEXCOORD2;
};

ShardOut ShardVS(float3 corner : POSITION0, float4 place : TEXCOORD1, float4 turn : TEXCOORD2, float4 light : COLOR0, float4 shade : COLOR1)
{
    ShardOut o;
    float kind = floor(light.a * 255 + .5);
    float3 v = corner;
    if (kind > .5) v *= kind < 1.5 ? float3(1, .62 + .25 * corner.x, .10) : kind < 2.5 ? float3(1, .22 - .14 * corner.x, .14) : float3(1, .06, .06);
    o.World = place.xyz + Turned(v * place.w, turn);
    o.Clip = ToClip(o.World - Eye);
    o.Light = float4(light.rgb, kind > 2.5);
    o.Shade = shade.rgb;
    return o;
}

float3 ShardColor(ShardOut i, out float3 n)
{
    n = normalize(cross(ddx(i.World), ddy(i.World)) + float3(0, 0, 1e-9));
    n *= dot(n, Eye - i.World) < 0 ? -1 : 1;
    float lit = (dot(n, Sun) > .1) * Sunlight(i.World, Sun, 1, false, true, true) * OverHills(i.World) * SunStrength;
    return lerp(Tint(i.Shade, TintShade), Tint(i.Light.rgb, TintLight), lit);
}

float4 ShardPS(ShardOut i) : COLOR0
{
    float3 n, color = ShardColor(i, n);
    return float4(Aired(lerp(color, i.Light.rgb, i.Light.a), i.World), 1);
}

struct DustOut
{
    float4 Clip : POSITION0;
    float3 World : TEXCOORD0;
    float4 At : TEXCOORD1;          // -1 to 1; how thick; a number of its own
    float3 Light : TEXCOORD2;
    float3 Shade : TEXCOORD3;
};

// A flat cloud that faces the eye and is drawn out the way it flies
DustOut DustVS(float3 corner : POSITION0, float4 place : TEXCOORD1, float4 turn : TEXCOORD2, float4 light : COLOR0, float4 shade : COLOR1)
{
    DustOut o;
    float3 view = normalize(place.xyz - Eye), way = turn.xyz / max(length(turn.xyz), .01);
    float3 along = way - view * dot(way, view), flat_ = normalize(cross(view, float3(0, 0, 1)) + float3(1e-5, 0, 0));
    float seen = length(along);
    along = seen > .15 ? along / seen : flat_;
    o.World = place.xyz + (along * corner.x * (1 + 1.6 * seen) + cross(along, view) * corner.y * .62) * place.w;
    o.Clip = ToClip(o.World - Eye);
    o.At = float4(corner.xy, turn.w, place.w * 40);
    o.Light = light.rgb;
    o.Shade = shade.rgb;
    return o;
}

float4 DustPS(DustOut i) : COLOR0
{
    float2 p = i.At.xy;
    float angle = atan2(p.y, p.x), r = length(p) * (1.12 + .1 * sin(angle * 3 + i.At.w) + .07 * sin(angle * 5 - i.At.w));
    // two flat steps, the inner one thicker
    float soft = max(fwidth(r), .001);
    float a = (saturate((1 - r) / soft + .5) * .5 + saturate((.62 - r) / soft + .5) * .5) * i.At.z * .5;
    float3 color = lerp(Tint(i.Shade, TintShade), Tint(i.Light, TintLight), OverHills(i.World) * SunStrength * .8);
    return float4(Aired(color, i.World) * a, a);
}

// ------------------------------------------------------------ streaks of light from the sun, see SunRays
float4 StreakFrom[6];               // where each begins, in heights of the picture from its middle, and its direction
float4 StreakShape[6];              // length, half width, widening, brightness with the side of the soft edge as its sign
float4 StreakColor;                 // a: strength

struct StreakOut
{
    float4 Clip : POSITION0;
    float2 At : TEXCOORD0;          // along and across
    float4 Shape : TEXCOORD1;
};

StreakOut StreakVS(float3 corner : POSITION0)
{
    StreakOut o;
    float4 from = StreakFrom[(int)corner.z];
    o.Shape = StreakShape[(int)corner.z];
    float reach = (o.Shape.y + o.Shape.z * o.Shape.x) * 4.5;                // room for the wing
    // it begins outside, because its end is slanted against the edge of the picture. The pixels cut it
    o.At = float2(lerp(-reach, o.Shape.x, corner.x), corner.y * reach);
    float2 p = from.xy + from.zw * o.At.x + float2(-from.w, from.z) * o.At.y;
    o.Clip = float4(p * float2(2 * HalfViewport.y / HalfViewport.x, 2), 1, 1);
    return o;
}

float4 StreakPS(StreakOut i) : COLOR0
{
    float f = i.At.x / i.Shape.x, t = max(i.At.x, 0), side = i.At.y * sign(i.Shape.w);
    float width = (i.Shape.y + i.Shape.z * t) * (1 - .45 * smoothstep(.45, 1, f));
    float core = saturate((width - abs(side)) / (.0014 + .004 * smoothstep(0, 1, f)) + .5) * (.72 + .28 * saturate(1 + side / width));
    float off = side < 0 ? side / (width * 1.9) : max(side - width * .6, 0) / (width * .5);
    float along = (1 - smoothstep(.3, 1, f)) * (.78 + .22 * exp(-t / .12));
    float a = max(core, .3 * exp(-off * off)) * along * abs(i.Shape.w) * StreakColor.a;
    a = min(a, .92);
    return float4(StreakColor.rgb * a, a * .75);
}

// ------------------------------------------------------------ circles of spots
struct SpotOut
{
    float4 Clip : POSITION0;
    float3 At : TEXCOORD0;          // from the middle, and see SpotMesh.Vertices
};

SpotOut SpotVS(float4 position : POSITION0)
{
    SpotOut o;
    o.Clip = ToClip(position.xyz + float3(0, 0, .02) + SpotAt - Eye);
    o.Clip.z -= Near * .2 * .06;                           // as decals do, and above tire marks
    o.At = float3(position.xy, position.w);
    return o;
}

float4 SpotPS(SpotOut i) : COLOR0
{
    float3 color = Tint(SpotColor, TintLight);
    float d = SpotRadius - length(i.At.xy), soft = max(fwidth(d), .0001);
    float3 pale = Tint(float3(1, .95, .8), TintLight);
    // a ring of two colors between two lines, so that it shows on any ground at any hour, and light inside
    float4 inside = saturate((d - float4(0, .1, .42, .6)) / soft + .5);
    float light = saturate((d - .68) / soft + .5);
    float a = lerp(1, .3, light) * inside.x;
    float3 ring = lerp(lerp(lerp(lerp(Ink, color, inside.y), pale, inside.z), Ink, inside.w), pale, light);
    float evening = saturate(TintLight.w * 2);             // the road is orange too then
    float3 foot = lerp(lerp(color, pale, evening), Ink, evening * (step(i.At.z, .06) + step(.26, i.At.z)));
    float rim = i.At.z < .34 ? .7 : i.At.z < .67 ? .45 : .22;
    return i.At.z < 0 ? float4(ring * a, a) : float4((i.At.z < .34 ? foot : color) * rim, rim);
}

technique Spot { pass P { VertexShader = compile vs_3_0 SpotVS(); PixelShader = compile ps_3_0 SpotPS(); } }
technique PuffInk { pass P { VertexShader = compile vs_3_0 BallInkVS(); PixelShader = compile ps_3_0 BallInkPS(); } }
technique PuffFill { pass P { VertexShader = compile vs_3_0 BallVS(); PixelShader = compile ps_3_0 BallPS(); } }
technique Shards { pass P { VertexShader = compile vs_3_0 ShardVS(); PixelShader = compile ps_3_0 ShardPS(); } }
technique Bits { pass P { VertexShader = compile vs_3_0 BitVS(); PixelShader = compile ps_3_0 BitPS(); } }
technique Dust { pass P { VertexShader = compile vs_3_0 DustVS(); PixelShader = compile ps_3_0 DustPS(); } }
technique Mark { pass P { VertexShader = compile vs_3_0 MarkVS(); PixelShader = compile ps_3_0 MarkPS(); } }
technique Darken { pass P { VertexShader = compile vs_3_0 DarkenVS(); PixelShader = compile ps_3_0 DarkenPS(); } }
technique Streak { pass P { VertexShader = compile vs_3_0 StreakVS(); PixelShader = compile ps_3_0 StreakPS(); } }
technique Solid { pass P { VertexShader = compile vs_3_0 SolidVS(); PixelShader = compile ps_3_0 SolidPS(); } }
technique Fade { pass P { VertexShader = compile vs_3_0 FadeVS(); PixelShader = compile ps_3_0 FadePS(); } }
technique Glass { pass P { VertexShader = compile vs_3_0 SolidVS(); PixelShader = compile ps_3_0 GlassPS(); } }
technique Caster { pass P { VertexShader = compile vs_3_0 CasterVS(); PixelShader = compile ps_3_0 CasterPS(); } }
technique SmokeCaster { pass P { VertexShader = compile vs_3_0 SmokeCasterVS(); PixelShader = compile ps_3_0 CasterPS(); } }
technique Outline { pass P { VertexShader = compile vs_3_0 LineVS(); PixelShader = compile ps_3_0 LinePS(); } }
technique Sky { pass P { VertexShader = compile vs_3_0 SkyVS(); PixelShader = compile ps_3_0 SkyPS(); } }


// ------------------------------------------------------------ night, see Night.cs. Nothing of it runs by day
float4 LightView2;                  // of the picture of the lamp light: center xy, 1 / width, height that alpha 0 stands for
float4 LightNear;                   // centers of its two finer parts beside it, a quarter and a sixteenth as wide
float3 LightShift;                  // from the point that lights count from to that of the renderer
float LampLight;                    // on the ground, 1 as made
float OwnCar;                       // 1 for the body of the driven car, 2 while its lamps are off
float3 Ambient;                     // on everything that no lamp lights: darker outside of the towns
float4 QuestDark;                    // where a quest keeps the windows dark, and z: how far around it, 0 for nowhere
float4 QuestLit;                     // two houses whose ground floor is lit there, xy and zw
float4 Windows;                     // xy: the renderer's point in the world, modulo 64, so that each copy keeps its own windows. z: how far the lamps are on, 0 to 1. w: the share of the windows that are lit, 0 to 1. One vector, as UniformTests counts them
float4 BeamAt;                      // between the headlights of the driven car. w: .5 while only its left lamp shines and -.5 while only its right one does, see Night.Side and OneLamp
float4 BeamWay;                     // ahead xy, slope, strength
float BeamReach;                    // meters
float4 CityGlow[4];                 // on the horizon: way xy, half the width of its glow, strength
float StarLight;
float4 StarDeep;                    // the middle of the night, see StarPlan.cs: how much of it there is, how much its stars twinkle, the glow of the band, its star light
float GlowLight;                    // how much of its color the glow of a town puts on the horizon: 1, and less in the middle of the night
float3 StarBand;                    // the band of stars lies around this

texture LightMap;
sampler2D LightSampler = sampler_state
{
    Texture = <LightMap>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp;
};

texture FreeWay;
sampler2D FreeSampler = sampler_state
{
    Texture = <FreeWay>; MinFilter = Point; MagFilter = Point; MipFilter = None; AddressU = Clamp; AddressV = Clamp;
};

struct NightOut
{
    float4 Clip : POSITION0;
    float4 World : TEXCOORD0;       // w: glass
    float4 Normal : TEXCOORD1;      // w: kind of light, see NightPaint.cs
    float3 Light : TEXCOORD2;
    float3 Mid : TEXCOORD3;
    float3 Shade : TEXCOORD4;
    float4 Painted : TEXCOORD5;     // without the colors of the hour. w: number of the window in its building
    float4 Cell : TEXCOORD6;        // along the wall and up, in the model; number of the building; 1: the driven car, -1: rock whose faces only look turned
};

// A whole number that is the same in all corners of a face. Some graphics cards give each pixel a slightly different one, and Chance makes speckles of that
float Whole(float x)
{
    return floor(x + .5);
}

NightOut NightVSMade(SolidIn i)
{
    NightOut o;
    bool front = IsFront(i.Paint);
    if (front) OfFront(i.Position, i.Paint, i.Lean);
    SolidOut d = SolidVSMade(i);
    o.Clip = d.Clip;
    o.World = d.World;
    float kind = floor(i.Shade.a * 255 + .5);
    if (kind > 220 && kind < 250 && QuestDark.z > 0)
    {
        // 244: every room of the ground floor is lit, and warm. 248: none
        if (min(distance(i.Place.xy, QuestLit.xy), distance(i.Place.xy, QuestLit.zw)) < 5) kind = 244;
        else if (distance(i.Place.xy, QuestDark.xy) < QuestDark.z) kind = 248;
    }
    if (OwnCar > 1.5 && kind > 196 && kind < 212) kind = 0;
    o.Normal = float4(d.Normal, kind > 160 && kind < 250 ? kind : 0);
    o.Light = d.Light.rgb;
    o.Mid = d.Mid;
    o.Shade = d.Shade;
    float slot = i.Mid.a * 255;
    float paint = slot > 3.5 ? 0 : slot > 2.5 ? i.Paint.z : slot > 1.5 ? i.Paint.y : i.Paint.x;
    o.Painted = float4(paint > .5 ? Painted(Paints[(int)(paint - .5)].x) : i.Light.rgb, slot);
    if (IsTree(i.Paint)) o.Painted.rgb = lerp(o.Painted.rgb, float3(.36, .31, .31), Burnt(Part(i.Position.z), i.Lean));
    if (o.Normal.w < 1 && OwnCar < .5)
    {
        // warm light on the teal of the roads would be green: it gets a color of its own there, a warm gray with some violet
        float teal = saturate((min(o.Painted.g, o.Painted.b) - o.Painted.r) * 3);
        o.Painted.rgb = lerp(o.Painted.rgb, dot(o.Painted.rgb, float3(.299, .587, .114)) * float3(1.20, 1.13, 1.08), teal);
        // grass and leaves are pale and dry in it
        float green = paint > .5 && !front ? 0 : saturate((o.Painted.g - max(o.Painted.r, o.Painted.b)) * 5);
        o.Painted.rgb = lerp(o.Painted.rgb, dot(o.Painted.rgb, float3(.299, .587, .114)) * float3(.98, .98, .70), green * .72);
    }
    float2 at = fmod(i.Place.xy + Windows.xy + 6400, 64);
    // what can move has one number wherever it is, or its windows would go on and off as it drives: a train, a machine that a car knocks over. 7: its glass is lit
    float building = Riding > .5 ? 7 : floor(at.x * 2 + .5) + floor(at.y * 2 + .5) * 131 + floor(i.Place.z * 2 + .5) * 17;
    o.Cell = float4(dot(i.Position.xy, float2(-i.Normal.y, i.Normal.x)), i.Position.z, building, kind > 140 && kind < 160 ? -1 : min(OwnCar, 1));
    return o;
}

float Hard(float x, float at)
{
    return saturate((x - at) / max(fwidth(x), .0005) + .5);
}

// What is seen through the glass of a shop: a room 1.4 m deep, painted on its back wall in flat colors, which moves behind the glass as the eye does
float3 Inside(NightOut i, float3 n)
{
    i.Cell.z = Whole(i.Cell.z);
    float3 d = i.World.xyz - Eye;
    float deep = 1.4 / max(-dot(d, n), .5 * length(d) * .3);
    float x = i.Cell.x + dot(d.xy, float2(-n.y, n.x)) * deep, z = i.Cell.y + d.z * deep;
    float blur = max(fwidth(x), fwidth(z));
    float room = Chance(float2(i.Cell.z, 37));
    float3 wall = room < .5 ? float3(1, .80, .48) : room < .8 ? float3(1, .72, .46) : float3(.86, .92, .78);
    float3 color = lerp(wall, float3(1, .95, .78), step(2.45, z));
    // shelves with things on them, some of the wall free
    float row = floor((z - .95) / .52), up = frac((z - .95) / .52), thing = floor(x / .30);
    float full = step(.35, Chance(float2(floor(x / 1.9), i.Cell.z + 9))) * step(.95, z) * step(z, 2.45);
    float tall = .25 + .5 * Chance(float2(thing, row + i.Cell.z));
    float3 goods = Chance(float2(thing + 4, row * 3 + i.Cell.z)) < .5 ? float3(.86, .46, .36) : float3(.62, .40, .50);
    float3 shelf = up < .1 ? wall * float3(.62, .50, .52) : up < tall ? goods : wall * .84;
    color = lerp(color, shelf, full);
    color = lerp(color, float3(.55, .34, .34), step(z, .95));                             // the counter
    color = lerp(color, float3(.78, .50, .40), step(z, .95) * step(.86, z));
    return lerp(color, wall * .9, saturate((blur - .05) / .10));
}

// The light of a car with one headlamp out ends close beside the middle of the car on the side of that lamp: what this adds to how far sideways a point is in the drop of light.
// side: m to the left of the car's middle. ahead: m. lamp: .5 while only the left one shines, -.5 for the right one, 0 for both
float OneLamp(float side, float ahead, float lamp)
{
    return abs(lamp) * 2 * max(-side * sign(lamp), 0) / (.05 * ahead);
}

// What the lamps on the ground and our headlights make of a color. flat_: below 0 for rock, see NightPaint. lamp: their light alone
float3 UnderLamps(float3 world, float3 n, float3 painted, float3 color, float flat_, bool pools, bool beam, out float3 lamp)
{
    lamp = 0;
    float3 grey = float3(.299, .587, .114);
    float3 paint = lerp(painted, dot(painted, grey), .18);         // under a lamp colors are paler, so that the teal road isn't green
    if (pools)
    {
        // a wall takes the light that lies on the ground before it, less the higher it is
        float2 on = world.xy + n.xy * .9, wide = (on - LightView2.xy) * LightView2.z, at = clamp(wide, -.499, .499);
        float2 closer = (on - LightNear.xy) * LightView2.z * 4, closest = (on - LightNear.zw) * LightView2.z * 16;
        float part = 0;
        if (max(abs(closer.x), abs(closer.y)) < .49) { at = closer; part = 1; }
        if (max(abs(closest.x), abs(closest.y)) < .49) { at = closest; part = 2; }
        float4 l = tex2D(LightSampler, float2((at.x + .5 + part) / 3, .5 - at.y));
        float up = world.z - (LightView2.w + l.a * 128);
        float f = max(l.r, max(l.g, l.b));
        float3 hue = l.rgb / max(f, .004);
        f *= saturate(1.15 - max(up, 0) / 4.6) * step(-2.5, up) * step(-.4, n.z) * Windows.z;
        // the picture ends, and the light with it over its last 16 m: what lies farther out would take the pixel at its edge, and a lamp there lit a streak to the horizon
        f *= saturate((.5 - max(abs(wide.x), abs(wide.y))) * 32);
        float less = (1 - LampLight) * .34;
        // some of the night stays in it: light alone, this dim, would be brown
        lamp = (paint * hue * float3(1.05, 1, .90) * (Hard(f, .12 + less) * .31 + Hard(f, .52 + less) * .27) + color * .34) * lerp(.65, 1, min(LampLight, 1.6)) * step(.12 + less, f + fwidth(f));
    }
    if (beam)
    {
        float3 d = world - BeamAt.xyz;
        float ahead = dot(d.xy, BeamWay.xy), side = dot(d.xy, float2(-BeamWay.y, BeamWay.x)), up = d.z - ahead * BeamWay.z;
        // long drops inside each other that all begin at the bumper, the shortest one the brightest. Their upper side is as round as
        // their end: a flat top made a rectangle on a wall, and a straight edge across a road that rises
        float x = max(ahead, .05), y = max(abs(side) - .5, 0) / (.27 * x) + OneLamp(side, x, BeamAt.w), z = max(up, 0) / (.35 + .055 * x);
        float f = 1 - x / max(1 - y * y - z * z, .001) / BeamReach;
        f *= max(step(dot(n, d), 0), step(flat_, -.5)) * step(.02, ahead);
        // nothing gets past the first thing in the way, see HeadlightShade.cs
        float way = side / (max(ahead, 0) + 1);
        f *= step(ahead + 1, tex2D(FreeSampler, float2(way / 2.2 + .5, .5)).r + .3) * step(abs(way), 1.1);
        float3 shine = (paint * float3(1.04, .98, .66) * (Hard(f, .02) * .14 + Hard(f, .32) * .21 + Hard(f, .60) * .33) + color * .42) * BeamWay.w * step(.001, f);
        lamp = dot(shine, grey) > dot(lamp, grey) ? shine : lamp;
    }
    color = lerp(color, lamp, saturate((dot(lamp, grey) - dot(color, grey)) / .03 + .5));      // the brighter one, so that their colors don't mix
    return color;
}

float3 NightColor(NightOut i, bool windows, bool pools, bool beam)
{
    // ---- the moon, or what is left of the day
    float3 n = normalize(i.Normal.xyz);
    float nl = dot(n, Sun);
    float3 bends = fwidth(n);
    float bend = bends.x + bends.y + bends.z;
    float faces = Cut(nl, lerp(ShadeAt.x, ShadeAt.y, saturate(n.z)), bend), lit = min(faces, min(Sunlight(i.World.xyz, n, nl, bend >= .0001, false, faces > 0), OverHills(i.World.xyz))) * SunStrength;
    float3 color = lerp(i.Shade, lerp(i.Mid, i.Light, Cut(nl, .62, bend)), lit) * Ambient;
    float3 lamp, grey = float3(.299, .587, .114);
    color = UnderLamps(i.World.xyz, n, i.Painted.rgb, color, i.Cell.w, pools, beam, lamp);
    if (i.Cell.w > .5 && i.World.w < .5)
    {
        // the driven car can always be read: a dark color of its own, and a little moonlight on what the eye only grazes, which are its roof and its edges
        float3 way = normalize(Eye - i.World.xyz);
        float rim = Hard(1 - dot(n, way), .72) * step(-.1, n.z);
        float3 own = i.Painted.rgb * lerp(float3(.20, .25, .44), float3(.50, .36, .52), saturate((i.Painted.r - i.Painted.g) * 3)) * (n.z > .3 ? 1.12 : .92);
        color = lerp(color, own, saturate((dot(own, grey) * 1.12 - dot(color, grey)) / .03 + .5));      // not the larger of each channel: moonlight on red would be pink
        color = lerp(color, color * 1.18 + float3(.02, .02, .04), rim);
    }
    if (windows)
    {
        color = Aired(color, i.World.xyz);                 // before the windows, whose light gets through. The ground, which has none, gets its patches first
        float kind = i.Normal.w;
        if (kind > 0)
        {
            i.Painted.w = Whole(i.Painted.w);
            i.Cell.z = Whole(i.Cell.z);
            float3 unlit = color;
            // 240: a window. 236: one as wide as several rooms. 232: a wall of glass. 224: a shop's. 216: it shines in its own color. 208: tail lamps. 200: head lamps
            float2 room = kind > 238 ? 0 : float2(floor(i.Cell.x / 2.4 + 100), kind > 234 ? 0 : floor(i.Cell.y / 3.6));
            float a = Chance(float2(i.Painted.w + room.x * 7, i.Cell.z + room.y * 3)), b = Chance(float2(i.Cell.z + room.y, i.Painted.w * 3 + room.x + 5));
            float3 home = b < .55 ? float3(1, .84, .50) : b < .75 ? float3(1, .68, .34) : b < .9 ? float3(.80, .96, .88) : float3(1, .60, .66);
            float3 work = b < .5 ? float3(1, .93, .66) : b < .85 ? float3(.80, .97, .90) : float3(1, .80, .46);
            float on = step(a, Windows.w);
            if (kind > 246) on = 0;
            else if (kind > 242) { on = step(i.Cell.y, 3); home = float3(1, .84, .50); }
            if (kind > 230) color = lerp(max(color * .8, lamp * .4), kind > 238 ? home : work, on);
            else if (kind > 220) color = lerp(color, Inside(i, n), Windows.z * step(3, fmod(i.Cell.z, 10)));
            else if (kind > 212) color = lerp(color, min(i.Painted.rgb * 1.08 + .03, 1), Windows.z);
            else if (kind > 208.5) color = lerp(color, float3(.92, .86, .74), Windows.z);
            else if (kind > 204) color = lerp(color, float3(1, .16, .14), Windows.z);
            else color = lerp(color, float3(1, .97, .80), Windows.z);
            color = lerp(unlit, color, Through(distance(i.World.xyz, Eye), i.World.z));
        }
    }
    return color;
}

float4 NightShardPS(ShardOut i) : COLOR0
{
    float3 n, lamp, color = ShardColor(i, n);
    color = UnderLamps(i.World, n, i.Light.rgb, color, 0, true, true, lamp);
    return float4(Aired(lerp(color, i.Light.rgb, i.Light.a), i.World), 1);
}

float4 NightPSMade(NightOut i) : COLOR0 { return float4(NightColor(i, true, true, true), MarkRoom); }
struct NightFadeOut { NightOut Of; float4 At : TEXCOORD7; };
NightFadeOut NightFadeVS(SolidIn i)
{
    NightFadeOut o;
    float tree = IsTree(i.Paint) ? 1 : -1, share = i.Lean - (tree < 0 ? 0 : 4 * Burns(i.Lean));
    if (tree < 0) i.Lean = 0;
    o.Of = NightVSMade(i);
    o.At = float4(o.Of.Clip.xy, o.Of.Clip.w * tree, share);
    return o;
}
float4 NightFadePS(NightFadeOut i) : COLOR0
{
    Fades(i.At);
    return NightPSMade(i.Of);
}
// to measure what each part costs
float4 NoWindowsPS(NightOut i) : COLOR0 { return float4(Aired(NightColor(i, false, true, true), i.World.xyz), MarkRoom); }
float4 NoPoolsPS(NightOut i) : COLOR0 { return float4(NightColor(i, true, false, true), MarkRoom); }
float4 NoBeamPS(NightOut i) : COLOR0 { return float4(NightColor(i, true, true, false), MarkRoom); }
float4 MoonPS(NightOut i) : COLOR0 { return float4(Aired(NightColor(i, false, false, false), i.World.xyz), MarkRoom); }

// ---- how far the headlights get in each direction
// Without the color of the vertex, which it doesn't read: ShadowDusk's Vulkan profile leaves an unread input out of its list but keeps its place, and the next one is then missing (spike of issue 105)
float4 ColumnVS(float3 position : POSITION0, float4 info : TEXCOORD0, out float far : TEXCOORD0) : POSITION0
{
    far = info.z;
    return float4(position.xy, .5, 1);
}
float4 ColumnPS(PLACE float far : TEXCOORD0) : COLOR0 { return far; }

// ---- the picture of the lamp light on the ground: color times strength, and the height of the ground
struct PoolOut
{
    float4 Clip : POSITION0;
    float4 Color : TEXCOORD0;       // a: height
    float4 Info : TEXCOORD1;
};

PoolOut PoolVS(float3 position : POSITION0, float4 color : COLOR0, float4 info : TEXCOORD0)
{
    PoolOut o;
    float3 p = position + LightShift;
    o.Clip = float4((p.xy - LightView2.xy) * LightView2.z * 2, .5, 1);
    o.Color = float4(color.rgb, (p.z - LightView2.w) / 128);            // below 0 too: under a plane the ground is far below the height that the eye gives
    o.Info = info;
    return o;
}

float4 PoolPS(PoolOut i) : COLOR0
{
    float2 a = i.Info.xy;
    // 0: round. 1: the beam of a car, a.x from its nose, .75 with its left lamp out and 1.25 with its right one. 2: before a shop, a.x from its front
    float ahead = a.x * .5 + .5;
    float side = max(abs(a.y) * 4 - .5, 0) / (.27 * max(ahead * 15, .05)) + OneLamp(a.y * 4, max(ahead * 15, .05), (i.Info.z - 1) * 2);          // a drop, as our own light. It begins farther ahead than the car itself looks up its light (.9 m and a texel), or its front flickers
    float f = i.Info.z < .5 ? 1 - length(a) : i.Info.z < 1.5 ? min(1 - ahead / max(1 - side * side, .001), (ahead * 15 - 1.5) / .6) : min(1 - ahead, (1 - abs(a.y)) * 5);
    f = saturate(f * i.Info.w);
    return float4(i.Color.rgb * f, i.Color.a);
}

// ---- lamps, and the windows of faraway towns: discs that are never smaller than a pixel or so, so they neither flicker nor crawl
struct DotOut
{
    float4 Clip : POSITION0;
    float4 Color : TEXCOORD0;
    float4 At : TEXCOORD1;          // z: 1 with a halo. w: how much of the lamp there is beside its halo
};

DotOut DotVS(float3 position : POSITION0, float4 color : COLOR0, float4 info : TEXCOORD0)
{
    DotOut o;
    float3 p = position + LightShift - Eye;
    float dist = length(p), halo = step(1.5, info.w);
    float size = info.z * PixelsPerMeter / dist, least = (halo > .5 ? 1 : lerp(.9, 1.2, saturate(dist / 2500 - .4))) * LineScale;
    float shown = Windows.z;
    if (halo < .5)
    {
        // each window has its own number: the lower, the farther away it is still seen. FarWindows.Keep in Night.cs has the same numbers, and draws only those
        float keep = saturate(.55 * pow(1800 / dist, 2.1)) + .004;
        shown = saturate((dist - 350) / 500) * saturate((keep - info.w) * 12) * step(frac(info.w * 91.7), Windows.w * lerp(1.3, 2, saturate(dist / 2500 - .4)));
    }
    float turn = color.a * 255 / 250 * 6.2831853;                                 // the way that a lamp of a car shines, above 1: all around
    if (color.a < .99) shown *= saturate(dot(float2(cos(turn), sin(turn)), -p.xy / dist) * 4);
    else shown *= lerp(1, .55, saturate(dist / 3000 - .5));                       // far away lamps stand closely together
    shown *= saturate(.8 + .2 * size / least);
    // in the haze the lamp fades sooner than its halo, which gets wider
    float clear = Through(dist, p.z + Eye.z), core = halo > .5 ? sqrt(clear) : 1, wider = 1 + .5 * (1 - core);
    shown *= halo > .5 ? core : clear;
    float r = max(size, least) * (halo > .5 ? 3.2 * wider : 1);
    o.Clip = ToClip(p - p / dist * (dist < 3000 ? min(.5, dist * .1) : 25));          // far away the buildings are boxes around their real shape
    o.Clip.xy += info.xy * r / HalfViewport * o.Clip.w;
    if (shown < .02) o.Clip = float4(0, 0, -2, 1);
    o.Color = float4(color.rgb, shown);
    o.At = float4(info.xy, halo, core);
    return o;
}

float4 DotPS(DotOut i) : COLOR0
{
    float d = length(i.At.xy), soft = max(fwidth(d), .001);
    if (i.At.z < .5) return float4(i.Color.rgb, 1) * i.Color.a * saturate((1 - d) / soft);
    // the size of the lamp in its wider halo is worked out here: handed over by DotVS, an RTX card drew no lamp at all
    float core = saturate((.3125 / (1.5 - .5 * i.At.w) - d) / soft + .5) * i.At.w, ring = saturate((.6 - d) / soft + .5), wide = saturate((1 - d) / soft);
    return float4(lerp(i.Color.rgb * (ring * .16 + wide * .10), lerp(i.Color.rgb, 1, .55), core), core) * i.Color.a;
}

// ---- the sky, with the glow of towns below the horizon, in flat steps
float4 NightSkyPS(SkyOut i) : COLOR0
{
    float4 c = SkyPSMade(i);
    float3 ray = normalize(i.Ray);
    if (StarLight > .01)
    {
        // the moon: a ring of light, and its dark seas
        float3 right = normalize(float3(-SunDisc.y, SunDisc.x, 0));
        float2 m = float2(dot(ray, right), dot(ray, cross(SunDisc, right))) / sqrt(1 - SunSize * SunSize);
        float r = length(m), front = step(0, dot(ray, SunDisc));
        c.rgb += (Hard(-r, -1.75) * .05 + Hard(-r, -1.3) * .07) * float3(.7, .75, 1) * front * StarLight * step(1, r) * (1 - SkyVeil(ray.z));
        float seas = max(max(Hard(-length(m - float2(-.30, .28)), -.34), Hard(-length(m - float2(.22, .42)), -.20)), Hard(-length((m - float2(.28, -.22)) / float2(1.2, 1)), -.26));
        c.rgb = lerp(c.rgb, SkyHazed(SunColor * float3(.86, .84, .90), ray.z), seas * front);
    }
    if (StarDeep.z > .001)
    {
        // the band of stars: a glow that is widest and brightest in some stretches, with a dark lane in it
        float3 along = normalize(cross(StarBand, float3(0, 0, 1)));
        float across = dot(ray, StarBand), u = atan2(dot(ray, cross(along, StarBand)), dot(ray, along));
        float wide = .17 + .05 * sin(u * 5 + 1) + .03 * sin(u * 13), x = across / wide, glow = saturate(1 - x * x);
        float lane = saturate(1 - abs(across - .025 - .03 * sin(u * 9)) / (wide * .3));
        glow *= glow * (.8 + .2 * sin(u * 9 + across * 14)) * (1 - .55 * lane * lane);
        c.rgb += float3(.050, .045, .110) * glow * StarDeep.z * (1 - SkyVeil(ray.z)) * saturate(ray.z * 5 - .25);
    }
    float2 way = normalize(ray.xy);
    // a low band behind each town that thins out to both sides, in two flat steps
    float high = 0;
    for (int k = 0; k < 4; k++)
    {
        float off = acos(clamp(dot(way, CityGlow[k].xy), -1, 1)) / max(CityGlow[k].z, .01), thin = saturate(1 - off * off);
        high += CityGlow[k].w * thin * thin;
    }
    high = .115 * high / (1 + high * .5) - .035;             // seen from a height the land ends below 0
    float soft = max(fwidth(ray.z), .0002);
    c.rgb = lerp(c.rgb, float3(.42, .25, .55), saturate((high - ray.z) / soft) * .32 * GlowLight);
    c.rgb = lerp(c.rgb, float3(.66, .36, .54), saturate((high * .5 - .018 - ray.z) / soft) * .30 * GlowLight);
    return c;
}

// At.z: over .5 a bright one with a glint, whose square is three times as large as its disc
float4 StarPS(DotOut i) : COLOR0
{
    float d = length(i.At.xy);
    float2 a = abs(i.At.xy);
    float glint = max(saturate((.34 - d) * 6), saturate(1 - d) * saturate(1 - min(a.x, a.y) * 10) * .7);
    return float4(i.Color.rgb, 0) * i.Color.a * (i.At.z > .5 ? glint : saturate((1 - d) * 2));
}

// position: the way to it. color.a: where it is in its twinkling. info.w: 0 a star of every night, 1 one of the deep night, 2 one of those with a glint
DotOut StarVS(float3 position : POSITION0, float4 color : COLOR0, float4 info : TEXCOORD0)
{
    DotOut o;
    o.Clip = ToClip(position * 7000);
    o.Clip.xy += info.xy * info.z * LineScale / HalfViewport * o.Clip.w;
    o.Clip.z = o.Clip.w * .9999995;      // just before the sky, which they are drawn on: at .99999 they shone through clouds and mountains over 10 km away
    float twinkle = 1 - StarDeep.y * (.5 + .5 * sin(Time * (.7 + color.a * .9) + color.a * 40));
    o.Color = float4(color.rgb, StarLight * StarDeep.w * (info.w > .5 ? StarDeep.x : 1) * twinkle * (1 - SkyVeil(position.z)));
    if (o.Color.a < .004) o.Clip = float4(0, 0, -2, 1);
    o.At = float4(info.xy, info.w - 1, 1);
    return o;
}

technique NightFade { pass P { VertexShader = compile vs_3_0 NightFadeVS(); PixelShader = compile ps_3_0 NightFadePS(); } }
technique Night { pass P { VertexShader = compile vs_3_0 NightVS(); PixelShader = compile ps_3_0 NightPS(); } }
technique NightShards { pass P { VertexShader = compile vs_3_0 ShardVS(); PixelShader = compile ps_3_0 NightShardPS(); } }
technique NightNoWindows { pass P { VertexShader = compile vs_3_0 NightVS(); PixelShader = compile ps_3_0 NoWindowsPS(); } }
technique NightNoPools { pass P { VertexShader = compile vs_3_0 NightVS(); PixelShader = compile ps_3_0 NoPoolsPS(); } }
technique NightNoBeam { pass P { VertexShader = compile vs_3_0 NightVS(); PixelShader = compile ps_3_0 NoBeamPS(); } }
technique NightMoon { pass P { VertexShader = compile vs_3_0 NightVS(); PixelShader = compile ps_3_0 MoonPS(); } }
technique Column { pass P { VertexShader = compile vs_3_0 ColumnVS(); PixelShader = compile ps_3_0 ColumnPS(); } }
technique Pool { pass P { VertexShader = compile vs_3_0 PoolVS(); PixelShader = compile ps_3_0 PoolPS(); } }
technique Dots { pass P { VertexShader = compile vs_3_0 DotVS(); PixelShader = compile ps_3_0 DotPS(); } }

// The lights of a town far away: one copy of a square for each, see FarPoint in Night.cs. color.a names one of FarWindows.Sizes, and a light of a town shines all around
DotOut FarDotVS(float3 corner : POSITION0, float3 at : TEXCOORD1, float4 color : COLOR0, float number : TEXCOORD2)
{
    float which = color.a * 255;
    float size = which < .5 ? .5 : which < 1.5 ? .62 : which < 2.5 ? 1.1 : which < 3.5 ? 1.5 : 3;
    return DotVS(at, float4(color.rgb, 1), float4(corner.xy, size, number));
}

technique FarDots { pass P { VertexShader = compile vs_3_0 FarDotVS(); PixelShader = compile ps_3_0 DotPS(); } }
technique NightSky { pass P { VertexShader = compile vs_3_0 SkyVS(); PixelShader = compile ps_3_0 NightSkyPS(); } }
technique Stars { pass P { VertexShader = compile vs_3_0 StarVS(); PixelShader = compile ps_3_0 StarPS(); } }

// ------------------------------------------------------------ the ground of the land, see GroundPaint.cs
float4 GroundAt[4];                 // for each use of the texture: cosine and sine of its turn / its size, and where the renderer's point is in it
texture GroundMap;
sampler2D GroundSampler = sampler_state
{
    Texture = <GroundMap>; MinFilter = Anisotropic; MagFilter = Linear; MipFilter = Linear; MaxAnisotropy = 8; AddressU = Wrap; AddressV = Wrap;
};

// Water: the same for each use there, and it moves. Each shape is so many times longer than wide
float4 WaterAt[3];
static const float3 WaterSlim = float3(1.9, 1.4, 1.6);

// What kind of ground it is, and for sand and water the meters to the shore / 64, below 0 on the water. For what has no kind: 1 in a tunnel, else 0. flow: where a point of water is in a river, see GroundPaint.Flowing
float2 GroundKind(inout SolidIn i, out float3 flow)
{
    float2 what = float2(floor(i.Mid.a * 255 - 100 + .5), i.Normal.w);
    if (what.x > 0 && what.x < 50) i.Mid.a = 1; else what = float2(0, step(abs(what.x - 100), .5));
    flow = i.Normal.xyz;
    if (what.x > 4.5) i.Normal.w = 0;
    if (what.x > 5.5) i.Normal.xyz = float3(0, 0, 1);
    return what;
}

SolidOut GroundVS(SolidIn i)
{
    float3 flow;
    float2 what = GroundKind(i, flow);
    SolidOut o = SolidVSMade(i);
    if (what.x > 5.5) o.Normal = flow;
    o.Mirror = what;
    return o;
}

NightOut NightGroundVS(SolidIn i)
{
    float3 flow;
    float2 what = GroundKind(i, flow);
    NightOut o = NightVSMade(i);
    if (what.x > 5.5) o.Normal.xyz = flow;
    o.Cell.xy = what;
    return o;
}

float4 GroundPattern(float2 p, int use)
{
    float4 a = GroundAt[use];
    return tex2D(GroundSampler, float2(p.x * a.x + p.y * a.y, p.y * a.x - p.x * a.y) + a.zw);
}

float2 OnWater(float2 p, float4 a, float slim) { return float2(p.x * a.x + p.y * a.y, (p.y * a.x - p.x * a.y) * slim) + a.zw; }

// Water: bands that drift and change, two pale steps where it is shallow, foam along the sea that comes and goes, and some flat glints. A river has long bands that move down it.
// Small shapes are gone before they are too small to hold still.
float3 Rippled(float3 at, float2 what, float3 flow, float3 c, float3 shade, float night)
{
    float away = length(at - Eye), close = saturate(2 - away / 130), shore = what.y * -64, river = flow.z, sea = step(6.5, what.x) * (1 - river);
    float4 wide = tex2D(GroundSampler, OnWater(at.xy, WaterAt[0], WaterSlim.x)), vast = tex2D(GroundSampler, OnWater(at.xy, WaterAt[1], WaterSlim.y));
    float4 small = .5, down = .5;
    if (close > 0) small = lerp(.5, tex2D(GroundSampler, OnWater(at.xy, WaterAt[2], WaterSlim.z)), close);
    if (river > 0) down = tex2D(GroundSampler, float2(flow.x * 2 - Tides.x, flow.y * 64 / 96));         // 48 m long and 6 m wide
    float band = lerp(wide.r * .72 + vast.g * .28, down.r * .85 + small.g * .15, river);
    float3 deep = lerp(float3(.84, .91, .965), float3(.80, .86, .92), night), pale = lerp(float3(1.30, 1.16, 1.04), float3(1.22, 1.20, 1.14), night);
    // wide places are calm, and others have many bands
    float calm = (vast.b - .5) * .22, light = Hard(-band + calm, -.425);
    float3 by = lerp(1, deep, Hard(band + calm, .575)) * lerp(1, pale, light);
    // the border of a shallow is wavy, and moves with the bands
    float wave = (small.g - .5) * 5 + (lerp(wide.b, down.b, river) - .5) * lerp(5, 11, sea);
    float2 steps = lerp(float2(4.2, 1.5), float2(17, 7), sea);
    float step1 = Hard(wave - shore, -steps.x);
    float step2 = Hard(wave * .6 - shore, -steps.y);
    by = lerp(by, lerp(float3(1.52, 1.26, 1.05), float3(1.34, 1.30, 1.20), night), step1) * lerp(1, float3(1.24, 1.11, 1.02), step2);
    // glints open and close as the two layers pass each other, only in some places
    float glint = Hard(lerp(small.a, down.a, river) * close, .66) * Hard(vast.b + (wide.g - .5) * .5, .58) * close;
    by = lerp(by, by * float3(1.38, 1.22, 1.08), glint);
    // Under an orange sun ground and water would look alike: then it has the blue and violet that it has in the shade, and only what is pale on it has the color of the sun
    float evening = saturate((TintLight.x - TintLight.z) * 1.6);
    float3 cool = lerp(shade, c, .22);
    float warm = max(max(light * .16, step1 * .34 + step2 * .3), glint * .8);
    c = saturate(lerp(c, lerp(cool, c, warm), evening) * by);
    // Foam: the line at the edge of the sea runs up and back, another one farther out breaks up and closes. On a lake or a river only bits of a thin one
    float slow = vast.r * 20, line1 = lerp(.3, 1.2 + .8 * sin(Tides.y + slow), sea), line2 = 5.4 + 1.5 * sin(Tides.z + slow * .8) + (small.b - .5) * 3;
    float white = Hard(lerp((down.b - .55) * .6, .42 + .5 * (small.r - .5), sea) - abs(shore - line1), 0);
    white = max(white, Hard(2.2 * (small.r - .5) + .5 * sin(Tides.w + slow) - abs(shore - line2), 0) * sea);
    // white, but in the dark as blue as all else there
    float bright = dot(c, float3(.299, .587, .114));
    float3 foam = lerp(saturate(bright * float3(1.55, 1.62, 1.66) + .06 * (1 - night)), c * float3(1.7, 1.65, 1.45), night * saturate(1.8 - bright * 7));
    return lerp(c, foam, white * saturate(2.4 - away / 80));
}

// The color as it was is the main tone. Round, irregular patches of two sizes lie in it, as many lighter ones as darker ones. Far away the texture is even, and they are gone before they are too small to hold still.
// at: from the renderer's point. night: 1 where the colors are dark and bluish, and a change of hue alone wouldn't show
float3 Patched(float3 at, float2 what, float3 c, float night)
{
    float2 p = at.xy;
    float close = saturate(2 - length(at - Eye) / 130);         // farther away there are only large ones
    float4 wide = GroundPattern(p, 0), less = lerp(.5, GroundPattern(p, 1), close);
    float large = wide.r * .8 + less.g * .2, small = lerp(.5, GroundPattern(p, 2).b, close);
    float3 pale = float3(1.18, 1.08, .94), deep = float3(.91, .96, .95);
    if (what.x > 1.5) { pale = float3(1.09, 1.025, .985); deep = float3(.90, .97, .945); }         // rice
    if (what.x > 2.5) { pale = float3(1.015, 1.035, 1.15); deep = float3(.975, .935, .86); }       // wheat and stubble
    if (what.x > 3.5) { pale = float3(1.05, 1.03, .985); deep = float3(.945, .98, .98); }          // the strip beside a road is yellow already
    if (what.x > 4.5) { pale = float3(1.008, 1.022, 1.06); deep = float3(.985, .965, .92); }       // sand
    // under a lamp or in the headlights they are quieter: there the road counts
    float bright = saturate(dot(c, float3(.299, .587, .114)) * 4 - 1.4);
    pale = lerp(pale, lerp(float3(1.17, 1.13, 1.0), 1.05, bright), night);
    deep = lerp(deep, lerp(float3(.84, .885, .90), .95, bright), night);
    float3 by = lerp(1, pale, Hard(large, .565)) * lerp(1, deep, Hard(-large, -.405));
    by *= lerp(1, lerp(1, pale, .75), Hard(small + (large - .5) * .5, .63)) * lerp(1, lerp(1, deep, .9), Hard(-small + (.5 - large) * .5, -.35));
    if (what.x > 4.5)
    {
        // marks of the wind in some places, and two damp steps along the water, with a wavy border
        float marks = GroundPattern(p, 3).a * close, wave = (less.r - .5) * 7, shore = what.y * 64;
        by *= lerp(1, float3(.98, .962, .935), Hard(marks, .5) * Hard(wide.b, .62));
        by *= lerp(1, float3(.94, .90, .85), Hard(-shore + wave, -6.5)) * lerp(1, float3(.87, .85, .85), Hard(-shore + wave * .55, -2.8));
    }
    return lerp(c, saturate(c * by), step(.5, what.x));
}

// ---- the hail that lies on the ground, small grains between those of Hail.cs and on to far away
float4 HailLies;                    // xy: where the renderer's point is among the cells, z: meters of a cell, in which one grain lies, w: how much lies there, 0 to 1
float3 HailWhite;                   // x: how many times as large as they are the grains get drawn / 100, y: the share of the ground that all hide from above, z: the most that they hide

// One grain in each cell of that many meters, round in the picture. at: in the smallest cells, and right, down: how it changes from pixel to pixel
float Grains(float2 at, float2 right, float2 down, float times, float pixel)
{
    float2 p = at / times, cell = floor(p - .5);
    float turns = right.x * down.y - right.y * down.x, white = 0, least = pixel * max(Super, 1) * 1.3;
    turns = times * (turns < 0 ? -1 : 1) / max(abs(turns), 1e-9);
    for (int k = 0; k < 4; k++)                     // those of the four closest cells
    {
        float2 of = cell + float2(k % 2, k / 2), key = of - floor(of * times / 1024) * (1024 / times);
        float drawn1 = Draw(key + times), a = drawn1 / 1024, b = Rest(drawn1 * 630 + 1) / 1024, c = Rest(drawn1 * 233 + 5) / 1024;
        float2 v = of + float2(a, b) - p;
        float wide = (.5 + .6 * c * c) * HailWhite.x * sqrt(times), drawn = max(wide, least);
        float away = length(float2(v.x * down.y - v.y * down.x, v.y * right.x - v.x * right.y) * turns);
        white = max(white, saturate(drawn * .5 / pixel - away + .5) * max(wide / drawn, .5) * step(Rest(drawn1 * 787 + 77) / 1024, HailLies.w));
    }
    return white;
}

// The bridges and freeways above the ground, see HailDecks.cs: 1 and the height of the underside, or 0 and 0
float4 DecksAt;                     // xy: where the renderer's point is in the map, zw: the middle of the map, from that point
texture DeckMap;
sampler2D DeckSampler = sampler_state
{
    Texture = <DeckMap>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Wrap; AddressV = Wrap;
};

// How much a deck covers a place. The road on the deck is higher than its underside
float Covered(float3 at)
{
    float2 d = tex2D(DeckSampler, at.xy / 256 + DecksAt.xy).rg, away = abs(at.xy - DecksAt.zw);
    return d.x * step(at.z * d.x, d.y - .5 * d.x) * step(max(away.x, away.y), 127);
}

// How white a place is. Grains are round, so the flatter the eye looks along the ground, the more of it they hide: it gets whiter all the way from the car to far away.
float Hailed(float3 at, float3 n, bool dry)
{
    float3 to = at - Eye;
    float far = length(to), pixel = far / PixelsPerMeter, flat = max(-dot(to, n) / far, .003);
    float share = smoothstep(.55, .8, n.z) * dry * (1 - Covered(at));
    float2 p = at.xy / HailLies.z + HailLies.xy, right = ddx(p), down = ddy(p);
    // each step has cells twice as wide, so that none gets smaller than a few pixels, and one step turns into the next
    float step1 = max(log2(5.2 * pixel / flat / HailLies.z), 0), times = Whole(exp2(min(floor(step1), 9)));
    float grains = lerp(Grains(p, right, down, times, pixel), Grains(p, right, down, times * 2, pixel), frac(step1));
    // what is too small to be seen by itself, a little more in some places than in others
    float even = HailWhite.z * (1 - exp(-HailLies.w * HailWhite.y * (.7 + .6 * GroundPattern(at.xy, 1).b) / flat));
    // a grain is drawn at least a pixel wide, which is meters of land far away: a mountain side was full of dots. From there on only what is even stays
    return share * lerp(even, 1, grains * (1 - smoothstep(300, 1500, far)));
}

static const float3 HailLight = float3(1, 1, 1), HailMid = float3(.94, .965, 1), HailShade = float3(.80, .87, .97);
// the grains are as bright under a cloud as in the sun
float3 HailInShade() { return lerp(Tint(HailShade, TintShade), Tint(HailLight, TintLight), .85); }

// hail: as white as that, and the light and the shade that lie on it stay
float4 OnGround(SolidOut i, bool hail)
{
    float3 flow = i.Normal;
    bool wet = i.Mirror.x > 5.5;
    if (wet) i.Normal = float3(0, 0, 1);
    float white = 0;
    if (hail)
    {
        white = Hailed(i.World.xyz, normalize(i.Normal), !wet && (i.Mirror.x > .5 || i.Mirror.y < .5));
        i.Light.rgb = lerp(i.Light.rgb, Tint(HailLight, TintLight), white);
        i.Mid = lerp(i.Mid, Tint(HailMid, TintMid), white);
        i.Shade = lerp(i.Shade, HailInShade(), white);
    }
    float3 c = Shaded(i);
    // not a ?: which would work out both
    if (wet) c = Rippled(i.World.xyz, i.Mirror, flow, c, i.Shade, 0);
    else if (hail) c = lerp(Patched(i.World.xyz, i.Mirror, c, 0), c, white);
    else c = Patched(i.World.xyz, i.Mirror, c, 0);
    return float4(Aired(c, i.World.xyz), MarkRoom);
}

float4 OnNightGround(NightOut i, bool hail)
{
    float3 flow = i.Normal.xyz;
    bool wet = i.Cell.x > 5.5;
    if (wet) i.Normal.xyz = float3(0, 0, 1);
    float white = 0;
    if (hail)
    {
        white = Hailed(i.World.xyz, normalize(i.Normal.xyz), !wet && (i.Cell.x > .5 || i.Cell.y < .5));
        i.Light = lerp(i.Light, Tint(HailLight, TintLight), white);
        i.Mid = lerp(i.Mid, Tint(HailMid, TintMid), white);
        i.Shade = lerp(i.Shade, HailInShade(), white);
        i.Painted.rgb = lerp(i.Painted.rgb, HailLight, white);
    }
    float3 c = NightColor(i, false, true, true);
    if (wet) c = Rippled(i.World.xyz, i.Cell.xy, flow, c, i.Shade, 1);
    else if (hail) c = lerp(Patched(i.World.xyz, i.Cell.xy, c, 1), c, white);
    else c = Patched(i.World.xyz, i.Cell.xy, c, 1);
    return float4(Aired(c, i.World.xyz), MarkRoom);
}

float4 GroundPS(SolidOut i) : COLOR0 { return OnGround(i, false); }
float4 HailGroundPS(SolidOut i) : COLOR0 { return OnGround(i, true); }
float4 NightGroundPS(NightOut i) : COLOR0 { return OnNightGround(i, false); }
float4 NightHailGroundPS(NightOut i) : COLOR0 { return OnNightGround(i, true); }

// ------------------------------------------------------------ faraway towns: a box for each building, see FarTowns.cs
float4 TownAt;                      // from the renderer's point to that of the town, and w: meters from the eye where the models of its buildings end, or 0 when they aren't there
float TownSmall;                    // for each meter of a model's radius, the meters from the eye where it is too small to be drawn, see Culling
float TownSoft;                     // over this share of the way to there a model turns into its box, see Batch.Boxed
float4 TownColor;                   // that they turn to with the distance, and w: how far

struct BoxIn
{
    float3 Corner : POSITION0;      // -1 to 1 to the sides, 0 to 1 up
    float3 Normal : NORMAL0;
    float4 Model : TEXCOORD1;       // the middle of the model that it stands for, and its radius
    float4 Foot : TEXCOORD2;        // w: heading
    float3 Size : TEXCOORD3;
    float4 WallLight : COLOR0;
    float4 WallMid : COLOR1;        // a: the share of glass
    float4 WallShade : COLOR2;
    float4 RoofLight : COLOR3;
    float4 RoofMid : COLOR4;
    float4 RoofShade : COLOR5;
};

float Far(BoxIn i) { return distance(i.Model.xyz + TownAt.xyz, Eye); }

// How much of a building is the box: 0 where only the model is drawn, and 1 where the culling leaves that out
float Share(BoxIn i)
{
    float end = min(TownAt.w, i.Model.w * TownSmall);
    return end > 0 ? (Far(i) / end - 1) / TownSoft + 1 : 1;
}

SolidIn Boxed(BoxIn i)
{
    SolidIn o;
    bool roof = i.Normal.z > .5;
    float one = TownColor.w * saturate(Far(i) / 2500 - 1);                  // nothing yet where a model turns into a box
    o.Position = i.Corner * i.Size;
    o.Normal = float4(i.Normal, 0);
    o.Light = float4(lerp(roof ? i.RoofLight.rgb : i.WallLight.rgb, TownColor.rgb, one), 1);
    o.Mid = float4(lerp(roof ? i.RoofMid.rgb : i.WallMid.rgb, TownColor.rgb, one), roof ? 0 : i.WallMid.a);
    o.Shade = float4(lerp(roof ? i.RoofShade.rgb : i.WallShade.rgb, TownColor.rgb, one), 1);
    o.Place = float4(i.Foot.xyz + TownAt.xyz, i.Foot.w);
    o.Paint = 0;
    o.Lean = 0;
    return o;
}

// A box that isn't there yet shrinks to a point. Its w stays: with a 1 there, NVIDIA's driver took it to be 1 for all boxes, and divided everything they hand on by the distance
FadeOut BoxVS(BoxIn i)
{
    FadeOut o;
    o.Of = SolidVSMade(Boxed(i));
    o.At = float4(o.Of.Clip.xy, -o.Of.Clip.w, Share(i));
    if (o.At.w <= 0) o.Of.Clip.xyz = 0;
    return o;
}

NightFadeOut NightBoxVS(BoxIn i)
{
    NightFadeOut o;
    o.Of = NightVSMade(Boxed(i));
    o.At = float4(o.Of.Clip.xy, -o.Of.Clip.w, Share(i));
    if (o.At.w <= 0) o.Of.Clip.xyz = 0;
    return o;
}

technique Boxes { pass P { VertexShader = compile vs_3_0 BoxVS(); PixelShader = compile ps_3_0 FadePS(); } }
// Lit windows, as many as the walls have glass: the color, and w: 1 where one is
float4 LitWindow(NightOut i, float size)
{
    i.Cell.z = Whole(i.Cell.z);
    float2 room = floor(i.Cell.xy / (float2(2.4, 3.6) * size) + 100);
    float a = Chance(float2(room.x * 7, i.Cell.z + room.y * 3)), b = Chance(float2(i.Cell.z + room.y, room.x + 5));
    return float4(b < .5 ? float3(1, .93, .66) : b < .85 ? float3(.80, .97, .90) : float3(1, .80, .46), step(a, i.Painted.w / 255 * Windows.w));
}

// They grow with the distance, so that none is much smaller than a pixel: those of one size turn into those of twice that. The points of FarWindows are before them
float4 NightBoxPS(NightFadeOut i) : COLOR0
{
    Fades(i.At);
    float4 c = NightPSMade(i.Of);
    float far = distance(i.Of.World.xyz, Eye), size = max(log2(far / 1500), 0), one = exp2(floor(size)), bright = .75 * Through(far, i.Of.World.z);
    float4 a = LitWindow(i.Of, one), b = LitWindow(i.Of, one * 2);
    return float4(lerp(lerp(c.rgb, a.rgb, bright * a.w), lerp(c.rgb, b.rgb, bright * b.w), frac(size)), c.a);
}

technique NightBoxes { pass P { VertexShader = compile vs_3_0 NightBoxVS(); PixelShader = compile ps_3_0 NightBoxPS(); } }
technique Ground { pass P { VertexShader = compile vs_3_0 GroundVS(); PixelShader = compile ps_3_0 GroundPS(); } }
technique NightGround { pass P { VertexShader = compile vs_3_0 NightGroundVS(); PixelShader = compile ps_3_0 NightGroundPS(); } }
technique HailGround { pass P { VertexShader = compile vs_3_0 GroundVS(); PixelShader = compile ps_3_0 HailGroundPS(); } }
technique NightHailGround { pass P { VertexShader = compile vs_3_0 NightGroundVS(); PixelShader = compile ps_3_0 NightHailGroundPS(); } }

// ------------------------------------------------------------ lightning, see Bolts.cs
float4 FlashAt;                     // where a flash is brightest, w: 1 / meters that it lights up the clouds around it
float4 FlashLight;                  // its color, w: how bright it is now, 0 to 1. 0: there is none

// c: a color of a cloud at a place of the world. Two flat steps around the flash, with waves in their edges. For everything that clouds are drawn with
float3 Flashed(float3 c, float3 world)
{
    float3 d = (world - FlashAt.xyz) * FlashAt.w;
    float far = length(d * float3(1, 1, 1.3)) + .10 * sin(d.x * 9 + d.z * 7) * sin(d.y * 8 - d.z * 5), w = max(fwidth(far), .0005);
    float2 on = saturate((float2(1, .5) * (.5 + .5 * FlashLight.w) - far) / w + .5);
    return lerp(c, lerp(FlashLight.rgb, 1, on.y), (on.x * .5 + on.y * .5) * saturate(FlashLight.w * 1.4));
}

struct BoltOut
{
    float4 Clip : POSITION0;
    float4 Color : TEXCOORD0;
};

// position: from the eye
BoltOut BoltVS(float3 position : POSITION0, float4 color : COLOR0)
{
    BoltOut o;
    o.Clip = ToClip(position);
    o.Color = color;
    return o;
}

float4 BoltPS(BoltOut i) : COLOR0
{
    return float4(i.Color.rgb, MarkRoom);
}

technique Bolt { pass P { VertexShader = compile vs_3_0 BoltVS(); PixelShader = compile ps_3_0 BoltPS(); } }

// ------------------------------------------------------------ clouds, see Clouds.cs
float3 CloudLight, CloudMid, CloudDark, CloudRim;
float2 CloudSteps;                  // how much a side must face the sun to be light, and not to be dark
float CloudEven;                    // how much their light comes from everywhere: 1 under a closed sky, where no side faces the sun
float4 CloudMist;                   // the color of the mist inside, w: how much of the picture it is
float4 CloudAir;                    // meters where the haze on them begins, 1 / meters until it is thick, the most of it, and meters from the eye where they end

float4 CoverFrom;                   // xy: where the eye is in the field, z: how high over it the layer is, both for the size of the field, w: how closed it is, 1.1 times that

struct CloudOut
{
    float4 Clip : POSITION0;
    float3 P : TEXCOORD0;           // from the eye
    float4 N : TEXCOORD1;           // w: height in the cloud, 0 to 1
    float Left : TEXCOORD2;         // how much of it is left, while the eye is about to enter it
};

// size: half its length, half its width, and its height for a model that is 1 high, w: see Left
CloudOut CloudVSMade(float3 position : POSITION0, float4 normal : NORMAL0, float4 place : TEXCOORD1, float4 size : TEXCOORD2)
{
    CloudOut o;
    float s, c;
    sincos(place.w, s, c);
    float3 p = position * size.xyz, n = normalize(normal.xyz / size.xyz);
    o.P = float3(p.x * c - p.y * s, p.x * s + p.y * c, p.z) + (place.xyz - Eye);
    o.N = float4(n.x * c - n.y * s, n.x * s + n.y * c, n.z, normal.w);
    o.Clip = ToClip(o.P);
    o.Left = size.w;
    return o;
}

float4 CloudWet;                    // the haze of the rain on them, as Air is on the land. z is 0 without rain. w: the share of it that is left high overhead

// How much haze lies over a cloud. In rain as much as over a hill at the same distance, and a share of that high overhead, so that their shapes stay
float CloudHaze(float d, float up)
{
    float wet = (1 - exp(min(CloudWet.x - d, 0) * CloudWet.y)) * CloudWet.z * lerp(1, CloudWet.w, smoothstep(.04, .22, up));
    return max((1 - exp(min(CloudAir.x - d, 0) * CloudAir.y)) * CloudAir.z, wet);
}

// Far away they turn into the haze, and at their end into the sky behind them
float3 CloudFar(float3 c, float3 p)
{
    float d = length(p);
    c = lerp(c, AirColor, CloudHaze(d, p.z / d));
    return lerp(c, lerp(SkyHazed(SkyBands(p / d), p.z / d), AirColor, saturate(CoverFrom.w / 1.1)), smoothstep(CloudAir.w * .62, CloudAir.w * .96, d));
}

float4 CloudPSMade(CloudOut i) : COLOR0
{
    float3 n = normalize(i.N.xyz);
    // its foot is dark, and its top a little lighter than the sun alone would make it
    float tone = lerp(dot(n, Sun), n.z * .6, CloudEven) + (i.N.w - .45) * .55 - saturate(-n.z) * .5, w = max(fwidth(tone), .0005);
    float3 c = lerp(CloudDark, lerp(CloudMid, CloudLight, saturate((tone - CloudSteps.x) / w + .5)), saturate((tone - CloudSteps.y) / w + .5));
    return float4(CloudFar(Flashed(c, i.P + Eye), i.P), MarkRoom);
}

// The line around it: the same model a little larger, seen from inside. It fades with the distance
CloudOut CloudLineVS(float3 position : POSITION0, float4 normal : NORMAL0, float4 place : TEXCOORD1, float4 size : TEXCOORD2)
{
    CloudOut o = CloudVSMade(position, normal, place, size);
    o.P += normalize(o.N.xyz) * min(1.5 * LineScale * length(o.P) / PixelsPerMeter, size.x * .02);
    o.Clip = ToClip(o.P);
    return o;
}

float4 CloudLinePSMade(CloudOut i) : COLOR0
{
    return float4(CloudFar(lerp(CloudRim, CloudDark, smoothstep(2500, 7000, length(i.P))), i.P), MarkRoom);
}

// ---- the map of their shade: a disc for each ball of a cloud
float4 CloudBeam;                   // xy: the way that the shade gets longer, z: how much
float2 CloudShift;                  // 1 to the side for what comes in there

struct CloudShadeOut { float4 Clip : POSITION0; float2 At : TEXCOORD0; float High : TEXCOORD1; };

// ball: from the middle of its cloud, and its radius. of: where the cloud is in the field, over the foot of all, and how much of its size it has
CloudShadeOut CloudShadeVS(float3 corner : POSITION0, float4 ball : TEXCOORD1, float4 of : TEXCOORD2)
{
    CloudShadeOut o;
    float grown = of.w, over = 90 - of.z;                                             // from its foot up to the height of the map, see Clouds.Middle
    ball *= grown;
    float2 along = CloudBeam.xy;
    float2 p = of.xy + ball.xy + CloudWay.xy * (over - ball.z) + (along * corner.x * CloudBeam.z + float2(-along.y, along.x) * corner.y) * ball.w * 1.43;
    // the cloud as a whole is brought into the field, so that its balls stay together
    float2 whole = (of.xy + CloudWay.xy * over) * CloudFrom.z;
    p = p * CloudFrom.z - floor(whole) + CloudShift * (1 - 2 * step(.5, frac(whole)));
    o.Clip = grown > 0 ? float4(p.x * 2 - 1, 1 - p.y * 2, .5, 1) : float4(0, 0, -2, 1);
    o.At = corner.xy * 1.43;
    o.High = CloudFrom.w - over + ball.z;
    return o;
}

float4 CloudShadePS(CloudShadeOut i) : COLOR0
{
    float inside = 1.3 - length(i.At);                  // .3 at the outline
    clip(inside);
    return float4(inside, i.High / 2550, 0, 1);
}

float4 CloudNearPS(CloudOut i) : COLOR0 { return float4(CloudPSMade(i).rgb, i.Left); }
float4 CloudLineNearPS(CloudOut i) : COLOR0 { return float4(CloudLinePSMade(i).rgb, i.Left); }

float4 MistPS(SkyOut i) : COLOR0
{
    return CloudMist;
}

// ------------------------------------------------------------ water from the tires, see WaterBuffers.cs: tracks on the road, and sheets with drops beside the tires
float4 WaterColor;

struct WaterOut
{
    float4 Clip : POSITION0;
    float4 Look : TEXCOORD0;
    float4 Color : TEXCOORD1;
};

WaterOut WaterVS(float4 at : POSITION0, float4 look : TEXCOORD0)
{
    WaterOut o;
    float3 p = at.xyz - Eye;
    float far = length(p), splash = step(.5, abs(look.z)), drop = step(look.z, -.5);
    float3 right = normalize(float3(p.y, -p.x, 0) + float3(1e-5, 0, 0));
    p += (right * look.x + normalize(cross(right, p)) * look.y) * look.w * drop;
    p.z += .015 * (1 - splash);
    o.Clip = ToClip(p);
    o.Clip.z -= Near * .15 * .06 * (1 - splash);          // as MarkVS
    o.Look = look;
    // a splash right before the eye would hide the road, and a track gets lost in the haze over it
    o.Color = float4(lerp(WaterColor.rgb, AirColor, Thick(far, at.z)), at.w * lerp(1 - Thick(far, at.z), saturate((far - 1.5) / 2.5), splash));
    return o;
}

// the blend state writes only alpha, and keeps the lowest
float4 WaterTrackPS(WaterOut i) : COLOR0
{
    return float4(0, 0, 0, 1 - i.Color.a);
}

float4 WaterOverPS() : COLOR0
{
    return float4(WaterColor.rgb, 1);
}

// a sheet: clear, with a bright rim, all flat. It ends where its water has no life left, at its edges sooner, so that what comes apart is round. Drops are round and as bright as the rim
float4 SplashPS(WaterOut i) : COLOR0
{
    float up = i.Look.y, across = 2 * up - 1;
    float left = (i.Look.x - .25 * across * across * across * across - .1 * (1 - abs(sin(3.14159 * (2.5 * up + 2 * i.Look.z))))) * 1.6;           // to the end, in the measure of up
    float inside = min(1 - i.Look.w - up, left - .6 * i.Look.w * up);
    float bright = saturate(.5 - inside / max(fwidth(inside), .001));
    float sheet = lerp(.22 * saturate(.25 + left * 2), .9, bright) * saturate(left / max(fwidth(left), .001) + .5);
    float r = length(i.Look.xy), drop = saturate((1 - r) / max(fwidth(r), .001) + .5);
    float a = (i.Look.z < 0 ? drop : sheet) * i.Color.a;
    return float4(i.Color.rgb * a, a);
}

// Spike of issue 105: ShadowDusk's Vulkan profile doesn't find a shader of a technique that another function calls, so each of these is a function with the shader as its caller
float4 CloudPS(CloudOut i) : COLOR0 { return CloudPSMade(i); }
float4 CloudLinePS(CloudOut i) : COLOR0 { return CloudLinePSMade(i); }
CloudOut CloudVS(float3 position : POSITION0, float4 normal : NORMAL0, float4 place : TEXCOORD1, float4 size : TEXCOORD2) { return CloudVSMade(position, normal, place, size); }
float4 NightPS(NightOut i) : COLOR0 { return NightPSMade(i); }
NightOut NightVS(SolidIn i) { return NightVSMade(i); }
float4 SkyPS(SkyOut i) : COLOR0 { return SkyPSMade(i); }
SolidOut SolidVS(SolidIn i) { return SolidVSMade(i); }

technique WaterTrack { pass P { VertexShader = compile vs_3_0 WaterVS(); PixelShader = compile ps_3_0 WaterTrackPS(); } }
technique WaterOver { pass P { VertexShader = compile vs_3_0 DarkenVS(); PixelShader = compile ps_3_0 WaterOverPS(); } }
technique Splash { pass P { VertexShader = compile vs_3_0 WaterVS(); PixelShader = compile ps_3_0 SplashPS(); } }

// ------------------------------------------------------------ rain, see RainBuffers.cs: a slim quad for each drop, thin at its upper end
float4 RainColor;

// The headlights shine on it, as on the road in NightColor. By day they are lost in its own color. bright: above 1 it is brighter at night
float3 RainLit(float3 p, float bright)
{
    float3 d = p + Eye - BeamAt.xyz;
    float ahead = dot(d.xy, BeamWay.xy), side = dot(d.xy, float2(-BeamWay.y, BeamWay.x)), y = max(abs(side) - .5, 0) / (.27 * max(ahead, .05)) + OneLamp(side, max(ahead, .05), BeamAt.w), z = max(d.z - ahead * BeamWay.z, 0) / (.35 + .055 * max(ahead, .05));
    float f = (1 - ahead / max(1 - y * y - z * z, .001) / BeamReach) * step(.02, ahead);
    float night = saturate((.7 - RainColor.g) * 5), lit = saturate(f * 4) * BeamWay.w * night;
    return lerp(RainColor.rgb * lerp(1, max(bright, 1), night), float3(1, .96, .78), lit * .8);
}

float4 RainVS(float3 corner : POSITION0, float4 from : TEXCOORD1, float4 way : TEXCOORD2, out float4 color : TEXCOORD0) : POSITION0
{
    float3 p = from.xyz + way.xyz * corner.y;                          // from the eye
    float3 aside = cross(way.xyz, p);
    aside /= max(length(aside), 1e-5);
    float wide = max(from.w, length(p) / PixelsPerMeter * max(Super, 1));      // never slimmer than a pixel, but then paler
    color = float4(RainLit(p, way.w), way.w * max(from.w / wide, .35));
    return ToClip(p + aside * (corner.x * .5 * wide * (1 - .7 * corner.y)));
}

float4 RainPS(PLACE float4 color : TEXCOORD0) : COLOR0
{
    return color;
}

// Hail: a white grain, drawn out by the way that it takes in a moment, with a line where it is large enough
struct HailOut { float4 Clip : POSITION0; float4 Color : TEXCOORD0; float4 At : TEXCOORD1; };     // At: in pixels, from the middle across and along its way, how long that is, and half its size

HailOut HailVS(float3 corner : POSITION0, float4 from : TEXCOORD1, float4 way : TEXCOORD2)
{
    float pixel = length(from.xyz) / PixelsPerMeter, wide = max(from.w, pixel * max(Super, 1) * 1.3), more = wide * .5 + pixel;
    float3 look = normalize(from.xyz), aside = cross(way.xyz, look);
    aside /= max(length(aside), 1e-8);
    float3 along = cross(look, aside);
    float far = dot(way.xyz, along), y = corner.y * far + (corner.y * 2 - 1) * more;
    HailOut o;
    o.Clip = ToClip(from.xyz + aside * (corner.x * more) + along * y);
    o.Color = float4(RainLit(from.xyz, 1.7), way.w * max(from.w / wide, .5));
    o.At = float4(corner.x * more, y, far, wide * .5) / pixel;
    return o;
}

float4 HailPS(HailOut i) : COLOR0
{
    float y = i.At.y - clamp(i.At.y, 0, i.At.z), inside = i.At.w - length(float2(i.At.x, y)), width = LineScale * 2;
    float3 color = lerp(i.Color.rgb, i.Color.rgb * float3(.72, .8, .92), saturate(-y - i.At.w * .25 + .5));
    color = lerp(color, Ink, saturate(width - inside + .5) * saturate(i.At.w / width - 2));
    return float4(color, i.Color.a * saturate(inside + .5));
}

technique Hail { pass P { VertexShader = compile vs_3_0 HailVS(); PixelShader = compile ps_3_0 HailPS(); } }
technique Rain { pass P { VertexShader = compile vs_3_0 RainVS(); PixelShader = compile ps_3_0 RainPS(); } }

// ---- the closed layer over the clouds, see CloudCover.cs. In place of the sky, after sun, moon and stars
float4 CoverLook;                   // x, y: how steep a lump is that is not dark, and one that is light, zw: a little to the side, toward the sun
texture CoverMap;
sampler2D CoverSampler = sampler_state
{
    Texture = <CoverMap>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Wrap; AddressV = Wrap;
};

float4 CoverPS(SkyOut i) : COLOR0
{
    float3 ray = normalize(i.Ray);
    float up = max(ray.z, .01), d = CoverFrom.z / up;
    float2 at = CoverFrom.xy + ray.xy * d, c = tex2D(CoverSampler, at).rg;
    d /= CloudFrom.z;
    float steep = c.g - tex2D(CoverSampler, at + CoverLook.zw).g, w = max(fwidth(steep), .0005), edge = CoverFrom.w - c.r, e = max(fwidth(c.r), .0002);
    float3 color = lerp(CloudDark, lerp(CloudMid, CloudLight, saturate((steep - CoverLook.y) / w + .5)), saturate((steep - CoverLook.x) / w + .5));
    // without a side toward the sun, what hangs lower is darker
    float2 low = smoothstep(float2(.52, .88), float2(.68, 1.04), c.g);
    color = lerp(color, lerp(lerp(CloudLight, CloudMid, low.x), CloudDark, low.y), CloudEven);
    color = Flashed(color, Eye + ray * d);
    // the line around a gap, as around a cloud
    color = lerp(CloudRim, color, max(saturate(edge / e - 1.5 * LineScale * 2), smoothstep(2500, 7000, d)));
    color = lerp(color, AirColor, CloudHaze(d, ray.z));
    // far away it is all haze, over as much of the sky as it covers: there clouds turn into the same, see CloudFar
    float far = smoothstep(CloudAir.w * .3, CloudAir.w * .62, d);
    return float4(lerp(color, AirColor, far), lerp(saturate(edge / e + .5), saturate(CoverFrom.w / 1.1), far));
}

// Into the map of the shade: where the layer stands before the sun
struct CoverShadeOut { float4 Clip : POSITION0; float2 At : TEXCOORD0; };

CoverShadeOut CoverShadeVS(float3 corner : POSITION0)
{
    CoverShadeOut o;
    o.Clip = float4(corner.x, -corner.y, .5, 1);
    o.At = corner.xy * .5 + .5 + CoverLook.xy;
    return o;
}

float4 CoverShadePS(CoverShadeOut i) : COLOR0
{
    float inside = .3 + (CoverFrom.w - tex2D(CoverSampler, i.At).r) * 3;         // .3 at the outline, as of a cloud
    clip(inside);
    return float4(inside, 1, 0, 1);
}

technique CloudCover { pass P { VertexShader = compile vs_3_0 SkyVS(); PixelShader = compile ps_3_0 CoverPS(); } }
technique CloudCoverShade { pass P { VertexShader = compile vs_3_0 CoverShadeVS(); PixelShader = compile ps_3_0 CoverShadePS(); } }

technique CloudNear { pass P { VertexShader = compile vs_3_0 CloudVS(); PixelShader = compile ps_3_0 CloudNearPS(); } }
technique CloudLineNear { pass P { VertexShader = compile vs_3_0 CloudLineVS(); PixelShader = compile ps_3_0 CloudLineNearPS(); } }

technique CloudMistLayer { pass P { VertexShader = compile vs_3_0 SkyVS(); PixelShader = compile ps_3_0 MistPS(); } }
technique Cloud { pass P { VertexShader = compile vs_3_0 CloudVS(); PixelShader = compile ps_3_0 CloudPS(); } }
technique CloudLine { pass P { VertexShader = compile vs_3_0 CloudLineVS(); PixelShader = compile ps_3_0 CloudLinePS(); } }
technique CloudShade { pass P { VertexShader = compile vs_3_0 CloudShadeVS(); PixelShader = compile ps_3_0 CloudShadePS(); } }

// ---- the picture at the size of the window, where it has fewer pixels, see Sharpness.cs. Catmull and Rom's curve through four pixels each way keeps edges steeper than a straight line
// between two. It never leaves the colors of the closest four, or a light rim would stand beside every line
float2 SmallSize;                   // in pixels
texture SmallMap;
sampler2D SmallSampler = sampler_state
{
    Texture = <SmallMap>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp;
};

struct LargerOut { float4 Clip : POSITION0; float2 At : TEXCOORD0; };

LargerOut LargerVS(float3 corner : POSITION0)
{
    LargerOut o;
    o.Clip = float4(corner.xy, .5, 1);
    o.At = float2(corner.x, -corner.y) * .5 + .5;
    return o;
}

float4 LargerPS(LargerOut i) : COLOR0
{
    float2 at = i.At * SmallSize - .5, b = floor(at), f = at - b;
    float2 w0 = f * (-.5 + f * (1 - .5 * f)), w1 = 1 + f * f * (-2.5 + 1.5 * f), w2 = f * (.5 + f * (2 - 1.5 * f)), w3 = f * f * (-.5 + .5 * f), w = w1 + w2;
    float2 p0 = (b - .5) / SmallSize, p = (b + .5 + w2 / w) / SmallSize, p3 = (b + 2.5) / SmallSize, one = 1 / SmallSize, c = (b + .5) / SmallSize;
    // the four corners of the 4 x 4 weigh so little that they are left out
    float3 sum = tex2D(SmallSampler, p).rgb * w.x * w.y + tex2D(SmallSampler, float2(p0.x, p.y)).rgb * w0.x * w.y + tex2D(SmallSampler, float2(p3.x, p.y)).rgb * w3.x * w.y
        + tex2D(SmallSampler, float2(p.x, p0.y)).rgb * w.x * w0.y + tex2D(SmallSampler, float2(p.x, p3.y)).rgb * w.x * w3.y;
    sum /= w.x * w.y + (w0.x + w3.x) * w.y + w.x * (w0.y + w3.y);
    float3 a00 = tex2D(SmallSampler, c).rgb, a10 = tex2D(SmallSampler, c + float2(one.x, 0)).rgb, a01 = tex2D(SmallSampler, c + float2(0, one.y)).rgb, a11 = tex2D(SmallSampler, c + one).rgb;
    return float4(clamp(sum, min(min(a00, a10), min(a01, a11)), max(max(a00, a10), max(a01, a11))), 1);
}

technique Larger { pass P { VertexShader = compile vs_3_0 LargerVS(); PixelShader = compile ps_3_0 LargerPS(); } }
