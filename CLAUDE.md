# Relativistic Cargo Trader (RelativeHaulage)

A single-player 3D cargo-trading game in Unity 6 (6000.6.11f1, URP). The player flies between stars at relativistic speeds, so that amateurs can feel special relativity: clocks disagree, the sky changes, and information arrives late.

Design document (the source of truth for what the game should be):
https://claude.ai/code/artifact/6e21619c-0664-49a7-a7c3-605ac8e1bf82

Check the design doc before building a feature. If the code and the doc disagree, ask the maintainer, and do not decide which is right.

## Layout
- `Assets/Core/`: the simulation. Plain C# with no Unity code, in double precision, under its own assembly definition (`RelativisticTrader.Core`). Ship state, clocks, market, stations, factions, power, autopilot.
- `Assets/Game/`: Unity scripts (MonoBehaviours, HUD, sky rendering, audio, input).
- `Assets/Tests/EditMode/`: NUnit tests for `Core`. Tests live here and nowhere else.
- `Assets/Data/stars.bytes`: baked star catalogue. `SourceData/BakeStars.py` produces it.
- `.plastic` and `ignore.conf` belong to another version control tool. Leave them alone.

## Conventions
- Natural units: c = 1, distances in light-years, times in years. `Units` has the conversions.
- The ship is a Lorentz frame stepped in proper time. Prices and ownership are pure functions of (seed, station, galaxy time) so no world simulation is needed.
- Game logic goes in `Core` with tests. `Game` only draws, plays and reads input.
- Inspector fields get a `[Tooltip]` so truncated names can be read in the editor.
- No C# compiler is available to Claude in its sandbox, so Claude's code is not compiled or tested until the maintainer runs it in Unity. Say so when handing over code.
- When adding a `.cs` file, remember Unity creates its `.meta` file on first import. Commit the `.meta` files that Unity makes.

## Design guardrails
- Never pause or freeze game time. Overlays (comms, help) sit on top of a ship that keeps flying.
- The relativistic drive is forward-only.
- The galaxy clock is hidden from the player.
- No instant knowledge or orders at a distance. Information arrives by light-speed signals and is dated.
- Do not invent design. If a feature touches an undecided area, ask first.

## Working rules
- One purpose per branch, named by type and topic: `feature/power-system`, `fix/rel-speed-readout`, `docs/design-notes`.
- Commit messages: short imperative summary under about 72 characters, with an optional body for the why. Add the issue number when there is one, e.g. `Fix closing speed readout (#12)`.
- Push a branch once the maintainer and Claude have agreed what the work is. Open a pull request only after the maintainer has looked at the work and said so.
- Delete a branch once its pull request is merged, locally and on GitHub.
- Bugs and fixes are tracked in GitHub issues.
- Bug handling: write the expected behaviour first, compare it with the observed behaviour, then make one change at a time.
- Do not remove or rewrite working code that the task did not touch.
