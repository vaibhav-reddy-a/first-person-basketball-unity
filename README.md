# First-Person Basketball — Unity Port

Full Unity port of the browser game: half-court shootaround, practice-vs-defender,
1v1 and 2v2 match modes, with the analytic shot solver, timed shot meter, procedural
arms, auto-dribble, catching, passing, steals/jump-blocks, and bot/defender AI.

Everything is **built from code at runtime** — court, glass backboard, torus rim,
physically simulated net, gym environment, textured ball, characters, UI, and
synthesized audio. You do not author any scenes or import any assets to play.
A clean upgrade path to rigged characters (Mixamo) is included.

---

## 1. Install Unity (you don't have it yet — follow exactly)

1. Download **Unity Hub**: <https://unity.com/download>
2. In Unity Hub → *Installs* → *Install Editor* → pick **Unity 6 LTS**
   (version `6000.0.x LTS` — any 6000.0 patch is fine). Include the
   **Mac (Apple silicon)** build support that's selected by default.
   - This project uses Unity 6 APIs (`Rigidbody.linearVelocity`,
     `PhysicsMaterial`). **Unity 2022 or older will not compile it.**
3. In Unity Hub → *Projects* → *New project* → choose the
   **Universal 3D** template (URP) → name it anything → *Create project*.
   - The code is pipeline-agnostic and also runs on a Built-in (non-URP)
     project — you just lose the post-processing extras (see below).

## 2. Add the game

1. Quit nothing — with the project open, copy the `Assets/HoopsFPS` folder from
   this repo into the project's `Assets/` folder (Finder is fine; Unity
   auto-imports when you refocus the editor).
2. One project setting: **Edit → Project Settings → Player → Other Settings →
   Active Input Handling → Both**. (The code uses the classic Input API; the
   URP template ships with the new Input System active.) Unity restarts the
   editor when you change this — let it.
3. Open the template's `SampleScene` (or any empty scene) and press **Play**.
   The whole game self-assembles: gym, hoop, ball, teammate, defenders, menu.

> First run reality check: this port was written without a Unity install to
> compile against. If the Console shows red compile errors on import, copy the
> first few error lines back to the assistant — they are typically one-line
> API fixes, and one round trip should clear them.

## 3. Playing

Menu (mouse): **Sandbox Shootaround**, **Practice vs Defender**, **1v1 Match**,
**2v2 Match**. Esc pauses back to the menu. After Start/Resume, click once to
capture the mouse.

| Input | Action |
| --- | --- |
| Mouse | Look |
| WASD / Shift / Space | Move / sprint / jump |
| LMB hold + release | Shot meter — release in the green for a guaranteed swish |
| T | Trajectory preview toggle |
| E | Pass to teammate (chest/lob by distance, leads a moving receiver) |
| B | Spawn a practice lob at yourself |
| R / G | Reset ball / reference perfect free throw |
| H / P | Controls overlay / live tuning panel |

Game rules ported 1:1: meter windows scale with distance and shrink while
moving/airborne/contested; defenders press the ball and poke careless dribbling
(stand-still dribbling gets progressively riskier); you steal by staying on the
carrier ~3s or jump-blocking a rising shot; matches are first-to-11,
make-it-take-it, check-ball after makes, live possession flips on rebounds.

## 4. Tuning

Two options, both live:
- **P** in game opens the tuning panel (meter, shot arc, steals, defender, bots,
  movement, audio).
- Menu bar **HoopsFPS → Create Config Asset** creates
  `Assets/HoopsFPS/Resources/GameConfig.asset` — every gameplay constant in the
  inspector, persisted between sessions. Without the asset, code defaults
  (the tuned values from the web build) are used.

## 5. Upgrading graphics with downloaded assets

Every visual has a drop-in slot under `Assets/HoopsFPS/Resources/HoopsFPS/`;
gameplay never knows which tier is rendering, and deleting a prefab falls back
to the procedural version. Gameplay surfaces (floor plane, lines, rim, board,
sensors) always stay code-built so the physics is exact.

| Slot (prefab name) | Replaces | Notes |
| --- | --- | --- |
| `BotCharacter` | All bot bodies | Rigged + animated — see section 5b |
| `BallModel` | Ball visual | Auto-scaled to the collider diameter |
| `Environment` | Gym walls/bleachers/ceiling | Placed at court center; size for a ~15×14m court at origin-to-+z |

Where to get assets (all free tiers):
- **Unity Asset Store** (best integration): in a browser, assetstore.unity.com →
  search "basketball court", "gym interior", "sports hall" — plenty of free
  packs. Buy/claim in the browser, then in Unity: *Window → Package Manager →
  My Assets → Import*. (If the registry warning blocks My Assets, sign into
  Unity Hub with the same account.)
- **Sketchfab** (sketchfab.com): filter Downloadable + CC0/CC-BY, search
  "basketball", "basketball court", "gym". Download as FBX or glTF, drop the
  file into `Assets/HoopsFPS/Characters/` (Unity imports it), then drag it
  into the matching Resources slot as a prefab.
