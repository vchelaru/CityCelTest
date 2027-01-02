using System.Numerics;
using CityCelTest;
using CityGen;
using Stories;
using Xunit;

public class StoryTests
{
    static Vector2? Place(string text) => text switch { "here" => new(0, 0), "there" => new(1000, 5000), _ => null };
    static StoryBook Book(string text) => StoryBook.Parse([("talks/test.txt", text)], Place);
    static string Mistakes(string text) => Assert.Throws<FormatException>(() => Book(text)).Message;

    const string Errand = """
        quest milk: Fresh milk
        step buy: Buy the milk
        step bring: Bring it home
          place there
          radius 10
        quest cat: The lost cat
        step find: Find the cat
        talk begin
        A: Milk, please.
        ? Sure -> yes
        ? Never -> end
        ? As always -> yes if helped
        part yes
        start milk
        set helped
        A: Thanks!
        """;

    /// <summary>Everything that is said until the talk ends, with these choices.</summary>
    static string Play(Story story, params int[] picks)
    {
        var said = new List<string>();
        int pick = 0;
        for (int i = 0; story.Talk != null; i++)
        {
            Assert.True(i < 1000, "it doesn't end");
            said.Add((story.Speaker + " " + story.Text).Trim());
            if (story.Choices.Count == 0) story.Next();
            else if (pick < picks.Length) story.Pick(picks[pick++]);
            else break;
        }
        return string.Join(" | ", said);
    }

    [Fact]
    public void A_choice_leads_to_its_part_and_the_part_ends_the_talk()
    {
        var story = new Story(Book("talk t\nA: One\n? Left -> left\n? On -> next\nA: Two\npart left\nA: Three\npart other\nA: Never"));
        story.Start("t");
        Assert.Equal(["Left", "On"], story.Choices);
        story.Next();                                         // a question is not passed over
        Assert.Equal("One", story.Text);
        Assert.Equal("A One | A Three", Play(story, 0));
        story.Start("t");
        Assert.Equal("A One | A Two", Play(story, 1));
    }

    [Fact]
    public void A_choice_with_an_if_is_only_there_when_it_holds_and_leads_where_it_says()
    {
        var story = new Story(Book(Errand));
        story.Start("begin");
        Assert.Equal(["Sure", "Never"], story.Choices);
        Play(story, 0);
        story.Start("begin");
        Assert.Equal(["Sure", "Never", "As always"], story.Choices);
        Assert.Equal("A Milk, please. | A Thanks!", Play(story, 2));
    }

    [Theory]
    [InlineData("milk new", "new")]
    [InlineData("milk offered", "offered")]
    [InlineData("milk active", "active bring")]
    [InlineData("milk at buy", "active")]
    [InlineData("milk at bring", "bring")]
    [InlineData("milk done", "done")]
    [InlineData("milk failed", "failed")]
    [InlineData("not milk active", "new offered done failed")]
    [InlineData("milk active and helped", "")]
    [InlineData("milk active and not helped", "active bring")]
    public void A_condition_holds_in_these_states_only(string condition, string states)
    {
        foreach (var (state, how) in new[] { ("new", ""), ("offered", "offer milk"), ("active", "start milk"), ("bring", "start milk\nadvance milk"), ("done", "start milk\nfinish milk"), ("failed", "start milk\nfail milk") })
        {
            var story = new Story(Book($"{Errand}\ntalk do\n{how}\nA: Hm\ntalk ask\ngo yes if {condition}\nA: No\npart yes\nA: Yes"));
            story.Start("do");
            Play(story);
            story.Start("ask");
            Assert.Equal(states.Split(' ').Contains(state) ? "A Yes" : "A No", Play(story));
        }
    }

