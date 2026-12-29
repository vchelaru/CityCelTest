// Cel shading, geometric outlines and cascaded hard shadows. World space is Blender's: meters, +Z up.
#define CASCADES 4
#define DepthRange 1200.0            // meters along the sunbeams, as in CelRenderer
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
float ShadowSize;                   // texels along one cascade
float PixelsPerMeter;               // at a distance of 1 m
float2 HalfViewport;
float LineScale;                    // viewport height / 720
float Super;                        // rendered pixels per screen pixel
float3 Sky[8];                      // bands from the horizon up
float3 RayRight, RayUp, RayForward;
float Time;                         // seconds of driving
float MarkRoom;                     // the most that tire marks darken the ground; solids leave it in alpha
float MarkLife;                     // seconds
float MarksLaid, MarksKept;
float4 Paints[216];                 // of up to 72: light, mid and shadow color of every palette entry, for copies with their own paint

float3 SpotAt, SpotColor;
float SpotRadius;

texture ShadowMap;
sampler2D ShadowSampler = sampler_state
{
    Texture = <ShadowMap>; MinFilter = Point; MagFilter = Point; MipFilter = None; AddressU = Clamp; AddressV = Clamp;
};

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

// The time of day turns a painted color c toward another one of the same brightness contrast. 0, 0, 0, 0 leaves it alone.
float3 Tint(float3 c, float4 t)
{
    return saturate(c * (1 - t.w) + dot(c, float3(.299, .587, .114)) * t.xyz);
}

// p: from the eye. World coordinates of a kilometer or more leave so few digits that depth 150 m away would be off by centimeters,
// and faces close together would flicker. So the eye is taken off first, and depth comes from the same number as the distance.
float4 ToClip(float3 p)
{
    float4 c = mul(float4(p, 1), ViewProjection);
    c.z = c.w * Depths.x + Depths.y;
    return c;
}

// Only painted reflections are white in all three steps, even in shade (and clouds, which cast no shadow and get a strength of 1).
bool IsGlint(float4 shade)
{
    return dot(shade.rgb, 1) > 2.999;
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
    float4 Shade : COLOR2;         // a = 0: glass with stripes that move, see Mirrored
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

SolidOut SolidVS(SolidIn i)
{
    SolidOut o;
    float3 n = Turn(i.Normal.xyz, i.Place.w, i.Paint.w, i.Lean);
    float3 turned = Turn(i.Position, i.Place.w, i.Paint.w, i.Lean);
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
        int k = (int)(paint - .5) * 3;
        o.Light.rgb = Paints[k].rgb;
        o.Mid = Paints[k + 1].rgb;
        o.Shade = Paints[k + 2].rgb;
    }
    o.Light.rgb = Tint(o.Light.rgb, TintLight);
    o.Mid = Tint(o.Mid, TintMid);
    o.Shade = Tint(o.Shade, TintShade);
    return o;
}

// Compares one texel with the depth the receiving surface has at that texel, so slopes don't shadow themselves.
// plane: depth where the surface point is, then its change per texel in x and y.
// puff: it isn't darkened by tire smoke, whose depth is below 0, see SmokeCasterVS.
float Tap(float2 cell, float2 t, float corner, float3 plane, bool puff)
{
    float depth = min(plane.x + dot(plane.yz, cell - t), 1);      // nothing stands beyond the end of the map
    float caster = tex2D(ShadowSampler, (cell + .5) * float2(1.0 / (CASCADES * ShadowSize), 1.0 / ShadowSize) + float2(corner, 0)).r;
    return step(depth, puff && caster < 0 ? 1 : abs(caster));
}

