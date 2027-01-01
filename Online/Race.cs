using System.Numerics;

namespace Online;

/// <summary>
/// A race from one place on a road to another, which the host makes up in the window of Esc: all begin on the road at the start, in the lanes, and whoever is at the end first has won, by any
/// way. The others have Grace seconds to arrive, and everybody sees the times. Where it begins and ends are numbers of the round: the places of the cars, and the end in its Setup.
/// </summary>
public sealed class Race : Event
{
    /// <summary>m around the end: a car that is this close has arrived. As wide as a main road with its lanes both ways.</summary>
    public const float Arrives = 12;
    /// <summary>m that the end is from the start at least, straight.</summary>
    public const float Shortest = 200;
    /// <summary>m from one row of the grid to the next, and between the middles of two cars beside each other at least: no car is longer than 5 m or wider than 2.</summary>
    public const float Row = 8, Beside = 2.7f;
    const float NextLane = 4.2f;                                        // m to the middle of a lane beside, at most: farther away is another road, or the other side of a divided one
    const float Along = MathF.PI / 15;                                  // how far a lane may turn from the way of the grid

    public override byte Number => 2;
    public override string Name => "Race";
    public override int Least => 1;
    public override float Counts => 5;
    /// <summary>After ten minutes nobody waits for anybody any more.</summary>
    public override float Lasts => 600;
    public override float Shows => 10;
    public override bool Returns => false;
    public override bool Bars => false;
    /// <summary>The traffic comes back far from all cars, out of sight, from then on.</summary>
    public override float? Quiet => 8;

    /// <summary>The numbers of a race: where it ends, in the world.</summary>
    public static byte[] Setup(Vector2 end)
    {
        var bytes = new byte[8];
        var w = new Writer(bytes);
        w.Float(end.X);
        w.Float(end.Y);
        return bytes;
    }

    public override bool Fits(ReadOnlySpan<byte> setup) => setup.Length == 8 && float.IsFinite(End(setup).X) && float.IsFinite(End(setup).Y);
    static Vector2 End(ReadOnlySpan<byte> setup) => new(BitConverter.ToSingle(setup), BitConverter.ToSingle(setup[4..]));
    /// <summary>Where this race ends.</summary>
    public static Vector2 End(Round r) => End(r.Setup);

    public override Vector2? Leads(Round r) => r.Stage == Stage.Over ? null : End(r);

    public override void Sees(Round r, int player, Vector2 at)
    {
        if (Vector2.Distance(at, End(r)) < Arrives) r.Finish(player);
    }

    /// <summary>The first at the end has won. It is over when all who still play are there, or when the time is: that of the first and the Grace after it, or Lasts.</summary>
    public override int? Ends(Round r)
    {
        bool all = true;
        for (int i = 0; i < Party.Players; i++) all &= !r.Plays(i) || r.Time[i] > 0;
        if (!all && r.Clock > 0) return null;
        return r.First is var first && first != Round.Nobody ? first : Round.Unwon;
    }

    /// <summary>
    /// Where so many cars begin: in the lanes of the road at the first place, beside each other where the road has lanes for it and row after row behind, all along the road the way that
    /// the first one looks. lanes: places in the middle of lanes with their way, a meter apart along each, clear of crossings, as LaneSpots finds them; those of the other side of the road count too,
    /// because no traffic drives during the start. least: so many must have a place, those who are in the game; the places beyond them are for whoever joins before it begins, as far as
    /// the road has room. Null: it has no room for the least, as before a crossing.
    /// </summary>
    public static Place[]? Grid(IEnumerable<Place> lanes, Place first, int count, int? least = null)
    {
        var (sin, cos) = MathF.SinCos(first.Heading);
        Vector2 ahead = new(cos, sin), left = new(-sin, cos);
        int rows = count + 4;
        // of each row, the lanes that cross it: how far to the left, and how far the place in the lane is from the row
        var found = new List<(float Left, float Off)>[rows];
        for (int i = 0; i < rows; i++) found[i] = [];
        float reach = rows * Row + 1, wide = Party.Players * NextLane;
        foreach (var lane in lanes)
        {
            var by = lane.At - first.At;
            float back = -Vector2.Dot(by, ahead), side = Vector2.Dot(by, left);
            if (back < -.6f || back > reach || MathF.Abs(side) > wide || MathF.Abs(MathF.Sin(lane.Heading - first.Heading)) > MathF.Sin(Along)) continue;
            int row = (int)MathF.Round(back / Row);
            float off = MathF.Abs(back - row * Row);
            if (row >= rows || off > .6f) continue;
            int same = found[row].FindIndex(f => MathF.Abs(f.Left - side) < 1);
            if (same < 0) found[row].Add((side, off));
            else if (off < found[row][same].Off) found[row][same] = (side, off);
        }
        var places = new List<Place>(count);
        for (int row = 0; row < rows && places.Count < count; row++)
        {
            // from the lane of the first car outward to both sides, as long as the next lane is right beside
            var own = found[row].Where(f => MathF.Abs(f.Left) < 1).ToList();
            if (own.Count == 0) continue;
            var taken = new List<float> { own[0].Left };
            foreach (int way in (ReadOnlySpan<int>)[-1, 1])
            {
                float last = own[0].Left, edge = last;
                foreach (var f in found[row].Where(f => (f.Left - own[0].Left) * way > 1).OrderBy(f => f.Left * way))
                {
                    if (MathF.Abs(f.Left - edge) > NextLane) break;
                    edge = f.Left;
                    if (MathF.Abs(f.Left - last) < Beside) continue;
                    taken.Add(last = f.Left);
                }
            }
            foreach (float side in taken.OrderBy(MathF.Abs)) if (places.Count < count) places.Add(new(first.At - ahead * (row * Row) + left * side, first.Heading));
        }
        return places.Count < (least ?? count) ? null : [.. places];
    }
}
