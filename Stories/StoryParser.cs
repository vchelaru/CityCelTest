using System.Globalization;
using System.Numerics;

namespace Stories;

/// <summary>Reads the files of talks/ word by word. First it collects names, then it reads what uses them, so the order in the files doesn't matter.</summary>
sealed class StoryParser(Func<string, Vector2?> place, IEnumerable<string>? played = null)
{
    // so that nothing runs out of its box; longer lines of a talk go on by themselves on the next page
    internal const int LongestTitle = 32, LongestStep = 60, LongestChoice = 80, LongestSpeaker = 24, LongestAction = 40, LongestName = 28, MostChoices = 4;
    /// <summary>What a name of a place can't begin with: then it says what to do there, which is the action.</summary>
    internal static readonly string[] Verbs = ["Look", "Buy", "Repair", "Paint", "Sleep", "Talk", "Go", "Get", "Fix", "Fill", "Drive", "Take", "Start", "Enter", "Visit", "See", "Sell", "Rest"];
    const float Widest = 60;                                                    // meters; see Story.Cell
    static readonly string[] Blocks = ["talk", "radio", "quest", "spot", "lines"];

    readonly record struct Row(string File, int Number, string Text)
    {
        public string First => Text.Split(' ', 2)[0];
        public string Rest => Text.Split(' ', 2) is [_, var rest] ? rest.Trim() : "";
    }

    sealed record Block(Row Head, List<Row> Rows);

    readonly StoryBook _book = new();
    readonly List<string> _mistakes = new();
    readonly Dictionary<string, Quest> _quests = new();
    readonly HashSet<string> _set = new();                                      // by any talk
    readonly HashSet<string> _played = [.. played ?? []];                                        // the quests of quests/, which "if <quest> done" can name

    void Wrong(Row row, string what) => _mistakes.Add($"{row.File}, line {row.Number}: {what}");

    public StoryBook Read(IEnumerable<(string Name, string Text)> files)
    {
        var blocks = new List<Block>();
        foreach (var (name, text) in files)
        {
            Block? now = null;
            int number = 0;
            foreach (var raw in text.Split('\n'))
            {
                var row = new Row(name, ++number, raw.Trim());
                if (row.Text == "" || row.Text[0] == '#') continue;
                if (Blocks.Contains(row.First) && !IsSpeech(row.Text)) blocks.Add(now = new(row, new()));
                else if (row.First == "quest") blocks.Add(now = new(row, new()));                // "quest name: Title" looks like speech
                else if (now == null) Wrong(row, "this belongs to nothing yet: begin with talk, radio, quest, spot or lines, and a name");
                else now.Rows.Add(row);
            }
        }

        var quests = blocks.Where(b => b.Head.First == "quest").Select(b => (Block: b, Quest: NameQuest(b))).ToList();
        var talks = blocks.Where(b => b.Head.First is "talk" or "radio").Select(b => (Block: b, Talk: NameTalk(b))).ToList();
        foreach (var row in talks.SelectMany(t => t.Block.Rows)) if (row.First == "set" && !IsSpeech(row.Text)) _set.Add(row.Rest);
        foreach (var (block, quest) in quests) ReadSteps(block, quest);
        foreach (var (block, talk) in talks) ReadTalk(block, talk);
        foreach (var block in blocks.Where(b => b.Head.First == "lines")) ReadLines(block);
        var names = new HashSet<string>();
        foreach (var block in blocks.Where(b => b.Head.First == "spot"))
        {
            if (!IsName(block.Head, block.Head.Rest)) continue;
            if (!names.Add(block.Head.Rest)) Wrong(block.Head, $"there is another spot {block.Head.Rest}");
            ReadPlace(block.Head, block.Rows, block.Head.Rest, null);
        }
        if (_mistakes.Count > 0) throw new FormatException(string.Join('\n', _mistakes));
        return _book;
    }