    [Fact]
    public void A_quest_goes_through_its_steps_and_is_done_after_the_last()
    {
        var story = new Story(Book(Errand + "\ntalk on\nadvance milk\nA: On"));
        var milk = story.Book.Quests[0];
        void Say(string talk) { story.Start(talk); Play(story, 0); }
        Say("on");
        Assert.Equal(QuestState.None, story.State("milk"));                    // it hasn't begun
        Say("begin");
        Assert.Equal(("Buy the milk", milk), (story.Active(milk)!.Text, story.Current));
        Say("on");
        Assert.Equal(("Bring it home", new Vector2(1000, 5000)), (story.Active(milk)!.Text, story.Active(milk)!.Place!.Value));
        Say("on");
        Assert.Equal((QuestState.Done, null, milk), (story.State("milk"), story.Current, story.Over));
        Say("begin");
        Assert.Equal(QuestState.Done, story.State("milk"));                    // what is done stays done
    }

    [Fact]
    public void A_quest_that_failed_can_begin_again_from_its_first_step()
    {
        var story = new Story(Book(Errand + "\ntalk lose\nadvance milk\nfail milk\nA: Oh"));
        story.Start("begin");
        Play(story, 0);
        story.Start("lose");
        Assert.Equal(QuestState.Failed, story.State("milk"));
        Play(story);
        story.Start("begin");
        Play(story, 0);
        Assert.Equal("buy", story.Active(story.Book.Quests[0])!.Name);
    }

    [Fact]
    public void The_quest_that_changed_last_shows_until_another_is_chosen_or_it_is_over()
    {
        var story = new Story(Book(Errand + "\ntalk both\nstart milk\nstart cat\nA: Two\ntalk found\nfinish cat\nA: Miau"));
        var (milk, cat) = (story.Book.Quests[0], story.Book.Quests[1]);
        story.Start("both");
        Assert.Equal(cat, story.Current);
        story.Follow(milk);
        Assert.Equal(milk, story.Current);
        story.Follow(cat);
        Play(story);
        story.Start("found");
        Assert.Equal(milk, story.Current);
    }

    const string Stops = """
        talk hello
        A: Hello
        spot a
          place here
          radius 6
          starts hello
          if not later
        radio call
        B: Drive on
        spot b
          place there
          radius 20
          driving
          starts call
        talk never
        set later
        A: Bye
        """;

    [Fact]
    public void A_talk_at_a_spot_starts_only_with_Enter_in_the_circle()
    {
        var story = new Story(Book(Stops));
        story.Drive(new(5, 0), 3);
        Assert.Null(story.Enter());                           // too fast
        Assert.Equal(("a", false), (story.Inside!.Name, story.SlowEnough));
        story.Drive(new(7, 0), 0);
        Assert.Null(story.Inside);
        Assert.Null(story.Enter());                           // outside
        Assert.Equal("a", Assert.Single(story.Shown).Name);
        for (int i = 0; i < 100; i++) story.Drive(new(5, 0), 0);
        Assert.Null(story.Talk);
        Assert.Equal("a", story.Enter()!.Name);
        Assert.Equal("hello", story.Talk!.Name);
        Assert.Null(story.Enter());
        Play(story);
        story.Start("never");
        Play(story);
        story.Drive(new(0, 0), 0);
        Assert.Null(story.Enter());                           // its if doesn't hold any more
        Assert.Empty(story.Shown);
    }

    [Fact]
    public void A_spot_on_another_level_starts_nothing()
    {
        var story = new Story(Book(Stops)) { Reaches = _ => false };
        story.Drive(new(0, 0), 0);
        Assert.Null(story.Enter());
        Assert.NotEmpty(story.Shown);
    }

    [Theory]
    [InlineData(13, 15, true)]                                // 3 m outside of the circle
    [InlineData(-9, 0, true)]
    [InlineData(0, 60, false)]
    [InlineData(16, 15, false)]
    public void A_step_goes_on_by_itself_when_the_car_is_slow_and_about_there(float away, float kmh, bool done)
    {
        var story = new Story(Book(Errand + "\ntalk on\nadvance milk\nA: On"));
        story.Start("begin");
        Play(story, 0);
        story.Start("on");
        Play(story);
        story.Drive(new(1000 + away, 5000), kmh / 3.6f);
        Assert.Equal(done ? QuestState.Done : QuestState.Active, story.State("milk"));
        Assert.Null(story.Enter());
    }

