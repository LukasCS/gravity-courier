# Gravity Courier

An original puzzle platformer written as a **Unity 6** project. You are a courier in a closed station:
run left and right, flip gravity while you stand on a floor or a ceiling, and carry every parcel to a
green drop zone without touching the spikes. Six levels, one parcel carried at a time, a clock and a
par time per level.

Web page (once the laptop session publishes it): https://lukascs.github.io/gravity-courier/

The page is a **replay of a recorded real run**, not the Unity game: the Unity WebGL build is not run yet
(see below). Each level's route was played through the game's own rule code and every step was saved
to `site/data/recording.json`; the page draws those saved steps and says so at the top.

## Why this proves the skill (Unity)

- A full Unity project written by hand: assembly definitions for the rules, the game, the editor tools and
  two test assemblies; a `MonoBehaviour` game loop on `FixedUpdate` at 60 steps per second; sprites,
  sounds and text made in code (no imported assets); saved best scores with `PlayerPrefs`; input that
  works with the Input System package or the old Input Manager.
- Game rules kept out of `MonoBehaviour`s in an engine-free assembly (`GravityCourier.Core`,
  `noEngineReferences: true`) using whole numbers only, so a recorded list of inputs replays exactly.
- Tests at both levels: EditMode NUnit tests for the rules (the same files also run under plain .NET
  in CI, 28 tests), and a PlayMode test that plays each level's route inside the running game.
- A route finder (`dotnet/Solver`, breadth-first search over the real rule code) proves that every level
  can be finished within par before it ships.
- A batch-mode build script (`Assets/Editor/BuildWebGL.cs`) that makes the scene and builds an
  uncompressed WebGL player for GitHub Pages.

## How it plays

| Rule | Value |
|---|---|
| Run | 6 tiles per second (Left/Right or A/D) |
| Flip gravity | Space, Up or W; only while standing on a floor or a ceiling |
| Fall | gravity 7, top speed 14 tiles per second (units: 1/600 tile per step) |
| Parcels | walk into one to pick it up; carry one at a time; walk into a drop zone to deliver |
| Spikes | touching one sends you back to the start; a carried parcel goes back to its shelf |
| Stars | 3 within par with no deaths, 2 within par, 1 otherwise |
| Score | 1000 per parcel, plus 50 per second under par, minus 250 per death |

Other keys: R restarts the level, G plays the route the solver found, Esc goes to the title screen.

## Run it

Without Unity (what CI runs):

```
pip install -r requirements.txt        # Pillow, for drawing frames
python tools/see_it_run.py             # exit code 0 means every check passed
```

`see_it_run.py` checks: the 28 rule tests pass (the Unity EditMode test files, run under .NET with NUnit);
the route finder finishes all six levels and finds exactly the shipped routes; the recording on the page
matches a fresh run of the current rule code step for step; `site/replay.js` draws every saved step
without errors (in Node, with a stand-in canvas); the page loads from a plain static file server; the
Unity project files are complete; the screenshots are 1280x800. It reports the Unity WebGL build as
"not run yet" unless `site/play/index.html` exists.

Other commands:

```
dotnet test dotnet/Tests                                     # rule tests
dotnet run --project dotnet/Solver                           # find routes, write unity/Assets/Resources/Routes
dotnet run --project dotnet/Recorder                         # record the routes into site/data/recording.json
python tools/draw_frames.py                                  # draw shots/*.png from the recording
python tools/prove.py                                        # re-measure the numbers below
```

With Unity 6 (laptop session, needs a signed-in Unity Personal license):

```
Unity -batchmode -quit -projectPath unity -runTests -testPlatform EditMode -testResults editmode.xml
Unity -batchmode -quit -projectPath unity -runTests -testPlatform PlayMode -testResults playmode.xml
Unity -batchmode -quit -projectPath unity -executeMethod GravityCourier.EditorTools.BuildWebGL.Build -logFile -
```

## Measured

