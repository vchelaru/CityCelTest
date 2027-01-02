using System.Numerics;
using CityCelTest;
using CityGen;
using Stories;
using Xunit;

/// <summary>The files of quests/ and the places that they name, without the game.</summary>
public class QuestFileTests
{
    const string Head = "point,place,action,who,details\n";
    static readonly Dictionary<string, QuestPlace> Places = new() { ["home"] = new("home", new(1, 2), default, default), ["doctor"] = new("doctor", new(300, 0), default, default) };

    static StoryBook Read(string text)
    {
        var book = new StoryBook();
        PlayedQuest.Read(book, [("quests/test.csv", text)], QuestActions.Kinds, Places);
        return book;
    }

    [Fact]
    public void It_plays_row_by_row_with_what_a_spreadsheet_puts_in_quotes()
    {
        var story = new Story(Read("\uFEFF" + Head + "a,home,start,,Night\r\n,,say,Dad (worried),\"Is it \"\"time\"\", dear?\"\r\n,,say,Mom,Yes.\r\n,,wait,,2\r\nb,doctor,drive,,Drive\r\n,,end,,\r\n"));
        story.Play(story.Book.Played[0]);
        story.Step(0);
        Assert.Equal(("Dad", "worried", "Is it \"time\", dear?", true), (story.Speaker, story.Mood, story.Text, story.Stages));
        story.Next();
        Assert.Equal(("Mom", "", "Yes."), (story.Speaker, story.Mood, story.Text));
        story.Next();
        story.Step(1.9f);
        Assert.True(story.Stages && story.Current == null);
        story.Step(.2f);
        Assert.Equal((false, new Vector2(300, 0), "Drive"), (story.Stages, story.Active(story.Current!)!.Place, story.Active(story.Current!)!.Text));
        story.Drive(new(300, 0), 15);
        story.Step(0);
        Assert.NotNull(story.Playing);                                      // too fast
        story.Drive(new(300, 0), 1);
        story.Step(0);
        Assert.Equal((null, null, QuestState.Done), (story.Playing, story.Current, story.State("test")));
    }

    /// <summary>A failure that the test sets off: who names it.</summary>
    sealed class Fails(QuestRow row) : QuestWatch
    {
        public static string Now = "";
        readonly string _name = row.Who;
        public override bool Failed(Story story, float seconds) => Now == _name;
        public override QuestAction[] Then { get; } = [QuestActions.Kinds["say"](row)];
    }

    [Fact]
    public void A_failure_holds_in_its_own_point_only_and_starts_that_point_over()
    {
        var book = new StoryBook();
        PlayedQuest.Read(book, [("quests/test.csv", Head + "a,home,start,,T\nfirst,doctor,fail,one,First failed\n,,drive,,To the doctor\nsecond,home,fail,two,Second failed\n,,drive,,Home\n,,end,,")],
            QuestActions.Kinds.Append(new("fail", r => new Fails(r))).ToDictionary(k => k.Key, k => k.Value), Places);
        var story = new Story(book);
        Fails.Now = "";
        story.Play(book.Played[0]);
        story.Step(0);
        story.Drive(new(300, 0), 1);
        story.Step(0);
        Assert.Equal(("Home", 1), (story.Active(story.Current!)!.Text, story.Watched));
        Fails.Now = "one";                                                  // of the drive that is over
        story.Step(0);
        Assert.Null(story.Talk);
        Fails.Now = "two";
        story.Step(0);
        Assert.Equal("Second failed", story.Text);
        Fails.Now = "";
        story.Next();
        story.Step(0);
        Assert.Equal(("Home", 1, null), (story.Active(story.Current!)!.Text, story.Watched, story.Talk));
    }

    static StoryBook Waiting(float[] damage, params (string Name, string Rows)[] files)
    {
        var book = new StoryBook();
        var measures = new Dictionary<string, QuestMeasure> { ["damage"] = new("percent", 0, 100, _ => damage[0]) };
        PlayedQuest.Read(book, files.Select(f => ($"quests/{f.Name}.csv", Head + f.Rows)), QuestActions.Kinds.Append(new("open", r => new QuestActions.Open(r, measures))).ToDictionary(k => k.Key, k => k.Value), Places);
        return book;
    }