    [Fact]
    public void The_talk_of_a_step_runs_once_for_each_visit_and_a_driver_who_is_too_fast_hears_of_it_early()
    {
        var story = new Story(Book(Errand.Replace("  place there", "  place there\n  starts drop\n  action Drop it").Replace("step buy: Buy the milk\n", "") + "\ntalk drop\nA: One\nA: Two"));
        story.Start("begin");
        Play(story, 0);
        story.Drive(new(1030, 5000), 60 / 3.6f);
        Assert.Equal(("Drop it", false), (story.Inside!.Action, story.SlowEnough));
        story.Drive(new(1013, 5000), 4);
        Assert.Null(story.Enter());
        Assert.Equal("One", story.Text);
        Play(story);
        for (int x = 13; x > -17; x--) story.Drive(new(1000 + x, 5000), 4);
        Assert.Null(story.Talk);
    }

    [Fact]
    public void A_radio_starts_while_driving_past_and_waits_while_a_talk_runs()
    {
        var story = new Story(Book(Stops));
        story.Drive(new(1015, 5000), 30);
        Assert.True(story.Talk!.Radio);
        story.Start("hello");
        Assert.Equal("call", story.Talk.Name);
        story.Next();
        Assert.Equal("hello", story.Talk!.Name);
    }

    [Fact]
    public void A_spot_across_the_edge_of_its_square_is_found()
    {
        foreach (var way in new Vector2[] { new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(.7f, .7f), new(-.7f, -.7f) })
        {
            var story = new Story(Book(Stops.Replace("radius 6", "radius 60")));
            story.Drive(way * 59, 0);
            Assert.Equal("a", story.Inside?.Name);
        }
    }

    [Fact]
    public void The_place_of_a_step_does_nothing_before_the_step()
    {
        var story = new Story(Book(Errand + "\ntalk on\nadvance milk\nA: On"));
        story.Drive(new(1000, 5000), 0);
        Assert.Equal(QuestState.None, story.State("milk"));
        story.Start("begin");
        Play(story, 0);
        story.Start("on");
        Play(story);
        story.Drive(new(1000, 5009), 0);
        Assert.Equal(QuestState.Done, story.State("milk"));
    }

    [Fact]
    public void Code_can_ask_a_question_of_its_own()
    {
        var story = new Story(StoryBook.Empty);
        int picked = -1;
        Assert.True(story.Ask("Garage", "Which one?", ["Slow", "Fast", "Van"], i => { picked = i; Assert.Null(story.Talk); }));
        Assert.False(story.Ask("Garage", "Again?", ["Yes", "No"], _ => { }));
        Assert.Equal(["Slow", "Fast", "Van"], story.Choices);
        story.Pick(1);
        Assert.Equal((1, null), (picked, story.Talk));
    }

    [Fact]
    public void New_files_keep_the_quests_and_begin_the_talk_that_runs_again()
    {
        var story = new Story(Book(Errand + "\ntalk long\nA: One\nA: Two"));
        story.Start("begin");
        Play(story, 0);
        story.Start("long");
        story.Next();
        story.Book = Book(Errand.Replace("Buy the milk", "Buy two bottles") + "\ntalk long\nA: Uno\nA: Two");
        Assert.Equal("Uno", story.Text);
        Assert.Equal("Buy two bottles", story.Active(story.Current!)!.Text);
    }

    [Fact]
    public void Driving_makes_no_garbage()
    {
        var story = new Story(Book(Stops));
        story.Drive(new(30, 0), 9);
        Assert.Equal(0, Allocations.Least(() => { for (int i = 0; i < 1000; i++) story.Drive(new(30, i % 9), 9); }));
    }