float Row(float2 b, float y, float2 t, float corner, float3 plane, float4 wx, bool puff)
{
    return dot(float4(Tap(b + float2(-1, y), t, corner, plane, puff), Tap(b + float2(0, y), t, corner, plane, puff),
                      Tap(b + float2(1, y), t, corner, plane, puff), Tap(b + float2(2, y), t, corner, plane, puff)), wx);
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
float Sunlight(float3 world, float3 n, float nl, bool curved, bool puff)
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
    float corner = min(pick, CASCADES - 1) / CASCADES;
    float3 plane = float3(p.z - (.004 + c.w * .7) / DepthRange, tilt * float2(1, -1) * c.w / DepthRange);
    float4 wx = float4(1 - f.x, 1, 1, f.x) / 3;
    float4 wy = float4(1 - f.y, 1, 1, f.y) / 3;
    float sum = Row(b, -1, t, corner, plane, wx, puff) * wy.x + Row(b, 0, t, corner, plane, wx, puff) * wy.y
              + Row(b, 1, t, corner, plane, wx, puff) * wy.z + Row(b, 2, t, corner, plane, wx, puff) * wy.w;
    float lit = saturate((sum - .5) / max(fwidth(sum), .02) + .5);
    return pick > CASCADES - .5 ? 1 : lit;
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
    float lit = min(Cut(nl, lerp(ShadeAt.x, ShadeAt.y, saturate(n.z)), bend), Sunlight(i.World.xyz, n, nl, bend >= .0001, false)) * SunStrength;
    float3 color = lerp(i.Shade, lerp(i.Mid, i.Light.rgb, Cut(nl, .62, bend)), lit);
    // hard diagonal sky reflections on tower glass
    float d = dot(i.World.xyz, float3(.055, .055, .04)) + GlintFrom;
    float e = max(fwidth(d), .0001);
    float r = frac(d);
    float stripe = saturate((r - .72) / e + .5) * saturate((1 - r) / e + .5);
    return lerp(color, Glint, stripe * i.World.w * GlintStrength);
}

// Without blending, so that the graphics card colors only what is in front.
float4 SolidPS(SolidOut i) : COLOR0
{
    return float4(Shaded(i), MarkRoom);
}

// The painted reflections, which let the glass below show through.
float4 GlassPS(SolidOut i) : COLOR0
{
    // the two stripes of a pair
    float m = frac(i.Mirror.x), soft = max(fwidth(i.Mirror.x), .0001);
    float2 pair = saturate((m - float2(.40, .565)) / soft + .5) * saturate((float2(.515, .61) - m) / soft + .5);
    float opacity = i.Light.w * lerp(1, pair.x + pair.y, i.Mirror.y);
    return float4(Shaded(i), opacity);          // the blend state writes MarkRoom to alpha
}

// ------------------------------------------------------------ shadow casters
struct CasterOut
{
    float4 Clip : POSITION0;
    float Depth : TEXCOORD0;
};

CasterOut CasterVS(float3 position : POSITION0, float4 normal : NORMAL0, float4 shade : COLOR2, float4 place : TEXCOORD1, float4 paint : TEXCOORD2, float lean : TEXCOORD3)
{
    CasterOut o;
    float3 p = mul(float4(Turn(position, place.w, paint.w, lean) + place.xyz, 1), LightView).xyz;
    o.Clip = float4((p.xy - CascadeClip.xy) * CascadeClip.z, p.z, 1);
    // A reflection would darken the glass that shows through it. A decal, such as a wiper or a pane, floats so closely above its surface that
    // its shadow there would be thinner than the texels, and break up into bits. What it lies on casts the same shadow elsewhere.
    if (IsGlint(shade) || normal.w > .1) o.Clip = float4(0, 0, -2, 1);
    o.Depth = p.z;
    return o;
}

float4 CasterPS(CasterOut i) : COLOR0
{
    return float4(i.Depth, 0, 0, 1);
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
    float4 Info : TEXCOORD0;        // end (0, 1), side (-1, 1), width (below 0: leaf-colored ink), feature size in meters
    float4 Place : TEXCOORD1;
    float4 Paint : TEXCOORD2;
    float Lean : TEXCOORD3;
};

