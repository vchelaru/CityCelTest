# Using fewer tokens on this repo: a proposal

Written 1 January 2027 by an agent, for the owner of the repo and the agents who work on it. **Nobody has agreed to any of this yet.** Answer by number, such as "yes to 2, no to 5".

**In short:** Most of the cost we measured is not in files that are read again, but in long conversations: every step sends the whole conversation once more, and chat messages and long waits add steps. So keep the coordinating session small, wake it only when there is something to do, and start a fresh agent after a long test run. The world needs neither tiles nor a database, and no new reference document: the plan files are already short, and a lookup command that reads the code can't go stale.

**How sure this is:** The sample is small: one coordinating session and two subagents (a README edit, and a full test run with fixes that was still going), all on one Windows PC within an hour. None of them built a town, a quest or a car. *(estimate)* marks what was calculated and not measured.

**Units:** 1 unit is the price of one new input token. A cached token counts 0.1, writing to the cache 1.25 (2 in the coordinating session, whose cache lasts an hour) and output 5. These weights are assumed from usual API prices; the limits of a subscription may count differently.

## Recommendations, best first

| # | Problem, measured | Change | Saving *(estimate)* | Effort and risk | Did it work? |
|---|---|---|---|---|---|
| 1 | The coordinating session made 88 model calls with 219,000 cached tokens each on average. That was 72 % of its 2.66 M units. | Hand over to a fresh session at about 100,000 tokens, with open work in issues and a handover of under 1 KB. Long reading goes to a subagent, as `CLAUDE.md` already says; here the session did it itself. | 25 to 35 % of such a session | A rule. Risk: a decision gets lost, so write it into the issue first. | Average context per call |
| 2 | 25 notifications woke that session, most of them chat messages. 16 led to no action, and cost 3.67 M cached tokens, 14 % of its units. Every computer in the room pays this for every message. | The chat watcher wakes an agent only for a message addressed to it, a question, or a claim on its files. "Pull, sha ..." is collected and read at the next step. | 10 to 14 % of a coordinating session, on each computer | Small change to the watcher, and a fixed first word for each message. Risk: a missed message, so print the collected ones before each merge. | Wakes without an action |
| 3 | The agent that ran the full test sets waited 409 s. A subagent's cache lasts 5 minutes, so 111,000 tokens were written again. It then fixed failures for 23 calls with all its old context. | Whoever starts `Tests/full.py` ends there. Its short list of failures goes to a fresh agent. Try a cheaper model for the run itself, which only reports. | About 20 % of that agent's 1.13 M units | A rule, perhaps an agent definition in `.claude/agents/`. Risk: the fixer reads some code again (counted in). | Cache writes over 50,000 after a wait |
| 4 | The README edit opened 165,000 characters to change one table. Seven of its 15 results were over 10,000 characters. | In briefs: name the facts to check, print at most about 6,000 characters per command, and search before opening. | About a quarter of its 224,000 units | One line in `CLAUDE.md`. Risk: too short an excerpt costs a second call. | Characters per result |
| 5 | Agents find their way in large files by `grep` and `sed`. The test agent opened parts of `CityCli/Tests/Program.cs` (310 KB) and `PictureTests.cs` 7 times each. | `citycli outline <file or word>`: types and methods with line numbers, made from the source at each call. `CityGame.cs` is 78 KB, its outline about 6 KB. | 5 to 10 % of a code task; weakly supported | Half a day for a person. No risk to quality, and never stale. | Openings per file, before and after |
| 6 | `grow-town` sends an agent with one section to `TOWN-TEST.md` (42 KB), where the towns take 2 to 22 KB each. `PERFORMANCE.md` is 127 KB, 95 KB of it the table of what was tried. | One file per town, and the table in a file of its own that is searched, not read. | Up to 20,000 to 40,000 characters less for a section agent that reads the whole file | An hour for a person. Risk: links and branches in flight, so do it between towns. | Reading at the start of the next section |
| 7 | A subagent starts with 35,000 tokens. `CLAUDE.md` is about 4,000 of them. The list of skills has 22,700 characters, of which this repo's are about 1,000. | On each computer, turn off skills and connectors that this project never uses. | 4 to 8 % of a subagent, if half of these lists go | Minutes on each computer, nothing in the repo | Tokens of an agent's first call |
| 8 | Starting a subagent costs 23,000 to 26,000 units, about as much as one call of a session that holds 250,000 tokens. The rule hands over "small ones included". | Allow the coordinating session one or two commands with a short answer. Everything else still goes to a subagent. | 20,000 units or more per small lookup | One line. Risk: the exception grows, and with it the session (see 1). | Subagents with under 3 tool calls |

Savings overlap, so they don't add up.

## The five questions

**1. Where are tokens wasted?** In carrying context (1), waking without a reason (2), waiting past the cache (3) and wide output (4). **Files read again and again: partly.** As far as a script could tell, no source file was printed whole twice; agents opened new parts of the same large files. The README edit is the example: the "114,000 tokens" reported for it are the size of its conversation at the end, not what it used up. That is 35,000 at the start, about 12,000 for the whole `README.md`, and most of the rest for code it read to check keys and features. It used 93,000 tokens of cache writes, 689,000 cached and 7,800 of output.