    // ------------------------------------------------------------ mistakes in the files
    /// <summary>However the quest ends, the car carries nothing then.</summary>
    [Theory]
    [InlineData("finish")]
    [InlineData("fail")]
    [InlineData("advance")]
    public void A_step_says_what_the_car_carries_until_it_is_over(string end)
    {
        var story = new Story(Book($"""
            quest q: Q
            step fetch: Fetch it
            step bring: Bring it
              place there
              carries medium
            quest more: More
            step bring: Bring it
              carries large
            talk take
            A: Go
            start q
            A: Here
            advance q
            talk both
            start more
            A: And this
            finish more
            talk ends
            {end} q
            A: Done
            """));
        story.Start("take");
        story.Next();
        Assert.Equal(("q", null), (story.Current!.Name, story.Carries));
        story.Next();
        Assert.Equal(LoadSize.Medium, story.Carries);
        story.Start("both");
        Assert.Equal(LoadSize.Large, story.Carries);
        story.Next();
        Assert.Equal(LoadSize.Medium, story.Carries);
        story.Start("ends");
        Assert.Null(story.Carries);
    }

    [Theory]
    [InlineData("A: Hi", 1, "belongs to nothing yet")]
    [InlineData("talk\nA: Hi", 1, "needs a name")]
    [InlineData("talk two words\nA: Hi", 1, "is no name")]
    [InlineData("talk t\nA: Hi\ntalk t\nA: Hi", 3, "another talk")]
    [InlineData("talk t", 1, "nobody says anything")]
    [InlineData("talk t\nA:", 2, "A says nothing")]
    [InlineData("talk t\nA name that is much too long: Hi", 2, "at most 24 fit")]
    [InlineData("talk t\npart a\nA: Hi", 2, "before its first part")]
    [InlineData("talk t\nA: Hi\npart a\nA: Ho\npart a\nA: Ha", 5, "another part a")]
    [InlineData("talk t\nA: Hi\npart end\nA: Ho", 3, "no part can have the name end")]
    [InlineData("talk t\nA: Hi\nshout loud", 3, "'shout' is unknown")]
    [InlineData("talk t\nA: Hi\ngo away", 3, "no part 'away'")]
    [InlineData("talk t\nA: Hi\n? One -> end", 2, "has 1 choice:")]
    [InlineData("talk t\nA: Hi\n? 1 -> end\n? 2 -> end\n? 3 -> end\n? 4 -> end\n? 5 -> end", 2, "has 5 choices")]
    [InlineData("talk t\n? One -> end\nA: Hi", 2, "right below what somebody says")]
    [InlineData("talk t\nA: Hi\n? One\n? Two -> end", 3, "say where this choice leads")]
    [InlineData("talk t\nA: Hi\n? One -> on\n? Two -> end", 3, "no part 'on'")]
    [InlineData("talk t\nA: Hi\n? One -> end if x\n? Two -> end if x\nset x", 2, "every choice of this line has an if")]
    [InlineData("talk t\nA: Hi\ngo end if happy", 3, "no talk ever sets 'happy'")]
    [InlineData("talk t\nA: Hi\nclear happy", 3, "no talk ever sets 'happy'")]
    [InlineData("talk t\nA: Hi\ngo end if milk active", 3, "no quest 'milk'")]
    [InlineData("talk t\nA: Hi\nstart milk", 3, "no quest 'milk'")]
    [InlineData("talk t\nA: Hi\ngo end if q\nquest q: Q\nstep s: S", 3, "say in which state")]
    [InlineData("talk t\nA: Hi\ngo end if q open\nquest q: Q\nstep s: S", 3, "is no state of a quest")]
    [InlineData("talk t\nA: Hi\ngo end if q at x\nquest q: Q\nstep s: S", 3, "has no step 'x'")]
    [InlineData("talk t\nA: Hi\nadvance q x\nquest q: Q\nstep s: S", 3, "has no step 'x'")]
    [InlineData("quest q\nstep s: S", 1, "write quest <name>: <text>")]
    [InlineData("quest q: Q", 1, "has no step")]
    [InlineData("quest q: Q\nstep s: S\nstep s: S", 3, "another step s")]
    [InlineData("quest q: Q\nstep s: S\nquest q: Q\nstep s: S", 3, "another quest q")]
    [InlineData("quest q: Q\nstep s: This is a very long thing to do, which would never fit into its box", 2, "at most 60 fit")]
    [InlineData("quest q: Q\nstep s: S\n  place nowhere", 3, "no place 'nowhere'")]
    [InlineData("quest q: Q\nstep s: S\n  radius 9", 2, "step s has no place")]
    [InlineData("quest q: Q\nstep s: S\n  carries much", 3, "'much' is no size")]
    [InlineData("quest q: Q\nstep s: S\n  carries small\n  carries large", 4, "carries is there twice")]
    [InlineData("spot s\n  place here", 1, "starts nothing")]
    [InlineData("spot s\n  place here\n  starts t", 3, "no talk or radio 't'")]
    [InlineData("spot s\n  place here\n  radius 500\n  starts t\ntalk t\nA: Hi", 3, "from 3 to 60")]
    [InlineData("spot s\n  place here\n  driving\n  starts t\ntalk t\nA: Hi", 1, "only a radio can start while driving")]
    [InlineData("spot s\n  place here\n  place here\n  starts t\ntalk t\nA: Hi", 3, "place is there twice")]
    [InlineData("talk t\nA: Hi\npart a\nA: Ho\n? On -> a\n? Back -> a\npart b\ngo a", 0, "")]                       // never reached: fine
    [InlineData("talk t\nA: Hi\ngo a\npart a\nA: Ho\n? On -> a\n? Back -> a", 5, "can never end")]
    [InlineData("talk t\nA: Hi\nset x\ngo a\npart a\ngo a if x\nA: Ho", 6, "in a circle")]
    public void A_mistake_is_named_with_its_line(string text, int line, string message)
    {
        if (line == 0) { Book(text); return; }
        var said = Mistakes(text);
        Assert.StartsWith($"talks/test.txt, line {line}: ", said);
        Assert.Contains(message, said);
        Assert.Single(said.Split('\n'));
    }

