# CityCelTest

- **Ready to test means on `main`.** The user tests by running the game from this folder. When a change builds and you have looked at it once, merge it into `main` and push, without asking first, and tell the user what to try. The full test sets run after that, and a failure is fixed in a second commit. Only a change to how the car drives waits for its physics tests. Leave proposals they haven't agreed to off `main`.
- **Every check needs a reason.** Before testing something, name what in this change could break it. If nothing could, skip it. The user is often waiting to try the result.
- **The session the user talks to does no work itself.** It hands every investigation, fix, test run and picture to a subagent, small ones included, and keeps to answering, briefing agents, and merging and pushing what they finish.
- Several agents work at once, each in its own worktree next to this folder (`../city-wt-<task>`). Don't edit files in this folder while working on a task.
- **The world will get large.** Positions are 32-bit floats counted from 0,0, whose steps grow with distance: 0.06 mm at 1 km, about 1 mm at 10 km, 8 mm at 100 km. New physics, ground and rendering code works from a nearby point (the car, the eye) and never relies on small differences between large coordinates. The car does this with a floating origin: `CarState.Position` counts from `CarState.Origin`, and `InWorld` is their sum. `IWorld.From(origin)`, `Batch.From` and `CelRenderer.Draw(..., origin)` take the same point.
- `Content/Cel.mgfx` is compiled from `Content/Cel.fx`. When a merge conflicts on it, take either side, `touch Content/Cel.fx` and build.
- Scenes, buildings and the look the user wants: `.claude/skills/citycli/SKILL.md`.
