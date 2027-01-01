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
| open | `after aunt and damage over 40`: the quests that are finished before it, and the car's damage `over` or `under` a percent, with `and` between them | the row below `start`. The quest lies in wait: it is in no list, and begins by itself, once, when the car stops at the row's place while all of it holds. No `car` row: the player's car stays as it is |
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
| repair | `free` | the repair shop's screen opens for the car where it stands, and one repair costs nothing. The next row comes when the player leaves it. A place for it in Watase: `repair_shop_watase` |
| fail | `hit over 5: Careful! Please drive safely.` (percent of damage) or `off the way over 100: ...` (meters) | stands above the `drive`, in the same point. That point starts over. It holds to the end of its point only |
| on the way | `after 20: Nice evening, isn't it?` (seconds of the drive) or `passing <place>: We're halfway.` (within 40 m of a place, at any speed). `who` says it. At most 70 letters | stands above the `drive`, in the same point, as `fail` does. The line shows in the small box at the top while the player drives on, and goes by itself. Once each time the point begins, one line at a time, and it is gone when the drive ends |
| end | nothing, or the quest that starts next | always the last row |

When a quest ends or is left, everything it changed is as before.

A home with a bed is a spot in `talks/` that `opens bed`: the player sleeps there and chooses the hour to wake up at. `if <quest> done` below it keeps it until the quest is over. `talks/sample.txt` says how.