    [Fact]
    public void All_mistakes_come_at_once_with_their_files()
    {
        var said = Assert.Throws<FormatException>(() => StoryBook.Parse([("a.txt", "talk t\nA: Hi\ngo x"), ("b.txt", "\ntalk u\nA: Hi\ngo y")], Place)).Message;
        Assert.Equal("a.txt, line 3: this talk has no part 'x'\nb.txt, line 4: this talk has no part 'y'", said);
    }

    [Fact]
    public void Texts_can_have_any_letters_and_marks()
    {
        var story = new Story(Book("talk t\n源造: 天神まで、10:30 に。 # Café -> \u00e0 plus: go\n: Nobody speaks"));
        story.Start("t");
        Assert.Equal("源造 天神まで、10:30 に。 # Café -> à plus: go | Nobody speaks", Play(story));
    }

    // ------------------------------------------------------------ the files of the game
    static (Region Region, StoryBook Book) Real()
    {
        var folder = AppContext.BaseDirectory;
        Catalog.Use(BuildingType.Load(Path.Combine(folder, "buildings")));
        Assert.Empty(PlanCheck.Run(File.ReadAllText(Path.Combine(folder, "city.txt")), null, out var region, land: RegionTests.Landscape, drawn: RegionTests.Drawn, sections: RegionTests.Sections));
        CityFiles.Root = folder;
        return (region!, StoryBook.Parse(StoryPlaces.Texts(), p => StoryPlaces.Find(region!.Plan, p), StoryPlaces.Played()));
    }

