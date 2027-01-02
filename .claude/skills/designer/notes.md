# Design notes

This is the current thinking, and any of it can change. Numbers are starting points, and none are settled until they've been tested.

## What a scene can use today

- **There are no human figures in the world, for now** (user): no player, nobody at a door, in a room, in a car or on the sidewalk. People exist only as a face and text in the dialog box.
- A scene is made of places seen from outside, cars, weather, the hour, light, the camera, fades, and dialog. There are no rooms.
- So the player is the car. Never suggest that somebody wakes up, walks, waves, hands something over or gets in.

## Direction

- An open-city game in the vein of GTA, without its emphasis on violence and crime.
- Everything in it is positive. The story is uplifting and encouraging, and okay for kids.
- Heavy things need balance. Too much: driving a critically injured friend to the hospital, who dies if the player is late. Wanted: a Ghibli-like feel, where real-world things make it seem like an actual world instead of a Disney fairy tale.
- Slow and cozy, with Stardew Valley as the reference for the feel: going slowly, enjoying the scenery and fulfilling quests. Not about craziness, wrecks or killing.
- The big goal: driving slowly is enjoyable in itself, unlike in other driving games. The user's first idea of what it takes is how the world looks and feels: day and night, amazing lighting, haze, weather, particles, wildlife, puddles that splash, and a world where things happen, such as airplanes leaving contrails.
  - Slow shows you more: things you miss at 100 km/h, such as a cat on a wall, a shop changing its sign or a neighbor watering plants. Slow is the better way to play without punishing fast.
  - The world changes: the same road differs by hour, weather and season, and because of what the player did. Weather comes first.
  - The car feels good at 40 km/h: gentle weight, a lean in corners, a soft bounce. Narrow streets with things close to the road make slow feel like moving.
  - Drives have a rhythm: every minute or so something small happens, such as a view opening up, a train crossing or a radio call. Short trips with a few of those beat long empty ones.
  - The test: one five-minute drive in the old neighborhood, fully polished. It works if you want to drive it again the next day. The final verdict waits for sound, which does much of the work in a cozy drive.
- New things are always introduced through story, and with care, before they become routine.
- Principle: any cost, like rent, damage or repairs, can take the player to 0 but never below. At 0, the people they know help them work their way back up.
- Renting can end in a gift: once someone knows the player well, they may say "You know what, just keep it."
- At 0, the player keeps the use of what they rent, like the navigation system with its line on the maps.
- Principle: systems are married to each other. Everything the player buys or does to a car has a use in gameplay: a blue car for pizza, a clean car for a movie scene, a van for flower deliveries. In Forza, painting or fixing up a car looks nice and is pointless.
- Principle: there is always something to do, but not everything. Most missions are locked until the player earns their way in, by having the right car, look or condition. "Nobody is locked out" is not a rule for single events. Some jobs, and joining a friend in co-op, stay open to everyone and earn less.
- People will still play in a silly way, and the game can't be too strict about that.
- Set in an invented place that looks Japanese. Nobody calls it Japan, and its customs, history and map are made up.
- 90s style: no cell phones and no Google Maps.
- Kids expect a "blue line" to follow, as in a real car or in Forza, so it isn't something to unlock. Maybe it's borrowed or rented in the story. Open: whether it shows only on the maps or on the road too.
- Any Japanese text in the game has to be checked for correctness.

## Scope

- Ambitious, because AI can build so much: a really large world, a lot of dialog and a lot of relationship threads.
- Finish one neighborhood completely first: five or six people, real threads, small purchases, the van job and evenings. The user's kids play it. Then it's the standard for the next neighborhoods, built one at a time, each with its own idea.
- Each part of a town has its own purpose, and quests grow out of that. Sakura is the test, with deliveries only for now, see `towns/Sakura/NOTES.md`.
- New test towns keep coming, each in an empty spot of the map with new roads to its neighbors, so that the map fills up and connects more and more. Later, old test towns are removed completely and new ones take their places. Before each new town, talk with the user about what the last one taught.
- The first neighborhood is an old one at the edge of the big city.
- The full game has to run well on an ordinary family laptop.
- No sound for now, so no music, engine sounds or babble sounds yet.
- Co-op is a must, at least in free roam. Online comes first, each player on their own computer, including two laptops in the same house. A small group, more than 2 but fewer than 8, joins by invitation only. Single player and co-op are the same game: the world belongs to the player who started it, and others join and leave it whenever they want. For now, whatever a joining player earns belongs to that world's profile, and player 1 gets to spend it. How it works in the story gets decided later.
- A joining player drives either a free basic car in a different color, which earns less money, or one of player 1's own cars, which earns the full amount. That gives buying more cars a real benefit in multiplayer.