    [Fact]
    public void A_quest_that_lies_in_wait_begins_when_the_car_stops_at_its_place_in_the_state_it_names_and_only_once()
    {
        float[] damage = [0];
        var story = new Story(Waiting(damage, ("aunt", "a,doctor,start,,Aunt\n,,end,,"), ("repair", "a,home,start,,Repair\n,,open,,after aunt and damage over 40\n,,say,Aunt,Oh dear!\n,,end,,")));
        PlayedQuest aunt = story.Book.Played[0], repair = story.Book.Played[1];
        void Arrive(Vector2 at, float speed = 1)
        {
            story.Drive(new(900, 900), 1);                                  // away, so that it is a new visit
            story.Drive(at, speed);
            story.Step(0);
        }
        damage[0] = 60;
        Arrive(new(1, 2));
        Assert.Null(story.Playing);                                         // the aunt's quest isn't finished
        story.Play(aunt);
        story.Step(0);
        Assert.Equal((QuestState.Done, true, false), (story.State("aunt"), story.Hides(repair), story.Hides(aunt)));
        damage[0] = 0;
        Arrive(new(1, 2));
        Assert.Equal((null, null, 0), (story.Playing, story.Talk, story.Shown.Count));        // a whole car: nothing shows it
        damage[0] = 41;
        Arrive(new(300, 0));
        Arrive(new(1, 2), 15);
        Assert.Null(story.Playing);                                         // elsewhere, and driving past
        Arrive(new(1, 2));
        Assert.Equal((repair, "Oh dear!"), (story.Playing, story.Text));
        story.Next();
        story.Step(0);
        Assert.Equal((null, QuestState.Done, false), (story.Playing, story.State("repair"), story.Hides(repair)));
        Arrive(new(1, 2));
        Assert.Null(story.Playing);                                         // once
        Assert.Equal(["aunt", "repair"], story.Finished);
        var next = new Story(story.Book);                                   // the next time that the game runs
        next.Remember(["aunt"]);
        next.Drive(new(1, 2), 1);
        Assert.Equal(repair, next.Playing);
    }

    [Fact]
    public void A_quest_that_was_left_waits_again_but_not_while_the_car_still_stands_there()
    {
        var story = new Story(Waiting([50], ("repair", "a,home,start,,Repair\n,,open,,damage over 40\n,,say,Aunt,Oh dear!\n,,end,,")));
        story.Drive(new(1, 2), 0);
        story.Leave();
        story.Drive(new(1, 2), 0);
        Assert.Null(story.Playing);
        story.Drive(new(900, 900), 1);
        story.Drive(new(1, 2), 0);
        Assert.NotNull(story.Playing);
    }

    [Theory]
    [InlineData("repair", 3, "damage over 40 or money under 5", "'damage over 40 or money under 5' is no condition: write 'after <quest>', 'before <quest>', 'damage over <percent>', 'damage from <percent>', 'damage under <percent>', 'hour 6:00 to 12:00', with 'and' between several")]
    [InlineData("repair", 3, "money under 5", "'money under 5' is no condition")]
    [InlineData("repair", 3, "after nobody", "there is no quest 'nobody' that it could come after: write aunt, repair")]
    [InlineData("repair", 3, "damage over 100", "this quest can never open: damage is from 0 to 100 percent, and never over 100")]
    [InlineData("repair", 3, "damage over 50 and damage under 50", "this quest can never open: damage is from 0 to 100 percent, and never over 50 and under 50")]
    [InlineData("repair", 3, "after repair", "this quest can never open: it comes after repair, which can't be finished before it")]
    public void A_condition_that_nobody_knows_or_that_never_holds_is_named_with_its_row(string file, int row, string open, string message)
    {
        var said = Assert.Throws<FormatException>(() => Waiting([0], ("aunt", "a,doctor,start,,Aunt\n,,end,,"), ("repair", $"a,home,start,,Repair\n,,open,,{open}\n,,end,,"))).Message;
        Assert.Contains($"quests/{file}.csv, row {row}: {message}", said);
    }

