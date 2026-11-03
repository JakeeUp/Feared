# Feared

**A gothic 2.5D action game where your chain is your sword.** Swing from it, yank enemies in with it, zip to the
heavy ones, and fight well enough that the dead start to fear *you*. Elite fights turn into timing-based, turn-based
battles played right where you stand.

<p align="center">
  <img src="Docs/media/overview.gif" width="720" alt="The hero crossing the moonlit cathedral grounds, then yanking a ghoul in with the chain and finishing it with a combo">
</p>

<p align="center">
  <b>Unity 6 (6000.6.6f1)</b> · URP · Input System · Cinemachine · C# ·
  <b>9 assemblies</b> · <b>~22k lines runtime</b> · <b>~300 automated tests</b>
</p>

> **Status: in development.** One level (the Cathedral) is playable end to end, and the Showcase level has a bay for
> each mechanic. A WebGL build is planned and not yet validated.

---

## Contents

- [The mechanics](#the-mechanics)
- [Architecture](#architecture)
- [Engineering highlights](#engineering-highlights)
- [Getting started](#getting-started)
- [Testing](#testing)
- [Regenerating the GIFs](#regenerating-the-gifs)
- [Controls](#controls)
- [Project layout](#project-layout)
- [Credits](#credits)

## The mechanics

Every clip below was recorded by the game itself. A scripted PlayMode fixture drives real keyboard input through the
Input System in the Showcase level, where each mechanic has its own bay
([how it works](#regenerating-the-gifs)).

### Movement and combat

<table>
<tr>
<td width="50%"><img src="Docs/media/movement.gif" alt="Running, jumping up steps, double jump and air dash onto a ledge"></td>
<td width="50%"><img src="Docs/media/combat.gif" alt="Smashing pots, a three-hit combo, an up-slash launcher and a pogo"></td>
</tr>
<tr>
<td><b>Movement.</b> Fast run, double jump and air dash, with full 3D lane depth. It's tuned to flow like Hollow Knight: hang at the apex, cut a jump short by letting go early, no input lock.</td>
<td><b>Combat.</b> A 1-2-3 combo, an up-slash launcher and a pogo (down-slash) in the air. Attacks don't root you, and every hit is driven by frame data (startup, active and recovery frames).</td>
</tr>
<tr>
<td><img src="Docs/media/parry.gif" alt="Parrying an enemy swing on the beat, then punishing with a combo"></td>
<td><img src="Docs/media/abilities.gif" alt="Casting Blade Ring, Bubble Shield and Mend"></td>
</tr>
<tr>
<td><b>Parry.</b> Press parry as a hit lands to deflect it and stagger the attacker. Any action cancels the counter window. A whiffed parry leaves you open.</td>
<td><b>Abilities.</b> Blade Ring, Bubble Shield and Mend, bought with XP in the upgrade menu.</td>
</tr>
</table>

### The Chain: one tool for traversal and combat

<table>
<tr>
<td width="50%"><img src="Docs/media/chain-swing.gif" alt="Swinging between two rings over a pit and climbing the chain to a relic"></td>
<td width="50%"><img src="Docs/media/chain-yank.gif" alt="Yanking a light enemy across the floor straight into a combo"></td>
</tr>
<tr>
<td><b>Swing.</b> Hook a ring, carry your momentum, let go at the top of the arc and catch the next one. Hold up or down to climb the chain.</td>
<td><b>Yank.</b> Light enemies get pulled to you, straight into a combo.</td>
</tr>
<tr>
<td><img src="Docs/media/chain-zip.gif" alt="Zipping boots-first to a heavy enemy that won't budge"></td>
<td><img src="Docs/media/dread.gif" alt="Building the Dread meter by mixing moves until the enemy flees at FEARED rank"></td>
</tr>
<tr>
<td><b>Zip.</b> Heavy enemies don't budge, so the chain pulls you to them instead, and you arrive boots first.</td>
<td><b>Dread.</b> A style meter scored on variety. Repeating a move earns less. At <b>FEARED</b>, light enemies break and run, and the chain is how you catch them.</td>
</tr>
</table>

### Turn-based battles, in place

<p align="center">
  <img src="Docs/media/turn-based-battle.gif" width="720" alt="Landing the first blow for ADVANTAGE, then a turn-based fight with timed strikes and parries ending in VICTORY">
</p>

Fodder dies on the field. Elites start a **turn-based battle on the spot**, with no scene change. Land the first
blow and you get **ADVANTAGE**. Get hit first and you're **AMBUSHED**. Turns go in speed order. Strikes and parries are
timed against a closing ring, and an all-Perfect string earns **ONE MORE** turn.

## Architecture

The code is split into nine assemblies with a one-way dependency graph, so the compiler enforces the layering:

```mermaid
graph TD
    Core[Brawler.Core<br/><i>state machine · event bus · input buffer · frame clock</i>]
    Combat[Brawler.Combat<br/><i>damage · frame data · hitboxes · Dread</i>]
    Battle[Brawler.Battle<br/><i>pure turn-based model</i>]
    Progression[Brawler.Progression<br/><i>XP · wallet · abilities</i>]
    Presentation[Brawler.Presentation<br/><i>camera · HUD · VFX · billboards</i>]
    Player[Brawler.Player<br/><i>controller · states · chain</i>]
    Enemy[Brawler.Enemy<br/><i>AI states · attack tokens</i>]
    Level[Brawler.Level<br/><i>encounters · battle director · run flow</i>]
    Editor[Brawler.Editor<br/><i>level builders · batch tools</i>]

    Combat --> Core
    Battle --> Combat
    Progression --> Combat
    Presentation --> Progression
    Player --> Presentation
    Enemy --> Presentation
    Level --> Player
    Level --> Enemy
    Level --> Battle
    Editor --> Level
```

*Arrows point at dependencies. Indirect references are left out for readability; the `.asmdef` files are the source
of truth.*

- **`Brawler.Battle` knows nothing about Unity scenes.** It depends only on Core and Combat. `BattleSession` is a plain
  C# model of turns, icons, timing windows and a seeded enemy brain, so the whole ruleset is unit-tested without
  Play Mode. `Level/Battle/BattleDirector` is the thin MonoBehaviour that stages the model in the world.
- **Systems talk through an event bus** (`IEventBus`, plus a ScriptableObject handle for scene wiring). `HitEvent`,
  `DreadChangedEvent` and `BattleStartedEvent` are published once and picked up by hitstop, screen shake, the HUD,
  audio and enemy morale. None of those systems reference each other.
- **Player and enemies are explicit state machines** (`IState<TContext>` in Core): Idle, Move, Air, Attack, Dash,
  Parry, WallSlide, Grapple, Zip, Hitstun. Each state owns its transitions, so a new verb is a new state, not another
  branch in a giant `Update`.
- **Data lives in ScriptableObjects**: movement tuning, attack frame data, enemy settings and battle rules. Designers
  tune numbers without touching code.

## Engineering highlights

| | |
| --- | --- |
| **Levels are generated, not hand-placed** | `CathedralBuilder` (split into partial classes per zone) rebuilds the Cathedral, the Proving Grounds and the Showcase from code. A level change is a reviewable diff instead of a binary scene merge, and everything can be rebuilt headless. |
| **Frame-accurate combat** | Attacks have startup, active and recovery frames on a fixed 50 Hz clock, with hitstop, an input buffer (one pending press per command) and cancel windows. |
| **Fair crowd combat** | An `AttackTokenPool` limits how many enemies can swing at once, and Dread scales their hesitation between attacks. |
| **Ref-counted gameplay lock** | `GameplayLock` lets pause, the upgrade menu and battles freeze the field independently, and restores each behaviour's previous enabled state, so overlapping UI can't leave the player stuck. |
| **Headless tooling** | `BatchTools` rebuilds levels, renders screenshots from chosen camera points, builds a standalone player and runs a render benchmark from the command line. |
| **Deterministic media capture** | The GIFs on this page come from a PlayMode fixture that locks time with `Time.captureFramerate` and reacts to game state rather than wall-clock time, so a take comes out the same on any machine. |

## Getting started

1. Clone the repo and open it with **Unity 6000.6.6f1**. Package versions are pinned in `Packages/manifest.json`.
2. Open `Assets/_MyFiles/Scenes/Cathedral.unity` (the real level) or `Showcase.unity` (one bay per mechanic) and press
   **Play**.

> Third-party art and audio packs live in `Assets/_ThirdParty`, which is **not** in the repo (see [Credits](#credits)).
> Without them the level builders fall back to plain geometry, so a fresh clone runs but looks greybox.

Showcase keys: `[` and `]` warp between bays, `H` hides the UI, `F10` unlocks all abilities, `F2` sets the Dread rank to FEARED.

To rebuild the generated content from scratch, run these menu items in order: **Brawler → Build Test Scene**, then
**Setup Everything (Hero, Enemy, HUD, Packs)**, then **Rebuild Everything (Roster, HUD, Cathedral)**. The last one
also runs headless:

```sh
Unity.exe -batchmode -projectPath . -executeMethod Brawler.Editor.BatchTools.RebuildAll
Unity.exe -batchmode -projectPath . -executeMethod Brawler.Editor.BatchTools.BuildShowcase
Unity.exe -batchmode -projectPath . -executeMethod Brawler.Editor.BatchTools.CaptureShots -shot tower:86,6.6,0.8
```

## Testing

| Suite | Count | Covers |
| --- | --- | --- |
| EditMode | ~294 | State machines, input buffer, frame data, Dread scoring, the whole `BattleSession` ruleset, run ranking |
| PlayMode | 15 | Real keyboard input driving the hero, chain verbs in the level, battle transitions, the Showcase dummies, a frame-time budget |
| Media | 10 clips (opt-in) | Records the GIFs on this page. `[Explicit]`, so it never runs in a normal pass. |

Run them from **Window → General → Test Runner**, or headless:

```sh
Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode.xml
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/playmode.xml
```

PlayMode tests inherit from `InputTestFixture` and feed input through virtual devices, so they exercise the same code
path as a real keyboard.

## Regenerating the GIFs

```sh
# 1. Record: plays each scripted clip and writes its frames to Logs/Clips/<clip>/ (about 5 minutes, needs a GPU)
Unity.exe -batchmode -projectPath . -runTests -testPlatform PlayMode -testCategory Media

# 2. Encode: trims each clip and writes palette-optimised GIFs to Docs/media/ (needs ffmpeg)
python Tools/make_gifs.py            # or name clips: python Tools/make_gifs.py parry dread
```

Each clip's script is in `Assets/_MyFiles/Tests/Media/ReadmeClips.cs`. The scripts react to game state instead of
timers: "run until in chain range", "parry when the enemy's swing is three frames from active", "press when the battle
ring turns gold". That way they keep working when the tuning changes.

## Controls

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Move | WASD or arrows | Left stick |
| Attack | J or left mouse | West face button |
| Dash | Left Shift or K | East face button |
| Jump | Space | South face button |
| Parry | L or right mouse | Right shoulder |
| Chain | E | Right trigger |
| Pause | Esc / P | Start |
| Upgrades | Tab | Select |
| Abilities | 1 / 2 / 3 | North button / left shoulder / left trigger |

On-screen prompts follow the last device used.

## Project layout

```
Assets/_MyFiles/
  Scripts/
    Core/          engine-light primitives: state machine, event bus, input buffer, gameplay lock
    Combat/        damage, frame data, hitboxes, Dread
    Battle/        pure turn-based battle model (no MonoBehaviours)
    Player/        controller, states, chain targeting
    Enemy/         enemy AI states, attack director and tokens
    Progression/   XP, wallet, abilities
    Presentation/  camera rig, HUD, VFX, billboarded sprites
    Level/         encounters, battle director and HUD, run flow (title, pause, results)
    Editor/        level builders and headless batch tools
  Tests/
    EditMode/  PlayMode/  Media/
  Data/            ScriptableObject tuning: movement, attacks, enemies, battle rules
Docs/media/        README GIFs (generated)
Tools/             make_sfx.py (SFX from CC0 foley), make_gifs.py (README media)
```

`ARCHITECTURE.md` is the original day-one scaffold spec, kept for history. The code has moved on since.

## Credits

Third-party content stays out of the repo (`Assets/_ThirdParty` is git-ignored), including purchased packs, which
can't be redistributed. The hero, enemy, slash-effect and UI sprites come from itch.io packs, each used under its own
license. The CC0 sources are:

- Cathedral architecture: SigilsVault, [Modular Cathedral Kit](https://sigilsvault.itch.io/modular-cathedral-kit)
- Graveyard props: Kenney, [Graveyard Kit](https://kenney.nl/assets/graveyard-kit), plus the Mini Dungeon chest and Board Game Icons for the battle cues
- Breakable pots: FabinhoSC, [Stylized Vases and Pots](https://opengameart.org/content/stylized-vases-and-pots)
- Sound effects: built by `Tools/make_sfx.py` from [Tinysized SFX](https://opengameart.org/content/fantasy-sound-effects-tinysized-sfx) and [Fantasy Weapons and Apparel](https://opengameart.org/content/fantasy-weapons-and-apparel-sfx-library), plus synthesized blade swings

Code and design by Jacob Fernandez.
