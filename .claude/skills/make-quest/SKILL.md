---
name: make-quest
description: Writing and checking quests and story scenes. Triggers: quests/, opening.csv, citycli talk, new quest, dialog, story scene, failure condition.
---

# Making a quest

`quests/README.md` says how a quest is written. What the game can show in a scene, and the scenes the user wants, are in `.claude/skills/designer/` (`notes.md`, `scenarios.md`).

## Tools

`citycli talk --help` has the details.

| To | Use |
|---|---|
| begin a quest | `citycli new-quest <name> <place> <place> ...`: the file plays at once, with the car at the first place and a drive to each further one, and its answer is the file with row numbers. Only the title and the lines are `(to write)`, and `citycli talk` names the rows that still are |
| know which places, faces with their moods, cars and weathers a cell can name, and the points of each quest | `citycli talk` |
| pick a place: what is built there, on which street, and whether a car can stop | `citycli talk --places <town> --text` for the list in seconds. Without `--text` also pictures: read `out/places/<town>_<section>_places.png`, one section at a time. It also works while a quest names a place that is gone: each such place is one line `MISSING:` with its rows |
| find a house for a new place | `citycli talk --places <town>.<street>` for every building along a street, or `--places <town> --type clinic` for one kind in a town: each line is a `place` line to copy, with the floors, the sign's text, a parked car and `BLOCKED` behind its `#` |
| make a new place | P in the game, with the car before it: the `place` line is on the screen and in `out/places.txt` |
| see every screen, each failure with the drive after it, and the quests that follow | `citycli talk <quest> --dir out/<quest>`, then read `out/<quest>/<quest>_sheet.png` |
| judge a move of the camera | its one picture on the sheet: four moments from its start to its end, each with how far it is |
| see only the part that changed | the same with `--only <point>`, or `--from <point>` to play on from there |
| see it as a player with a gamepad does (buttons in the hints, letters for the name) | the same with `--pad` |
| wait less for the next run | nothing: the hidden game of a run stays open 10 minutes, and its first line says whether the run was in it. `--alone` runs without it. The sheet of a quest has the quests that follow it too, so never run those again by themselves. `--times` adds a line that says where the seconds went |
| let a quest wait for the player's state (a wrecked car, another quest's end) | a row `open` below `start`, see `quests/README.md`. With `, without asking` it begins with no offer (rule 13). `citycli talk` lists what it waits for. `citycli talk <quest>` first stops a whole car at its place and says in one line that nothing begins, then puts the car there with that damage |
| pick the number for `damage over` | `citycli talk --damage 10,25,40,60 --at <place>`: one sheet with the car at each, `out/talks/<place>_damage.png` |
| let it get later during a drive (leave in daylight, arrive in the dusk) | `hour` with `17:00, 18:30 at arrival`: the hour follows the way driven, so a quick and a slow driver arrive in the same light |
| write a line about a drive (its length, the light, the street lights) | the lines below each drive of `citycli talk <quest>`: seconds and meters, and the share of the way and the hour at which the street lights come on |
| know that what a quest opens is reached without driving back | its line `spot <name> (opens bed): there after it, and the car stands in its circle`. `SO CLOSE THAT THE PLAYER IS SENT BACK` is a mistake |
| have somebody say a line during a drive, without stopping the car | a row `on the way` above the `drive`, see `quests/README.md`. The sheet has a picture of each |
| see a free repair | the row `repair`: the sheet has the shop before, presses Enter as the player does, and has it again with the car repaired |
| make something depend on how often a job was done, or on the car's paint | the conditions `times <job> from 10` and `the car is <look>` in `open`, `refuse`, `say once` and `end if`, see `quests/README.md`. `citycli talk` lists the conditions and the looks |
| have a line said one time only in a job (a hint, a welcome) | a row `say once`, with conditions before a colon if it waits for something. `citycli talk <job> --text` lists these rows |
| pay more for a delivery that arrives in time | a row `tip` with `in time` right below `pay` with `by the minute`, and rows `say in time one of` beside the customer's `say one of`, see `quests/README.md`. `citycli talk <job> --text` lists each customer's tip and time |
| have the owner of a shop say something that fits the hour (morning, lunch, the last load) | one row `say of the hour` in the job: every load gets a line. The lines are in `talks/job_lines.txt`, or in the shop's own bucket. `citycli talk <job> --text` lists each moment with its hours for this shop and its lines, and says that no hour is without one |
| skip a quest for a player who already has what it sends them for | a row `end if` below `open`: `the car is Pizza blue: pizza_job` |
| open a spot of `talks/` only after a quest of `quests/` (a bed, a shop) | `if <quest> done` below the spot. `citycli talk <quest>` says in one line each that the spot isn't there before the quest and is there after it |
| know from a recording why a circle did nothing or a quest didn't begin | its lines `circles` (`Story.Circles`): each circle near the car with what Enter does there now, the spots that have no circle because they were used, and each quest that waits where the car stands with what it waits for |
| try a point in the game | Page Down and Page Up while the quest plays. H loads the changed file and stays at the point |