    [Fact]
    public void A_quest_waits_at_a_place_and_open_stands_below_start()
    {
        Assert.Contains("row 3: this needs a place", Assert.Throws<FormatException>(() => Waiting([0], ("repair", "a,,start,,Repair\n,,open,,\n,,end,,"))).Message);
        Assert.Contains("row 4: open is the row right below start", Assert.Throws<FormatException>(() => Waiting([0], ("repair", "a,home,start,,Repair\n,,wait,,1\n,,open,,\n,,end,,"))).Message);
        Assert.Equal(("home", "after aunt and damage under 10"), Waiting([0], ("aunt", "a,,start,,A\n,,end,,"), ("repair", "a,home,start,,R\n,,open,,after aunt and damage under 10\n,,end,,")).Played[1].Opens is { } o ? (o.Spot.Name, o.Text) : default);
    }

    [Fact]
    public void The_list_of_stories_follows_the_story_and_not_the_names_of_the_files()
    {
        var book = new StoryBook();
        (string, string) File(string name, string next) => ($"quests/{name}.csv", Head + $"a,home,start,,{name}\n,,end,,{next}\n");
        PlayedQuest.Read(book, [File("alone", ""), File("birthday", "trip"), File("opening", "birthday"), File("trip", ""), File("zoo", "zoo")], QuestActions.Kinds, Places);
        Assert.Equal(["opening", "birthday", "trip", "alone", "zoo"], book.InOrder.Select(q => q.Quest.Name));
    }

    [Theory]
    [InlineData("Alex", "Happy birthday, Alex!")]
    [InlineData("", "Happy birthday!")]
    public void A_line_says_the_name_of_the_player(string name, string said)
    {
        var story = new Story(Read(Head + "a,home,start,,T\n,,say,Mom,\"Happy birthday, {player}!\"\n,,end,,")) { Player = () => name };
        story.Play(story.Book.Played[0]);
        story.Step(0);
        Assert.Equal(said, story.Text);
    }

    /// <summary>A beat between two places without stopping the car: the line shows while the drive goes on, once, and is gone when the drive ends.</summary>
    [Fact]
    public void A_line_is_said_on_the_way_after_some_seconds_or_at_a_place_and_the_drive_goes_on()
    {
        var story = new Story(Read(Head + "a,home,start,,T\nb,doctor,on the way,Mom (happy),after 2: Nice evening!\n,,on the way,Dad,passing home: We just left.\n,,drive,,Go\n,,say,Mom,Here.\n,,end,,"));
        story.Play(story.Book.Played[0]);
        void Drives(Vector2 car, float seconds) { story.Drive(car, 10); story.Step(seconds); }
        story.Step(0);
        Drives(new(100, 0), 1);
        Assert.True(story.Talk == null && story.Doing is { Drives: true });
        Drives(new(20, 2), .5f);                                            // near home, whatever the speed
        Assert.Equal(("Dad", "We just left.", true, true), (story.Speaker, story.Text, story.Talk!.Radio, story.Doing is { Drives: true }));
        Drives(new(100, 0), 1);                                             // 2 s are over, but one line at a time
        Assert.Equal("We just left.", story.Text);
        story.Next();
        Drives(new(100, 0), .1f);
        Assert.Equal(("Mom", "happy", "Nice evening!"), (story.Speaker, story.Mood, story.Text));
        story.Next();
        Drives(new(20, 2), 5);
        Assert.Null(story.Talk);                                            // once each
        story.Play(story.Book.Played[0]);
        story.Step(0);
        Drives(new(100, 0), 3);
        Assert.Equal("Nice evening!", story.Text);
        story.Drive(new(300, 0), 0);                                        // arrives while it shows: the drive ends, and the line with it
        story.Step(.1f);
        Assert.Equal(("Here.", false), (story.Text, story.Talk!.Radio));
    }