    /// <summary>
    /// A bucket of lines for the moments of a shop's day: "lines job_lines", and below it rows such as "morning: A bright day ahead." Several rows of a moment are said in turn, see Story.Told.
    /// "afternoon from 3: Great job so far." is only said from the third delivery of the day on. A moment that the bucket has needs a row without "from", so that no load is without a line.
    /// </summary>
    void ReadLines(Block block)
    {
        if (!IsName(block.Head, block.Head.Rest)) return;
        if (!_book.Lines.TryAdd(block.Head.Rest, new())) { Wrong(block.Head, $"there is another bucket of lines {block.Head.Rest}"); return; }
        if (block.Rows.Count == 0) Wrong(block.Head, $"the bucket {block.Head.Rest} has no line: write rows such as '{JobMoments.Morning}: A bright day ahead.'");
        var bucket = _book.Lines[block.Head.Rest];
        foreach (var row in block.Rows)
        {
            var (when, line) = row.Text.Split(':', 2, StringSplitOptions.TrimEntries) is [var a, var b] ? (a, b) : (row.Text, "");
            string[] words = when.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string moment = words.Length > 0 && JobMoments.All.Contains(words[0]) ? words[0] : "";
            int from = 1;
            if (moment == "" || words.Length == 2 || words.Length > 3 || words.Length == 3 && words[1] != JobMoments.From) Wrong(row, $"'{when}' is no moment of a shop's day: write {string.Join(", ", JobMoments.All)}, a colon and the line");
            else if (words.Length == 3 && (!int.TryParse(words[2], out from) || from < 2)) Wrong(row, $"'{words[2]}' is no delivery of the day from which on the line is said: write a number from 2, as in '{moment} {JobMoments.From} 3: {line}'");
            else if (line == "") Wrong(row, "there is no line after the colon");
            else (bucket.TryGetValue(moment, out var all) ? all : bucket[moment] = new()).Add(new(line, from));
        }
        foreach (var (moment, lines) in bucket)
            if (lines.All(l => l.From > 1)) Wrong(block.Head, $"the bucket {block.Head.Rest} has no line for the first load of '{moment}': every row of it has '{JobMoments.From}'. Write one row '{moment}: ...' without it");
    }

    static bool IsSpeech(string text) => text.IndexOf(':') is >= 0 and var colon && (colon + 1 == text.Length || text[colon + 1] == ' ');

    /// <summary>One word of letters, digits, _ and -.</summary>
    bool IsName(Row row, string name)
    {
        if (name != "" && name.All(c => char.IsLetterOrDigit(c) || c is '_' or '-')) return true;
        Wrong(row, name == "" ? $"{row.First} needs a name" : $"'{name}' is no name: use one word of letters, digits, _ and -");
        return false;
    }

    /// <summary>"name: text"</summary>
    (string Name, string Text) Titled(Row row, int longest)
    {
        int colon = row.Rest.IndexOf(':');
        if (colon < 0)
        {
            Wrong(row, $"write {row.First} <name>: <text>");
            return (row.Rest, "?");
        }
        var (name, text) = (row.Rest[..colon].Trim(), row.Rest[(colon + 1)..].Trim());
        IsName(row, name);
        if (text == "") Wrong(row, "there is no text after the colon");
        if (text.Length > longest) Wrong(row, $"this text has {text.Length} letters, and at most {longest} fit");
        return (name, text);
    }

    // ------------------------------------------------------------ quests and spots
    Quest NameQuest(Block block)
    {
        var (name, title) = Titled(block.Head, LongestTitle);
        var quest = new Quest(name, title);
        if (!_quests.TryAdd(name, quest)) Wrong(block.Head, $"there is another quest {name}");
        _book.Quests.Add(quest);
        quest.Steps = block.Rows.Where(r => r.First == "step").Select(r => new Step(r.Rest.Split(':')[0].Trim(), "", null)).ToArray();
        return quest;
    }

