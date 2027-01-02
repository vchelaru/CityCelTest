namespace CityCli;

/// <summary>One command's help: Summary is its line in the overview, the rest prints with --help.</summary>
record CommandHelp(string Name, string Summary, string Usage, string Details, string Example);

/// <summary>The single source of truth for what each command does.</summary>
static class Help
{
    static readonly CommandHelp[] Commands =
    [
        new("check",
            "Print every mistake in city.txt, with its line and what to change, and the models that are not exported yet",
            "citycli check [<hub>[/<section>]] [--town-only] [--fits \"<lot or landmark line>\"] [--sees <landmark or stands>] [--plan <file>] [--land <file>]",
            """
            It reads the plan and builds the whole city, so it also finds what only shows then: a lot that is taken, a landmark
            without room, a freeway through a town. When the plan has none of those, it looks at the finished city: streets without
            room for a car, streets that leave the level ground of their town in land.txt, rivers that the slope
            around a town lifts over the ground beside them, buildings that face no sidewalk, things that "stands" in land.txt puts into a town or the edge of a road, with a place that is free,
            roads that no car can reach, bridges over nothing, roads on a bank without a reason, rows of trees along a part of a road that have gaps, every freeway driven both ways, and models that stop a car where only low ground is
            to be seen. It also follows every lane of the traffic, and finds roads over the land that begin lower or higher than their
            town, lanes that something stands in, and towns where cars can't turn around to get to a parking place.
            To put something beside a road over the land, write in land.txt how far along and on which side. It finds the place and faces the road:
              stands teahouse on Minami at 1080 left       Also farm, hamlet, grove, shrine, wayside, tree and torii. The meters are those of "shot" and "drive".
            For a freeway that bends too tightly it searches via points that work, and says so when it finds none.
            It writes nothing. A missing model is no mistake in the plan, but counts for the exit code: "shot" exports it.
            Without mistakes it also prints where every ordered lot begins and ends along its road, and its middle.
            With a hub: the lots of that hub only, and the lengths along each of its roads that no lot line has taken.
              lot on <road> at <position> ...              Takes the lot that is at this position, so its middle may be some meters away.
              lot on <road> centered at <position> ...     Puts the middle of the lot at this position and moves its neighbors.
              lot on <road> centered at <position> <side> = farm
                                                           A farm: house, storehouse and shed around a yard that is open to the road, 22 m along
                                                           the road and 20 m deep. Where a street or a lot lies behind, it names the closest place with room.
            --fits "<line>"     Before a lot or a landmark is ordered: whether its line would stand, as in
                                  check Watase/shrine --fits "lot on Fuji centered at 60 right = bathhouse"
                                It reads the town with the line as the last one of the section, or of the hub in city.txt, and says what
                                "check <hub> --town-only" would: "fits" with the lot it gets, or what is in the way there and the closest place
                                below and above on that side of the road where the same check has nothing to say, every 0.5 m. A place where
                                the lot has room and the finished streets complain is listed with the complaint. It writes nothing, and looks
                                at the town alone, in the time of two to four "--town-only". Exit code 0: it fits at the position asked.
            Also with a hub, how much its buildings repeat: the share that has another one of the same model and the same colors within 60 m, the share
            that has one of the same model, and the ten worst places, those with the most in the same colors first. It also names the
            houses beside one of the same kind. The word varied at the end of the hub line gets rid of both, without lot lines:
              hub Alpha A at 0,0 varied walls=white,wood,stone roofs=roof_gray,black
            walls and roofs are the colors that are allowed there, and can also end an area line. A lot line with another type or other colors changes one house. This is no mistake, and doesn't count for the exit code.
            With a hub and all models exported, also the most draws that a frame there will probably have, and where: it looks from every 25 m of its streets,
            both ways, and of the roads that lead there, at 14:00. Traffic counts as usual, and the mirror of a car in reverse, which adds up to 450, not
            at all. PROBABLY OVER THE DRAW LIMIT is a warning only: "drive" there counts the real ones.
            An area line can end with types and how often they come up. 0 leaves a type out, and types it doesn't name stay as they are:
              area oldtown 0,0 -> 90,60 ryokan=2 kura=0
            It is rough: a wide type comes up less in short streets. The usual numbers, to compare with:
              AREAMIXES
            homes=suburb at its end gives each home its own distance from the street, edge and place for a car; also city and old.
            trees=1 at its end makes a closed wood of what is free there, as around a shrine; .5 half as close, 0 none. It wins over trees= of the center line.
            built=.7 at its end leaves gaps between the houses. "center" lets a whole town thin out: see the top of city.txt.
            In an area with new numbers other lots are drawn, so check where its "at" lots are now.
            With a section, as Sakura/center for towns/Sakura/center.txt: its mistakes, lots and streets only, and how many mistakes are elsewhere.
            With a hub, what concerns the town itself comes first, after 2 to 10 s: mistakes in its lines, lots that don't fit, houses without a sidewalk, and all that
            makes its streets undrivable, at once: blocked streets, angles too sharp, crossings too close together, narrow roads with less than 35 cm beside a car, lanes that jump or lead nowhere, a ramp that is too steep, bends too tightly, has no room to leave or to merge or runs through a lot or a landmark of the plan, with what to write in its place, corners where
            a delivery truck has no room. Where another point for the end of a street works, it names it; it tried it on the two streets alone. Without mistakes its
            lots and repeats follow, and warnings: a grid, long straight streets, too few T-junctions and a road overhead that follows a street (TownShape.Limits), traffic lights less than 60 m apart on one road, what reaches into a road on columns, and in a town of sections the streets that no area line covers.
            The rest follows when the whole city is built, with all mistakes once more.
            --town-only         With a hub: stop after that first part, for the many checks while you edit. Its last line says what it didn't look at, so run
                                the whole check before you hand anything over. The exit code is only about the first part.
            --sees <name>       With a hub, and instead of everything above: from which of its streets a landmark of the hub, or a thing that a "stands" line of
                                land.txt puts on the land, is in the driver's view, such as "check Jokamachi --sees castle". For each street and direction
                                it says how much of its length that is, from where to where, how large the thing gets in the picture, and what hides it.
                                It takes seconds and needs no picture, so ask it as soon as the streets are laid, and again when houses stand.
                                Where several have the name, it lists them, to be written as "shrine at 2376,-1446".
            --plan <file>       Another file in place of city.txt, such as Tests/bent_town.txt. It is read without land.txt and drawn.txt, which are
                                about the real city, so all its land is level. Its sections are in the towns/ folder beside it. "map", "shot" and "drive" take it too.
            --land <file>       Another file in place of land.txt, also with --plan, for a town or a road on uneven ground. It needs the towns and roads
                                of the plan. Nothing made from it is kept in Content/Land. "map", "shot" and "drive" take it too.
            Exit code 0: nothing to do. 1: something is listed.
            """,
            "citycli check Minato"),
        new("tight",
            "Say how many cm a car has left in each narrow street of a town, and which thing is closest there",
            "citycli tight <hub>[.<road>] [--plan <file>]",
            """
            It drives the game's car along the middle of each narrow road, and around the corners at its crossings on the best line that it finds there,
            with the width of the other road. It measures to the real models from 12 cm to 1.7 m over the ground, so wares, pots and signs count that stop no car.
            It looks at the town alone and takes a few seconds.
            For each road one line: its tightest place, the cm to what is closest, and what that is. Everything else that leaves less than 35 cm follows, each marked TOO TIGHT.
            With a road, as Jokamachi.Kaji: only that one, which can also be an alley. Roads with two lanes are looked at by "check <hub> --town-only".
            Exit code 0: there are 35 cm everywhere. 1: something is too tight.
            """,
            "citycli tight Jokamachi.Kaji"),
        new("rails",
            "Say in one short answer what a railway over the land is like: heights, bends, bridges, trains, crossings, and what is under the standard",
            "citycli rails [<rails>] [--plan <file>] [--land <file>]",
            """
            For a line 'rails <name> ...' of the plan, or for all of them without a name. Places are meters along it, which a spot of "shot" takes too: <rails> at <meters>.
            It says where the towns lie on it, its heights, the steepest grade and the tightest bend, its bridges and tunnels, and how it meets the roads over the land.
            Of its trains: how long one is around, where two of them pass, and which way between two such places is the slowest: that one sets how often trains come.
            Of each level crossing in a town: how much of the time cars wait there.
            The standard is the Japanese one for ordinary railways. A line may be under it, as a game may, and what a train can't drive is a mistake that "check" names.
            --plan <file>       Another file in place of city.txt, see "check".
            --land <file>       Another file in place of land.txt, see "check".
            Exit code 0: nothing is under the standard. 1: something is.
            """,
            "citycli rails Kanjo --plan Tests/rail_world.txt --land Tests/rail_world_land.txt"),
        new("review",
            "Say in one screen how a town is: what is wrong, worst first, how the drives in went, what is boring, and pictures of all its streets",
            "citycli review <hub>[/<section>] [--quick] [--all] [--before <plan>] [--out <folder>] [--plan <file>] [--land <file>]",
            """
            It builds the city once, and does with it what "check <hub>", "drive --quick <hub>", "shot" and "compare" do.
            On top stands what is wrong, the worst first, each with its line of the plan: mistakes, models that are missing or look open, drives
            that don't arrive or hit something, too many draws, the shape of the streets, and streets on which nothing new comes into view for 15 s or more. Up to 15 lines. Then follow:
              check                 The shape of the town and its draws, when the city has no mistakes.
              compared with ...     With --before: what "compare <plan>" says, up to 15 lines.
              driven in             One drive by each road that leads there, from 500 m before the town to its middle. Each has a number, so
                                    "drive <place> --after <number>" goes on from its end.
              boring streets        How much of a drive along every street has nothing new in view. A house like one seen in the last minute isn't new. A crossing of the street where the driver can turn is, and a landmark by its place.
                                    Then, for each such street, both ways and the worse first: how fast it is driven, and a line for each stretch with
                                    what was new before and after it, all that is new at one moment counting as one, and how much came into view without being new. A model has its lot beside it, as a "lot" line names it.
                                    What is ordered within 40 m and never counted has a line with the reason: too low, beside the car, or hidden by which house.
                                    For a section all of it, for a town 15 lines and the rest in <hub>_boring.txt. With --all every thing by name and second.
              tall buildings        Facts for whoever plans the town, which fail nothing. A count line, then two lists by street and place, 8 lines of each and the rest in <hub>_tall.txt and <hub>_high.txt:
                                    the buildings over 3 floors that have, on one side, no building and no paved ground for 30 m, streets not counted, with that side and what lies there: grass, field, the town's edge,
                                    or by name a park, a square, a river, water, rails or the land of a landmark. "for 40 m": then a building follows. And the buildings higher than the road they face allows:
                                    a lane 3 floors, a street 5, a main road 10, and more only on an avenue within 100 m of another tower. Floors are the number in a model's name (zakkyo_56x5),
                                    and for a type of buildings/ its "floors" line: without one it is never named. With --all what every side of a building meets.
              pictures              One from each end of every street into it by day, and one of each main road and road out at 21:00, up to 16 on a sheet, each with its spot.
            <hub>/<section>     Only the streets of that section, and those of city.txt on which it has a lot or a landmark. It drives on no road into the town.
                                Mistakes are still told from everywhere.
            --all               Also the lots, the free lots, the tight places, the houses that repeat, and every line of the long lists.
            --quick             Without the drives and the pictures, for after an edit. It still names the boring streets and the tall buildings. "check <hub> --town-only" is faster still, and looks at the town alone.
            --before <plan>     An earlier city.txt, or the folder that it is in with its towns/ folder.
            --out <folder>      Default: out/review. Lists there of another review of the same town that are older than its plan are removed, and it says which. The sheets are <hub>_day_1.png, <hub>_night.png and so on, or <hub>_<section>_day_1.png, and older ones are replaced.
            --plan <file>       Another file in place of city.txt, see "check".
            --land <file>       Another file in place of land.txt, see "check".
            Exit code 0: no mistake, and all models are exported. 1: "check" has something to say. Boring streets, the shape, repeats and draws don't count.
            """,
            "citycli review Watase/east --quick"),
        new("map",
            "Draw the city from above, or one hub, to a PNG and print its path",
            "citycli map [<hub>] [--lanes | --heights | --signs] [--out <file.png>] [--plan <file>] [--land <file>]",
            """
            Without a hub: the whole land, with its coordinates for hubs, freeway points and seas.
            With a hub: its roads by name, with the position along each road every 20 m, in the hub's own coordinates. These are the
            numbers that lot and landmark lines and "shot" use. Every building has its type on it.
            In a town with sections, each one has a color for its streets and its name on it. Streets that they share are as ever.
            --lanes             With a hub: the lanes that traffic drives on, with their directions, the turns, and the parking spaces.
            --heights           With a hub that is in land.txt: the land up to 500 m around the town, to find a place and a height for it. Numbers every
                                100 m, in the hub's own coordinates: the height of the ground as it is without the "town" line of the hub, and on water
                                the height of the water. Rivers and lakes with their names and heights, the box that the "town" line makes level, and
                                how far its slope reaches. End it before a river, or the river rises with it. The names on streets and buildings
                                are left out.
            --signs             No map: every sign of the map on M on one sheet, as large as the map shows it in a window of 1280 x 720, with a number
                                and no name, and beside it a .txt that says what each number is meant to be. Show the sheet alone to an agent that
                                knows nothing of the game, and ask what each pictogram shows: a sign that it can't name is drawn again. Default: out/signs.png.
            --out <file.png>    Default: out/map.png, out/map_<hub>.png or out/map_<hub>_heights.png. An older file is replaced.
            --plan <file>       Another file in place of city.txt, see "check".
            --land <file>       Another file in place of land.txt, see "check".
            """,
            "citycli map Minato"),
        new("shot",
            "Take screenshots of places named as in the plan, and print their paths",
            "citycli shot \"<spot>\" [\"<spot>\" ...] [--hour 17:45] [--dir <folder>] [--sharpness 0.5] [--msaa 2] [--draws [--kinds 15]] [--plan <file>] [--land <file>]",
            """
            A spot is one of:
              <hub>.<road> at <position> <direction>       Along the road: from behind the car, driving that way. Across the road: from
                                                           the sidewalk or the edge of the road, at the building on that
                                                           side: the one of a lot line with this position, or the closest.
              <freeway> at <meters> toward <hub>           From behind the car. The meters count from the hub the plan names first.
              <hub>.<road> at <position> <direction> from above
              <freeway> at <meters> toward <hub> from above
              <hub> from above                             The whole hub, seen from the south.
              <hub> eye <x,y,height> to <x,y,height>       From any place to any other, in the hub's coordinates. The heights count from the sea.
                                                           With "at <seconds>" behind it, trains and barriers are where they are then.
              land <x,y> <degrees>                         From behind the car, anywhere on the land, in its coordinates. 0 looks east, 90 north.
              <rails> at <meters> [back] [from above]      Along a railway over the land, from between its rails, or back the other way. "rails" says what
                                                           lies at how many meters.
              <rails> train <1, 2, ...> at <seconds>       A train of a railway over the land, seen from before it, when the drive is that old. A row of
                                                           times follows it around.
              map                                          The map that M opens in the game, with the car where the spot before left it.
              map wide <meters>                            The same map with so many meters from left to right. 40000 shows the whole land.
              map click <x,y>                              From behind the car, on the road closest to this place, in the coordinates of the whole land.
            Direction is north, south, east or west. The position is x on a road that runs east-west and y on one that runs
            north-south, as on "map <hub>". On a road that bends or runs at an angle, the direction is ahead, back, left or right, as its
            points are written in city.txt, and the position is the meters from the first point. Each picture has its spot and the hour written on it.
            Models that are missing or older than their file in buildings/ are exported first, with Blender. That takes a few seconds more.
            One call with several spots is much faster than several calls.
            --draws             Also what the draws of each picture are made of: each kind of building, tree or sign with its draws, triangles and copies in view,
                                the most draws first, and the lines of the plan that ask for it. For a place that "drive" or "check" finds over the limit.
                                Draws that hold several kinds at once are rows of their own, and so are the sky, clouds and effects, so the rows add up to
                                the picture's draws, with their sum in the last row. It counts the traffic, which the picture leaves out.
                                "drive --draws" lists the worst place of a drive in the same run.
            --kinds <n>         So many rows of kinds for --draws, the rest in one row, or all. Default: 15.
            --hour <h:mm>       Default: the start time in daylight.txt.
            --dir <folder>      Default: out/shots. The spot is the file name, and an older file with that name is replaced.
            --sharpness <n>     Pixels of the scene for each one of the window, as in the pause menu: 0.5, 1 or 2. Default: as in the game.
            --msaa <samples>    Of MSAA for the scene: 0, 2 or 4. Default: as in the game, 2 at a sharpness of 2 and 4 below. For comparing looks.
            --plan <file>       Another file in place of city.txt, see "check".
            --land <file>       Another file in place of land.txt, see "check".
            """,
            "citycli shot \"Sakura.Ekimae at 40 ahead\" \"Sakura.Shotengai at 12 ahead\" --hour 17:45"),
        new("stage",
            "Take pictures of models put into the city by a file, such as people",
            "citycli stage <file> [--hour 17:45] [--dir <folder>]",
            """
            The file has lines "put <model> <x,y,z> <degrees>", with the .mesh beside it or a model as "mika*walk_2" for one of the street, "shot <name> eye <x,y,z> to <x,y,z> <lens> [lines <n>]",
            where the lens is half the picture's width at 1 m (the game's: .70), "shot <name> car <x,y> <degrees> [plain]" from the driving
            camera, and "size <w>,<h>". Models of people come from art/people.py.
            """,
            "citycli stage out/people/cast.txt"),
        new("state",
            "Take pictures of named moments of the game, such as a job's offer or its pay, without playing to them",
            "citycli state [<name> ...] [--size 1280x720] [--dir <folder>] [--alone]",
            """
            Without a name: the states of states.txt, whose first lines say how to write one. With names: the hidden game goes to each of them, and its picture is in out/states/<name>.png,
            with its label above it. The answer has a line for each: the file, the label and what is on the screen. Every state begins with a clean game, in a story and a purse of its own.
            The game itself begins in one with --state <name>: the player's own money and finished quests are neither read nor changed then.
            A run leaves its hidden game open for 10 minutes, as talk does, and the next run is in that game. What only comes from motion (the middle of a drive, a crash) is no state: take drive or shot.
            """,
            "citycli state offer paid"),
        new("talk",
            "Check the files of talks/ and quests/, or show every line of one talk, radio call or quest as the game does",
            "citycli talk [<name>] [--from <point> | --only <point>] [--pad] [--times] [--pick 1,2,...] [--hour 17:45] [--size 1280x720] [--dir <folder>] [--alone]\n       citycli talk --places <town>[/<section>] [--text] [--size 1280x720] [--dir <folder>] [--alone]\n       citycli talk --places <town>.<street> | <town>[/<section>] --type <kind>\n       citycli talk <quest> --text | --damage 10,25,40,60\n       citycli talk --damage 10,25,40,60 --at <place> [--size 1280x720] [--dir <folder>] [--alone]",
            """
            Without a name: every mistake with its file and line, or a list of all talks, radio calls and quests. A talk that can't end is a mistake.
            For the quests of quests/ the list has their points with their rows, and what the cells can name: every place, who has a face in which moods, by the name on the box (faces.txt),
            every car and every weather. For a new place, stop the car before it in the game and press P: the line "place ..." for city.txt or towns/ is on
            the screen and in out/places.txt, and the list has the newest three.
            With a name: one picture of each page, and one after the end, with the car near the spot that starts it.
            With the name of a quest of quests/: plays it from its first row to its last, and then the quests that begin at its end. A picture of each line, one of each
            move of the camera with four moments of it from its start to its end, and three of each drive: its start, its middle and its end, each with the hour that it has there in its line, so that
            the light at arrival can be judged. It drives itself at 40 km/h with the real traffic, and says how long the drive took and how many meters it is, and where on it the street
            lights come on: the share of the way and the hour at which they begin and at which they are fully on, or "on from the start" or "never on". Before each drive it makes every
            failure of the rows "fail" above it happen once, without a hit or a detour: a picture of what is said, and one of the drive that begins again.
            Each line of the answer has the point and the row of the spreadsheet. <name>_sheet.png in the folder has all pictures in one, each with its number,
            quest, point and row, FAILS and AGAIN for a failure and the drive after it, and DARK where the scene itself is black.
            A quest with a row "open" lies in wait: the list has its place and what it waits for, and a condition that nobody knows, or that can never hold, is a
            mistake. Played by its name, a whole car stops at that place first, and a line says that nothing begins. Then the car stands there with the damage that it
            waits for, which it got where a new game begins, so that what it lost doesn't lie in the pictures. A spot of talks/ with "if <quest> done" has a line
            that says whether it is there before the quest, and one after it, with whether the quest leaves the car in its circle or how many meters from it.
            A look at a place keeps the car above the box of a talk: when the car stands in the lane below the camera, the camera stands further along the
            road. Where no such point shows it whole, the line of the picture ends with THE BOX CUTS THE CAR.
            A row "on the way" has a picture of its line in the small box, with the drive going on under it.
            At a row "repair" it presses Enter as the player does: a picture of the shop before, and one after with the car repaired.
            --pick and --hour are not for these. quests/README.md says how to write one.
            <quest> --text, or with --damage 10,25,40,60: no game and no pictures, but what the quest asks and pays: its spot with its hours and what is said after them,
            each customer with the pay, the meters that it pays for, the seconds at 40 km/h, the meters of the player's line and those that a run of talk drives there, each with PAID FOR
            and the percent where it is more than 10 % from the paid way, and for each damage what happens with and without the money for the repair.
            A run with a name leaves its hidden game open, and the next run in the same folder is in that game and doesn't wait for one to start. It reads talks/ and
            quests/ again in every run. When the code or another file of the city has changed, a new game starts. The first line, on stderr, says which it was, why a
            new one started and how long the run took. The game ends after 10 minutes without a run, and runs from a copy of this program in the temporary folder.
            talks/sample.txt begins with how a talk, a quest and a spot are written.
            --places <town>     In place of a name: the places of a town that a quest can name, or with <town>/<section> those of one section. The answer lists
                                them by section: name, street, position and side, and the type of building there. NO BUILDING: nothing is built within 15 m behind
                                the street front there, and no landmark has its land there. BLOCKED: a car can't stand in the stop of the place, with what is in
                                it and how far away the game puts the car. Both come from the plan as it is built, not from a picture, and the last lines name
                                all such places. <town>_places.png has a picture of each, and <town>_<section>_places.png those of one section, which is small
                                enough to read at once; the answer names the files with their sizes. A picture is what "look" shows of the place in a quest,
                                with the car where the game puts it, and has its number, section, name, street and building on it. All 53 of Watase take 100 s.
                                A quest or a spot that names a place that no map has doesn't stop it: the first lines are one "MISSING:" for each
                                such place, with its file and rows. Default of --dir: out/places.
            --places <town>.<street>
                                Every building along that street in its order, without a game and in seconds. Each line is a "place" line to copy, and behind its #
                                is the type, the floors, what its signs say, whether its side or back is to the street, a car or truck parked at it, and BLOCKED
                                when a car can't stop anywhere before it. A sign of a built-in type such as ramen or konbini isn't told.
            --type <kind>       With --places: only buildings of this type, such as clinic or house, along the street or in the whole town or section, with the same
                                lines. A type that isn't there is answered with those that are.
            --damage <percents> In place of a name: the player's car at each of these damages, from close by, on one sheet <place>_damage.png, each with the
                                percent asked for and the one that the car has. For choosing the number of "damage over" in a row "open". With --at <place>.
            --text              With --places: the list only, without a game and without pictures, in seconds. It also says what the signs of a building say.
            --from <point>      Of a quest: begin at the first row of this point and not at the start, to see its end without its drive. The hour, the weather,
                                the traffic, the lights, the car and where it stands are as the rows above leave them; nothing of those rows is shown.
                                In the game, Page Up and Page Down do the same while a quest plays: the point before, and the next.
            --only <point>      The same, and it stops where that point ends: the shortest way to see one changed part.
            --pad               Of a quest: as a player with a gamepad sees it, with the buttons in the hints and the letters to choose where the name is asked.
            --times             Of a quest: a last line with the seconds that the run spent on starting the game, on the rows, on driving and on pictures.
            --alone             In a game of its own that ends with the run, as every other command.
            --pick <numbers>    Which choice to take at each question, from 1. Default: always the first.
            --hour <h:mm>       Default: the start time in daylight.txt.
            --size <WxH>        Of the window. Default: 1280x720.
            --dir <folder>      Default: out/talks.
            Exit code 1: the files have mistakes.
            """,
            "citycli talk genzo --pick 2,1 --hour 17:45\ncitycli talk opening --only arrive --dir out/opening\ncitycli talk --places Watase --text\ncitycli talk --places Watase.Sakae\ncitycli talk --places Watase --type clinic\ncitycli talk --places Watase/west"),
        new("drive",
            "Drive the car of the game along the roads or by hand, and see and read what the drive was like",
            "citycli drive \"<place>\" | --hand \"<inputs>\" [--from \"<spot>\" | --after <drive>] [--speed 40] [--for <seconds>] [--every <seconds>] [--hour 17:45] [--car van] [--draws] [--plan <file>] [--land <file>]\n       citycli drive --quick \"<hub>\" | \"<spot> -> <place>\" [...] [--car van] [--draws] [--plan <file>] [--land <file>]",
            """
            It drives with the pedals and the wheel only, in the real traffic: it slows down for bends, stops at red lights and lets others go first.
            It takes the quickest way, as the line on the map does: seconds at the speed of each road, and more for every crossing. It names the roads of that way with their meters.
            Narrow roads, alleys and dead ends have no lanes: there it keeps to the middle at up to 20 km/h, and it never turns around in them.
            A place is <hub>, <hub> <landmark>, <hub>.<road> at <position>, <hub> <x,y>, or <x,y> of the whole land.
            It prints a sheet of pictures from the driving camera, each with the time of the drive, the place and the speed on it, and in words: how far,
            how fast, how much the car leaned, dipped and bounced, what it waited for, hits, and where it is now. It also says where the most draws and
            the most triangles were, counted every 2 seconds of the drive, and warns when a frame has more of them than it may. "shot" takes the places as they are written there.
            It lists the longest stretches of 20 s and more where nothing new came into view, without the time that the car stood. New is a landmark, an
            ordered lot, a crossing, water within 100 m, something that "stands" in land.txt, and a building of a model that wasn't seen in the last minute. It
            counts from where it is a tenth as high as it is far away (a house from about 70 m), and not behind buildings or hills. A bend is nothing
            new, and neither are trees, fields and things far away. Each line ends with what came next.
            --quick               Without pictures and faster than real time, for several routes at once: whether each arrives, the roads of its way, its hits, and about the most draws and triangles
                                  of a frame. A route is "<spot> -> <place>", or only a town for all roads into it, each from 500 m before it. All five roads into
                                  Shinto take a minute. Exit code 1: one didn't arrive, or hit something. Each has a number for --after, too:
                                    citycli drive --quick Shinto "Sakura.Ekimae at 20 ahead -> Sakura shrine"
            --hand <inputs>       Instead of a place: <seconds> [steer <-1 to 1>] [throttle <-1 to 1> | speed <km/h>], and more after a comma.
                                  Steer 1 is left. A throttle below 0 brakes, and drives back once the car stands.
            --draws               Also what the frame with the most draws is made of, kind by kind, as "shot --draws" lists it, with its --kinds. With --quick, of the worst place of all routes.
            --from <spot>         Along a road, as for "shot". Default: where the game starts.
            --after <drive>       Goes on exactly where that drive ended, by its number, or last. The new drive has both in it.
            --speed <km/h>        That it keeps where nothing is in the way. Default: what the traffic drives on each road, such as 20 to 50 in a town
                                  and up to 80 on a freeway.
            --for <seconds>       Ends the drive then, also on the way. Default: when it has arrived, or stood for a minute.
            --every <seconds>     Between two pictures. Default: nine, evenly over the drive.
            --hour <h:mm>         The clock stands still at this time. Default: the start time in daylight.txt.
            --car <name>          A file in cars/. Default: the one in handling.txt.
            --plan <file>         Another file in place of city.txt, see "check". A drive that goes on with --after needs it again.
            --land <file>         Another file in place of land.txt, see "check". With --after too.
            Each drive has a folder of its own, out/drives/<number>. "session" takes the recording in it.
            """,
            "citycli drive \"Sakura shrine\" --from \"Sakura.Ekimae at 20 ahead\" --for 60 --hour 17:45"),
        new("compare",
            "List what an edit of city.txt or land.txt changed, with before and after pictures if you name spots",
            "citycli compare <earlier plan> [<hub>/<section>] [\"<spot>\" ...] [--out <file.png>] [--plan <file> | --land <earlier land.txt>]",
            """
            The earlier plan is a copy of city.txt from before the edit, or the folder it is in. It is built with buildings/ as it is now.
            Towns with sections need towns/ beside that copy: mkdir -p out/before && cp -r city.txt towns out/before, and compare out/before.
            With a section, as Sakura/center: only what changed along its streets, and on which streets elsewhere, with how many changes on each.
            One line for every building, road, landmark, hub and freeway that was added, removed or moved, or is another one now. A line
            for a building begins with a spot that "shot" and this command take. Buildings that only changed their color, floors or
            signs are listed too. Trees and parked cars are not.
            With spots, written as for "shot": also one picture with BEFORE on the left and AFTER on the right, a row for each.
            --out <file.png>    Default: out/compare.png. An older file is replaced.
            --plan <file>       What to compare with, instead of city.txt. As for "check".
            --land <file>       A copy of land.txt from before the edit, for the earlier plan. When city.txt is as before, name it as the earlier plan.
                                Also lists every town whose level ground changed, every freeway and road over the land that moved or has another
                                height, and every river and lake that moved or has another height. Of a road: where, in meters from the hub that the
                                plan names first, as "shot" takes them. Of a river: in the coordinates of the whole land. By how much is always the
                                most, with the place of it. The last line says that nothing else changed. The hills between them are not compared.
            """,
            "citycli compare out/before.txt \"Yunohana.Yunokami at 88 north\""),
        new("show",
            "Show one type by itself, in all its colors, before it is placed anywhere",
            "citycli show <type> [--out <file.png>]",
            """
            One picture with the type on an empty road, from the front and from the front left: one row for every color that its walls
            or its roof come in. The colors are next to each other as they come, not in every combination. It takes the types of lot
            lines, the widest size of each, and landmarks. city.txt is not read or changed, and models are exported first, as for "shot".
            --out <file.png>    Default: out/show_<type>.png. An older file is replaced.
            """,
            "citycli show ryokan"),
        new("mark",
            "List the places marked with Z in the game, or measure how much flickers at one of them",
            "citycli mark [<number>] [--drive <meters> [--back <meters>] [--step <meters>]]",
            """
            Z in the game marks what is under the mouse, for surfaces that flicker. marks.txt keeps the marks and their state. It is
            this computer's own: git leaves it out, and a fresh clone has none until Z is pressed. This command changes
            nothing in it.
            Without a number: every mark with its state, the model under it, the closest road and the surfaces that lie there.
            A note that the player typed about a mark, with the button that the game offers after Z, is the line under it.
            With a number: the same view again, from a camera that moves ahead 3 mm per frame for 16 frames. It prints how many
            pixels within 40 of the mark change and change back, and the path of a picture of the view. 0 is a view that holds still.
            The view is drawn in the weather of the mark, which it prints: clouds, rain, haze, wind, and the lightning that glowed in
            that frame (flash), which is not drawn again. The first marks don't say it, and get the weather of clouds.txt.
            --drive: for what comes and goes only while the car drives, which a mark can't show, since it is made standing. The
            camera and the car drive so many meters straight ahead along the ground, from --back meters before the mark's place, a
            --step (0.1 m) in each frame, at the sharpness of the game. It prints in which frames the model under the mark was in
            the lists of the culling and in which level of detail, as model:level. NOTHING means that it was not drawn. frames.txt
            in the folder it names has a line for each frame, and the sheets beside it have the pixels around the marked place.
            As in: citycli mark 105 --drive 40 --back 12 --step 0.05
            """,
            "citycli mark 3"),
        new("flicker",
            "Measure how much flickers in the whole picture, from places named as in the plan",
            "citycli flicker \"<spot>\" [\"<spot>\" ...] [--hour 17:45]",
            """
            A spot is written as for "shot", without the map. From each one the camera moves ahead 3 mm per frame for 16 frames,
            as for "mark", and the car stands still. It prints how many of the 1280 x 720 pixels change and change back. Surfaces flicker first where
            they are far away, so take spots that see a hub from a distance.
            """,
            "citycli flicker \"Aozora at 60 toward Tenjin\""),
        new("session",
            "Report what happened in the last played session, print its steps, or drive it again to see if a bug is still there",
            "citycli session [<recording>] [--replay | --around <step>]",
            """
            The game records every session while someone plays, in out/sessions/, and the file's first lines explain it. When the game
            starts, it deletes recordings older than ten minutes, except the last one. Copy one that you work with.
            Without a file it takes the last recording, also of a game that still runs.
            Without options: when and how long, events (start, R, map clicks, H, wind, sky and haze where their sliders
            stopped, every lightning), top speed, and the suspicious moments, worst first:
            a place, height or angle that changed more in one step than the speeds explain, a sudden gain of speed, spin or energy, a car
            that is stuck or tipped over for seconds, a car whose underside is 0.3 m or more below the ground, and values that are not finite. It reports what the numbers do, not why.
            --replay                   Drives the recorded input through the physics of the code as it is now, with the car and the city of the
                                       recording. Says that every step is exactly the same, or which one differs first, and then also
                                       lists the suspicious moments of the new drive. Exit code 1 when it differs.
            --around <step>            The lines of the 10 steps before and after a step.
            --around <first>-<last>    The lines from one step to another.
            """,
            "citycli session --around 1234"),
        new("sketch",
            "Draw several street plans for a new town side by side, and write the one you like as road lines",
            "citycli sketch <file> [--seed <n>] [--count <n>] [--beside <hub>] [--out <file.png>] | citycli sketch <file> --seed <n> --to <plan>",
            """
            The file says what is known of the town, one thing in a line, in meters, in the town's own coordinates. # begins a comment.
              town <name> <city|oldtown|station|suburb|grown> <x,y> -> <x,y>     What it is, and two corners of its land.
              arrives <street> <x,y> <north|south|east|west>               A road into it: its name there, where it begins, and the side it comes from. Two or more.
              old <x,y> -> <x,y> [-> ...]                                  A road that was there first.
              river <x,y> -> <x,y> [-> ...]                                Only the roads that arrive cross it. Also slope, for the foot of one.
              station <x,y>                                                The middle of the town, which the first roads lead to. Also shrine.
            A grown city has parts of several ages, and its first roads are yours. In place of arrives and old:
              way <name> <avenue|main|street|quiet|old> <x,y> -> ...       One of its first roads, the oldest first. Where an older one runs, it ends there or crosses it. Two or more.
                                                                           => in place of -> where the view along it may be long.
              rim <name> <type> <x,y> -> ...                               A lane at the edge, of which only parts stay.
              quarter <planned|old|station|offices|amusement|market|homes|village> <x,y> [turned=<degrees>]
                                                                           What the part around this place is, and how its streets lie.
              center <x,y> <m to the fields> [top=<0 to 1>]                Where it is densest, and how tall it gets there. One or more.
              gap <what it is> <x,y> -> <x,y> -> <x,y> [-> ...]            Land that only the first roads enter, by its corners.
              rail <x,y> -> <x,y> [-> ...]                                 The railway. Only the first roads cross it.
              also <line of city.txt>                                      Goes into the plan as it is, such as railway or ramp.
            Every sketch passes "check --town-only", and its numbers lie within those of real Japanese towns, see WORLD.md 28 and 29.
            The same file and number give the same sketch. In the picture: red avenue, orange main, blue street, green quiet, purple lane.
            --seed <n>          The number of the first sketch. Default: 1. For others than those you saw, take a higher one.
            --count <n>         How many, up to 12. Default: 6.
            --beside <hub>      Also draws this town of city.txt, to compare.
            --out <file.png>    Default: out/sketch.png. An older file is replaced.
            --to <plan>         Writes the sketch with the number of --seed to a new file, as a plan with one hub, its streets by quarter. No picture.
                                It has streets only: areas, lots, landmarks and freeways are yours. Edit it there with "check <name> --town-only --plan <plan>"
                                and "map <name> --plan <plan>", then move its lines to city.txt.
            """,
            "citycli sketch out/shin.txt --beside Shinto"),
        new("new-building",
            "Start a new building type or landmark from a working template, and export its model",
            "citycli new-building <name> [--as landmark]",
            """
            The name is one word of small letters, such as bathhouse. It writes two files and touches nothing else:
              buildings/<name>.txt    its size, the space around it, its colors, where steam comes out, and the areas where it comes up by itself
              buildings/<name>.py     builds the model, in Blender
            --as landmark    A landmark: the .txt also has its own piece of land, with what stands on it and other grounds, and landmark
                             lines place it instead of lot lines. No building has a sign on the map on M: a sign is only where the player
                             can do something, and comes from a spot in talks/ with its "name" line.
            From then on lot lines can use the type. It prints what to do next.
            Building models needs Blender and the scripts in art/. Set CITY_BLENDER to Blender's program file, or CITY_ART to the scripts' folder, if they are somewhere else.
            """,
            "citycli new-building bathhouse"),
        new("new-quest",
            "Start a new quest as a file that already plays, with a drive from place to place and a mark where every line belongs",
            "citycli new-quest <name> <place> <place> [<place> ...]",
            """
            Writes quests/<name>.csv and touches nothing else: the start with the player's car at the first place, then for each further place in turn
            the two usual failures (a hit over 5 percent, off the way over 100 m), the drive there with the goal "To <place>", and a line on
            arrival, then the end. Two places make one drive. The title and every line are (to write), and nobody speaks them yet: it writes no story.
            The answer is the file with its row numbers, so nothing else has to be read to go on. "citycli talk" has no mistake in it, and names every
            row that is still (to write), in any quest.
            The name is at most 20 small letters, digits and _. A quest that is there is never replaced. A place is a name of a place line in
            city.txt or towns/: "citycli talk --places <town> --text" lists them.
            """,
            "citycli new-quest first_delivery village_farm east_store"),
        new("weather",
            "Print the calendar of the weather that changes by itself: what each day of a month is, or every hour of one day",
            "citycli weather [--seed <n>] [--days <n>] [--from <day>] [--hours]",
            """
            The weather follows from a seed, a day and an hour alone (WeatherPlan.cs), so this needs no game and says what the game will show.
            A month is 30 days and one shuffled deck: 20 fine days, 5 cloudy, 1 grey, 2 with light rain, 1 with rain and 1 storm. A line is a
            day, or a row of fine ones: its weather, how strong its rain or storm is (mild, normal, strong), whether its storm has hail, and the
            hours at which its clouds come, its peak or its rain begins and ends, and the sky is open again.
            --seed <n>          Default: "seed" of clouds.txt.
            --days <n>          So many days. Default: 30, and 1 with --hours.
            --from <day>        The first day, 1 for that of a new game. Default: 1.
            --hours             For each day its 24 hours instead: the state, how cloudy, the wind of the clouds and at the ground, the rain,
                                the share of lightning.txt's flashes, hail, and the degrees that the wind is turned from that of clouds.txt.
            The states and their numbers are the "weather" lines of clouds.txt.
            """,
            "citycli weather --seed 7\ncitycli weather --seed 7 --from 18 --hours"),
        new("rtc",
            "Try the channel that games over the internet go through, between two copies of this command",
            "citycli rtc offer|answer [--stun] [--seconds <n>]",
            """
            Start "citycli rtc offer" at one computer. It prints one long line, the offer. Start "citycli rtc answer" at the other, paste that line there,
            and paste the line that it prints, the answer, back into the first. Then both send 1200 bytes 30 times a second for a minute, as a game does,
            and say how many came, how many got lost and the longest time without one. Nothing of the game is sent, and no game has to run.
            --stun              Also asks a server in the internet (Cloudflare, else Google) for this computer's address there, which two computers in
                                different networks need. Without it only two in the same network, or two copies on one computer, find each other.
            --seconds <n>       So long instead of 60.
            The lines hold the addresses of the computer, so they are for the other player only.
            Only on Windows and on Macs with Apple's chip: it needs libdatachannel (datachannel.dll, libdatachannel.dylib), which lies beside citycli.
            Exit code 0: packets came, all of them whole. 1: no channel, or nothing came.
            """,
            "citycli rtc offer --stun"),
    ];

    public static CommandHelp Find(string name) => Commands.First(c => c.Name == name);

    public static string Overview() => $"""
        citycli makes and checks the scenes of the city. The plan is city.txt, and its first lines explain what can stand in it.
        Edit the plan by hand; these commands say what is wrong with it and show what it looks like.

        {string.Join("\n", Commands.Select(c => $"  {c.Name,-14}{c.Summary}"))}

        "citycli <command> --help" has the details. Exit code 2: the command itself could not run, and stderr says what to change.
        Run it in the city's folder:  dotnet run --project CityCli -c Release -- <command>
        """;

    public static string For(CommandHelp c) => $"{c.Summary}.\n\nUsage: {c.Usage}\n\n{c.Details.Replace("AREAMIXES", string.Join("\n  ", CityGen.Plan.AreaTypes.Select(a => $"{a,-10}{CityGen.CityBuilder.MixText(new(a))}")))}\n\nExample: {c.Example}";
}