    [Theory]
    [InlineData("a,home,start,,T\n,,on the way,Mom,Nice evening!\n,,drive,,Go\n,,end,,", 3, "'Nice evening!' doesn't say when: write 'after <seconds>: <what is said>' or 'passing <place>: <what is said>'")]
    [InlineData("a,home,start,,T\n,,on the way,Mom,before 3: Hi\n,,drive,,Go\n,,end,,", 3, "'before 3' is no moment of a drive")]
    [InlineData("a,home,start,,T\n,,on the way,Mom,passing harbor: Hi\n,,drive,,Go\n,,end,,", 3, "there is no place 'harbor' on any map")]
    [InlineData("a,home,start,,T\n,,on the way,Mom,after 3: Hi\nb,,drive,,Go\n,,end,,", 3, "no drive comes below it in its point")]
    [InlineData("a,home,start,,T\n,,on the way,Mom,after 3: This line is far too long to be read at a glance by somebody who drives a car.\n,,drive,,Go\n,,end,,", 3, "and at most 70 fit")]
    public void A_line_on_the_way_that_is_written_wrong_is_named_with_its_row(string rows, int row, string message) => A_mistake_is_named_with_its_row(rows, row, message);

    /// <summary>A quest can begin without the one that asks the name: from the list of stories, or where no name is kept.</summary>
    [Fact]
    public void A_line_with_the_name_of_the_player_waits_until_the_game_has_asked_for_it()
    {
        var (name, asked) = ("", 0);
        var story = new Story(Read(Head + "a,home,start,,T\n,,say,Mom,Hello!\n,,say,Mr. Oki,\"Oh, you're {player}!\"\n,,end,,")) { Player = () => name, Names = () => { asked++; return name != ""; } };
        story.Play(story.Book.Played[0]);
        story.Step(0);
        Assert.Equal(("Hello!", 0), (story.Text, asked));                       // a line without the name asks nothing
        story.Next();
        story.Step(0);
        story.Step(0);
        Assert.True(story.Talk == null && asked >= 2 && story.Playing != null, "the line waits, and asks every frame");
        name = "Alex";
        story.Step(0);
        Assert.Equal("Oh, you're Alex!", story.Text);
    }

    /// <summary>H, in the middle of a quest.</summary>
    [Fact]
    public void Loaded_again_it_goes_on_at_its_point_and_without_that_point_it_is_left()
    {
        string Rows(string second, string line) => Head + $"a,home,start,,T\n,,say,Dad,One\n{second},,say,Dad,\"{line}\"\n,,end,,";
        var story = new Story(Read(Rows("b", "Two")));
        story.Play(story.Book.Played[0]);
        story.Step(0);
        story.Next();
        story.Step(0);
        story.Book = Read(Rows("b", "Two, better"));
        story.Step(0);
        Assert.Equal("Two, better", story.Text);
        story.Book = Read(Rows("c", "Three"));
        Assert.Equal((null, null), (story.Playing, story.Talk));
    }

    [Fact]
    public void A_file_with_semicolons_reads_the_same()
        => Assert.Equal("Yes, it's time", Read("point;place;action;who;details\na;home;start;;Yes, it's time\n;;end;;").Quests.Single().Title);

    [Theory]
    [InlineData("a,home,start,,T\n,,dance,,\n,,end,,", 3, "'dance' is no action: write start, say, wait, say one of, say of the hour, customer, drive, pay, carries, on the way, end")]
    [InlineData("a,nowhere,start,,T\n,,end,,", 2, "there is no place 'nowhere' on any map")]
    [InlineData("a,\"62,0\",start,,T\n,,end,,", 2, "there is no place '62,0' on any map")]
    [InlineData("a,,start,,T\n,,drive,,Go\n,,end,,", 3, "this needs a place")]
    [InlineData("a,,start,,T\n,,wait,,long\n,,end,,", 3, "'long' is no number of seconds")]
    [InlineData("a,,start,,T\n,,say,Dad,", 3, "write what they say")]
    [InlineData("a,,say,Dad,Hi\n,,end,,", 2, "a quest begins with the action start")]
    [InlineData("a,,start,,T\n,,say,Dad,Hi", 3, "a quest ends with the action end")]
    [InlineData("a,,start,,T\nb,,wait,,1\na,,end,,", 4, "another point a above")]
    [InlineData("a,,start,,T\n,,end,,tomorrow", 3, "there is no quest 'tomorrow' that could begin at the end: write test, or nothing")]
    [InlineData("a,,start,,T\n,,say,Dad,\"Hi", 3, "a cell begins with a quote")]
    public void A_mistake_is_named_with_its_row(string rows, int row, string message)
    {
        var said = Assert.Throws<FormatException>(() => Read(Head + rows)).Message;
        Assert.Contains($"quests/test.csv, row {row}: ", said);
        Assert.Contains(message, said);
    }