    void ReadSteps(Block block, Quest quest)
    {
        if (quest.Steps.Length == 0) Wrong(block.Head, $"quest {quest.Name} has no step: write step <name>: <what to do>");
        for (int i = 0, n = 0; i < block.Rows.Count;)
        {
            var row = block.Rows[i++];
            if (row.First != "step") { Wrong(row, $"'{row.First}' is unknown here: a quest is made of steps"); continue; }
            var (name, text) = Titled(row, LongestStep);
            if (quest.Steps.Take(n).Any(s => s.Name == name)) Wrong(row, $"quest {quest.Name} has another step {name}");
            var more = block.Rows.Skip(i).TakeWhile(r => r.First != "step").ToList();
            i += more.Count;
            LoadSize? carries = null;
            foreach (var r in more.Where(r => r.First == "carries"))
            {
                if (carries != null) Wrong(r, "carries is there twice");
                carries = r.Rest switch { "small" => LoadSize.Small, "medium" => LoadSize.Medium, "large" => LoadSize.Large, _ => null };
                if (carries == null) Wrong(r, $"'{r.Rest}' is no size: write carries small, medium or large");
            }
            more.RemoveAll(r => r.First == "carries");
            var at = more.Count == 0 ? null : ReadPlace(row, more, $"{quest.Name} {name}", (quest, n));
            quest.Steps[n++] = new(name, text, at, carries);
        }
    }

