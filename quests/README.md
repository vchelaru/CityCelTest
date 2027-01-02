# Quests

Each `.csv` file here is a quest, and its file name is the quest's name. Edit it in a spreadsheet program or as text, save, and press H in the running game.
A new one: `citycli new-quest <name> <place> <place> ...` writes a file that plays, with the car at the first place, a drive to each further place with its two failures, and `(to write)` where the title and each line belong. `citycli talk` names the rows that still have it.
In the game, Story Mode of the title screen starts the first quest in the order of the story that wasn't played to its end, and the first of all when every one was. Any other one: Esc, Stories, which Free Mode doesn't have. A quest with a row `open` is in that list only after it was played to its end, and one that opens `every time` never. While it plays, Page Down begins it again at its next point and Page Up at the one before, with the hour, the weather and the car that it would have there.
`citycli talk` finds mistakes and names the row, and lists every place, face with its moods, car and weather that a cell can name.
`citycli talk --places <town>` lists every place of a town with its street and building, and puts a picture of each on one sheet.
`citycli talk --damage 10,25,40,60 --at <place>` shows the car at each of these damages on one sheet, for the number of `damage over`.
`citycli talk <name>` plays it by itself and puts a picture of every line, drive and failure on one sheet. A move of the camera is one picture with four moments of it, from its start to its end. `--from <point>` begins at that point, and `--only <point>` also stops where it ends. `--pad` shows it as a player with a gamepad sees it. Its hidden game stays open for 10 minutes, so the run after a change takes seconds.

| Column | What goes in |
|---|---|
| point | Starts a new part of the quest. Empty: the same as above |
| place | A name from a `place` line in `city.txt` or `towns/`. Empty: that of the row above, also across a point: a row that names another place (a house for `lights`) changes it for the rows below, so name the place again in the `drive` after it. For a new one, stop the car before it in the game and press P: the line is on the screen and in `out/places.txt` |
| action | One of the words below |
| who | For `say` and `fail`: who speaks, with a mood: `Dad (worried)`. That is the name on the box. The faces are in `Content/Portraits`, and `faces.txt` gives a name the face of a file that is called otherwise: `Mr. Sato = neighbor`. Without a face yet, the box has the name and a `?`, and `citycli talk` lists who |
| details | See below |