    /// <summary>A car that arrives from the other end stops in the lane below the camera of the place, and the box of a talk left only its roof.</summary>
    [Fact]
    public void A_look_at_a_place_moves_its_eye_along_the_road_when_the_box_would_cut_the_car()
    {
        var place = new QuestPlace("shop", new(0, 0), new(0, 6), new(7, -6));
        const float lens = .7f, tall = 9 / 16f, covers = .3f;
        StoryPlaces.Shows From(QuestPlace at, Vector2 car) => StoryPlaces.Sees(new(at.Eye, 2.2f), new(at.Front, .6f), car, 0, 3.4f, 1.5f, 1.4f, lens, tall, covers);
        QuestPlace Framed(Vector2 car) => StoryPlaces.Framed(place, 2.2f, .6f, car, 0, 3.4f, 1.5f, 1.4f, lens, tall, covers);
        Assert.Equal((StoryPlaces.Shows.Whole, place), (From(place, new(0, 0)), Framed(new(0, 0))));           // in the stop: as ever
        Assert.Equal((StoryPlaces.Shows.Out, place), (From(place, new(60, 0)), Framed(new(60, 0))));           // far away: as ever
        Vector2 below = new(5, -3.6f);                                                                         // in the other lane, near the eye
        Assert.Equal(StoryPlaces.Shows.Cut, From(place, below));
        var moved = Framed(below);
        Assert.Equal((StoryPlaces.Shows.Whole, -6f, place.Front), (From(moved, below), moved.Eye.Y, moved.Front));
    }

    sealed class Asks(QuestRow row) : QuestAction, IAsks
    {
        public string What => row.Details;
    }

    static string[] Shape(params (string Name, string Rows)[] quests)
    {
        var book = new StoryBook();
        PlayedQuest.Read(book, quests.Select(q => ($"quests/{q.Name}.csv", Head + q.Rows)), QuestActions.Kinds.Append(new("ask", r => new Asks(r))).ToDictionary(k => k.Key, k => k.Value), Places);
        return [.. QuestShape.Look(book.InOrder)];
    }

    /// <summary>What the user found by playing: a goal about somebody nobody has heard of, an end into nothing, and a second screen for one question.</summary>
    [Fact]
    public void Talk_names_a_quest_that_drives_before_a_line_ends_in_nothing_or_asks_twice()
    {
        Assert.Empty(Shape(("good", "a,home,start,,T\n,,say,Mom,We go to the doctor.\n,,ask,,name\nb,doctor,drive,,Go\n,,say,Mom,Now you can go anywhere.\n,,end,,")));
        Assert.Equal(["quests/silent.csv, row 4: the first drive begins before anybody has said where it goes and why"],
            Shape(("silent", "a,home,start,,T\n,,wait,,1\nb,doctor,drive,,Go\n,,say,Mom,Here.\n,,end,,")));
        Assert.Equal(["quests/open.csv, row 6: it ends right after a drive, and no quest follows: a last line says what the player can do now"],
            Shape(("open", "a,home,start,,T\n,,say,Mom,Go!\nb,doctor,drive,,Go\n,,wait,,1\n,,end,,")));
        Assert.Equal(["quests/mute.csv, row 4: it ends with nothing said, and no quest follows: a last line says what the player can do now"], Shape(("mute", "a,home,start,,T\n,,wait,,1\n,,end,,")));
        // a quest that leads into another needs no last line, and what it asked isn't asked again there; a quest that nothing leads into may ask it
        Assert.Equal(["quests/b.csv, row 3: asks the name again, after quests/a.csv, row 3: one thing is asked once", "quests/twice.csv, row 4: asks the name again, after quests/twice.csv, row 3: one thing is asked once"],
            Shape(("a", "a,home,start,,T\n,,ask,,name\n,,end,,b"), ("b", "a,home,start,,T\n,,ask,,name\n,,say,Mom,Done.\n,,end,,"), ("other", "a,home,start,,T\n,,ask,,name\n,,say,Mom,Done.\n,,end,,"),
                ("twice", "a,home,start,,T\n,,ask,,name\n,,ask,,name\n,,say,Mom,Done.\n,,end,,")));
    }