    [Fact]
    public void Every_talk_in_the_files_can_be_played_to_its_end()
    {
        var (_, book) = Real();
        foreach (var talk in book.Talks.Keys)
        {
            var open = new Queue<int[]>([[]]);
            for (int tries = 0; ; tries++)
            {
                Assert.True(tries < 2000 && open.Count > 0, $"{talk} doesn't end");
                var picks = open.Dequeue();
                var story = new Story(book);
                story.Start(talk);
                Play(story, picks);
                if (story.Talk == null) break;
                for (int i = 0; i < story.Choices.Count; i++) open.Enqueue([.. picks, i]);
            }
        }
    }

    /// <summary>Mark 152: a circle is only where Enter does something now. Every spot of talks/ that has one, once its "if" holds and in its hours; and after what it is for was done, it has none until the car has left.</summary>
    [Fact]
    public void Every_circle_in_the_files_can_be_used_when_the_car_stands_in_it_and_is_gone_while_it_cannot()
    {
        CityFiles.Root = AppContext.BaseDirectory;
        var places = new Dictionary<string, Vector2>();                // any place is somewhere of its own: the city isn't needed for this
        var book = StoryBook.Parse(StoryPlaces.Texts(), p => places.TryGetValue(p, out var at) ? at : places[p] = new(places.Count * 1000, 0), StoryPlaces.Played());
        var seen = new List<string>();
        foreach (var spot in book.Spots.Where(s => s.Asks))
        {
            var story = new Story(book) { Hour = () => spot.Hours?.From ?? 12 };
            story.Remember(spot.After);
            story.Drive(spot.Place + new Vector2(spot.Radius - .5f, 0), 0);
            if (!story.Shown.Contains(spot)) continue;                // it waits for more than the files of talks/ say, such as a job for its first quest
            seen.Add(spot.Name);
            Assert.True(story.Inside == spot && story.SlowEnough && spot.Action != null, $"spot {spot.Name} has a circle, and a car that stands in it is told nothing: {story.Circles()}");
            Assert.True(story.Enter() == spot && (spot.Opens != null || story.Talk != null), $"spot {spot.Name} has a circle, and Enter does nothing in it: {story.Circles()}");
            story = new Story(book) { Hour = story.Hour };
            story.Remember(spot.After);
            story.Use(spot);
            story.Drive(spot.Place, 0);
            Assert.True(!story.Shown.Contains(spot) && story.Inside == null && story.Circles().Contains($"used=\"{spot.Name}\""), $"spot {spot.Name} was used and still has a circle: {story.Circles()}");
            story.Drive(spot.Place + new Vector2(spot.Radius + 30, 0), 0);
            story.Drive(spot.Place, 0);
            Assert.True(story.Inside == spot, $"spot {spot.Name} doesn't come back after the car has left: {story.Circles()}");
        }
        Assert.Contains("home", seen);
        Assert.True(seen.Count >= 9, string.Join(", ", seen));
    }

    [Fact]
    public void Places_are_found_by_hub_and_by_road()
    {
        var (region, _) = Real();
        var hub = region.Plan.Hubs.Find(h => h.Name == "Yunohana")!;
        Assert.Equal(new((float)hub.X + 85, (float)hub.Y + 36), StoryPlaces.Find(region.Plan, "Yunohana.Yumoto at 36"));
        Assert.Equal(new((float)hub.X + 36, (float)hub.Y), StoryPlaces.Find(region.Plan, "Yunohana.Yukemuri at 36"));
        Assert.Equal(new((float)hub.X + 5, (float)hub.Y - 7.5f), StoryPlaces.Find(region.Plan, "Yunohana 5,-7.5"));
        Assert.Equal(new(5, -7.5f), StoryPlaces.Find(region.Plan, "5,-7.5"));
        foreach (var wrong in new[] { "Yunohana", "Nowhere 1,2", "Yunohana.Yumoto at 999", "Yunohana.Nope at 5", "1;2", "" }) Assert.Null(StoryPlaces.Find(region.Plan, wrong));
    }

