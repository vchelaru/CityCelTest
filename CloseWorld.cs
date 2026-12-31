using System.Numerics;
using System.Runtime.InteropServices;
using CarPhysics;

namespace CityCelTest;

public sealed partial class World
{
    public IWorld Close(Vector2 at, float reach, IWorld? last)
    {
        if (!_open) return this;                         // here parked cars stop things, too, and those can go
        var close = last as CloseWorld ?? new CloseWorld();
        close.Go(this, at, reach);
        return close;
    }

    /// <summary>
    /// What one thing can touch in one step. It asks for the ground and for walls some 40 times, mostly in the same two or three cells, so what a cell has within its reach is
    /// written down at the first question. Every answer is the same as the world's, and a question from farther away goes to the world. The lists are used again for the next thing.
    /// </summary>
    sealed class CloseWorld : IWorld
    {
        const float Strays = .5f;                        // m that a circle may be pushed around by one wall after the other before the whole world is asked

        readonly record struct Box(Vector2 Min, Vector2 Max, WorldArea Area, int Solid);
        readonly record struct Side(Vector2 A, Vector2 Along, float Half);
        record struct Spot(int X, int Y, WorldArea[] Areas, int Box0, int Box1, int Side0, int Side1, bool Ways);
        record struct Built(Terrain Of, int X, int Y, int Face0, int Face1, int Wall0, int Wall1);

        World _world = null!;
        Vector2 _at;
        float _reach;
        readonly List<Spot> _spots = new();
        readonly List<Built> _built = new();
        readonly List<Box> _boxes = new();
        readonly List<Side> _sides = new();
        readonly List<int> _faces = new(), _walls = new();

        public void Go(World world, Vector2 at, float reach)
        {
            (_world, _at, _reach) = (world, at, reach);
            _spots.Clear(); _built.Clear(); _boxes.Clear(); _sides.Clear(); _faces.Clear(); _walls.Clear();
        }

        bool Reaches(Vector2 p, float radius) => MathF.Abs(p.X - _at.X) + radius <= _reach && MathF.Abs(p.Y - _at.Y) + radius <= _reach;
        bool Touches(Vector2 min, Vector2 max) => max.X >= _at.X - _reach && min.X <= _at.X + _reach && max.Y >= _at.Y - _reach && min.Y <= _at.Y + _reach;

        Spot At(double x, double y)
        {
            int i = WorldArea.Index(x), k = WorldArea.Index(y);
            foreach (ref readonly var s in CollectionsMarshal.AsSpan(_spots)) if (s.X == i && s.Y == k) return s;
            var near = _world.Near(x, y);
            int box = _boxes.Count, side = _sides.Count;
            bool ways = false;
            foreach (var area in near)
            {
                ways |= area.Rough is LandWays w && w.Reaches(x, y);
                foreach (int n in area.Near(x, y).Solids)
                    if (area.ParkedAs[n] < 0 && _world.Near(area.Solids[n]) is var b && Touches(b.Min, b.Max)) _boxes.Add(new(b.Min, b.Max, area, n));
            }
            for (int n = near.Length - 1; n >= 0; n--)
                foreach (int m in near[n].Near(x, y).Walls)
                {
                    ref readonly var w = ref near[n].Walls[m];
                    Vector2 a = w.A.From(_world._origin), b = w.B.From(_world._origin), wide = new(w.Half);
                    if (Touches(Vector2.Min(a, b) - wide, Vector2.Max(a, b) + wide)) _sides.Add(new(a, b - a, w.Half));
                }
            var spot = new Spot(i, k, near, box, _boxes.Count, side, _sides.Count, ways);
            _spots.Add(spot);
            return spot;
        }

        Built At(Terrain terrain, Vector2 p)
        {
            var (i, k) = terrain.CellOf(p, _world._origin);
            foreach (ref readonly var s in CollectionsMarshal.AsSpan(_built)) if (s.X == i && s.Y == k && s.Of == terrain) return s;
            int face = _faces.Count, wall = _walls.Count;
            terrain.Within(p, _at - new Vector2(_reach), _at + new Vector2(_reach), _world._origin, _faces, _walls);
            var built = new Built(terrain, i, k, face, _faces.Count, wall, _walls.Count);
            _built.Add(built);
            return built;
        }

        public Vector2 PushOut(Vector2 center, float radius, float height)
        {
            if (!Reaches(center, radius + Strays * 2)) return _world.PushOut(center, radius, height);
            var origin = _world._origin;
            var spot = At((double)center.X + origin.X, (double)center.Y + origin.Y);
            var at = center;
            foreach (ref readonly var b in CollectionsMarshal.AsSpan(_boxes)[spot.Box0..spot.Box1])
            {
                if (b.Area.Misses(b.Solid, height - b.Area.Rise)) continue;
                OutOf(b.Area, b.Solid, b.Min, b.Max, ref at, radius, origin);
                if (Strayed(at)) return _world.PushOut(center, radius, height);
            }
            foreach (ref readonly var s in CollectionsMarshal.AsSpan(_sides)[spot.Side0..spot.Side1])
            {
                OutOf(s.A, s.Along, s.Half, ref at, radius);
                if (Strayed(at)) return _world.PushOut(center, radius, height);
            }
            var push = at - center;
            if (push != Vector2.Zero) spot = At((double)(center + push).X + origin.X, (double)(center + push).Y + origin.Y);
            foreach (var area in spot.Areas)
            {
                var from = center + push;
                var more = Vector2.Zero;
                if (area.Terrain is { } terrain)
                {
                    var built = At(terrain, from);
                    if (built.Wall1 > built.Wall0) more = terrain.PushOut(CollectionsMarshal.AsSpan(_walls)[built.Wall0..built.Wall1], from, radius, height - area.Rise, origin, Strays, out bool strayed) is var m && !strayed ? m : new(float.NaN);
                    if (float.IsNaN(more.X)) return _world.PushOut(center, radius, height);
                }
                if (spot.Ways || more != Vector2.Zero || push != Vector2.Zero) more += area.Rough?.PushOut((double)from.X + more.X + origin.X, (double)from.Y + more.Y + origin.Y, radius, height - area.Rise) ?? Vector2.Zero;
                push += more;
                if (Strayed(center + push)) return _world.PushOut(center, radius, height);
            }
            return push;

            bool Strayed(Vector2 now) => now != center && Vector2.DistanceSquared(now, center) > Strays * Strays;
        }

        public GroundPoint GroundAt(Vector2 p, float below)
        {
            if (!Reaches(p, 0)) return _world.GroundAt(p, below);
            double x = (double)p.X + _world._origin.X, y = (double)p.Y + _world._origin.Y;
            var near = At(x, y).Areas;
            var land = Land(near, x, y, below);
            foreach (var area in near)
                if (area.Terrain is { } terrain && At(terrain, p) is var b && b.Face1 > b.Face0
                    && terrain.Under(CollectionsMarshal.AsSpan(_faces)[b.Face0..b.Face1], p, below - area.Rise, _world._origin) is { } t && t.Height + area.Rise >= land.Height) land = new(t.Height + area.Rise, Surface.Road, t.Slope);
            return land;
        }

        public Vector2 PushOut(Vector2 center, float radius) => _world.PushOut(center, radius);
        public (float Height, Surface Surface) GroundAt(Vector2 point) => _world.GroundAt(point);
    }
}
