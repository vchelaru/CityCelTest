# CityCelTest

- **Ready to test means on `main`.** The user tests by running the game from this folder. When a change builds, its tests pass and you have looked at its pictures, merge it into `main` and push, without asking first. Then tell the user what to try. Leave proposals they haven't agreed to off `main`.
- Several agents work at once, each in its own worktree next to this folder (`../city-wt-<task>`). Don't edit files in this folder while working on a task.
- `Content/Cel.mgfx` is compiled from `Content/Cel.fx`. When a merge conflicts on it, take either side, `touch Content/Cel.fx` and build.
- Scenes, buildings and the look the user wants: `.claude/skills/citycli/SKILL.md`.