    /// <summary>The lines below a spot or a step. of: the quest and the step.</summary>
    Vector2? ReadPlace(Row head, List<Row> rows, string name, (Quest Quest, int Step)? of)
    {
        Vector2? at = null;
        float radius = 8;
        bool driving = false, deck = false;
        string? action = null, called = null, sign = null;
        Talk? talk = null;
        string? opens = null;
        Vector2? parks = null;
        Hours? hours = null;
        Talk? closedTalk = null;
        double closedUntil = 0;
        string? plays = null, lines = null;
        Term[] terms = of is { } s ? [new(false, s.Quest, QuestState.Active, s.Step, null)] : [];
        var seen = new HashSet<string>();
        foreach (var row in rows)
        {
            if (!seen.Add(row.First)) Wrong(row, $"{row.First} is there twice");
            switch (row.First)
            {
                case "place":
                    at = place(row.Rest);
                    if (at == null) Wrong(row, $"there is no place '{row.Rest}': write the name of a place line, <hub> <x,y>, <hub>.<road> at <position>, or <x,y>");
                    break;
                case "radius":
                    if (!float.TryParse(row.Rest, NumberStyles.Float, CultureInfo.InvariantCulture, out radius) || !(radius is >= 3 and <= Widest)) Wrong(row, $"a radius is a number of meters from 3 to {Widest}");
                    break;
                case "driving":
                    driving = true;
                    if (row.Rest != "") Wrong(row, "driving stands alone");
                    break;
                case "deck":
                    deck = true;
                    if (row.Rest != "") Wrong(row, "deck stands alone");
                    break;
                case "action":
                    action = row.Rest;
                    if (action.Length is 0 or > LongestAction) Wrong(row, $"an action is what to do there, in up to {LongestAction} letters");
                    break;
                case "name" when of == null:
                    called = row.Rest;
                    if (called.Length is 0 or > LongestName) Wrong(row, $"a name is what the place is called, in up to {LongestName} letters");
                    else if (Verbs.Contains(called.Split(' ')[0], StringComparer.OrdinalIgnoreCase)) Wrong(row, $"'{called}' says what to do there, which is the action. A name is what the place is called, and begins with whose it is: name Oki's Repair Shop");
                    break;
                case "sign" when of == null:
                    sign = row.Rest;
                    if (!StoryBook.Signs.Contains(sign)) Wrong(row, $"there is no sign '{sign}' to choose: write {string.Join(" or ", StoryBook.Signs)}. Without this line a spot has the sign of what it opens");
                    break;
                case "starts":
                    if (!_book.Talks.TryGetValue(row.Rest, out talk)) Wrong(row, $"there is no talk or radio '{row.Rest}'");
                    break;
                case "opens" when of == null:
                    opens = row.Rest;
                    if (!StoryBook.Opened.Contains(opens)) Wrong(row, $"there is no '{opens}' to open: write {string.Join(" or ", StoryBook.Opened)}");
                    break;
                case "hours" when of == null:
                    hours = Hours.Parse(row.Rest);
                    if (hours == null) Wrong(row, $"'{row.Rest}' are no hours: write hours 6:00 to 19:00");
                    break;
                case "closed" when of == null:
                    if (row.Rest.Split(" until ", StringSplitOptions.TrimEntries) is not [var says, var until] || Hours.Clock(until) is not { } late) Wrong(row, "write closed <talk> until <hour>, such as: closed cleaning until 21:00");
                    else if (!_book.Talks.TryGetValue(says, out closedTalk) || closedTalk.Radio) Wrong(row, $"there is no talk '{says}'");
                    else closedUntil = late;
                    break;
                case "plays" when of == null:
                    plays = row.Rest;
                    if (!_played.Contains(plays)) Wrong(row, $"there is no quest '{plays}' in quests/{(_played.Count == 0 ? "" : $": write {string.Join(", ", _played.Order())}")}");
                    break;
                case "bucket" when of == null:
                    if (!_book.Lines.ContainsKey(lines = row.Rest)) Wrong(row, $"there is no bucket of lines '{lines}': write a block 'lines {lines}' with rows such as '{JobMoments.Morning}: A bright day ahead.'");
                    break;
                case "parks" when of == null:
                    parks = place(row.Rest);
                    if (parks == null) Wrong(row, $"there is no place '{row.Rest}': write the name of a place line, <hub> <x,y>, <hub>.<road> at <position>, or <x,y>");
                    break;
                case "if" when of == null: terms = Terms(row, row.Rest); break;
                default: Wrong(row, $"'{row.First}' is unknown here: use place, deck, radius, driving, action, starts{(of == null ? ", opens, plays, hours, closed, bucket, parks, name, sign or if" : " or carries")}"); break;
            }
        }
        if (!seen.Contains("place")) Wrong(head, $"{head.First} {(of == null ? name : head.Rest.Split(':')[0])} has no place");
        bool marks = of == null && !seen.Contains("starts") && opens == null && plays == null && sign != null;             // it only marks a place on the map
        if (of == null && !seen.Contains("starts") && opens == null && plays == null && sign == null) Wrong(head, $"spot {name} starts nothing: write starts <talk or radio>, or opens <{string.Join(" or ", StoryBook.Opened)}>, or plays <quest>, or sign <{string.Join(" or ", StoryBook.Signs)}> for one that only marks a place on the map");
        if (marks && driving) Wrong(head, $"spot {name} only marks a place on the map: leave out driving");
        if (plays != null && (action == null || called == null)) Wrong(head, $"spot {name} plays {plays}: write action <what the player does there>, and name <what the place is called>");
        if (plays != null && (opens != null || sign != null) || driving && (plays != null || hours != null) || marks && hours != null) Wrong(head, $"spot {name}: plays is for a spot that opens nothing, and hours with a spot where the player presses Enter");
        if (seen.Contains("closed") && hours == null) Wrong(head, $"spot {name} has no hours that it is closed after: write hours 6:00 to 19:00");
        // whatever has a sign on the map has a name for it
        if (called == null && (opens != null || marks || of == null && !driving && talk != null && !talk.Lines.OfType<Say>().Any(s => s.Speaker != "")))
            Wrong(head, $"spot {name} has a sign on the map and no name for it: write name <what the place is called>, such as: name Oki's Repair Shop. The action stays what Enter does there");
        if (called != null && opens != null && _book.Spots.Find(s => s.Opens == opens && s.Called == called) is { } twin) Wrong(head, $"spot {name} is called '{called}' as spot {twin.Name} is, which opens {opens} too: two of a kind never share a name");
        if (opens != null && seen.Contains("starts")) Wrong(head, $"spot {name} starts a talk and opens a place: leave one out");
        if (opens != null && action == null) Wrong(head, $"spot {name} opens {opens} without saying what the player does there: write action <what to do>, such as: action Buy gas");
        if (seen.Contains("parks") && opens != StoryBook.Bed) Wrong(head, $"spot {name} parks the car somewhere without a bed: parks goes with opens {StoryBook.Bed}");
        if (opens != null && driving) Wrong(head, $"{opens} opens only for a car that stands: leave out driving");
        if (driving && talk is { Radio: false }) Wrong(head, $"{talk.Name} is a talk, which takes the keys: only a radio can start while driving");
        if (at is { } p) (marks ? _book.Marks : _book.Spots).Add(new(name, p, radius, driving, talk) { If = terms, Advances = talk == null ? of?.Quest : null, OfStep = of != null, Opens = opens, Plays = plays, Lines = lines, Hours = hours, ClosedTalk = closedTalk, ClosedUntil = closedUntil, Parks = parks, Deck = deck, _action = action, _called = called, Sign = sign });
        return at;
    }