- **Mixamo** (mixamo.com): characters + animations, see below.
- **Poly Haven / ambientCG**: CC0 PBR textures (wood floors, concrete, padding)
  to upgrade materials on any of the above.

To fill a slot: import the model, drag it into an open scene to check
scale/orientation, then drag it from the Hierarchy into
`Assets/HoopsFPS/Resources/HoopsFPS/` and name it exactly as the slot. Delete
it from the scene. Press Play.

## 5b. Rigged characters via Mixamo

The bots render through a two-tier visual system. Out of the box they are
procedural (capsule body, swinging limbs, readable poses). To upgrade to real
animated characters:

1. Go to **mixamo.com** (free, Adobe account). Pick a character (e.g. one of
   the athletic models), download as **FBX for Unity, T-pose**.
2. Download animations **with "In Place" checked** where offered. Get one of
   each, names containing roughly: *Idle*, *Jog/Run*, a hand-raise/wave (for
   calling), a *dribble/hold*, a *shoot/throw*, a *catch*. Mixamo's search has
   multiple basketball-specific clips — anything close works; the importer
   matches by name substring.
3. Drop the character + animation FBXs into `Assets/HoopsFPS/Characters/`.
   Select the character FBX → Inspector → Rig → **Humanoid** → Apply. Do the
   same for each animation FBX.
4. Select all the animation FBXs in the Project window, then run
   **HoopsFPS → Build Bot Animator From Selected Clips**.
5. Drag the character model into the scene, add an **Animator** component with
   the generated `BotAnimator` controller, then drag it to
   `Assets/HoopsFPS/Resources/HoopsFPS/` and name the prefab **BotCharacter**.
   Delete it from the scene.

Next Play: teammate and defenders automatically use the rigged character
(driven via Speed/Call/Hold/Shoot/Catch animator parameters). Delete the
prefab to fall back to procedural bodies. First-person arms remain procedural
by design (they're tuned and they read well); swapping in FPS-arm assets is a
future step.

## 6. Project layout

```
Assets/HoopsFPS/
  Scripts/
    Core/    GameConfig (all tuning), GameEvents (typed event contract),
             ProceduralAssets (materials/textures/torus), Bootstrap, SurfaceMarker
    Court/   CourtBuilder (gym + floor + OOB), HoopBuilder (glass board, rim ring,
             stanchion), NetSim (verlet net), ScoringSensors (makes/swish/2-3pt)
    Ball/    BallController (state machine, grab/launch/knock-loose), ShotSolver +
             ShotMath (the analytic solver + shared error model)
    Player/  PlayerController, PlayerArms (+ArmPoses, two-bone IK), Possession,
             Shooting (meter), Pass, Catch (+steals/jump-block, B spawner)
    Bots/    BotVisual (procedural body / Mixamo tier), TeammateAI, DefenderAI
    Modes/   ModeManager (menu/pause), Sandbox, Match1v1, Match2v2
    UI/      HudController, DebugPanel
    Audio/   AudioSynth (generated clips), AudioDirector (event-driven)
  Editor/    Config asset creator, Mixamo Animator builder
```

Engine-design notes: physics at fixed 60 Hz (`Time.fixedDeltaTime` set in
Bootstrap) with Rigidbody interpolation; the ball uses ContinuousDynamic CCD
against the 24-sphere rim ring; all gameplay state changes happen in
`FixedUpdate`; tuning constants live only in `GameConfig`.

## Post-processing (URP projects only)

Bloom/vignette/ACES are gated behind a scripting define so the code compiles
on any pipeline. In a URP project: **Edit → Project Settings → Player → Other
Settings → Scripting Define Symbols** → add `HOOPS_URP` → Apply. Skip this on
Built-in projects.

## 7. Troubleshooting

- **`error CS0234: 'Universal' does not exist in 'UnityEngine.Rendering'`** →
  fixed in this version (post-FX moved behind the `HOOPS_URP` define). If you
  see it, you have the old `Bootstrap.cs` — re-copy `Assets/HoopsFPS`.
- **Pink/magenta materials** → Built-in project: materials auto-fall back to
  the Standard shader, so this should not happen; if it does, re-copy the
  folder. URP project: should not happen at all.
- **`[Package Manager Window] Unable to perform online search ... lacks valid
  authentication credentials`** → unrelated to this project and harmless for
  playing: the editor isn't signed in / can't reach Unity's package registry
  for *search*. Sign into Unity Hub or ignore it.
- **`InvalidOperationException ... Input`** → step 2.2 (Active Input
  Handling = Both) wasn't applied.
- **Two audio listeners warning** → harmless; Bootstrap disables template
  cameras/listeners it finds, but only after load.
- **Ball tunnels through the rim** → confirm `Physics.defaultSolverIterations`
  logs no errors and the ball's collision detection is Continuous Dynamic
  (Bootstrap sets both; only relevant if you modified BallController).

---

## License

MIT © Vaibhav Reddy A