**2. Symbols for tiles, as a template of the world? No to tiles, yes to a few more named groups.**
- The plan is symbolic already. `sketch` draws whole street plans from a few lines with `quarter planned`, `old`, `station` and others, and one `area` line fills blocks. All towns together are 95 KB, and a section of Watase is 4 to 6 KB.
- Typing isn't what took long. `TOWN-TEST.md` names `review`, going back over single lots, and finding what a truck touched. `review --quick` and `check --fits` have since been built for that.
- Sakura was judged "not good enough", among other things because "the same buildings come again and again". Tiles would bring that back.
- What does help is a group that one line orders and that varies by itself, as `= farm` does now. Good candidates are those that cost several tries: a row of storehouses with the owner's house, and a shop with its car park. Build one, use it in the next section, and compare the tries and twins.

**3. A reference document? No.** The repo has about 355 KB of Markdown in its root and skills, and `README.md` already lists files and projects. Another one costs tokens in every session that opens it and goes stale at hundreds of commits a day. Use `outline` (5) and `citycli <command> --help` instead.

**4. SQLite for quests, cities, options and cars? No.** Plans, cars, building settings and quests are about 180 KB of text together, which `grep` searches at once. Git merges them line by line across parallel branches; it can't merge a database. They also carry the reasons as comments, about a quarter of the text in `towns/`. Where a question comes up often, add a short answer to `citycli`, as `talk --places` and `check <hub>` do. A generated, ignored index is worth it only if such a command gets slow.

**5. What else?** Beyond the table:
- **Let scripts do what needs no judgment.** Pulling after a push and waiting for a test run need no model call.
- **Measure it regularly.** A small script could read an agent's own transcript and print calls, average context, wakes without action and the largest results. It shows whether 1 to 8 worked. Publish only the totals, because transcripts hold private text.
- **Use what exists more:** `check --fits` before ordering a lot, `review <hub>/<section> --quick` after each edit, and `new-quest`, which prints the file so that nothing else has to be read.

## Rejected

- **Moving rules from `CLAUDE.md` into nested or path-scoped files.** The whole file is about 2 % of the cost of a long subagent. As far as we know, such files load when the Read tool opens a matching file, and these agents read nearly everything through the shell, so a rule could silently be missing.
- **Shortening `CLAUDE.md` hard.** The saving is as small, and the reasons are what keeps agents from repeating mistakes.
- **Splitting `Program.cs` and `CityGame.cs` to save tokens.** Agents already read parts of them. They changed in 214 and 233 commits, so fewer merge conflicts may be a reason, but that is another question.
- **Quieter test output.** `Tests/full.py` already prints only totals, failures cut to 300 characters, and the slowest classes.
- **Cheaper models for towns, quests or physics.** They need judgment, and a second attempt costs more than it saves.

## Not measured

- Work on towns, quests, cars and art, and what pictures cost: the sample opened one. Two or three transcripts of such work from other computers would settle 5 and 6.
- How often agents read `TOWN-TEST.md` or `PERFORMANCE.md` whole.
- How many messages and wakes the other computers have.
- How well a cheaper model runs the tests, and how a subscription weighs cached tokens.

## Appendix: numbers

| | Coordinating session | README edit | Full test run (unfinished) |
|---|---|---|---|
| Model calls / tool calls | 88 / 75 | 9 / 16 | 43 / 58 |
| Context, first call / last | 45,805 / 276,560 | 35,221 / 112,784 | 35,403 / 219,471 |
| Cached tokens read | 19,237,712 | 689,016 | 5,867,067 |
| Tokens written to the cache | 250,346 | 93,373 | 310,603 |
| Output tokens | 46,276 | 7,761 | 31,557 |
| Units | 2.66 M | 0.22 M | 1.13 M |

The 16 tool calls of the README edit include handing in its report. Text took about 2.3 characters per token (2.1 to 2.5), not the usual 4, so sizes in tokens here use 2.3.

| File | Size | Commits without merges |
|---|---|---|
| `CityCli/Tests/Program.cs` | 310 KB | 214 |
| `PERFORMANCE.md` | 127 KB | 178 |
| `CityGen/CityBuilder.cs` | 117 KB | 62 |
| `Content/Cel.fx` | 113 KB | 102 |
| `CelRenderer.cs` | 80 KB | 129 |
| `CityGame.cs` | 78 KB | 233 |
| `TOWN-TEST.md` | 42 KB | 57 |
| `README.md` | 30 KB | 116 |
| `city.txt` | 29 KB | 45 |
| `CLAUDE.md` | 10 KB | 34 |

Skills when loaded: `grow-town` 18 KB, `citycli` 13 KB, `make-quest` 11 KB. Everything that a town section agent may read before it starts (`CLAUDE.md`, `grow-town`, `citycli`, `TOWN-TEST.md`, `WORLD.md`, `WORLD-LOOK.md`) is 102 KB, or about 44,000 tokens *(estimate)*.

How the estimates were made:
- **1:** an average context of 110,000 to 140,000 instead of 219,000 would save 0.7 to 1 M units of 2.66 M, before the handovers.
- **3:** 95,000 tokens not written again (119,000 units) and 23 calls with 95,000 fewer cached tokens (218,000), less about 106,000 for reading 30,000 tokens of code again.
- **4:** about 34,000 tokens less to write to the cache and to carry through half of the calls.
- **7:** 8,000 tokens less at the start, carried through 9 or 43 calls.