    /// <summary>What the user found by playing: at the farm nothing was said, and the goal just changed to the way back.</summary>
    [Fact]
    public void Talk_names_a_place_reached_by_driving_where_nothing_is_said()
    {
        Assert.Equal(["quests/farm.csv, row 4: the drive ends and the next begins in row 6 with nothing said: a line on arriving says that this is the place and what comes next (say without who is a note)"],
            Shape(("farm", "a,home,start,,T\n,,say,Mom,Drive to the doctor and back.\nb,doctor,drive,,Go\n,,wait,,1\nc,home,drive,,Back\n,,say,Mom,Now you can go anywhere.\n,,end,,")));
        // a note without a speaker is enough, and a line said during the next drive isn't said on arriving
        Assert.Empty(Shape(("note", "a,home,start,,T\n,,say,Mom,Drive to the doctor and back.\nb,doctor,drive,,Go\nc,home,say,,The doctor's. Now back.\n,,drive,,Back\n,,say,Mom,Now you can go anywhere.\n,,end,,")));
        Assert.Single(Shape(("way", "a,home,start,,T\n,,say,Mom,Drive to the doctor and back.\nb,doctor,drive,,Go\nc,home,on the way,Mom,after 5: Nice.\n,,drive,,Back\n,,say,Mom,Now you can go anywhere.\n,,end,,")));
    }

    /// <summary>While a quest is moved, its place is gone for a while: the answer is as long as the number of places, not of rows.</summary>
    [Fact]
    public void A_place_that_no_map_has_is_one_line_with_all_its_rows()
    {
        var said = Assert.Throws<FormatException>(() => Read(Head + "a,harbor,start,,T\n,,drive,,Go\n,,say,Dad,Hi\nb,home,drive,,Back\nc,harbor,drive,,Again\n,,end,,")).Message;
        Assert.Equal("quests/test.csv, row 2, 6: there is no place 'harbor' on any map\n  a place is a name that a line 'place <name> on <road> at <position> <side>' in the plan of a town gives. \"citycli talk --places <town> --text\" lists those of a town", said);
    }