    // ------------------------------------------------------------ talks
    Talk NameTalk(Block block)
    {
        IsName(block.Head, block.Head.Rest);
        var talk = new Talk(block.Head.Rest, block.Head.First == "radio");
        if (!_book.Talks.TryAdd(talk.Name, talk)) Wrong(block.Head, $"there is another talk or radio {talk.Name}");
        return talk;
    }

    void ReadTalk(Block block, Talk talk)
    {
        // where every part begins: each ends with a line that goes to the end of the talk
        var parts = new Dictionary<string, int>();
        if (block.Rows is [var first, ..] && IsPart(first)) Wrong(first, "a talk begins with what is said before its first part");
        int count = 0;
        foreach (var row in block.Rows)
        {
            if (IsPart(row))
            {
                if (IsName(row, row.Rest) && (row.Rest is "end" or "next" || !parts.TryAdd(row.Rest, count + 1))) Wrong(row, $"{(row.Rest is "end" or "next" ? "no part can have the name" : "this talk has another part")} {row.Rest}");
                count++;
            }
            else if (row.First != "?") count++;
        }
        var lines = new List<Line>();
        var rows = new List<Row>();
        void Add(Row row, Line line) { lines.Add(line); rows.Add(row); }
        int To(Row row, string part, int next)
        {
            if (part == "end") return count;
            if (part == "next") return next;
            if (parts.TryGetValue(part, out int at)) return at;
            Wrong(row, $"this talk has no part '{part}'");
            return count;
        }

        foreach (var row in block.Rows)
        {
            var rest = row.Rest;
            if (row.First == "?") ReadChoice(row);
            else if (IsPart(row)) Add(row, new Go(count, []));
            else if (IsSpeech(row.Text)) ReadSpeech(row);
            else if (row.First == "go")
            {
                var w = rest.Split(" if ", 2, StringSplitOptions.TrimEntries);
                Add(row, new Go(To(row, w[0], lines.Count + 1), w.Length > 1 ? Terms(row, w[1]) : []));
            }
            else if (row.First is "set" or "clear")
            {
                if (IsName(row, rest) && _quests.ContainsKey(rest)) Wrong(row, $"{rest} is a quest: set needs another name");
                if (row.First == "clear" && !_set.Contains(rest)) Wrong(row, $"no talk ever sets '{rest}'");
                Add(row, new Mark(rest, row.First == "set"));
            }
            else if (row.First is "offer" or "start" or "advance" or "finish" or "fail") ReadChange(row);
            else
            {
                Wrong(row, $"'{row.First}' is unknown here: a line is <speaker>: <text>, ? <choice> -> <part>, or begins with part, go, set, clear, offer, start, advance, finish or fail");
                Add(row, new Go(count, []));
            }
        }
        talk.Lines = lines.ToArray();
        if (!lines.OfType<Say>().Any()) Wrong(block.Head, $"nobody says anything in {talk.Name}");
        for (int i = 0; i < lines.Count; i++)
            if (lines[i] is Say { Choices.Length: > 0 } say)
            {
                if (say.Choices.Length is < 2 or > MostChoices) Wrong(rows[i], $"this line has {say.Choices.Length} choice{(say.Choices.Length == 1 ? "" : "s")}: give it 2 to {MostChoices}, or none");
                if (say.Choices.All(c => c.If.Length > 0)) Wrong(rows[i], "every choice of this line has an if, so there could be none: leave one without");
            }
        CheckEnds(talk, rows);

        static bool IsPart(Row row) => row.First == "part" && !IsSpeech(row.Text);

        void ReadSpeech(Row row)
        {
            int colon = row.Text.IndexOf(':');
            var (speaker, text) = (row.Text[..colon].Trim(), row.Text[(colon + 1)..].Trim());
            if (speaker.Length > LongestSpeaker) Wrong(row, $"the speaker's name has {speaker.Length} letters, and at most {LongestSpeaker} fit. A text without a speaker begins with a colon");
            if (text == "") Wrong(row, $"{(speaker == "" ? "this line" : speaker)} says nothing");
            Add(row, new Say(speaker, text, []));
        }

        void ReadChoice(Row row)
        {
            if (lines.LastOrDefault() is not Say say || rows[^1].File != row.File)
            {
                Wrong(row, "a choice belongs right below what somebody says");
                return;
            }
            int arrow = row.Rest.LastIndexOf("->", StringComparison.Ordinal);
            if (arrow < 0)
            {
                Wrong(row, "say where this choice leads: ? <choice> -> <part>, or -> next for the line below, or -> end");
                lines[^1] = say with { Choices = [.. say.Choices, new(row.Rest, count, [])] };
                return;
            }
            var text = row.Rest[..arrow].Trim();
            if (text == "") Wrong(row, "this choice has no text");
            if (text.Length > LongestChoice) Wrong(row, $"this choice has {text.Length} letters, and at most {LongestChoice} fit");
            var w = row.Rest[(arrow + 2)..].Split(" if ", 2, StringSplitOptions.TrimEntries);
            lines[^1] = say with { Choices = [.. say.Choices, new(text, To(row, w[0], lines.Count), w.Length > 1 ? Terms(row, w[1]) : [])] };
        }

        void ReadChange(Row row)
        {
            var w = row.Rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int? step = row.First switch { "start" => 0, "advance" => -1, _ => null };
            if (w.Length is 0 or > 2 || w.Length == 2 && row.First != "advance") Wrong(row, $"write {row.First} <quest>{(row.First == "advance" ? ", or advance <quest> <step>" : "")}");
            else if (Known(row, w[0]) is { } quest)
            {
                if (w.Length == 2) step = StepOf(row, quest, w[1]);
                Add(row, new Change(quest, row.First switch { "offer" => QuestState.Offered, "finish" => QuestState.Done, "fail" => QuestState.Failed, _ => QuestState.Active }, step));
                return;
            }
            Add(row, new Go(count, []));
        }
    }