| Action | Details | |
|---|---|---|
| start | the quest's title | always the first row |
| open | `after aunt and damage from 40 and hour 6:00 to 12:00`: conditions with `and` between them. `after` or `before` a quest: it is finished, or it isn't. The car's damage `over`, `from` (the number itself counts) or `under` a percent. `hour 6:00 to 12:00`. `can pay the repair` or `can't pay the repair`: the player's money and the damage of the car. `times tofu_job from 10` (also `over`, `under`): how often a quest that opens `every time` was played to its end, kept with the saved game. `times tofu_job today from 3`: the same for today only, which is not kept. A day ends when the clock's hour goes back, and after a sleep past midnight. `the car is Pizza blue` or `the car isn't Pizza blue`: the paint of the car the player drives, by a look of `paint.txt` or the name a car comes with. `citycli talk` lists all of them and the looks. `, every time` at the end: again and again, not once. `, without asking` as the last words: no box, it plays at once | the row below `start`. The quest lies in wait: when the car stops at the row's place while all of it holds, a box offers it with its title, who it is from, the first drive and its pay, and the player chooses Accept or Not now. After Not now it is offered at each new stop there, at any hour. No `car` row: the player's car stays as it is. Without a box begin only a quest that the row `end` of another one names, and one with `, without asking`: for a quest that the story gives at a moment the player didn't choose, such as waking up (`tofu.csv`). Its first rows then have somebody say why, above the first `drive` |
| pay | `1500`, or `by the minute`: by the length of the way between the two places of the `drive` above it, measured along the streets, so a detour pays no more (see "Prices"). `2000 and 400 per 100 m` still works | the player has the money at once, and the offer says it before, as one number. `{pay}` in a line above it is the same yen: `They pay you {pay} at the door.` |
| tip | `in time` | the row right below `pay` with `by the minute`: a drive that ends in time pays 20 % of that pay on top, in whole tens (see "Prices"). The offer says it under the pay ("Tip ¥490 in 6:00"), and the goal shows the time that is left. Late pays the pay alone, and nothing says so |
| carries | `small`, `medium` or `large`: a package lies on the car until the quest ends. `nothing`: it is gone | `,,carries,,medium` |
| customer | the name in a text, with a place in the column place: `shrine_inn,customer,,the Crane Inn` | several such rows above the first line: each time the quest goes to one of them, and never to the one of the last time. `{customer}` below is that one, as a place, as `who` and in a text |
| say one of | as `say` | of such rows right below each other one is said, and not the one of the last time: `,,say one of,Mrs. Tomo,This one goes to {customer}.` |
| say in time one of | as `say one of` | beside the customer's rows `say one of`, in a quest with a row `tip`: after a drive in time one of these is said in their place, and after a late one none of them: `,,say in time one of,{customer},Still hot! Here's a little extra.` |
| refuse | `damage from 40 and can pay the repair: I can't send tofu out in a car like that.`: conditions as in `open`, a colon with a space, and the line | above the first `drive`. While it holds, `who` says the line and the quest doesn't begin, and nothing is offered |
| say of the hour | nothing. `who` is the owner | for a job that a spot with `hours` plays, below the load's own lines: the owner adds a line that fits the moment of the shop's day, once a day for each moment. The lines are in a bucket of `talks/`, `talks/job_lines.txt` for every shop: a block `lines job_lines` with rows `morning:`, `midday:`, `afternoon:`, `closing:`, `last:` and `closed:`, whose comment says when each is. A shop with `bucket <name>` below its spot has its own block `lines <name>`; a moment that it lacks comes from the shared one. `closed` is said in place of the shop's `closed` talk. `{closes}` in a line is the closing hour. `citycli talk <job> --text` lists each moment with its hours for this shop, the line and its bucket |
| say once | as `say`, or with conditions as in `open`, a colon with a space, and the line: `times tofu_job from 10: Riku's Pizza is looking for drivers.` | said only the first time ever, for a quest that repeats; with conditions, the first time that they hold. Rows below each other are said one after the other. What was said is kept with the saved game, by the words of the line: a line that is changed is said once more. A line with a colon and a space in it needs conditions before it |
| end if | conditions as in `open`, a colon, and a quest or nothing: `the car is Pizza blue: pizza_job` | while they hold when the row is reached, the quest ends there as played to its end, and the named quest begins without asking. Otherwise the next row. `pizza.csv`: a car that is blue already isn't sent to the paint shop |
| say | the line. Without `who` it is a note, in a box with no name and no face, for a point the player reaches alone: `,,say,,The farm. As quiet as Dad said.` | `{player}` is the player's name. A player who has none yet is asked for it before the first line that says it; the sheet says Alex |
| drive | what the quest box says | until the car stops at the place |
| wait | `1.5` | seconds |
| fade | `out 1`, `in 2` | |
| look | nothing for the row's place, `close` for the house there without the car before it, which shows when the camera goes on, or `car`. `in 3` or `car, in 3`: the camera moves there in 3 seconds | the camera of a place stands across the road. When the car stands right below it, it stands further along the road, so that the box of a line doesn't cut the car |
| weather | a `weather` of `clouds.txt` | |
| hour | `23:30`. `9:00, goes on`: the day goes on from there afterwards. `17:00, 18:20 at arrival`: it is 17:00 where the next drive begins and 18:20 where it ends, however long the player takes, and the day goes on from there afterwards | the clock stands still while a quest plays |
| lights | `off`: the windows around the place are dark. `on`: the house at the place has light in its ground floor | two lit houses at most. Only a house with windows can be lit: `citycli talk` names a row that lights nothing |
| traffic | `none`, `normal` | |
| car | a file of `cars/`. Nothing: the player's own car | it stands at the place |
| ask | `name` | one screen: typed with the keys and Enter, or chosen from letters with a gamepad. It goes on only with a name |
| repair | `free`, `paid`: the player pays the price of the shop, or `done`: the car is whole without a screen, and nobody pays | the repair shop's screen opens for the car where it stands, and one repair costs nothing. The next row comes when the player leaves it. A place for it in Watase: `repair_shop_watase` |
| fail | `hit over 5: Careful! Please drive safely.` (percent of damage) or `off the way over 100: ...` (meters) | stands above the `drive`, in the same point. That point starts over. It holds to the end of its point only |
| on the way | `after 20: Nice evening, isn't it?` (seconds of the drive) or `passing <place>: We're halfway.` (within 40 m of a place, at any speed). `who` says it. At most 70 letters | stands above the `drive`, in the same point, as `fail` does. The line shows in the small box at the top while the player drives on, and goes by itself. Once each time the point begins, one line at a time, and it is gone when the drive ends |
| end | nothing, or the quest that starts next | always the last row |

