---
name: make-quest
description: Writing and checking quests and story scenes. Triggers: quests/, opening.csv, citycli talk, new quest, dialog, story scene, failure condition.
---

# Making a quest

`quests/README.md` says how a quest is written. What the game can show in a scene, and the scenes the user wants, are in `.claude/skills/designer/` (`notes.md`, `scenarios.md`).

## Nobody hands over a quest that they haven't watched

Tests and the merge only show that it runs. Before the user is told about it, whoever wrote it, and then somebody who didn't, goes through every screen in order with `citycli talk <quest> --dir out/<quest>`, as a player who knows nothing. For each picture, answer from the picture alone:

1. **Who speaks, to whom, and where are we?** The place they talk about is the one in the middle and the one that is lit.
2. **What changed since the last screen, and does a line or the camera say so?** A change of place, time or of who the player is needs one.
3. **Who am I, and what do I do now?** The goal says both.
4. **Read each word aloud, also titles, buttons and hints.** Would a person say it? Is it there for the player, or is it a label of ours?
5. **Does the picture agree with the line?** Nobody is woken in a house with all its lights on, and a surprise isn't in view before its line.
6. **What is on the screen that this moment doesn't need?** Keys, clock, build line, frame rate.

Fix what fails before handing over. What only the user can judge, such as the tone, is said with it in one line.

## Every quest improves the process

A quest isn't done until what got in the way is a line here, a check in the tool, or an issue. When the user finds something that the questions above should have caught, sharpen the question.
