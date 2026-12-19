<div align="center">

# 🛸 AlienDefense3D

### A 3D action tower defense game for Android — where *you* are the UFO.

Fly into the zombie horde, rip enemies and energy off the battlefield with a tractor beam,
and race back to build the defenses that keep your headquarters alive.

![Unity](https://img.shields.io/badge/Unity-6000.3.21f1-000000?logo=unity&logoColor=white)
![C#](https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white)
![URP](https://img.shields.io/badge/Render-URP-2E7DD7)
![Android](https://img.shields.io/badge/Platform-Android%20Portrait-3DDC84?logo=android&logoColor=white)
![UGS](https://img.shields.io/badge/Backend-Unity%20Gaming%20Services-222C37?logo=unity&logoColor=white)
![Tests](https://img.shields.io/badge/Edit%20Mode%20tests-1%2C274%20passing-brightgreen)

| Campaign map | Tractor beam combat | Coastal headquarters |
| :---: | :---: | :---: |
| [<img src="Docs/Portfolio/campaign-map.jpg" width="220" alt="Campaign Level 3 selection with coastal map and three reward goals">](Docs/Portfolio/campaign-map.jpg) | [<img src="Docs/Portfolio/tractor-beam-combat.jpg" width="220" alt="UFO using its green tractor beam on a zombie-filled road with a full cargo warning">](Docs/Portfolio/tractor-beam-combat.jpg) | [<img src="Docs/Portfolio/coastal-headquarters.jpg" width="220" alt="UFO flying in front of the shielded headquarters on the coastal battlefield">](Docs/Portfolio/coastal-headquarters.jpg) |

<sub>Screenshots from the Android development build — select any image for full size.</sub>

</div>

---

## ✨ At a glance

| | |
| --- | --- |
| **Genre** | Action tower defense with a player-controlled hero unit |
| **Platform** | Android, portrait, touch (virtual joystick) |
| **Engine** | Unity 6.3 · C# · Universal Render Pipeline |
| **Backend** | Unity Gaming Services — Authentication, Cloud Code (JavaScript), Cloud Save, Leaderboards |
| **Scale** | ~1,280 C# files · ~340k lines of C# · 5 handcrafted campaign stages · 13+ tower designs · 15 collectible saucers |
| **Quality** | 1,274 Edit Mode tests + ~120 Play Mode tests in Unity, plus offline Node.js tests for every Cloud Code module |
| **Role** | Solo project — design, gameplay programming, architecture, tools, UI, backend and technical art |

---

## 🎮 The core loop

Most tower defense games keep the player as a spectator. AlienDefense3D puts you *inside* the battle:

1. **Fly and collect.** Steer the UFO across the map. The tractor beam lifts vulnerable zombies and energy orbs into your cargo hold, and every action earns XP for in-battle UFO abilities.
2. **Build under pressure.** Fly to a build site and spend energy on one of **three randomized tower offers** — direct fire, slows, area damage, chain lightning, gravity wells and more.
3. **Make the trade-off.** A full cargo hold means a trip back to build. Stay out too long and the wave reaches your base; go back too early and you can't afford the right tower. The minimap tracks every lane.
4. **Beat the boss.** Each stage ends in a boss fight with an intro cinematic and a slow-motion, 360° kill cam.

---

## 🌍 Between battles — a full meta game

| Tower collection | Base at night |
| :---: | :---: |
| [<img src="Docs/Portfolio/tower-collection.jpg" width="230" alt="Tower Collection screen with tower designs, the UFO Base and upgrade cards">](Docs/Portfolio/tower-collection.jpg) | [<img src="Docs/Portfolio/base-at-night.jpg" width="230" alt="Buildable 3D base at night with illuminated streets and building upgrade indicators">](Docs/Portfolio/base-at-night.jpg) |
| **Base building popup** | **Season rewards** |
| [<img src="Docs/Portfolio/base-building-popup.png" width="230" alt="Genetics Research Center upgrade popup with requirements, construction time and start / finish buttons">](Docs/Portfolio/base-building-popup.png) | [<img src="Docs/Portfolio/season-rewards.png" width="230" alt="Galactic Season Rewards popup with the reward track from Bronze Commander to Cosmic Legend">](Docs/Portfolio/season-rewards.png) |

<sub>Bottom row: Unity Editor Play-mode captures of the current UI on real save data.</sub>

- **Tower collection & upgrade cards** — towers with their own mechanics, three visual evolution phases each, rarity and element, card-based permanent upgrades.
- **UFO hangar** — 15 procedurally built saucers, equipment shown as real 3D parts on the model, a glass cockpit with an alien pilot, research and evolution trees.
- **3D base** — construct and upgrade buildings on a timer, collect produced resources, research bonuses; a real-time day/night cycle follows the device clock, with ambient alien residents walking the streets.
- **Missions, events & rewards** — daily/weekly missions, Hall of Honor achievements, LiveOps event modes (Endless, Boss Hunt, Daily Challenge, Gold Rush) running on the campaign engine.
- **Social & competition** — global and friends leaderboards, seasons with tier rewards, a friends center with gifts and public profiles, Galactic Mail with claimable rewards.
- **Player identity** — avatars and animated frames, titles, profile with the equipped UFO rendered live.

---

## 🧠 Engineering highlights

### Architecture that scales to a large codebase
- **Composition roots, no singletons.** An [application root](Assets/_Game/Scripts/Runtime/Core/ApplicationCompositionRoot.cs) builds long-lived [`ApplicationServices`](Assets/_Game/Scripts/Runtime/Core/ApplicationServices.cs); a [battle root](Assets/_Game/Scripts/Runtime/Core/LevelCompositionRoot.cs) wires per-level systems and hands them to presenters. No service locator, no global event bus.
- **View / Presenter UI.** Views are dumb MonoBehaviours; presenters own the logic and are unit-testable without a scene.
- **Data-driven content.** Levels, towers, enemies, buildings, missions and rewards are ScriptableObjects. New level rules plug in through an [`ILevelMechanic`](Assets/_Game/Scripts/Runtime/Core/ILevelMechanic.cs) hook instead of `if (level == 5)` branches.

### Gameplay systems
- **Tractor beam & physics-free capture** — target selection, lift, cargo and pickups in [`UFOTractorBeamController`](Assets/_Game/Scripts/Runtime/Player/UFOTractorBeamController.cs).
- **Tower offers** — a [dealer](Assets/_Game/Scripts/Runtime/UI/TowerChoiceDealer.cs) builds randomized choices from the unlocked pool; tower behaviors are pluggable [attack strategies](Assets/_Game/Scripts/Runtime/Towers/AttackStrategyFactory.cs).
- **Multi-lane waves** — up to five routes per stage, spawn-rate tuned enemy mixes and mini-bosses, plus [crowd separation](Assets/_Game/Scripts/Runtime/Enemies/EnemyCrowdSeparation.cs) so hordes never overlap.
- **Boss presentation** — an [intro cinematic](Assets/_Game/Scripts/Runtime/Level/BossIntroController.cs) and a [kill cam](Assets/_Game/Scripts/Runtime/Level/VictoryCinematicController.cs) with bullet-time and a frozen orbit camera.

### Online services built to be cheat-resistant
- **Server-authoritative Cloud Code** — campaign runs are opened and validated on the server before the [score submission](Assets/_Game/UGS/CloudCode/submit_campaign_run.js) touches the leaderboard; repeat and replayed submissions are rejected.
- **Idempotent rewards** — mail, gift and season reward claims use ledgers and write locks, so a lost response or a double tap can never grant twice.
- **Account safety** — Unity Authentication with guest-preserving Google Play Games linking and account-bound saves.
- **Tested offline** — every Cloud Code module has Node.js tests ([`Backend/UGS/CloudCode/tests`](Backend/UGS/CloudCode/tests)).

### Persistence
- **Versioned JSON saves** with a [migration pipeline](Assets/_Game/Scripts/Runtime/Save/SaveMigrationPipeline.cs) (currently schema v12), backup recovery and cloud progress sync.

### Tools — the editor as a production pipeline
- **Idempotent builders** generate whole scenes and UI screens from code (campaign levels from recipes + kits, the Base world, every menu screen). Running a builder twice gives the same result, so content stays reproducible.
- **Asset bakers** photograph 3D models into UI icons (towers, buildings) with consistent studio lighting.
- **Play-mode capture & QA tools** render real screens at five phone resolutions, apply clearly labelled fixtures for rare states and verify the save file is byte-identical afterwards.
- **Validators** for content integrity, artwork bindings and economy rules run as Edit Mode tests.

### Mobile performance
- Merged static meshes and LOD'd boss models, glow quads instead of point lights for night lighting, sprite import sizes tuned for Android memory.
- Diagnosed and fixed a Vulkan-only rendering corruption (MSAA render textures with URP post-processing), verified on a physical device.

---

## 🗺️ Architecture overview

```mermaid
flowchart LR
    Boot[Bootstrap scene] --> AppRoot[ApplicationCompositionRoot]
    AppRoot --> Services[ApplicationServices<br/>save · economy · inventory · auth · online]
    Services --> Menu[MainMenu presenters<br/>Base · Shop · Defense · Profile · Social]
    Services --> LevelRoot[LevelCompositionRoot]
    LevelRoot --> Battle[Battle systems<br/>waves · towers · UFO · bosses · VFX]
    LevelRoot --> Mech[ILevelMechanic<br/>per-stage rules]
    Services -. Cloud Code / Cloud Save .-> UGS[(Unity Gaming Services)]
```

---

## 📁 Project layout

```
Assets/_Game/
├── Scripts/
│   ├── Runtime/        # gameplay, meta, online, UI (View/Presenter) — one assembly
│   ├── Editor/         # scene & UI builders, bakers, validators, capture tools
│   └── Tests/          # Edit Mode + Play Mode suites
├── Data/               # ScriptableObject content: levels, towers, buildings, missions, rewards
├── UGS/CloudCode/      # server scripts deployed to Unity Gaming Services
├── Art/ · Prefabs/ · Scenes/
Backend/UGS/CloudCode/tests/   # offline Node.js tests for Cloud Code
```

---

## ▶️ Run locally

1. Install **Git LFS**, clone the repository and run `git lfs pull`.
2. Open the project in Unity Hub with **Unity 6000.3.21f1** (add *Android Build Support* to build for devices).
3. Open [`Bootstrap.unity`](Assets/_Game/Scenes/Bootstrap/Bootstrap.unity), press **Play** and choose the first stage on the campaign map.
4. Tests: **Window → General → Test Runner** in Unity, or `node --test Backend/UGS/CloudCode/tests` for the backend.

> **Audio:** this public repository includes only the CC0 sounds (Kenney, Qvantor). The music and other third-party sound packs are not redistributed here, so those cues are silent in a fresh clone.

---

## 🚧 Project status

AlienDefense3D is an **active, in-development** project. The single-player campaign, towers, UFO progression and base are playable on Android development builds. Campaign leaderboards run on a live Unity Gaming Services environment; friends, seasons, clans, mail and LiveOps events are implemented and tested against a **development** environment and are not yet released. Some collection content in the screenshots uses development unlocks.

---

<div align="center">

**Phan Thanh Tu** · [GitHub @tulklk](https://github.com/tulklk)

*Built with Unity — gameplay, systems, tools and backend by one developer.*

</div>
