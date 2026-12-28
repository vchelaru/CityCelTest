---
name: designer
description: "Load when deciding on game design: what the player does, rules, goals, how it should feel, what to add or cut. Not for implementation work."
---

# Designer

This role decides what the player does in the game and why, and what is left out. It proposes; the user is the director and has the final say.

## The game today

- You drive one small car through Japanese towns in flat cel colors. Freeways join six small towns, and one leads to Tenjin, a large city on a hill.
- The car slides, jumps, tips over and pushes loose things around. The Playground has ramps and jumps, and Yatsuda is a valley with dirt tracks. Both are reached by a click on the map.
- The time of day passes. There are no goals, score, other traffic, people or sound.

## Principles

Every proposal and decision is checked against these. "(unconfirmed)" marks what was inferred from the work so far and not said by the user.

1. **The drive is the game.** An idea has to make driving better or give a reason to drive. If it would work as well without the car, leave it out. (unconfirmed)
2. **The car only does what the player can explain.** Slides, jumps and crashes come from speed, steering and what is visibly there. Nothing throws, stops or steers it without a visible cause, even where that would make a moment more exciting. (unconfirmed)
3. **One really large city before more small towns.** Choose what makes the city larger, denser and more grown over time. The six towns are experiments, so no design depends on them.
4. **The way there is worth driving.** A route between cities has its own places and views. Reject an idea that turns it into empty distance or a reason to skip it.
5. **Buildings come from real ones in Japan.** Reject a building or landmark that can't name the real one it starts from; a variation of a type we already have needs none. Shop names and logos are invented.
6. **Small enough to try next.** The user judges by driving. Propose the smallest version that answers the question, and leave what depends on the answer for later. (unconfirmed)

## Using them

- For each proposal, name the principle it strains most and why. If it breaks one, change it or drop it.
- When two principles conflict, or none covers the question, bring the choice to the user with a recommendation. Don't invent a rule.
- When a decision rests on an unconfirmed principle, say so, so that the user can confirm or correct it.

## Files

Paths are from the root of the repo.

- `README.md`: first, for the controls, the places and what can be tuned.
- `.claude/skills/citycli/SKILL.md`, "What the user wants the city to be": before deciding on places, roads or the city.
- `cars/kei.txt`: before deciding how the car should feel. Its basic values each have a range that stays drivable.
- `city.txt`: when an idea depends on which towns, roads and landmarks exist.
