using Xunit;

namespace CityCli.Tests;

/// <summary>A job that repeats, in a made-up town: nothing in the game knows the tofu shop. The order "job" plays it with the real keys and then with the gamepad.</summary>
public class JobRunTests(Xunit.Abstractions.ITestOutputHelper output)
{
    /// <summary>places: more of them, each a line of the plan.</summary>
    internal static Folder Town(string places = "")
    {
        var f = new Folder(Folder.Plan[..Folder.Plan.IndexOf("hub Beta")] + """
            place flowers on Side at 20 west
            place inn on Back at 100 north
            place cafe on Back at 20 north

            """ + places);
        f.Write("talks/flowers.txt", """
            talk sweeping
            Mika: We're closed. Come back in the morning!
            spot flowers
              place flowers
              radius 6
              action Take flowers
              name Mika's Flowers
              hours 7:00 to 18:00
              closed sweeping until 20:00
              plays roses
            """);
        f.Write("quests/roses.csv", """
            point,place,action,who,details
            begin,flowers,start,,Roses
            ,,open,,every time
            ,,refuse,Mika,damage from 40: Not in that car!
            ,inn,customer,,the Old Inn
            ,cafe,customer,,Cafe Blue
            ,flowers,say,Mika,Take these to {customer}. They pay {pay}.
            ,,carries,,small
            go,{customer},drive,,Bring the roses to {customer}
            there,,say,{customer},Lovely!
            ,,pay,,by the minute
            ,,end,,
            """);
        return f;
    }

    [Fact]
    public void A_job_is_offered_with_its_pay_pays_it_and_refuses_a_wreck_and_a_closed_hour()
    {
        using var f = Town();
        var told = f.Draw("job");
        output.WriteLine(told.Text);
        Assert.True(told.Code == 0, told.Text);
        var said = told.Text.Split('\n').Select(l => l.Split(": ", 2)).Where(l => l.Length == 2).GroupBy(l => l[0]).ToDictionary(g => g.Key, g => g.First()[1]);
        long all = 0;
        foreach (var with in new[] { "Enter", "A" })
        {
            var offer = System.Text.RegularExpressions.Regex.Match(said[$"{with} the offer"], @"^Roses \| (¥[\d,]+) \| \[Yes\] \| \[No\];");     // one number: what this delivery pays
            Assert.True(offer.Success, said[$"{with} the offer"]);
            string pay = offer.Groups[1].Value;
            Assert.Matches($"Take these to (the Old Inn|Cafe Blue). They pay {pay}\\.", said[$"{with} the load"]);
            Assert.Equal($"paid {pay.Replace("¥", "").Replace(",", "")}", said[with]);
            Assert.Matches($@"^none; shows ¥\S+ \+¥{all += long.Parse(pay[1..].Replace(",", ""))}$", said[$"{with} the wrap-up"]);          // a job's only sign is the gain in the money plate: the number of the offer, on top of one that still stands there
        }
        Assert.Contains("carries Small", said["A the drive"]);
        Assert.Contains("Not in that car!", said["dented without money"]);
        Assert.Equal("no quest", said["after it"]);
        Assert.Contains("[Enter] Take flowers", said["offered again in the same circle"]);
        Assert.Contains("closing: Enter: talk Mika: We're closed.", told.Text);
        Assert.StartsWith("hint Mika's Flowers: open 7:00 to 18:00", said["closed"]);           // and no key: nobody is there
    }

    [Fact]
    public void Talk_says_without_a_game_what_a_job_pays_when_it_is_open_and_what_a_dent_does()
    {
        using var f = Town();
        var told = f.Run("talk", "roses", "--damage", "39,40");
        output.WriteLine(told.Text);
        Assert.True(told.Code == 0, told.Text);
        Assert.Contains("open 7:00 to 18:00", told.Text);
        Assert.Contains("until 20:00, Mika: We're closed.", told.Text);
        Assert.Matches(@"the Old Inn \(inn\): ¥[\d,]+0 for \d+ m, \d+ s at 40 km/h", told.Text);
        Assert.Contains("Cafe Blue (cafe): ¥", told.Text);
        Assert.Contains("damage 39 %, with the money for the repair: begins", told.Text);
        Assert.Contains("damage 40 %, without the money for the repair: refused: Not in that car!", told.Text);
        Assert.DoesNotContain("no spot starts it", f.Run("talk").Text);
    }