A row whose first cell begins with `#` is a comment.

## Prices

Everything is counted in minutes of deliveries. `delivery 1000 10` in `shops.txt` is the whole rule: a delivery of one minute pays ¥1,000, and each further minute adds 10 % to all of it, so `pay | by the minute` pays 1000 × m × (1 + 0.10 × (m − 1)), in whole tens. The minutes m are the meters of the way at 40 km/h (667 m a minute), never the time the player took. The way is the shorter of the two that a car has from the first place, facing one way on its road or the other, driven without turning around on the spot: the same delivery always pays the same, however the player has parked. The line on the map shows that same way during every delivery (a `drive` with something on the car after `carries`, or one that is paid `by the minute`), with a turn at its start where the car faces the longer one; any other drive keeps the quickest way from how the car stands. `citycli talk <quest> --text` lists what each customer pays and, beside it, the meters of the player's line and those that a run of `citycli talk` drives there, each with `PAID FOR` and the percent where it is more than 10 % from the paid way.

`tip 20 2.5 30` in `shops.txt` is the rule of a row `tip | in time`: 20 % of the pay on top, when the drive took at most 2.5 times the seconds of its way at 40 km/h and 30 more, rounded up to 10 s. A way of 1,466 m is 132 s, so it pays ¥2,460 and ¥490 more within 6:00. The clock starts with the drive and counts its seconds, as `on the way | after 20` does: it stands still in a pause, and the length of the day changes nothing. `citycli talk <quest> --text` lists each customer's tip and time.

| thing | minutes | yen | where |
|---|---|---|---|
| a delivery of 1 minute | 1 | 1,000 | `shops.txt`, `delivery` |
| a delivery of 2 / 5 minutes | | 2,200 / 7,000 | |
| a full tank of the kei (27 l) | 3 | 3,000 | `shops.txt`, `gas 111` for a liter |
| a full repair of the kei | 3.5 | 3,500 | `shops.txt`, `repair kei 35` for a percent; the other cars keep their ratio to it, up to 39,400 for the super. A repair shop takes less from a player the more it repaired for them, as a gas station does: 3 % for each of the first 5 full repairs, then 1 % for each |
| the cheapest paint | 5 | 5,000 | `paint.txt`; each next one in the list costs more, in clear numbers with no formula to see: 6,000, 7,000, 8,500, 10,000, and further ones 12,000, 14,500, 17,500, 21,000, 25,000 |
| a mod (the ram bar) | 60 | 60,000 | `shops.txt`, `mod` |

When a quest ends or is left, everything it changed is as before. After its end a small plate says what was paid and how much money there is now. It goes by itself after a few seconds, and at once when the next quest begins.

**A job that repeats** is a quest with `open` ending in `, every time`, rows `customer`, `carries` and `pay` (and `tip` below it, as `pizza_job.csv` has), and a spot in `talks/places.txt` that `plays` it, with `hours` and a `closed` talk (`talks/sample.txt` says how). `tofu_job.csv` and the spot `tofu_shop` are the example. Nothing else has to be written. `citycli talk <job> --text` answers without a game: the hours, each customer with meters, seconds, pay and tip, and what happens at `--damage 10,25,40,60` with and without the money for the repair. The prices of repairs and the money at the start are in `paint.txt`.

A home with a bed is a spot in `talks/` that `opens bed`: the player sleeps there and chooses the hour to wake up at. `if <quest> done` below it keeps it until the quest is over. `talks/sample.txt` says how.