All from one run of `python tools/prove.py` on 2026-12-16 on a Windows 11 laptop (Intel Core Ultra 9 275HX, .NET 8.0.428).
Full output: `tools/prove_out.json`.

- Rule tests: 28 passed, 0 failed (NUnit reports 30 ms).
- `python tools/see_it_run.py`: 9 of 9 checks passed (one of them reports the Unity build as not run yet).
- Route finder: 6 of 6 levels finished with 0 deaths, 231,003 states searched in 436 ms in total.

| Level | Route found | Par | Flips | States searched | Search time | Score |
|---|---|---|---|---|---|---|
| 1. First Shift | 4.70 s | 14 s | 2 | 2,787 | 11 ms | 1465 |
| 2. Ceiling Hatch | 6.10 s | 16 s | 3 | 12,175 | 13 ms | 1495 |
| 3. Two Boxes | 9.45 s | 26 s | 6 | 36,324 | 50 ms | 2827 |
| 4. Service Shaft | 15.35 s | 24 s | 13 | 53,381 | 94 ms | 2432 |
| 5. Spike Garden | 8.42 s | 30 s | 7 | 21,511 | 17 ms | 3079 |
| 6. Night Delivery | 10.03 s | 40 s | 4 | 104,825 | 251 ms | 4498 |

- Recording: 3,243 saved steps (54 s of play), 82,317 bytes of JSON.
- The par times are set for a person playing, so the routes found by search are far inside them.

## Tested versions

- .NET SDK 8.0.134 (rule code built with C# 9, the language version Unity 6 uses)
- NUnit 3.14.0, NUnit3TestAdapter 4.6.0, Microsoft.NET.Test.Sdk 17.11.1
- Node.js 22.23.5 (page script check)
- Python 3.13.18, Pillow 13.0.0
- Unity 6000.0.32f1: **not run yet** (project written for it; see below)

## Not run yet

- **Unity editor import, EditMode and PlayMode tests in Unity, and the WebGL build**: not run yet, needs
  Unity sign-in. No Unity editor or license was available, and no account was made. The Unity side
  (`Assets/Scripts/Game`, `Assets/Editor`, `Assets/Tests/PlayMode`) was only compiled against hand-written
  stand-ins for the few Unity types it uses, to catch typing mistakes; that is not the real UnityEngine.
  Unity will also create the `.meta` files and the rest of `ProjectSettings/` on first open.
- **Package versions** in `unity/Packages/manifest.json` (Input System 1.11.2, Test Framework 1.4.5) are
  the ones expected for Unity 6000.0 and have not been resolved by Unity yet.
- **The web page in a real browser**: the page script was run in Node with a stand-in canvas only.
- **CI and GitHub Pages**: the workflow has not run on GitHub yet (nothing is pushed).
- **A person playing it**: no human play test yet, so the par times are estimates.

## Layout

```
unity/                    Unity 6 project
  Assets/Scripts/Core/    rules (engine-free, tested under .NET too)
  Assets/Scripts/Game/    MonoBehaviour, code-made sprites and sounds, keyboard reading
  Assets/Editor/          batch-mode WebGL build into site/play
  Assets/Resources/       Levels/levelNN.txt and the solver's Routes/levelNN.txt
  Assets/Tests/           EditMode (NUnit) and PlayMode tests
dotnet/                   Core.csproj, Tests (runs the EditMode files), Solver, Recorder
site/                     static replay page, data/recording.json, shots/
shots/                    1280x800 frames drawn from the recording (not Unity screenshots)
tools/                    see_it_run.py, prove.py, check_replay.js, draw_frames.py
```

All levels, rules, art and sounds are original, made for this project. No outside data is used.

## Screenshots

![First shift start](shots/01_first_shift_start.png)

![Two boxes carrying](shots/02_two_boxes_carrying.png)

![Service shaft upside down](shots/03_service_shaft_upside_down.png)

![Spike garden](shots/04_spike_garden.png)