    /// <summary>Issue 112: a count of deliveries, a row that is said once, the paint of the car, a hiring that a car in that paint skips, and the second shop on the map once it was named.</summary>
    [Fact]
    public void Ten_deliveries_bring_a_hint_once_and_a_second_job_that_wants_the_car_in_its_paint()
    {
        using var f = Town("place pies on Main at 110 north\nplace paint on Back at 60 north\n");
        f.Write("quests/roses.csv", File.ReadAllText(Path.Combine(f.Root, "quests", "roses.csv")).Replace(",flowers,say,Mika,Take these to {customer}. They pay {pay}.",
            ",flowers,say once,Mika,times roses from 10: Riku's Pies is looking for drivers.\n,,say once,Mika,times roses from 10: It's on Main.\n,flowers,say,Mika,Take these to {customer}. They pay {pay}."));
        f.Write("talks/pies.txt", """
            spot pies
              place pies
              radius 6
              action Deliver pies
              name Riku's Pies
              plays pies
              if hire done
            spot wanted
              place pies
              sign job
              name Riku's Pies
              if times roses from 11 and not hire done
            """);
        f.Write("quests/hire.csv", """
            point,place,action,who,details
            begin,pies,start,,Drivers wanted
            ,,open,,times roses from 10
            ,,end if,,the car is Pizza blue: pies
            ,,say,Riku,Every car of mine is blue. Come back in Pizza blue!
            go,paint,drive,,To the paint shop
            ,,end,,
            """);
        f.Write("quests/pies.csv", """
            point,place,action,who,details
            begin,pies,start,,Pies
            ,,open,,"after hire, every time"
            ,,refuse,Riku,the car isn't Pizza blue: That's not my blue.
            ,inn,customer,,the Old Inn
            ,cafe,customer,,Cafe Blue
            ,pies,say once,Riku,That's my blue! The job is yours.
            ,,say,Riku,A pie for {customer}.
            go,{customer},drive,,Bring the pie to {customer}
            there,,say,{customer},Thanks!
            ,,pay,,by the minute
            ,,end,,
            """);
        var told = f.Draw("hired");
        output.WriteLine(told.Text);
        Assert.True(told.Code == 0, told.Text);
        string Names(string text) => System.Text.RegularExpressions.Regex.Replace(text, "the Old Inn|Cafe Blue", "X");
        string Pays(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"¥[\d,]+", "¥");
        const string load = "Mika: Take these to X. They pay ¥.; drive Bring the roses to X", shops = "Mika's Flowers as job", pie = "Riku: A pie for X.; drive Bring the pie to X";
        Assert.Equal($"""
            delivery 1: {load}
            map before delivery 10: {shops}
            delivery 10: {load}
            map before delivery 11: {shops}
            delivery 11: Mika: Riku's Pies is looking for drivers. | Mika: It's on Main. | {load}
            map before delivery 12: {shops}, Riku's Pies as job
            delivery 12: {load}
            done 12 times
            at the second shop before the hiring: Drivers wanted | [Yes] | [No]
            the hiring: Riku: Every car of mine is blue. Come back in Pizza blue!; drive To the paint shop
            map after the hiring: {shops}, Riku's Pies as job
            in another paint, Plain red: Riku: That's not my blue.; and it is over; done 0 times
            painted Pizza blue: True, Pizza blue
            in that paint: Riku: That's my blue! The job is yours. | {pie}; done 1 times
            in that paint again: {pie}; done 2 times
            """, Pays(Names(told.Text)));
    }
}
