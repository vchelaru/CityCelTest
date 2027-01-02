using CityCelTest;
using CityGen;
using Daylight;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

/// <summary>What is drawn, on a way through the real city: every copy, in the same order, as the plain way finds it (OldCulling).</summary>
public class CullingTests
{
    static readonly float[] Splits = [CelRenderer.Near, 13, 42, 130, 420];

    /// <summary>As CelRenderer aims at a picture, except that the shadow maps don't move in whole texels.</summary>
    static Sights Look(Vector3 eye, Vector3 ahead, double hour, Flat origin)
    {
        var view = Matrix.CreateLookAt(eye, eye + ahead, Vector3.UnitZ);
        var projection = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(.7f * 9 / 16), 16 / 9f, CelRenderer.Near, 20000);
        var sun = SunPath.Light(hour);
        var light = Matrix.CreateTranslation(-eye) * CelRenderer.LightSpace(sun);
        var cascades = new Vector4[CelRenderer.CascadeCount];
        for (int c = 0; c < cascades.Length; c++)
        {
            float width = Splits[c + 1] * 2.2f;
            var middle = Vector3.Transform(eye + Vector3.Normalize(ahead) * Splits[c + 1] * .75f, light);
            cascades[c] = new(middle.X, middle.Y, 1 / width, width / 2048);
        }
        return new(view * projection, eye, projection.M22 * 360, 16 / 9f, origin, light, sun, cascades, cascades.Length, false);
    }

    /// <summary>All that the renderer reads.</summary>
    static List<string> Found(Batch[] batches, ReadOnlySpan<Copy> places, float closest)
    {
        var all = new List<string> { $"closest {closest:R}" };
        for (int n = 0; n < batches.Length; n++)
        {
            var b = batches[n];
            if (b.Full > 0) { if (b.Shown > 0) all.Add($"{n} woods {b.Shown} {b.Round}"); continue; }
            for (int k = 0; k < b.ViewCount.Length; k++)
                if (b.ViewCount[k] > 0) all.Add($"{n} {b.Model.Name} view {k} {b.ViewCount[k]} {Hash(places.Slice(b.ViewStart[k], b.ViewCount[k]))}");
            // the last three of ViewCount take their triangles from the levels, too
            if (b.ViewCount.Sum() > 0) all.Add($"{n} levels {string.Join(' ', b.LodEdges)}, {string.Join(' ', b.LodTriangles)}, {string.Join(' ', b.LodReflections)} runs {(b.Model.Sections.Length > 0 ? string.Join(' ', b.Runs) : "")}");
            for (int c = 0; c < b.ShadowMaps && b.CastsShadow; c++)
                if (b.ShadowCount[c] > 0) all.Add($"{n} {b.Model.Name} shadow {c} {b.ShadowCount[c]} {Hash(places.Slice(b.ShadowStart[c], b.ShadowCount[c]))} runs {(b.Model.Sections.Length > 0 ? string.Join(' ', b.ShadowRuns[c]) : "")}");
        }
        return all;
    }

    static int Hash(ReadOnlySpan<Copy> places)
    {
        var hash = new HashCode();
        hash.AddBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(places));
        return hash.ToHashCode();
    }

    /// <summary>
    /// Marks 103 and 105: a hotel 500 m away came and went while the car drove. The offices in front of it were far enough away for their far model, which is that of
    /// 16 floors for every height and had no lower shapes, so each hid what was behind it as if it were that high.
    /// </summary>
    [Fact]
    public void What_is_seen_above_a_low_building_far_away_is_drawn()
    {
        CityFiles.FindRoot();
        CelModel office = new(null, CityFiles.Model("office_160x16a"), Folder.Materials), far = new(null, CityFiles.Model("far_office_160x16a"), Folder.Materials);
        CelModel house = new(null, CityFiles.Model("zakkyo_48x9"), Folder.Materials);
        Batch offices = new(office, new Copy[2], true, moves: true) { Far = far }, high = new(house, new Copy[1], true, moves: true), low = new(house, new Copy[1], true, moves: true);
        Batch[] batches = [offices, high, low];
        Culling culling = new();
        culling.MakeRoom(batches.Sum(b => b.Places.Length));
        // a high office close by fills a part of the picture, so that the culling looks for what is hidden at all. 300 m ahead stands one of six floors,
        // and behind its middle a house of nine and one of two, above the ground, which hides nothing in this world
        offices.Move(0, new(new Vector4(20, 4, 0, 0)), default);
        offices.Move(1, new(new Vector4(300, -20, 0, 0), new(1, 0, Tall.Lower("office_160x6a"), 0)), default);
        high.Move(0, new(new Vector4(335, -12.7f, 5, MathF.PI / 2)), default);
        low.Move(0, new(new Vector4(335, -12.7f, 5, MathF.PI / 2), new(1, 0, Tall.Lower("zakkyo_48x2"), 0)), default);
        culling.Find(batches, Look(new(0, 0, 10), Vector3.UnitX, 14, default), null, null);
        Assert.Equal(1, offices.ViewCount[CelRenderer.FarBand]);                          // the low one, with its far model
        Assert.Equal(0, low.ViewCount.Sum());                                             // its walls hide what is behind them
        Assert.Equal(1, high.ViewCount.Sum());
        // what a mark says about the two
        Assert.Equal(["zakkyo_48x9:3"], culling.Draws(batches, new(335, -12.7f, 5)));
        Assert.Equal(["office_160x16a:3"], culling.Draws(batches, new(300, -20, 0)));
    }

    /// <summary>A delivery truck close behind the car held the camera, and its sides hid the car and the road.</summary>
    [Fact]
    public void A_vehicle_that_the_eye_is_in_is_left_out_with_its_wheels_but_keeps_its_shadow()
    {
        CityFiles.FindRoot();
        CelModel body = new(null, CityFiles.Model("carbody_boxtruck"), Folder.Materials), wheel = new(null, CityFiles.Model("wheel_boxtruck"), Folder.Materials);
        Batch own = new(body, new Copy[1], true, moves: true) { Own = true }, trucks = new(body, new Copy[2], true, moves: true), wheels = new(wheel, new Copy[8], true, moves: true);
        Batch lamps = new(body, new Copy[2], false, moves: true) { Tinted = Tinted.Lamp };
        Batch[] batches = [own, trucks, wheels, lamps];
        Culling culling = new();
        culling.MakeRoom(batches.Sum(b => b.Places.Length));
        var origin = new Flat(4096, -8192);
        var mirror = new SmallPicture(null!, _ => { }, null, 200, []);
        // the eye looks along the trucks, 1 m above the ground. One truck drives far ahead, and the nose of the other is so far ahead of the eye
        void Truck(float nose)
        {
            for (int t = 0; t < 2; t++)
            {
                float x = t == 0 ? nose - body.Box.Max.X : 30;
                trucks.Move(t, new(new Vector4(x, 0, 0, 0)), origin);
                lamps.Move(t, trucks.Places[t], origin);
                for (int w = 0; w < 4; w++) wheels.Move(t * 4 + w, new(new Vector4(x + (w < 2 ? 1.8f : -1.8f), w % 2 == 0 ? .8f : -.8f, .4f, 0)), origin);
            }
            own.Move(0, new(new Vector4(9, 0, 0, 0)), origin);
        }
        (int Own, int Trucks, int Wheels, int Lamps) See(SmallPicture? small = null)
        {
            culling.Find(batches, Look(new(0, 0, 1), Vector3.UnitX, 14, origin), null, small);
            return (own.ViewCount.Sum(), trucks.ViewCount.Sum(), wheels.ViewCount.Sum(), lamps.ViewCount.Sum());
        }
        float length = body.Box.Max.X - body.Box.Min.X;
        Truck(length + 4);                                                // all of it is ahead
        Assert.Equal((1, 2, 8, 2), See());
        Truck(4);
        Assert.Equal((1, 1, 4, 1), See());
        foreach (var b in new[] { trucks, wheels })
            Assert.Contains(Enumerable.Range(0, b.ShadowMaps), c => culling.Places.AsSpan(b.ShadowStart[c], b.ShadowCount[c]).ToArray().Any(p => p.Place.X < 5));

        // its tail creeps back and forth where it comes and goes: it changes once each way
        string Creep(SmallPicture? small, float from, float to)
        {
            string seen = "";
            for (int i = 0; i <= 60; i++)
            {
                Truck(length + MathHelper.Lerp(from, to, i / 60f) + (i % 2 == 0 ? .05f : -.05f));
                char now = See(small).Trucks == 2 ? 'y' : 'n';
                if (seen.Length == 0 || seen[^1] != now) seen += now;
            }
            return seen;
        }
        Assert.Equal("yn", Creep(null, 1, -1));
        Assert.Equal("ny", Creep(null, -1, 1));

        // the mirror shows one that is as close as when it touches the car, whatever the large picture does
        Truck(length + .3f);
        Assert.Equal((1, 1, 4, 1), See());
        Assert.Equal((1, 2, 8, 2), See(mirror));
        Assert.Equal((1, 1, 4, 1), See());
        Assert.Equal("yn", Creep(mirror, 1, -1));
    }

    [Fact]
    public void What_is_drawn_on_a_way_through_the_city_is_what_the_plain_way_finds()
    {
        CityFiles.FindRoot();
        var source = new CitySource(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
        using var around = new Surroundings(source, new Palette(CityFiles.Materials), true, null, null, _ => { });
        CelModel body = new(null, CityFiles.Model("carbody"), Folder.Materials), wheel = new(null, CityFiles.Model("wheel"), Folder.Materials);
        Batch cars = new(body, new Copy[40], true, moves: true) { GlintStrength = 1 }, wheels = new(wheel, new Copy[160], true, moves: true);
        Culling culling = new();
        PlainCulling plain = new();
        var hub = source.Ask(0).Result.Region.Plan.Hubs.Find(h => h.Name == "Tenjin")!;
        var avenue = new Flat((float)hub.X - 5.3f, (float)hub.Y - 190);
        int frame = 0, copies = 0, fronts = 0, hidden = 0, fading = 0, worlds = 0, lines = 0;
        Batch[]? last = null;

        void Frame(Flat at, float height, Vector3 ahead, double hour)
        {
            around.Need(new(at, 0), new(at, 0), false);
            if (last != around.Now!.Batches) worlds++;
            last = around.Now.Batches;
            var origin = CarPhysics.Car.Near(at);
            // traffic on both sides of the avenue, some of it tipped, and one car that was just pushed over
            for (int i = 0; i < cars.Count; i++)
            {
                var place = avenue + new Flat(i % 2 * 9, i * 14 + frame * (i % 2 == 0 ? 1.7f : -1.3f)) - origin;
                float ground = around.Now.World.GroundAt(place + origin).Height, turn = i % 2 == 0 ? MathF.PI / 2 : -MathF.PI / 2;
                cars.Move(i, new Copy(new Vector4(place.X, place.Y, ground, turn), new Vector4(i % 5, 0, 0, i % 3 * .02f), i == 7 && frame > 5 ? 1.2f : i % 4 * .01f), origin);
                for (int w = 0; w < 4; w++) wheels.Move(i * 4 + w, new Copy(new Vector4(place.X + (w % 2 - .5f) * 1.5f, place.Y + (w / 2 - .5f) * 2.5f, ground + .3f, turn), new Vector4(0, 0, 0, frame * .3f)), origin);
            }
            Batch[] batches = [.. last, cars, wheels];
            int room = batches.Sum(b => b.Full > 0 ? 0 : b.Places.Length);
            culling.MakeRoom(room);
            plain.MakeRoom(room);
            var eye = new Vector3(at.X - origin.X, at.Y - origin.Y, around.Now.World.GroundAt(at).Height + height);
            // one square of far woods is looked at in each picture, so that both ways would look at different ones
            foreach (var b in batches)
            {
                b.Sight?.Look(eye + new Vector3(origin, 0));
                foreach (var s in b.Sights ?? []) s.Look(eye + new Vector3(origin, 0));
            }
            var now = Look(eye, ahead, hour, origin);
            foreach (var b in batches) b.Left = 1;
            plain.Find(batches, now, null, null);
            var expected = Found(batches, plain.Places, plain.Closest);
            copies += plain.Count;
            fronts += plain.LeftOver;
            hidden += plain.LeftOut;
            fading += batches.Sum(b => b.ViewCount[^1] + b.ViewCount[^2] + b.ViewCount[^3]);
            foreach (var b in batches) b.Left = 1;                        // the first way took some of it
            culling.Find(batches, now, null, null);
            var found = Found(batches, culling.Places, culling.Closest);
            // or they would be drawn after everything else, and what is behind them would be colored first
            foreach (var b in batches.Where(b => b.Sources.Length > 1))
                for (int k = 0; k < b.Near.Length; k++) if (b.ViewCount[k] > 0) Assert.Equal(b.Sources.Min(s => s.Near[k]), b.Near[k]);
            foreach (var (e, f) in expected.Zip(found)) Assert.True(e == f, $"picture {frame}: {f}, and it should be {e}");
            Assert.Equal(expected.Count, found.Count);
            // the batches that share their outlines have those copies once more, level by level, see LineKin
            foreach (var b in batches.Where(b => b.Outlined is { Length: > 0 }))
                for (int k = 0; k < b.LineCount.Length; k++) Assert.Equal(b.Outlined!.Sum(o => o.ViewCount[k]), b.LineCount[k]);
            lines += culling.Lines;
            Assert.Equal(plain.Count - plain.LeftOver, culling.Count - culling.Lines);
            frame++;
        }

        for (int i = 0; i < 24; i++) Frame(avenue + new Flat(MathF.Sin(i) * 2, i * 15), 2.5f, new(MathF.Sin(i * .4f) * .5f, 1, -.05f), 14);
        Frame(avenue + new Flat(200, 100), 90, new(-1, .3f, -.6f), 16.8);                 // the free camera, a low sun
        Frame(avenue + new Flat(200, 100), 90, new(.2f, -1, -.3f), 16.8);
        var north = Countryside.Start.Position + Countryside.InCity;                      // a jump on the map, to where other areas load
        for (int i = 0; i < 6; i++) Frame(north + new Flat(0, i * 20), 2, new(MathF.Sin(i), MathF.Cos(i), 0), 14);
        for (int i = 0; i < 4; i++) Frame(avenue + new Flat(0, 100 + i * 7), 2.5f, new(0, i % 2 == 0 ? 1 : -1, 0), 14);
        Assert.True(worlds >= 3, $"{worlds} worlds");
        Assert.True(fronts > 100, $"{fronts} shop fronts");
        Assert.True(hidden > 10000, $"{hidden} copies behind walls");
        Assert.True(copies > 100000 && fading > 100, $"{copies} copies, {fading} that change");
        Assert.True(lines > 500, $"{lines} copies whose outlines another batch draws");
    }

    /// <summary>
    /// A building changes to its far model where what that model leaves out is as small in the picture as at 250 m in one 720 pixels high, for which the
    /// far models were made: a larger picture changes later, and one with more pixels for each of the window up to one for one: beyond that they are mixed into the window's. At a fixed 250 m the ribs of a roof were pixels wide at 3840 x 2089 and came all at once (mark 150).
    /// A small or soft picture keeps the 250 m.
    /// </summary>
    [Theory]
    [InlineData(720, .5f)]
    [InlineData(720, 1f)]
    [InlineData(1080, .5f)]
    [InlineData(1080, 1f)]
    [InlineData(1080, 2f)]
    [InlineData(2089, .5f)]
    [InlineData(2089, 1f)]
    public void A_building_changes_to_its_far_model_by_the_pixels_it_is_drawn_with(int height, float sharpness)
    {
        CityFiles.FindRoot();
        CelModel house = new(null, CityFiles.Model("zakkyo_48x9"), Folder.Materials), far = new(null, CityFiles.Model("far_zakkyo_48x9"), Folder.Materials);
        Batch houses = new(house, new Copy[1], true, moves: true) { Far = far };
        Batch[] batches = [houses];
        Culling culling = new();
        culling.MakeRoom(1);
        var look = Look(new(0, 0, 10), Vector3.UnitX, 14, default);
        float perMeter = look.PixelsPerMeter * height / 720;
        look = look with { PixelsPerMeter = perMeter, Farther = CelRenderer.Farther(perMeter, sharpness) };
        const float made = 720 / 2 * (16 / 9f / .7f) / 250;               // pixels for a meter at 250 m in the picture the far models were made for
        float changes = 0;
        for (float away = 100; away < 2000 && changes == 0; away += 5)
        {
            houses.Move(0, new(new Vector4(away, 0, 0, 0)), default);
            culling.Find(batches, look, null, null);
            Assert.Equal(1, houses.ViewCount.Sum());
            if (houses.ViewCount[CelRenderer.FarBand] == 1) changes = away - houses.Radius;
        }
        float drawn = perMeter * Math.Min(sharpness, 1) / changes;                     // pixels for a meter where the far model takes over
        Assert.InRange(changes, 245, float.MaxValue);
        Assert.InRange(drawn, 0, made * 1.03f);
        if (perMeter * Math.Min(sharpness, 1) >= look.PixelsPerMeter * 720 / height) Assert.InRange(drawn, made * .97f, made * 1.03f);       // and no later than it has to
    }
}