    Quest? Known(Row row, string name)
    {
        if (_quests.TryGetValue(name, out var quest)) return quest;
        Wrong(row, $"there is no quest '{name}'");
        return null;
    }

    int StepOf(Row row, Quest quest, string name)
    {
        int at = Array.FindIndex(quest.Steps, s => s.Name == name);
        if (at < 0) Wrong(row, $"quest {quest.Name} has no step '{name}'");
        return Math.Max(at, 0);
    }

    /// <summary>"parcel active and not met_genzo", "parcel at carry"</summary>
    Term[] Terms(Row row, string text)
    {
        var terms = new List<Term>();
        foreach (var part in text.Split(" and ", StringSplitOptions.TrimEntries))
        {
            var w = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool not = w.Length > 0 && w[0] == "not";
            if (not) w = w[1..];
            if (w is ["times", var job, "over" or "from" or "under", var number])
            {
                if (!_played.Contains(job)) Wrong(row, $"there is no quest '{job}' in quests/ whose times it could count");
                if (!int.TryParse(number, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n)) Wrong(row, $"'{number}' is no whole number of times");
                terms.Add(new(not ^ w[2] == "under", null, default, null, null, (job, w[2] == "over" ? n + 1 : n)));
            }
            else if (w is [var flag])
            {
                if (_quests.ContainsKey(flag)) Wrong(row, $"{flag} is a quest: say in which state, as in {flag} active");
                else if (!_set.Contains(flag)) Wrong(row, $"no talk ever sets '{flag}'");
                terms.Add(new(not, null, default, null, flag));
            }
            else if (w is [var of, "at", var step]) { if (Known(row, of) is { } quest) terms.Add(new(not, quest, QuestState.Active, StepOf(row, quest, step), null)); }
            else if (w is [var name, var state])
            {
                QuestState? s = state switch { "new" => QuestState.None, "offered" => QuestState.Offered, "active" => QuestState.Active, "done" => QuestState.Done, "failed" => QuestState.Failed, _ => null };
                if (s == null) Wrong(row, $"'{state}' is no state of a quest: use new, offered, active, done or failed");
                else if ((_played.Contains(name) && !_quests.ContainsKey(name) ? new Quest(name, "") : Known(row, name)) is { } quest) terms.Add(new(not, quest, s.Value, null, null));
            }
            else Wrong(row, $"'{part}' is no condition: write <quest> <state>, <quest> at <step>, times <quest> from <number> (or over, under) for a quest that opens every time, or a name that a talk sets, with 'and' between them and 'not' before one");
        }
        return terms.ToArray();
    }

