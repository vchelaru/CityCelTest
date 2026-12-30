using CityGen;

namespace CityCelTest;

/// <summary>
/// The shade that mountains and large hills throw: how high it reaches over each corner of the rough land for one place of the sun. What is lower there stands in the shade.
/// That height changes gently from place to place and with the sun, also where the land itself is steep, so a border between two corners is smooth. No graphics.
/// </summary>
public sealed class HillShade(double x0, double y0, double step, int nx, float[] heights)
{
    /// <summary>A hill shades nothing closer than so many squares, or lower than so many meters above the light's edge: there the rough land and the fine one differ.
    /// So close by it is the fine land in the shadow maps that throws the shade, see SceneRegion.Own.
    /// The side of a hill that is turned away from the sun is dark by itself.</summary>
    const int Skip = 2;
    const float Slack = 3;
    /// <summary>Where nothing shades. As low as a half float goes, and a little more.</summary>
    public const float None = -60000;

    /// <summary>A narrow crest between two corners is higher at some of them than at others. Softened, it is not, and its shade has no waves.</summary>
    readonly float[] _soft = Soften(Soften(heights, nx, 1), nx, nx);

    static float[] Soften(float[] from, int nx, int next)
    {
        var to = new float[from.Length];
        for (int i = 0; i < from.Length; i++)
        {
            int at = next == 1 ? i % nx : i / nx, last = (next == 1 ? nx : from.Length / nx) - 1;
            to[i] = from[i] / 2 + (from[at > 0 ? i - next : i] + from[at < last ? i + next : i]) / 4;
        }
        return to;
    }

    /// <summary>As the land is, at each corner.</summary>
    public float[] Rough => heights;
    /// <summary>Softened, at each corner.</summary>
    public float[] Heights => _soft;
    /// <summary>How far each corner is from the sea or a lake, less than 0 in it, in large squares of the land. Empty: not known.</summary>
    public float[] Water { get; init; } = [];
    public double X0 => x0;
    public double Y0 => y0;
    public double Step => step;
    public int Nx => nx;
    public int Ny { get; } = heights.Length / nx;

    /// <summary>For one place of the sun: for each corner the height up to which it is in the shade, as half floats, which is what the graphics card reads.</summary>
    public sealed class Reach(HillShade of, Half[] top)
    {
        public HillShade Of => of;
        public Half[] Top => top;

        /// <summary>The three corners around a place: the first of them, and how much each counts.</summary>
        static int Weights(double at, Span<float> w)
        {
            int i = (int)Math.Floor(at + .5);
            float t = (float)(at + .5 - i), u = 1 - t;
            (w[0], w[1], w[2]) = (u * u / 2, 1 - u * u / 2 - t * t / 2, t * t / 2);
            return i - 1;
        }

        /// <summary>At a place, as OverHills in Cel.fx has it.</summary>
        public float At(double x, double y)
        {
            double u = Math.Clamp((x - of.X0) / of.Step, 0, of.Nx - 1), v = Math.Clamp((y - of.Y0) / of.Step, 0, of.Ny - 1);
            Span<float> across = stackalloc float[3], up = stackalloc float[3];
            int i = Weights(u, across), j = Weights(v, up);
            float all = 0;
            for (int b = 0; b < 3; b++)
                for (int a = 0; a < 3; a++) all += up[b] * across[a] * (float)top[Math.Clamp(j + b, 0, of.Ny - 1) * of.Nx + Math.Clamp(i + a, 0, of.Nx - 1)];
            return all;
        }
    }

    public Reach Of(System.Numerics.Vector3 sun) => Steps(sun).Last()!;

    /// <summary>In short steps, see Beside. sun: toward the topmost point of its disc: the ground is lit while any of it shows.</summary>
    public IEnumerable<Reach?> Steps(System.Numerics.Vector3 sun)
    {
        // The land is cut into lines toward the sun that are one square apart. Along each the shade sinks from one square to the next, unless the land there is higher.
        // So the height between two corners is looked up only twice, and a far shade is as sharp as a near one.
        bool east = Math.Abs(sun.X) >= Math.Abs(sun.Y);
        int n = east ? nx : Ny, lines = east ? Ny : nx, along = east ? 1 : nx, across = east ? nx : 1;
        float ahead = east ? sun.X : sun.Y, aside = (east ? sun.Y : sun.X) / ahead;               // squares to the side for each one along the line
        float sinks = (float)step * Math.Max(sun.Z, .002f) / Math.Abs(ahead);
        int first = (int)MathF.Floor(Math.Min(-aside * (n - 1), 0)), count = lines + 1 + (int)MathF.Ceiling(MathF.Abs(aside) * (n - 1));
        var on = new float[count * n];
        for (int l = 0; l < count; l++)
        {
            var row = on.AsSpan(l * n, n);
            row.Fill(None);
            float top = None;
            for (int k = 0; k < n; k++)
            {
                int i = ahead > 0 ? n - 1 - k : k;
                float at = first + l + aside * i;
                int j = (int)MathF.Floor(at);
                int a = Math.Clamp(j, 0, lines - 1) * across + i * along, b = Math.Clamp(j + 1, 0, lines - 1) * across + i * along;
                top = Math.Max(top - sinks, float.Lerp(_soft[a], _soft[b], at - j));
                int behind = ahead > 0 ? i - Skip : i + Skip;
                if (behind >= 0 && behind < n) row[behind] = top - Skip * sinks - Slack;
            }
            if (l % 64 == 63) yield return null;
        }
        var all = new Half[nx * Ny];
        for (int j = 0; j < lines; j++)
        {
            for (int i = 0; i < n; i++)
            {
                float at = j - aside * i - first;
                int l = Math.Min((int)at, count - 2);
                all[j * across + i * along] = (Half)Math.Max(float.Lerp(on[l * n + i], on[(l + 1) * n + i], at - l), None);
            }
            if (j % 64 == 63) yield return null;
        }
        yield return new(this, all);
    }
}