## Build order

Core systems and gameplay modes now, the story later. In the finished game the story comes first and introduces each mode.

Where it stands, as the user sees it (31 December 2026):

- **Systems:** most of them work, the core ones are fun to play, and the rest can surely be built. Performance is what is left to get under control.
- **Conceptual design,** such as quests and how they are threaded, goes well and can go on at any time.
- **The world is the critical path,** half design and half tech. The layout of the towns is the weakest part of the game, and quests need good places to stand in. The way there is to build towns, learn from each, and make each round faster than the last.
- **Today's world is for learning, so don't perfect it.** It will be changed a lot. What counts is finding the principles and being able to change things quickly. Put finishing touches in fast, and leave out work that only makes this one map more complete: ways in to every farm were called a waste. A rule or tool that every later world uses is worth the time.
- **Towns feel the same from inside.** There are many, but driving through one is like driving through another. For later, while the towns are still being tried out: each one has to feel different from the driver's seat.
- **A big downtown is badly missing,** like the center of Tokyo.
- **Streets are a mixture.** Small city streets belong in it, but far fewer than now.
- **Stories can be written before the world is final.** They belong to people and kinds of places ("the baker, on a shopping street"), never to coordinates or to one town's streets. When the world is redone, only where each person lives is set again.

Prove the big, risky systems first, the ones that may not work or may run too slowly, like night lighting and visible car damage. Money, percentages and other plain logic are certain to work, so they can wait and don't count as proving anything.

Each one gets a quick prototype that only answers whether it can work, in this order. The first two can be done side by side.

1. Night lighting: can headlights, streetlights, signs and lit windows fill a street, look good in this style and still run fast, also in the browser? Can remote roads be really dark, with the city's glow visible from far away?
2. Car damage: do dents land where the car was hit, add up over many crashes, and still look right with flat colors and outlines?
3. Characters: can we make people who fit this style, and many of them who don't all look alike? Waits for the mocks. The user worries most about how people look: cars and buildings are easy for Claude to make, and people haven't been proven. Buying ready-made characters is out, because matching this style would be near impossible. Also: can a street full of them walk and dodge convincingly without slowing the game down?
4. A really large world: does it stay fast and look right with a huge city full of tall buildings in view?
5. Lots of dialog: can a writer agent keep many characters distinct over hundreds of lines?

Large changes in the height of the land are a risky system too: how do they look in the game? As of 2026-12-29 agents are working on this, on night lighting and on people.

Co-op belongs in this list too, proposed for the top next to night lighting, because it touches every system. Can two players online drive in the same city, with the same traffic, and bump into each other smoothly?

## Quests and money