    /// <summary>The camera of a place, for a look at the house there over a car before it. Heights in the picture: 0 is its middle, 1 as far below it as the box of a talk begins.</summary>
    [Theory]
    [InlineData("street", 4.5f, 1.9f, 1.5f, .28f)]
    [InlineData("street", 3.3f, 1.4f, 1.9f, .17f)]
    [InlineData("avenue", 5.2f, 2.1f, 2.6f, .28f)]
    public void A_close_look_shows_a_house_from_its_foot_on_and_a_car_before_it_lies_below(string kind, float length, float width, float roof, float low)
    {
        foreach (string side in new[] { "west", "east" })
        {
            var at = StoryPlaces.Named(RegionPlan.Parse($"hub A a at 100,50\nroad Side {kind} 60,0 -> 60,80\nplace home on Side at 40 {side}").Hubs[0]).Single();
            var (eye, target) = StoryPlaces.OverCar(at, length, width, roof, low);
            Vector3 from = new(at.Eye, eye), way = Vector3.Normalize(new Vector3(at.Front, target) - from), right = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitZ)), up = Vector3.Cross(right, way);
            float Below(Vector2 p, float high) => new Vector3(p, high) - from is var to ? -Vector3.Dot(to, up) / Vector3.Dot(to, way) / low : 0;
            foreach (int s in new[] { -1, 1 })
                foreach (int t in new[] { -1, 1 })
                    Assert.InRange(Below(at.Stop + new Vector2(s * width / 2, t * length / 2), roof), 1.001f, 9);
            Assert.InRange(Below(at.Front, 0), .5f, 1.001f);
            Assert.InRange(eye, roof, 12);
        }
    }

    /// <summary>P in the game, for who writes a quest: the line that it writes for a car that stands at a place is the line of that place.</summary>
    [Theory]
    [InlineData("road Side street 60,0 -> 60,80", "place home on Side at 20 west")]
    [InlineData("road Side street 60,0 -> 60,80", "place home on Side at 33 east")]
    [InlineData("road Main main 0,0 -> 120,0", "place home on Main at 70 north")]
    [InlineData("road Bend street 0,0 -> 60,30 -> 120,0", "place home on Bend at 50 left")]
    [InlineData("road Bend street 0,0 -> 60,30 -> 120,0", "place home on Bend at 90 right")]
    public void The_line_that_P_writes_where_the_car_stands_is_the_line_of_the_place_there(string road, string place)
    {
        var plan = RegionPlan.Parse($"hub A a at 100,50\nroad Far street 300,0 -> 300,80\n{road}\n{place}");
        var home = StoryPlaces.Named(plan.Hubs[0]).Single();
        Assert.Equal((place.Replace("home", PlaceLine.Name), "city.txt"), PlaceLine.Of(plan, home.Stop, 1.2f));
    }

    [Fact]
    public void In_the_middle_of_a_road_P_writes_the_side_to_the_left_of_the_car_and_away_from_the_streets_nothing()
    {
        var plan = RegionPlan.Parse("hub A a at 100,50\nroad Side street 60,0 -> 60,80");
        Assert.Equal("place new_place on Side at 20 west", PlaceLine.Of(plan, new(160, 70), MathF.PI / 2)?.Line);
        Assert.Equal("place new_place on Side at 20 east", PlaceLine.Of(plan, new(160, 70), -MathF.PI / 2)?.Line);
        Assert.Null(PlaceLine.Of(plan, new(190, 70), 0));
        Assert.Null(PlaceLine.Of(plan, new(160, 170), 0));
    }

    [Fact]
    public void A_place_is_named_once_and_lies_in_the_lane_before_it()
    {
        var plan = RegionPlan.Parse("hub A a at 100,50\nroad Side street 60,0 -> 60,80\nplace home on Side at 20 west");
        var home = StoryPlaces.Named(plan.Hubs[0]).Single();
        Assert.Equal(("home", new Vector2(158.3f, 70)), (home.Name, home.Stop));
        Assert.True(home.Front.X < home.Stop.X && home.Eye.X > 160);
        var twice = Assert.Throws<PlanException>(() => RegionPlan.Parse("hub A a at 0,0\nroad Side street 60,0 -> 60,80\nplace home on Side at 20 west\nhub B b at 900,0\nroad Side street 60,0 -> 60,80\nplace home on Side at 30 east"));
        Assert.Contains("there is another place home", twice.Message);
        Assert.Contains("runs from 0 to 80", Assert.Throws<PlanException>(() => RegionPlan.Parse("hub A a at 0,0\nroad Side street 60,0 -> 60,80\nplace home on Side at 90 west")).Message);
    }

    [Fact]
    public void The_clock_stands_still_only_as_long_as_it_is_told_to()
    {
        var day = Daylight.Day.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "daylight.txt")));
        double hour = day.Hour;
        day.Stands = true;
        day.Advance(60);
        Assert.Equal(hour, day.Hour);
        day.Stands = false;
        day.Advance(60);
        Assert.NotEqual(hour, day.Hour);
    }
}