    [Fact]
    public void A_spot_opens_a_place_when_the_car_stands_in_it()
    {
        var story = new Story(Book("spot shop\nplace here\nradius 6\naction Paint\nname Yuki's\nopens paint_shop"));
        story.Drive(new(5, 0), 3);
        Assert.Null(story.Enter());                           // too fast
        story.Drive(new(5, 0), 0);
        Assert.Equal("Paint", story.Inside!.Action);
        Assert.Equal("paint_shop", story.Enter()!.Opens);
        Assert.Null(story.Talk);
        story.Drive(new(5, 0), 0);
        Assert.NotNull(story.Enter());                        // as often as the driver wants
    }

    [Theory]
    [InlineData("spot shop\nplace here\nopens bakery", "there is no 'bakery' to open")]
    [InlineData("talk t\nA: Hi\nspot shop\nplace here\nopens paint_shop\nstarts t", "leave one out")]
    [InlineData("spot shop\nplace here\nopens paint_shop\ndriving", "leave out driving")]
    [InlineData("spot shop\nplace here\nopens paint_shop", "spot shop opens paint_shop without saying what the player does there: write action <what to do>")]
    [InlineData("spot shop\nplace here\naction Buy gas\nopens gas_station", "line 1: spot shop has a sign on the map and no name for it: write name <what the place is called>")]
    [InlineData("spot shop\nplace here\naction Repair\nname Repair\nopens repair_shop", "line 4: 'Repair' says what to do there, which is the action")]
    [InlineData("spot shop\nplace here\naction Look at mods\nname look at mods\nopens mod_shop", "line 4: 'look at mods' says what to do there")]
    [InlineData("spot shop\nplace here\naction Paint\nname Paint Shop\nopens paint_shop", "begins with whose it is")]
    [InlineData("spot a\nplace here\naction Buy gas\nname Kenji's\nopens gas_station\nspot b\nplace there\naction Buy gas\nname Kenji's\nopens gas_station", "line 6: spot b is called 'Kenji's' as spot a is, which opens gas_station too: two of a kind never share a name")]
    [InlineData("talk t\n: Nobody is here.\nspot empty\nplace here\nstarts t", "line 3: spot empty has a sign on the map and no name for it")]
    [InlineData("spot mark\nplace here\nsign house", "line 1: spot mark has a sign on the map and no name for it")]
    [InlineData("spot mark\nplace here\nsign castle\nname Home", "line 3: there is no sign 'castle' to choose: write house")]
    [InlineData("spot mark\nplace here\nname Home", "spot mark starts nothing")]
    public void Mistakes_in_a_spot_that_opens_a_place(string text, string says) => Assert.Contains(says, Mistakes(text));

    /// <summary>The map names a place: a shop by its name line, a talk by who speaks first. A spot with only a sign marks a place, such as the player's home, while its "if" holds: it has no circle and Enter does nothing there.</summary>
    [Fact]
    public void A_spot_has_a_name_for_the_map_and_one_with_only_a_sign_marks_a_place_without_a_circle()
    {
        var story = new Story(Book("quest aunt: Aunt\nstep go: Go\ntalk move\nMari: Welcome.\nfinish aunt\nspot mari\nplace there\nradius 3\nstarts move\nif not aunt done\n"
            + "spot shop\nplace there\nradius 3\naction Repair\nname Oki's Repair Shop\nopens repair_shop\nif aunt failed\n"
            + "spot old\nplace here\nsign house\nname Home\nif not aunt done\nspot parents\nplace here\nsign house\nname Mom and Dad\nif aunt done\n"
            + "spot home\nplace there\nradius 3\naction Sleep\nname Home\nsign house\nopens bed\nif aunt done"));
        Assert.Equal(["mari", "shop", "home"], story.Book.Spots.Select(s => s.Name));
        Assert.Equal(["Mari", "Oki's Repair Shop", "Home"], story.Book.Spots.Select(s => s.Called));
        Assert.Equal("Repair", story.Book.Spots[1].Action);
        (string?, string?, string?)[] Signs() => [.. story.Signs.Select(s => (s.Called, s.Sign, s.Opens))];
        Assert.Equal([("Mari", null, null), ("Home", "house", null)], Signs());
        // the car stands on the mark: no circle, and nothing to enter
        story.Drive(new(0, 0), 0);
        Assert.Empty(story.Shown);
        Assert.Null(story.Inside);
        story.Drive(new(1000, 5000), 0);
        Assert.Equal("mari", story.Enter()!.Name);
        Play(story);
        Assert.Equal([("Home", "house", "bed"), ("Mom and Dad", "house", null)], Signs());
    }

