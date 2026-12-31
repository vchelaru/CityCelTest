using CarPhysics;
using CityCelTest;
using Microsoft.Xna.Framework;
using Xunit;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCli.Tests;

/// <summary>What hits do to a vending machine, and the cans that come out of it.</summary>
public class VendingMachineTests
{
    sealed class Level : IWorld
    {
        public Flat PushOut(Flat center, float radius) => default;
        public (float, Surface) GroundAt(Flat point) => (0, Surface.Road);
    }

    static readonly Level Ground = new();

    static (Movables Things, VendingMachines Machines, Scene Scene) Make(params Placed[] machines)
    {
        CityFiles.FindRoot();
        var things = new Movables([.. machines, .. Things.Cans], Things.Kinds);
        var scene = new Scene(_ => { }, new Palette(CityFiles.Materials), new(0, 0, 1, 1), [], things);
        return (things, new VendingMachines(things, scene), scene);
    }

    static Placed Machine(float x = 0) => new("vending_red", new(x, 0), 0, 0, "red");

    static void Run(Movables things, VendingMachines machines, float seconds)
    {
        for (int i = 0; i < seconds * 60; i++)
        {
            for (int k = 0; k < 2; k++) things.Step((float)Car.Step, Ground, default);
            machines.Follow(1 / 60f);
        }
    }

    static int[] Cans(Movables things) => Enumerable.Range(0, things.Count).Where(i => things.Kind(i).Name == Things.Can && things.Place(i, default).At.Z > -100).ToArray();
    static bool Drawn(Copy c) => c.Place.Z > -1000;

    [Fact]
    public void The_harder_the_hits_the_worse_it_looks_and_the_more_cans_come_out()
    {
        List<(int Look, int Cans)> seen = [];
        foreach (float speed in new[] { .8f, 3, 9, 17 })
        {
            var (things, machines, _) = Make(Machine());
            things.Broken!(0, new(speed, 0, 0));
            Run(things, machines, 1.5f);
            seen.Add((machines.Look(0), Cans(things).Length));
            Assert.Equal(machines.CansOut, Cans(things).Length);
        }
        Assert.Equal([0, 1, 2, 3], seen.Select(s => s.Look));
        Assert.Equal((0, 24), (seen[0].Cans, seen[3].Cans));
        Assert.True(seen[1].Cans is > 0 and < 10 && seen[2].Cans > seen[1].Cans && seen[2].Cans < 24, string.Join(" ", seen));
        // and many soft ones do it too, until it is empty
        var (t, m, _) = Make(Machine());
        for (int i = 0; i < 30; i++) t.Broken!(0, new(0, 2.5f, 0));
        Run(t, m, 10);
        Assert.Equal((3, 24), (m.Look(0), Cans(t).Length));
    }

    [Fact]
    public void Cans_roll_and_come_to_rest_on_the_ground_beside_the_machine()
    {
        var (things, machines, _) = Make(Machine());
        things.Broken!(0, new(20, 0, 0));
        Run(things, machines, 1.5f);
        var cans = Cans(things);
        var at = cans.Select(i => things.Place(i, default).At).ToArray();
        Assert.True(at.Max(p => p.Length()) > 1.5f);
        Run(things, machines, 30);
        Assert.Equal(0, things.Awake);
        foreach (int i in cans)
        {
            var p = things.Place(i, default).At;
            Assert.InRange(p.Z, -.1f, .18f);                    // lying, standing, or standing on its head: then its foot is 17 cm up
            Assert.True(p.Y < 0, $"{p}: they come out of the front");
            Assert.InRange(p.Length(), .4f, 15);
        }
    }

    [Fact]
    public void One_is_drawn_once_in_its_color_and_a_restart_makes_it_whole()
    {
        var (things, machines, scene) = Make(Machine());
        var copy = new Copy(new Vector4(5, 6, 0, 0), new Vector4(3, 0, 0, 0));
        int can = Enumerable.Range(0, things.Count).First(i => things.Kind(i).Name == Things.Can);
        Assert.Equal(copy, machines.Put(0, copy, default));
        Assert.False(Drawn(machines.Put(can, copy, default)));
        foreach (float speed in new[] { 3f, 6, 17 })
        {
            things.Broken!(0, new(speed, 0, 0));
            Run(things, machines, 1);
            Assert.False(Drawn(machines.Put(0, copy, default)));
            Assert.Equal([(Things.Wrecks[machines.Look(0) - 1], copy)], scene.Machines.SelectMany(b => b.Places.Where(Drawn).Select(c => (b.Model.Name, c))));
        }
        Assert.Contains(Cans(things), i => Drawn(machines.Put(i, copy, default)));
        things.Reset();
        machines.Clear();
        Assert.Equal((0, 0), (machines.Look(0), machines.CansOut));
        Assert.Empty(Cans(things));
        Assert.Equal(copy, machines.Put(0, copy, default));
        Assert.False(Drawn(machines.Put(can, copy, default)));
        Assert.DoesNotContain(scene.Machines, b => b.Places.Any(Drawn));
        // and full
        things.Broken!(0, new(17, 0, 0));
        Run(things, machines, 1);
        Assert.Equal(24, machines.CansOut);
    }

    [Fact]
    public void Many_machines_share_the_cans_and_all_of_them_are_one_batch()
    {
        var (things, machines, scene) = Make(Enumerable.Range(0, 8).Select(i => Machine(i * 3)).ToArray());
        for (int i = 0; i < 8; i++) things.Broken!(i, new(0, 20, 0));
        Run(things, machines, 4);
        Assert.Equal(Things.Cans.Count(), machines.CansOut);
        Assert.Single(scene.Things, b => b.Batch.Model.Name == Things.Can);
        Assert.Equal(8, Enumerable.Range(0, 8).Count(i => machines.Look(i) == 3));
    }

    [Fact]
    public void Nothing_is_made_in_a_frame_while_cans_lie_and_fly()
    {
        var (things, machines, _) = Make(Machine(), Machine(3));
        for (int i = 0; i < 2; i++) things.Broken!(i, new(0, 20, 0));
        Run(things, machines, 2);
        long least = long.MaxValue;
        for (int n = 0; n < 5; n++)
        {
            long was = GC.GetAllocatedBytesForCurrentThread();
            machines.Follow(1 / 60f);
            for (int i = 0; i < things.Count; i++) machines.Put(i, default, default);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - was);
        }
        Assert.Equal(0, least);
    }

    static Func<string, string?> Value(string text) => name => text.Split(' ').FirstOrDefault(w => w.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..];

    /// <summary>What Session.cs gets of each can.</summary>
    [Fact]
    public void A_replay_puts_the_cans_where_they_were()
    {
        var (things, machines, _) = Make(Machine());
        List<(int Step, string Text)> notes = [];
        int step = 0;
        machines.Thrown = t => notes.Add((step, Things.ToText(t)));
        things.Broken!(0, new(12, 0, 0));
        for (; step < 600; step++) { things.Step((float)Car.Step, Ground, default); if (step % 2 == 1) machines.Follow(1 / 60f); }
        Assert.NotEmpty(notes);
        var again = new Movables([Machine(), .. Things.Cans], Things.Kinds);
        int next = 0;
        for (step = 0; step < 600; step++) { again.Step((float)Car.Step, Ground, default); for (; next < notes.Count && notes[next].Step == step; next++) again.Throw(Things.Thrown(Value(notes[next].Text))); }
        for (int i = 0; i < things.Count; i++) Assert.Equal(things.Place(i, default), again.Place(i, default));
    }
}
