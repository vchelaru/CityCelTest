using System.Numerics;

namespace CityCelTest;

/// <summary>
/// The bridges and freeways around the eye, for the ground's shader, which can't know what is above it: for each square meter how low the underside of the highest deck there is.
/// What lies lower stays clean while it hails. The map lies still in the world and repeats after Size meters: when the eye moves on, only the rows and columns that come in are looked up,
/// a few for each picture. No graphics.
/// </summary>
public sealed class HailDecks
{
    public const int Size = 256;
    /// <summary>Rows or columns that are looked up for one picture. At 100 km/h and 60 pictures a second one comes in every other picture.</summary>
    const int Strips = 2;
    /// <summary>Of each square 1 and the height of the underside, or 0 and 0. So between two squares the shader still finds the height.</summary>
    public readonly Vector2[] Map = new Vector2[Size * Size];
    readonly HashSet<int> _columns = [], _rows = [];              // those that nobody has looked up yet, as meters of the world
    int _x, _y;                                                  // the first column and row
    bool _begun;
    object? _of;

    /// <summary>The middle of the map in the world.</summary>
    public (double X, double Y) Middle => (_x + Size / 2, _y + Size / 2);

    /// <summary>Whether rows or columns are still to be looked up.</summary>
    public bool Waits => _columns.Count + _rows.Count > 0;

    /// <summary>
    /// Before each picture. x, y: the eye in the world. of: when it is another one, the world has changed, and all is looked up again, but what was there stays until then.
    /// deck: the highest one at a place of the world. changed: a part of the map is new: its first column and row, and how many. all: at once, for a single picture.
    /// </summary>
    public void Follow(double x, double y, object of, Func<double, double, (float Top, float Bottom)?> deck, Action<int, int, int, int> changed, bool all = false)
    {
        int left = (int)Math.Floor(x) - Size / 2, low = (int)Math.Floor(y) - Size / 2;
        if (!_begun || Math.Abs((long)left - _x) >= Size || Math.Abs((long)low - _y) >= Size)
        {
            Array.Clear(Map);
            changed(0, 0, Size, Size);
            _of = null;
        }
        else
        {
            for (int i = left; i < left + Size; i++) if (i < _x || i >= _x + Size) { Clear(i, true); _columns.Add(i); }
            for (int j = low; j < low + Size; j++) if (j < _y || j >= _y + Size) { Clear(j, false); _rows.Add(j); }
        }
        (_x, _y, _begun) = (left, low, true);
        _columns.RemoveWhere(i => i < _x || i >= _x + Size);
        _rows.RemoveWhere(j => j < _y || j >= _y + Size);
        if (_of != of)
        {
            _of = of;
            _rows.Clear();
            for (int i = 0; i < Size; i++) _columns.Add(_x + i);
        }
        for (int n = 0; Waits && (all || n < Strips); n++)
        {
            // the closest one first
            int column = Closest(_columns, x), row = Closest(_rows, y);
            bool upright = _rows.Count == 0 || _columns.Count > 0 && Math.Abs(column + .5 - x) <= Math.Abs(row + .5 - y);
            (upright ? _columns : _rows).Remove(upright ? column : row);
            for (int k = 0; k < Size; k++)
            {
                var (i, j) = upright ? (column, _y + k) : (_x + k, row);
                Map[At(i, j)] = deck(i + .5, j + .5) is { } d ? new(1, d.Bottom) : default;
            }
            Tell(upright ? column : row, upright);
        }

        void Clear(int at, bool upright)
        {
            for (int k = 0; k < Size; k++) Map[upright ? At(at, k) : At(k, at)] = default;
            Tell(at, upright);
        }
        void Tell(int at, bool upright) => changed(upright ? at & Size - 1 : 0, upright ? 0 : at & Size - 1, upright ? 1 : Size, upright ? Size : 1);
    }

    static int At(int i, int j) => (j & Size - 1) * Size + (i & Size - 1);

    static int Closest(HashSet<int> of, double to)
    {
        int best = 0;
        double far = double.MaxValue;
        foreach (int i in of) if (Math.Abs(i + .5 - to) < far) (best, far) = (i, Math.Abs(i + .5 - to));
        return best;
    }

    /// <summary>How much a deck covers a place of the world, 0 to 1, as Covered in Cel.fx has it.</summary>
    public float Covers(double x, double y, float z)
    {
        if (Math.Max(Math.Abs(x - Middle.X), Math.Abs(y - Middle.Y)) > Size / 2 - 1) return 0;
        double u = x - .5, v = y - .5;
        int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
        var d = Vector2.Lerp(Vector2.Lerp(Map[At(i, j)], Map[At(i + 1, j)], (float)(u - i)), Vector2.Lerp(Map[At(i, j + 1)], Map[At(i + 1, j + 1)], (float)(u - i)), (float)(v - j));
        return z * d.X < d.Y - .5f * d.X ? d.X : 0;
    }
}