The sheet makes each failure happen by itself. Whether a hit or a detour really sets it off is what `QuestTests` shows, on its own small quest.

## The shape of a quest

Each of these was a mistake the user found by playing (1 January 2027). Check them before writing a line.

1. **A quest stands alone.** Whichever way it starts, its first screen has somebody say where we go and why. A goal alone ("To Aunt Mari's") tells the player nothing: they have never heard of her.
2. **A quest never ends in nothing.** Its last line says what the player can do now, or it ends into the next quest. "Go on, take it for a drive!" followed by nothing leaves them with a car and no idea.
3. **What a line promises, the quest then does.** If Mom says to take the car for a drive, the next thing is that drive, with a goal.
4. **A long drive isn't silent by accident.** If nobody speaks during it, the lines before it carry it: the player knows who waits at the end and what the drive means.
5. **One thing is asked once.** After a screen where the player typed or chose something, no second screen asks them to confirm it.
6. **What a person says about the world is true in the game.** "The middle of the night" is not 23:30. Check hours, weather, distances and sides of the street against what the player sees.
7. **A place the player is sent to can be found.** Its name on the map is a name ("Oki's Repair Shop"), never what you do there, and the player's home is marked.
8. **Nothing about time, distance or what will happen is guessed** (principle 8 of `game-design-principles`). Every such line, goal or hint is written after the quest was run and the hour, the lights, the minutes and the meters were read off it: `citycli talk <quest>` and `citycli drive`. Hours in the table prove nothing.
9. **Every stop gives the player something, and two stops in a row are one** (principle 7). A quest ends where the car stays, and what it opens (a bed, a shop) is reached from there. Before handing over, list the stops in order with what each one gives; a stop with nothing of its own goes.
10. **Every point the player reaches says something.** On arriving, a line or an instruction tells them they are in the right place and what comes next ("Return home now", or better a line that fits the moment). A goal that silently changes to the next one isn't enough.
11. **The player agrees to a quest and sees what it gave.** An offered quest asks first, with what it pays. Pay is a number on the screen before and when it is paid. The quest ends with a wrap-up of what the player got at its end (`Story.Gained`: the `pay` rows below its last `drive`; pay above a drive was in the money plate when it was paid), which shows for a few seconds and hides by itself while the player already drives. A job (a quest that opens `every time`) has none: the gain in the money plate is the only sign of a paid delivery. Only a story that leads into its next part goes on without asking.
12. **Text that isn't story is as short as it can be.** Goals, hints, offers, notes and buttons take a few words each; only what people say to each other may take room. Every offer has the same form, made by `OfferLines` in `CityQuest.cs`: the title, the pay, Yes and No. No line says what a button already does or what the player finds out by trying, and nothing is said twice.
13. **The game asks only where the player went to be asked.** A question (Yes / No) appears when the player stopped at a circle or chose a row, never at a moment the game chose: waking up, arriving, a scene ending. A quest that the story gives there begins by itself, with somebody saying why and the goal on the screen; a job the player may take or leave waits at its circle.

## Writing the lines

Read the file of each person who speaks in `characters/` first, and add to it what the quest settles about them.

Before the first line, write one sentence that says what the scene means to the people in it, and hold every line against it. "Their child moves out for good today" gives other lines than "drive to Aunt Mari's", which reads like a visit to a friend. A scene without such a sentence gets lines that only move the player along.

Write all lines of a quest in one go, as plain text, before any of them goes into a table. Then work on them:

1. **Say each line aloud as the person, to the person it is meant for.** Nobody tells their wife what she already knows, or explains the game.
2. **Each line does one job:** it says what happened, what somebody wants, or where we go next. One with no job goes. One with two jobs becomes two short sentences.
3. **A line comes before every change** of place or time. The camera alone doesn't explain it.
4. **Answer the last line.** A question gets its answer, and a request gets a yes together with what happens now ("Get your wife, I'll start the car!"), which leads into the drive.
5. **Use the words people use:** short forms, no "if he can", no "Here is your new car".
6. **Titles, goals and the lines of a failure are writing too.** A failure says what went wrong and what to do. "You" means one person in the whole box.
7. **Names are ours to choose:** short ones that an English speaker reads easily (Sato, Ken, Mari, Hana). Personalities, jokes and a past still wait for the user.
8. **Nobody calls the player a boy or a girl.** No "he", "she", "son", "daughter", "niece", "nephew", "young man": they say `{player}`. "Oh, you're {player}! Mari told me about you."

