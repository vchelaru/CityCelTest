---
name: grow-town
description: "Turning a square town into one that looks grown, in phases, and improving the process each time. Triggers: larger or organic town, bent or angled streets, town sections, density that thins out, TOWN-TEST.md."
---

# Growing a town

Many towns will be made this way, so each one has to be easier than the last. `TOWN-TEST.md` has the current town: its plan, phases, streets and log. The commands are in the `citycli` skill, and lessons about the land in `MAP-LEARNINGS.md`.

## Working order

1. Read the ground first: level land, rivers, and the roads that already arrive. `citycli map` shows roads only, and `Land.Ground` in `CityGen/Land.cs` gives height and water anywhere.
2. Give the town a reason and an old road through it, then a sketch from above. The user agrees to it before anything is built.
3. Give every section a purpose, one place that shows it from the road with room to stop beside it, and something it sends to and needs from the others. Deliveries follow from that.
4. Try the riskiest new thing alone, on made-up ground, before it goes into a town.
5. Build one section, drive it with `citycli drive`, and only then go on to the next.

## Every phase improves the process

A phase isn't done until what got in the way is written down where the next agent will meet it:

- **The tool or code is wrong, missing something or slow:** fix it if it is small and part of the task. Otherwise make a GitHub issue in this repo, after a search for duplicates, with the steps and what should happen instead, so that an agent can work from it alone.
- **A trap or a way around it that will come up in the next town:** a line or two here, under Traps. Remove it when the issue behind it is fixed.
- **What happened in this town:** the log in `TOWN-TEST.md`, with how long the slow steps took.

## Traps

- `check` says nothing about a street that leaves the level ground of its town. Compare with the `town` line in `land.txt` yourself.
- A side street redraws the buildings on the side of the street it joins. Settle the streets of a section before ordering lots on them, and run `compare` afterwards.