- **The city of the story is Watase** (user, after driving it). New quests are written for its places. Where the parents live is under Story.
- **A quest is a list of any number of points, each at a place with a name,** such as "the neighbor's house" or "the doctor's office" (user). A point does any mix of things: dialog, starting or ending the quest, a change of weather, fading in and out, moving the camera, and more kinds later. Nothing is built for just a start and an end. Maps can change, and as long as the names exist, no quest breaks: the names stand in the map itself, and never coordinates in a quest.
- **Making quests gets easier with each one, like making maps** (user), with tools and apps that help. It grows step by step: a tool is built when a real quest needs it.
- **Quests are content and not code** (user): plain tables like CSV, easy to view and edit, one row for each thing that happens at a point.
- **A quest can have conditions that make it fail at once** (user), each quest its own, written in its table with numbers that can be tuned. The first two are one hit of more than a given damage, and leaving the path by more than about a block. Then it fades out, says a line and starts over.
- Quests are deliveries, driving people somewhere, or meeting someone.
- **Every quest advances a story or a relationship** (user). None is filler.
- **Many quests are closed until the player buys what opens them** (user), and some purchases, like a car or a house, are very expensive.
- **There is far more to buy than money to buy it with** (user): dozens or hundreds of cars. The player can never have everything, so each purchase is a choice.
- **"Do you remember when..."** (user): the player can always say this to a person and gets the list of the quests done with that person, each with what it paid and what it could have paid, and can play any of them again. A replay pays in full every time, so a player who loves a quest can keep earning from it.
- **A quest's requirements always hold, also in a replay** (user), such as a car at full health. The player sees them when the quest is highlighted.
- **A perfect run gets a gold star** (user). It is only for collecting and opens nothing, so that no quest feels impossible.
- **The player is never stuck** (user). Whatever the car's state and money, something that moves them on can be started. A set of open quests that all need a car above 50 % is a dead end for a player at 20 %, and must not happen.
- **Some quests that need no repaired car are always open** (user), above all at the beginning. The first quests of the story have no requirement on the car.
- **That holds for the world, not for each place** (user). All quests of one place may need an undamaged car, such as picking up the guests of a fancy hotel. Then the player has to leave and go somewhere else.
- *(idea, user)* Quests that need a damaged car, such as going undercover.
- Open: whether the pay is shown dropping during the drive.
- **A quest's pay goes to the car's repairs first, and the player gets what is left, never less than 0** (user). It counts all damage on the car at the finish, old and new, and repairs as much as it took. With a quest of $300 and a repair of $500 the player gets $0 and a car that is $300 better. So a wrecked car never earns full pay. Each car has its own cost of repair, by its value: a beater is cheap to fix.
- **Each quest has its own rules about damage** (user): some can't be started with a wrecked car, some allow no damage, some fix the car for free (filming a movie, the derby).
- Most jobs pay the same however long they take, and a few have a deadline. Finishing faster only means getting the money sooner. Driving fast is fine if nothing gets damaged, but going slow is the sure way to make money.
- Clean driving is where the player earns more. Damage may be charged for, and staying above a certain condition (like 80%) gives a boost (like +20%).
- Every system has a time and place, also the wild ones. Driving fast belongs to the night racing clubs. Wrecking things belongs to a movie studio, with many scenes: a fast course where hitting objects makes the chase exciting, wrecking into another car to stop it, and a cliff or a big jump as the finale.
- Different movies need different cars, like a jeep for a dinosaur chase. Some lend the player the car and pay less. Others are only open to a player who owns the right one, even if that's a little unrealistic.
- For movie scenes and similar jobs, the studio may fix the damage for free: "We know this will bang up your car. Don't worry, we'll fix it up." The player's own car may have to be fully repaired before the scene, so the studio isn't a free repair for old damage. The studio has an on-site shop that can do it right there, but it costs more than the player's own mechanic.

## Quests in co-op

- When a quest starts, the other players can choose to teleport to it, so that everyone starts together.
- Togetherness bonus: a meter fills while the players are within a certain radius of each other and moving toward their destination. It only fills up to a certain amount, so driving around in circles over and over doesn't pay.
- *(proposal)* The meter counts meters that bring the group closer to the destination than it has been so far. Circles then add nothing, and a full meter means they drove the whole way together. It never goes down, so nobody gets blamed for falling behind.
- Open: what each player does in a quest, such as a delivery that one car could do alone.

## Damage and repairs

- Only hitting things hard damages the car. Small scrapes cost nothing.
- Rough driving matters for what's inside: some jobs carry something delicate, like a cake or a carsick passenger, that reacts to hard braking, sharp turns and bumps.
- Damage works like health (likely): below 0, or some other value, the quest is lost. A lost quest gives 0 reputation (tentative).
- Damage shows on the car where the wreck happened, and adds up in a way that looks realistic.
- A repair undoes damage, and nothing else: no tape or mismatched parts. If the player can only afford a little, it undoes a little.
- How bad it looks depends on how hard the hit was, and a hard one crushes the corner. The user has tested the damage in the game and it is where it should be.
- The player can take a janky car to the next quest, but starts it closer to losing, and that quest's pay goes to the repairs first (Quests and money).
- Some quests require a clean car.

## Reputation and progress