| Clumsy | Better | Why |
|---|---|---|
| Yes. It's time. | It's time. The baby is coming! | Time for what? |
| *(the camera jumps next door)* | We need a ride! I'll run next door and ask Mr. Sato. | nobody said where we go |
| I'm sorry to wake you. The baby is on the way. Will you drive us to the doctor? | Hello? Wake up, please! / The baby is coming! Can you drive us to the hospital? | too calm, and three jobs in one line |
| Drive your neighbors to the doctor *(the goal)* | To the hospital | the player plays themself and isn't necessarily the neighbor here, so they have no "neighbors" |
| We need a car! | We need a ride! | say what they really want: they ask to be driven, nobody gets a car |
| Of course. Get in! | Of course! Get your wife, I'll start the car! | says what happens next |
| Born today | What is your name? | a label of ours |
| *(the name is asked after driving as the neighbor)* | Hello, little one. / What is your name? | whose name? |
| The night you are born | The night you were born | nobody says it that way |

**Then give the lines to a new agent that knows nothing,** with one line for each picture and no explanation. It retells the story, says what the player does at each moment, where it was unsure, and which lines no person would say. That takes 15 seconds and finds what the writer can't see any more. Change the lines until the retelling is right.

## Nobody hands over a quest that they haven't watched

Tests and the merge only show that it runs. Before the user is told about it, whoever wrote it, and then somebody who didn't, goes through every screen of the sheet in order, as a player who knows nothing, and opens the single picture where the sheet is too small to read. For each picture, answer from the picture alone:

1. **Who speaks, to whom, and where are we?** The place they talk about is the one in the middle and the one that is lit.
2. **What changed since the last screen, and does a line or the camera say so?** A change of place or time needs one.
3. **What do I do now, and why?** Ask it on the first screen and after the last one too: started alone from Esc, Stories in Story Mode, does the quest explain itself, and does the player know what to do when it ends? The goal says it with a place. The player plays themself (the user), so the goal names no role.
4. **Read each word aloud, also titles, buttons and hints.** Would a person say it? Is it there for the player, or is it a label of ours?
5. **Does the picture agree with the line?** Nobody is woken in a house with all its lights on, a parked car is off, and a surprise isn't in view before its line.
6. **What is on the screen that this moment doesn't need?** Keys, clock, build line, frame rate.

Fix what fails before handing over. What only the user can judge, such as the tone, is said with it in one line.

## Traps with places

- **An empty place cell is that of the row above, also across a point.** A `lights` row that names a house moves every row below it there, the `drive` included: name the place again in the `drive`.
- **A spot that a quest ends in needs a radius over 8 m** (the aunt's bed has 9): the drive ends anywhere within 8 m of the place.
- **A drive ends when the car stops within 8 m of the place** (`Drive` in `Stories/QuestActions.cs`). Two places that follow each other need more than 17 m between them, or the second drive is over before it begins.
- **Two positions 6 m apart can be one building.** `talk --places <town>.<street>` has one line for each building, so two lines are two houses.
- **A quest that waits at a place begins once for each visit of it.** A drive that ends there and an offer that was made there use the visit up, until the car has left. Waking up in a bed is a new visit (`Story.Wake`), so a quest for the morning waits where the bed parks the car.
- **The sheet puts the car in the lane of the place's side.** A player who arrives from the other end stands in the other lane, so judge a short second drive from where the first one really ends.

## Traps with time

- **The clock stands still while a quest plays,** also with `goes on`, which only keeps the hour after the end. A drive that should end in another light needs `at arrival`.
- **A line about the light is checked against the hours:** the lamps come on from 17:36 to 17:54 (`Night.Lamps`), and the sun is down at 18:37 (`daylight.txt`).

## Every quest improves the process

A quest isn't done until what got in the way is a line here, a check in the tool, or an issue.

**A job that repeats is text only:** a quest with `, every time`, its customers and its pay (`quests/README.md`, "A job that repeats"), and a spot that `plays` it. Look at the pay, the ways and the damage gate with `citycli talk <job> --text` first, and play it once after that.

**Reuse first, and leave every new piece reusable.** Before a quest needs something new, look for a row or spot line that already does it. What is new is built for any quest: a row or spot line with an example in `quests/README.md`, never code that names this quest. A quest of a new kind (a job that repeats, a shop with opening hours) leaves the steps for the next one of its kind here. When the user finds something that the questions above should have caught, sharpen the question.