struct LineOut
{
    float4 Clip : POSITION0;
    float4 Edge : TEXCOORD0;        // signed pixels from the middle, half width, opacity, leaf ink
};

float4 LineClip(float3 p, float bias)
{
    return ToClip(p - p / length(p) * bias);
}

LineOut LineVS(LineIn i)
{
    LineOut o;
    float3 n0 = Turn(i.N0.xyz, i.Place.w, i.Paint.w, i.Lean), n1 = Turn(i.N1.xyz, i.Place.w, i.Paint.w, i.Lean);
    float3 a = Turn(i.A, i.Place.w, i.Paint.w, i.Lean) + (i.Place.xyz - Eye), b = Turn(i.B, i.Place.w, i.Paint.w, i.Lean) + (i.Place.xyz - Eye);     // from the eye
    float3 v = (a + b) * -.5;
    float dist = length(v);
    float shown = max(i.N0.w > .5, dot(n0, v) * dot(n1, v) < 0);

    float ppm = PixelsPerMeter / dist;
    // Lines grow close up and thin out far away, but slower than the objects do.
    float width = abs(i.Info.z) * LineScale * clamp(pow(7 / dist, .5), .35, 1.7);
    float fade = saturate(width) * saturate((i.Info.w * ppm / Super - 5) / 12);
    width = max(width, 1);
    float bias = .004 + .8 * width / ppm + dist * (.0004 + i.N1.w * .05 * .06);

    float4 ca = LineClip(a, bias), cb = LineClip(b, bias);
    // keep both ends in front of the camera, so the direction on screen stays valid
    float near = .05;
    float4 da = ca.w < near ? lerp(ca, cb, saturate((near - ca.w) / max(cb.w - ca.w, 1e-5))) : ca;
    float4 db = cb.w < near ? lerp(cb, ca, saturate((near - cb.w) / max(ca.w - cb.w, 1e-5))) : cb;
    float2 dir = (db.xy / db.w - da.xy / da.w) * HalfViewport;
    float len = length(dir);
    dir = len > .0001 ? dir / len : float2(1, 0);
    float half0 = width * .5 + .5;                         // half a pixel more for the soft edge
    float2 px = float2(-dir.y, dir.x) * i.Info.y * half0 + dir * (i.Info.x * 2 - 1) * width * .35;
    float4 c = i.Info.x < .5 ? da : db;
    c.xy += px / HalfViewport * c.w;
    float open = shown * step(near, max(ca.w, cb.w)) * step(.02, fade);
    o.Clip = open > .5 ? c : float4(0, 0, -2, 1);
    o.Edge = float4(i.Info.y * half0, width * .5, fade, step(i.Info.z, 0));
    return o;
}