- Reputation comes from visiting, not from paying. The player can visit anyone to gain it; needing a repair just forces a visit.
- Visits to a person are unlocked. While they don't know the player, a visit is worth nothing. A quest that introduces the player starts the reputation. Open: one quest, or several.
- The player chooses relationships by doing the quests that unlock them. The game controls how many are open, so nobody has 50 threads that are impossible to track. People the player hasn't met yet are still there later.
- Only a few threads are open at once. A new introduction comes when an open thread reaches a resting point, so the player never sees a limit. Two introductions can come together, so the player picks who to meet first.
- The quest list is organized by person, with one line on where things stand with each.
- A thread is mostly a few filler quests, and every few quests one that tells the story, where the player really builds a relationship with the person.
- A thread has an ending. After it, the person leaves the list and stays a friend to visit, with no more tasks.
- One visit per person per day counts, and visits should have something new in them.
- Start with one neighborhood and a small cast with real stories.
- Maybe: gifts, and favors done by driving for people. People hint at what they want.
- A body shop that gets to know the player gradually charges less.
- This is the player's progress. Better cars cost more to repair, but rising income and falling repair prices overcome that over time.

## Out of the car

- Decided: every place is entered the same way. The player stops in a circle on the ground and presses Enter, and they talk and choose in the dialog box. A picture of a yard, a counter or a dinner table with people in it was the earlier idea, and has to wait until there are human figures. They never walk, and leaving puts them back in the car where they stopped.
- Mocks of what characters look like are needed first. That comes later.

## Rags to riches

- Every purchase matters. The opposite of this game is Forza Horizon's progress, which the user hates: constant money, wheel spins and free cars, awards that are a chore to click through, and a car collection that means nothing.
- Spending money all the time is fine. Coffee gives a tired player a boost for a while, and they pay for it later. At dinner with friends they can offer to pay, or have to pay for themselves. Small permanent things for the car give a feeling of ownership.
- The money the player earns is always connected to the community.
- A house stores the player's cars, and is also where they host events with people they've met and have good relationships with.
- The delivery van is always bought, never given, because it's a goal to work toward.
- Money buys lots of small improvements along the way, so the player doesn't play for a long time getting nothing. The big things, like the house, may be bought in steps. Open: what the small things are.
- The player can paint their car. A look costs money once, and is free to return to later. Looks matter to the car club, for magazine photo shoots, and for jobs that need the car in the brand's color, like a blue car for pizza deliveries.
- Some quests are free to start, and others are unlocked by paying for something, like a paint job. The player earns their way to the next set of quests and keeps what they bought.
- The test for everything the player can buy: who does this bring them closer to? If there's no answer, it doesn't go in the game.
- Events introduce the player's friends to each other. They include driving: picking up food, collecting guests, taking people home at night.
- Events are held outdoors, in a yard or on the street, to keep them cheap to build.
- The player works up to buying their own place to stay, takes care of their car, upgrades it, and buys new cars.
- There may be more than six cars, but having them all takes a huge amount of time. Which one to get is a choice, and it costs the player.
- Garage space makes the choice of cars real: the house has few parking spots until the player builds more.
- Some jobs require certain vehicles. A delivery job lends its van for a "rent", and the player has to take care not to damage it. Later they can buy their own van and stop paying rent.
- A fancy sports car opens photo shoots: driving to scenic places for magazine ads and covers.

## Day, night and sleep

- A day lasts 32 real minutes (`minutes` in `daylight.txt`): the night from sunset to sunrise takes a third of it (`night 0.33`, about 10.5 minutes, 1 for each game hour), and the hours with sun take the other 21.5, about 1.6 minutes each. Set times like a 9:00 job or a dinner invitation work with that. GTA V runs a day in 48 minutes (2 for each game hour all day); Stardew Valley runs its day from 6:00 to 2:00 in about 14 minutes.
- The player can skip ahead to a chosen time, by napping at home or sitting in a café. The café can count as a visit.
- There is day and night. Night graphics still have to be worked out.
- Night looks different from place to place, which makes the world feel real: a glowing city, quiet moonlit areas, and remote places so dark that only the headlights show the way. Coming to the bright city from far away in the dark is a great experience.
- Sleep isn't required, but the player gets tired. After 24 hours awake the surroundings get harder to see. After 36 they risk falling asleep at the wheel and having an accident, and may wake up at home or in the hospital.
- Lost sleep may add up until the player catches up.
- Some jobs need the player at a set time, like a delivery job at 9:00 am. Others happen at night, like car clubs that meet at midnight and race in the streets for money, at some risk. The player has to choose between a late night and work the next day.
- Street racing stays for now, but the user may change it. It has to have no intent to hurt anyone and a story reason that makes it okay, like "Let's race to X, the streets are empty at this time of night". The alternative discussed is a car meet with racing only on a closed track.

## Characters