    /// <summary>From every line that can be reached there must be a way to the end, and no circle without something said, which would never stop.</summary>
    void CheckEnds(Talk talk, List<Row> rows)
    {
        var lines = talk.Lines;
        int end = lines.Length;
        IEnumerable<int> After(int i) => lines[i] switch
        {
            Go { If.Length: 0 } go => [go.To],
            Go go => [go.To, i + 1],
            Say { Choices.Length: > 0 } say => say.Choices.Select(c => c.To),
            _ => [i + 1],
        };
        var reached = new HashSet<int>();
        var open = new Stack<int>([0]);
        while (open.TryPop(out int i)) if (i < end && reached.Add(i)) foreach (int n in After(i)) open.Push(n);

        var ends = new HashSet<int> { end };
        while (reached.Where(i => !ends.Contains(i) && After(i).Any(ends.Contains)).ToList() is { Count: > 0 } more) ends.UnionWith(more);
        if (Circle(reached.Where(i => !ends.Contains(i))) is { } stuck) Wrong(rows[stuck], $"from here {talk.Name} can never end: lead some choice or go to end");
        else if (Circle(reached.Where(i => lines[i] is not Say)) is { } silent) Wrong(rows[silent], $"{talk.Name} can go in a circle here without anybody saying something");

        // the first line that these lines come back to, once those that only lead into the circle, or out of it, are taken away
        int? Circle(IEnumerable<int> of)
        {
            var left = of.ToHashSet();
            while (left.RemoveWhere(i => !After(i).Any(left.Contains)) + left.RemoveWhere(i => !left.Any(j => After(j).Contains(i))) > 0) { }
            return left.Count > 0 ? left.Min() : null;
        }
    }
}
