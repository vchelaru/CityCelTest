# To do

For when the immediate work runs out.

- **Snow.** Haze comes with it as with rain, and the air is clearer after it: see `HazeNow.Weather` in `Haze.cs`, and `Rain.cs`.
- **Wildfires** (issue 42), after the burning wrecks (issue 41, branch `burning-wrecks`), whose fire and smoke they use. Decided by the user:
  - Only a burning car starts one. No lightning: it would feel random, players wouldn't see the connection, and in reality it is very rare.
  - Each time the fire spreads, the chance that it spreads again gets smaller, so it dies out by itself.
  - Burnt trees stay burnt until the game restarts.
  - Later: they grow back slowly, over days in the game. A session is shorter than one such day today, so nobody would see it yet.