- Everyone the player talks to has their own personality, speech patterns and phrases, so each of them feels a certain way. This is important, and worth a lot of work by a writer agent. The characters themselves get worked out later.
- Some people are unthankful for the player's work. The player can be nice anyway, or never work with them again. With time and kindness they come to respect the player, which shows that kindness is important.
- When things start to feel routine, a reveal shows what the work meant. Example: after many deliveries that helped an owner's business grow, he finally says how much it meant to him. He may invite the player to dinner, which they can miss, and give them a gift that has an impact on the game. The player can also buy that thing themselves.
- No people on the sidewalks. The user decided against them (31 December 2026), so towns are planned to look right without any, and nobody asks again unless the user brings it up.
- We choose the names ourselves: short ones that an English speaker reads easily, nothing complicated (user). The neighbor is Mr. Sato.
- **Places have names of their own, like "Miko's Car Modding Shop"** (user). The map shows that name, never what the player does there, and the player's home is marked on it.
- **Each person has a file in `characters/`** (user), where their personality and way of speaking are built up. Read it before writing a line for them.

## How the story is told

- While driving: one or two short lines at a time, held for a calm moment like a red light or a straight, empty road. A passenger's story is spread over the trip, a line per stop.
- On arrival: a short talk of four to six lines, with a choice in it.
- Without words where possible: a shop's new sign, a cold drink on the counter.
- No AI voices. Each character has a babble sound while their text appears, as in Animal Crossing, that fits their personality. A few big moments, like a call from Mom, may get a real actor.
- Decide about voices again after watching whether the user's kids can follow the text while driving.

## Story (an idea so far)

- **In the final story the player starts in a small town and drives down to the city** (user). The parents and the neighbor live out there, a little remote. The drive to the doctor on the night of the storm stays short all the same. Until there is such a town, the parents live next to Watase or at its edge (user).
- **The drive to the aunt's house is longer, into the city, and very sentimental** (user): at sunset, as the street lights come on. The quest sets the hour.
- **The drive to the aunt is the second quest the player drives themself, and two to four times as long as the drive on the night of the storm** (user). An accident on it matters little: nothing makes it fail.
- **If the player arrives there with a wrecked car, the next quest is the aunt teaching them that a car can be repaired** (user). At the repair shop the person knows who they are, from the aunt, and repairs it for free this one time. A player who arrives without damage isn't told about it.
- **Some quests lie in wait for a condition** (user). They are not offered or mentioned until it holds, and start when the player next comes to their place in that state: the repair quest waits until the player returns to the aunt's house with a wrecked car.
- **Nobody calls the player a boy or a girl** (user). We don't know which they are, and they may be neither. No "he", "she", "son", "daughter", "niece" or "nephew": people use the player's name.
- **After the 16th birthday the player leaves home and lives with their aunt** (user). She introduces them to the people of the town.
- **The quest after the birthday is the drive to the aunt's house** (user). There she welcomes the player to stay and tells them where to park, so the house has a parking spot for the player.
- **At the aunt's house the player can go to sleep and chooses the hour to wake up** (user).
- **Layouts will change, so quests only name places** (user). Threads of quests can be designed before the towns are final.
- Sentimental and nostalgic, the way the user might look back on their own childhood.
- The player's parents buy their son or daughter a car and send them to the big city to make something of themselves. To the player it's just exciting: the game opens on a beautiful morning, slowly driving toward the city in wonder. The user's newer opening scene is in `scenarios.md`.
- A relative in the city may help, which starts the introductions.
- The car was secretly a big sacrifice, revealed later in the game.
- The player can choose to drive back home and build a relationship with the family, or not. Not going means they never thanked them, which makes the reveal hit harder.
- The player keeps the first car forever and can't sell it.

## Sakura, the first grown town

The user played it and was not impressed: long curved roads are boring, the long straight ways into town too, and the same buildings repeat over and over. It is a test to learn from, probably nowhere near final. Nothing gets fixed until the user says so.

## Shinto, the big downtown

The user played it: an improvement, with some good things. Bad: far too much of a grid, which Japan isn't; long, boring, straight roads; the road overhead mirrors the road below it, which makes it pointless; its ramp is an intersection, which is weird. The numbers are in `towns/Shinto/NOTES.md`, the rules in `WORLD.md` 28 to 31. The next step is the tools, not mending this town.

## The next town: one big city with everything