    /// <summary>A bed is a place that a spot opens, and it can name where the car stands after the night.</summary>
    [Fact]
    public void A_spot_opens_a_bed_and_says_where_the_car_parks()
    {
        var home = Book("spot home\nplace here\naction Sleep\nname Yuki's\nopens bed\nparks there").Spots[0];
        Assert.Equal((StoryBook.Bed, new Vector2(1000, 5000), "Sleep"), (home.Opens, home.Parks, home.Action));
        Assert.Null(Book("spot home\nplace here\naction Sleep\nname Yuki's\nopens bed").Spots[0].Parks);
        Assert.Contains("line 6: there is no place 'nowhere'", Mistakes("spot home\nplace here\naction Sleep\nname Yuki's\nopens bed\nparks nowhere"));
        Assert.Contains("parks goes with opens bed", Mistakes("spot shop\nplace here\naction Buy gas\nname Yuki's\nopens gas_station\nparks there"));
    }

    /// <summary>A spot can wait for a quest of quests/, which is read after the talks: the bed at the aunt's is there once she has welcomed the player.</summary>
    [Fact]
    public void A_spot_waits_for_a_quest_of_the_folder_quests()
    {
        const string home = "spot home\nplace here\naction Sleep\nname Yuki's\nopens bed\nif aunt done";
        Assert.Contains("line 6: there is no quest 'aunt'", Mistakes(home));
        var story = new Story(StoryBook.Parse([("talks/test.txt", home)], Place, ["aunt"]));
        Assert.Empty(story.Waiting);
        story.Remember(["aunt"]);
        Assert.Equal("home", Assert.Single(story.Waiting).Name);
    }

    /// <summary>Free Mode: what is left of a book is where a place opens and what the map marks. Nobody waits to talk, and no quest is in it.</summary>
    [Fact]
    public void A_book_without_its_stories_keeps_the_shops_the_bed_and_the_marks_of_the_map()
    {
        const string town = "quest milk: Fresh milk\nstep buy: Buy the milk\nplace there\nradius 10\ntalk begin\nA: Milk, please.\nstart milk\nspot asker\nplace here\nstarts begin\n"
            + "spot shop\nplace there\naction Repair\nname Mori's\nopens repair_shop\nspot home\nplace here\naction Sleep\nname Home\nopens bed\nif aunt done\nspot parents\nplace there\nsign house\nname Home\nif not aunt done";
        var all = StoryBook.Parse([("talks/test.txt", town)], Place, ["aunt"]);
        Assert.Equal(["asker", "shop"], new Story(all).Waiting.Select(s => s.Name).Order());
        var places = all.Places();
        Assert.Empty(places.Talks);
        Assert.Empty(places.Quests);
        Assert.Empty(places.Played);
        var story = new Story(places);
        Assert.Equal("shop", Assert.Single(story.Waiting).Name);
        Assert.Equal(["parents", "shop"], story.Signs.Select(s => s.Name).Order());
        story.Remember(["aunt"]);
        Assert.Equal(["home", "shop"], story.Signs.Select(s => s.Name).Order());
    }
}
