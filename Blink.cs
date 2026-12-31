using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>The lit blinkers of the cars in traffic: for each kind of car and each side a model of the parts of its lamps that light up, in the car's own coordinates.</summary>
static class Blink
{
    /// <summary>A copy of one that is off.</summary>
    public static readonly Copy Dark = new(new Vector4(0, 0, -5000, 0));

    /// <summary>The part of a lamp that lights up, with the numbers of the car's model: where it begins and ends to the side and upward, how far forward its lower
    /// and its upper edge are, and how far its corners are cut, those on the inside only where the lamp itself ends.</summary>
    readonly record struct Lens(float Y0, float Y1, float Z0, float Z1, float Low, float High, float CutY, float CutZ, bool Whole);

    // in the order of CarKind.All. At the back of the car and the taxi it's the orange part, elsewhere the outer half of the lamp
    static readonly (Lens Front, Lens Rear)[] Lenses =
    [
        (new(.475f, .619f, .515f, .678f, 1.510f, 1.487f, .022f, .017f, false), new(.432f, .648f, .606f, .692f, -1.534f, -1.524f, .022f, .018f, true)),
        (new(.528f, .688f, .515f, .678f, 1.960f, 1.937f, .024f, .017f, false), new(.480f, .720f, .606f, .692f, -2.034f, -2.024f, .024f, .018f, true)),
        (new(.504f, .634f, .51f, .69f, 1.658f, 1.646f, .022f, .018f, false), new(.533f, .634f, .408f, .552f, -1.642f, -1.642f, .017f, .012f, false)),
        (new(.774f, .911f, .652f, .860f, 3.060f, 3.053f, .018f, .018f, true), new(.590f, .716f, .734f, .911f, -3.110f, -3.110f, .018f, .018f, true)),
    ];

    /// <summary>The number of the model of a kind of car, for the left (1) or the right (-1).</summary>
    public static int Of(int kind, int side) => kind * 2 + (side > 0 ? 0 : 1);

    public static IEnumerable<CelModel> Models(ToGraphics graphics, Palette palette) => Lenses.SelectMany(l => new[] { Model(graphics, palette, l.Front, l.Rear, 1), Model(graphics, palette, l.Front, l.Rear, -1) });

    static CelModel Model(ToGraphics graphics, Palette palette, Lens front, Lens rear, int side)
    {
        var corners = new List<SolidVertex>();
        var triangles = new List<int>();
        var (on, middle) = (palette["blinker"], palette["blinker_middle"]);
        foreach (var l in new[] { front, rear })
        {
            int ahead = l.Low > 0 ? 1 : -1;
            // Lift makes a face win over what is up to 6% of it per meter of distance in front of it (SolidVS in Cel.fx). So this one, 6 cm inside the car,
            // comes out around the lamp from 20 m on, where the lamp alone would be too small to see. In front it stays below the hood.
            float top = ahead > 0 ? l.Z1 - .01f : (l.Z0 + l.Z1) / 2 + .1f;
            Face(l with { Y0 = l.Y1 - .24f, Y1 = l.Y1 + .02f, Z0 = top - .2f, Z1 = top, Whole = true }, 1, -.06f, .05f, on);
            // the outline of the lamp is drawn over these
            Face(l, 1, .002f, .022f, on);
            Face(l, .5f, .003f, .022f, middle);

            void Face(Lens f, float size, float outward, float lift, (Color Light, Color Mid, Color Shade) color)
            {
                float y = (f.Y0 + f.Y1) / 2, z = (f.Z0 + f.Z1) / 2, w = (f.Y1 - f.Y0) / 2, h = (f.Z1 - f.Z0) / 2, slope = (l.High - l.Low) / (l.Z1 - l.Z0), cut = f.Whole ? 1 : 0;
                int first = corners.Count;
                var normal = Vector3.Normalize(new(ahead, 0, -ahead * slope));
                foreach (var (dy, dz) in new[] { (w - f.CutY, -h), (w, f.CutZ - h), (w, h - f.CutZ), (w - f.CutY, h), (cut * f.CutY - w, h), (-w, h - cut * f.CutZ), (-w, cut * f.CutZ - h), (cut * f.CutY - w, -h) })
                {
                    float up = z + dz * size;
                    corners.Add(new SolidVertex { Position = new(l.Low + slope * (up - l.Z0) + ahead * outward, side * (y + dy * size), up), Normal = new(new Vector4(normal, lift / .05f)), Light = color.Light, Mid = color.Mid, Shade = color.Shade });
                }
                for (int k = 1; k < 7; k++) triangles.AddRange(ahead * side > 0 ? [first, first + k, first + k + 1] : [first, first + k + 1, first + k]);
            }
        }
        return new CelModel(graphics, corners.ToArray(), triangles.ToArray(), []);
    }
}