The user, 2026-12-31: "can we get one big city that has everything, small parts, big parts, gradual, gaps, organic growth, etc."

- One city that grew over time: its density falls gradually and unevenly from the center to the fields, with small old quarters inside the big part and gaps left on purpose.
- It is the first town planned with `citycli sketch`. The user about its second map, between Shinto and Minato: "the map looks great!" Its shape is settled.
- Its sections are then built on all computers at once, so the plan splits it into parts that share no files.
- The send-off on the 16th birthday is the player moving out for good, in the car the parents just gave them. It is a goodbye, never a visit or a sleepover, and Aunt Mari's house is home from then on.
- The drive to Aunt Mari stays at its length for now (2.3 km, about 6 minutes, measured). Watase is 1.8 km wide and her house is already the farthest with a parking spot, so a longer drive waits for the small home town.

## The first job: the tofu shop (user, 1 January 2027; not built)

- The morning after the arrival, Aunt Mari sends the player to a tofu shop in Watase. Pizza is kept for a job tied to paint.
- The first delivery is a story quest with lines. After it the shop is a job without end: take a load, deliver, come back, take the next. Every delivery pays.
- The shop is open during the day (the user said about 8:00 to 19:00; the designer proposed 6:00). From closing until two hours later they are inside cleaning and say to come back tomorrow. After that nobody is there.
- Its damage rule: pay never shrinks and the car may be dented freely, but past a certain damage the shop gives no more loads until the car is repaired (designer's proposal: 40 %, where the repair quest begins).
- Less money than the repair costs: the shop sends the player to Aunt Mari, who pays all of it, every time, and the player keeps what they have. With enough money she doesn't pay and gives the repair quest instead, which the player pays. The most this can be worth is one repair, so it is no way to cheat.
- Designer's proposals the user liked as a whole: paid at the customer and not back at the shop, and a different customer each time with pay by distance.
- This job is the first thing that pays, so money is built with it.
- What the user missed on first playing it, for every quest and job from now on: a quest that is offered asks before it begins and shows what it pays and needs; the pay is shown before and at the moment it is paid, as a number; the player's money can always be found; every quest ends with a wrap-up of what the player got, shown for a few seconds and hidden by itself, so the player drives on and is never stuck on it.

## Proposing a look
- What the game has today is one candidate and no default. Judge it, say what is weak, and draw whole alternatives beside it; never ask the user to pick between two of today's pieces. (user, 2027-01-01)
- The interface has no agreed style yet. Pages: branch `ui-guide`, run `ui-guide` in `CityCli/Tests/UiGuideRun.cs` takes the pictures of every piece.
- The "Paper slip" direction was tried on 1 January 2027 (price tag, receipt, talk slip, paper instruments, all running on branch `paper-money`) and dropped by the user: "I don't love this new style... We tried, this needs a deeper effort." The interface keeps its old look (dark plates, chrome dials), and the guide is written from it. A new look is a project of its own that the user starts; don't propose one in passing.

## The economy (user, 2027-01-02, being worked out)
- Every price is counted in minutes of deliveries. The pay of a 1-minute delivery is the base price; the drive back isn't counted, and tuning starts from there.
- First numbers from the user: a full tank 3 minutes; a full repair of the cheapest car 2 minutes (they are torn: gas should cost less than a wrecked car, but repairs shouldn't punish hard); the cheapest paint 5 minutes, each next one about 20 % more, rounded to even values; the first bar of an upgrade about 15 minutes.
- In the game since 2027-01-02 (table "Prices" in `quests/README.md`; the two numbers are `delivery 1000 10` in `shops.txt`): a delivery of one minute pays 1,000 yen, and each further minute adds 10 % to all of it (2 minutes 2,200, 5 minutes 7,000); minutes are the way's meters at 40 km/h. A liter of gas 111 yen (a full kei tank 3,000), a repair of the kei 20 yen a percent (2,000 in full; the other cars in their old ratio, the super 22,500), paints 5,000, 6,000, 7,000, 8,500, 10,000 by their place in the list (further ones 12,000, 14,500, 17,500, 21,000, 25,000), the ram bar 15,000. The tofu job's ways are short: 497 m to 1,367 m, so it pays 730 to 2,270 yen. The first story delivery pays a fixed 1,000.
- The offer of a delivery shows one number, the pay of that delivery, never a formula (user, 2027-01-02).
- A longer delivery is the better deal: it pays more per minute than a short one (user, 2027-01-02). Pay is worked out from the delivery's minutes (its measured meters at a set speed, never the time the player took), times the base price, times a bonus that grows with length.
- Later topic the user named: relationships at gas stations.
- Gas stations remember the player (user, 2027-01-02): each station counts what the player has bought there, in tanks, fractions included. Its price falls 3 % for each of the first 5 tanks and 1 % for each tank after that, forever, with no floor: price = base x 0.97^min(t,5) x 0.99^max(t-5,0). After 5 tanks 14 % off, after 30 a third off, after 100 two thirds off. A part of a tank counts as that part. Settled by the designer: a "tank" is one fixed number of liters for every car, and the price of a fill is the one at its start.
- The pump shows the player their price and percent off at that station (user agreed). Vehicles with much larger tanks will come (planes): the count is in liters, so they earn the discount by what they buy.
- The gas station's panel (user, 2027-01-02): one bar, what is in the tank solid white, what the fill adds green and hatched with "+15.0 L"; the player's price beside the usual one struck through with the percent off. A bar never uses yellow for an amount that isn't money, nor green for what the player doesn't have yet. Built as a mock on branch `pump-mock`; issue 104 has the details.
- Paint (user, 2027-01-02): each paint in the shop has its own fixed price, the cheapest 5 minutes, each next one in the list roughly 20 % more; the order of buying changes nothing. Prices are clear numbers (steps of 500 or 1,000) with small jumps, so that no formula shows: 5,000, 6,000, 7,000, 8,500, 10,000, 12,000, 14,500, 17,500, 21,000, 25,000. A paint bought for a car stays that car's forever; another car needs its own purchases.
- The ram bar costs 60 minutes (user, 2027-01-02): it removes most repair bills for good, so it isn't a first upgrade step. The 15 minutes are kept for the first bar of a real upgrade (speed, grip) when those exist.
- Repair (user, 2027-01-02): "users get in wrecks all the time. This needs to be beginner friendly." A full repair of the kei costs 3.5 minutes (between the 2 they named and the 5 the designer proposed), and repair shops give the same discount as gas stations, counted in full repairs. Don't raise what wrecks cost to make another system matter; lower the other thing's price instead.

## The second job: the pizza shop (user, 2027-01-02)
- It unlocks after 10 tofu deliveries: Mrs. Tomo says the pizza place may need drivers, if the player wants to go. The designer works out the dialog.
- Pizza is tied to painting: the shop hires a car in its blue ("Pizza blue" in the paint shop).
- Being drafted on branch `pizza`. Proposed by the designer and not agreed yet: a pizza that arrives in time pays a tip; being late costs nothing.
- Faces: one generic face for every speaker without a picture, until the game's style is settled (branch `generic-face`).
- Homes that a job delivers to are called by a family name ("the Mori house"), short and easy for English speakers, with nothing told about the people (user, 2027-01-02). Pizza's: Mori, Sato, Hara, Kato, Abe, Ueda, the Kashiwa flats, the Ono farm.
- Lines by the time of day (user, 2027-01-02): a shop's owner adds a line that fits the moment when handing over a load (morning and first load, midday, afternoon after a few deliveries, close to closing with the closing time, the last load, after closing). One shared bucket for all shops first; a shop gets its own bucket later, which replaces the shared one moment by moment. The user's example lines are in the issue "Lines by the time of day for a shop's job".
- The day is 32 real minutes (user, 2027-01-02: 64 "takes too long").

## Weather (user, 2027-01-02, being designed)
- Weather varies by itself, but not at random: most days are fair, "weather should be kinda rare, severe weather very rare", and free weather never reaches damaging wind (EF0 and up) unless the story asks for it.
- The story can force weather and time. When a quest ends, the free weather takes over again.
- It changes gradually and in a natural order: a rain storm builds with clouds, then wind, then rain.
- The design is being written by an agent; it becomes an issue for the coder.
- The user doesn't read Japanese (2027-01-02): what a sign says in Japanese is the designer's call. Check that each sign says what the place is, that a driver can read it arriving, and give the meaning in English when showing a picture.
- What the player enjoys is not rationed (user, 2027-01-02, on the lines by the time of day: "EVERY interaction with the tofu person should have flavor text"). Keep a repeated moment fresh with more lines and no line twice in a row, never with silence.