float4 LinePS(LineOut i) : COLOR0
{
    float a = saturate(i.Edge.y + .5 - abs(i.Edge.x)) * i.Edge.z;
    return float4(lerp(Ink, LeafInk, i.Edge.w) * a, a);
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

float4 SkyPS(SkyOut i) : COLOR0
{
    float3 ray = normalize(i.Ray);
    float v = saturate(ray.z * 600.0 / 210.0) * 7;
    float k = floor(v);
    float edge = saturate((v - k) / max(fwidth(v), .0001));
    float3 color = lerp(Sky[(int)max(k - 1, 0)], Sky[(int)k], edge);
    float d = dot(ray, SunDisc);
    return float4(lerp(color, SunColor, saturate((d - SunSize) / max(fwidth(d), .000001) + .5)), 1);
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
};

float3 BallAt(float3 n, float4 place, float kind, float radius)
{
    return place.xyz - Eye + n * float3(1, 1, abs(kind - 3) < .5 ? .75 : 1) * radius;
}

BallOut BallVS(float3 n : POSITION0, float4 place : TEXCOORD1, float2 info : TEXCOORD2)
{
    BallOut o;
    o.Clip = ToClip(BallAt(n, place, info.x, place.w));
    o.Normal = n;
    o.Light = abs(info.x - 1) < .5 ? float3(.88, .90, .93) : float3(1, 1, .99);
    o.World = float4(BallAt(n, place, info.x, place.w) + Eye, (info.x > 1.5) + (info.x > 3.5));
    return o;
}

// The rim is as wide as the outlines of buildings, and thinner around a puff that is nearly gone.
float4 BallInkVS(float3 n : POSITION0, float4 place : TEXCOORD1, float2 info : TEXCOORD2) : POSITION0
{
    float dist = max(length(place.xyz - Eye), .1);
    float width = 1.3 * LineScale * clamp(pow(7 / dist, .5), .35, 1.7) * dist / PixelsPerMeter;
    if (info.x > 3.5) width *= .25;
    return ToClip(BallAt(n, place, info.x, place.w + min(width, place.w * .3)));
}

float4 BallPS(BallOut i) : COLOR0
{
    float3 n = normalize(i.Normal);
    float nl = dot(n, Sun);
    float lit = min(saturate((nl - .3) / max(fwidth(nl), .001) + .5), max(Sunlight(i.World.xyz, n, nl, true, true), min(i.World.w, 1))) * SunStrength;
    if (i.World.w > 1.5) lit = lerp(lit, 1, .6);
    return float4(lerp(Tint(float3(.80, .84, .91), TintShade), Tint(i.Light, TintLight), lit), 1);
}

float4 BallInkPS() : COLOR0
{
    return float4(Ink, 1);
}

// ------------------------------------------------------------ streaks of light from the sun, see SunRays
float4 StreakFrom[6];               // where each begins, in heights of the picture from its middle, and its direction
float4 StreakShape[6];              // length (below 0: it begins softly in the picture, and not at its edge), half width, widening, brightness with the side of the soft edge as its sign
float4 StreakColor;                 // a: strength

struct StreakOut
{
    float4 Clip : POSITION0;
    float2 At : TEXCOORD0;          // along and across
    float4 Shape : TEXCOORD1;
    float Soft : TEXCOORD2;
};

StreakOut StreakVS(float3 corner : POSITION0)
{
    StreakOut o;
    float4 from = StreakFrom[(int)corner.z];
    o.Shape = StreakShape[(int)corner.z];
    o.Soft = step(o.Shape.x, 0);
    o.Shape.x = abs(o.Shape.x);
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
    float along = (1 - smoothstep(.3, 1, f)) * (.78 + .22 * exp(-t / .12)) * lerp(1, smoothstep(-.012, .03, i.At.x), i.Soft);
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
technique Mark { pass P { VertexShader = compile vs_3_0 MarkVS(); PixelShader = compile ps_3_0 MarkPS(); } }
technique Darken { pass P { VertexShader = compile vs_3_0 DarkenVS(); PixelShader = compile ps_3_0 DarkenPS(); } }
technique Streak { pass P { VertexShader = compile vs_3_0 StreakVS(); PixelShader = compile ps_3_0 StreakPS(); } }
technique Solid { pass P { VertexShader = compile vs_3_0 SolidVS(); PixelShader = compile ps_3_0 SolidPS(); } }
technique Glass { pass P { VertexShader = compile vs_3_0 SolidVS(); PixelShader = compile ps_3_0 GlassPS(); } }
technique Caster { pass P { VertexShader = compile vs_3_0 CasterVS(); PixelShader = compile ps_3_0 CasterPS(); } }
technique SmokeCaster { pass P { VertexShader = compile vs_3_0 SmokeCasterVS(); PixelShader = compile ps_3_0 CasterPS(); } }
technique Outline { pass P { VertexShader = compile vs_3_0 LineVS(); PixelShader = compile ps_3_0 LinePS(); } }
technique Sky { pass P { VertexShader = compile vs_3_0 SkyVS(); PixelShader = compile ps_3_0 SkyPS(); } }
