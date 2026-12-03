# AlienDefense3D

**3D action tower defense · Android (portrait) · Unity 6.3 · C# · URP**

Pilot a UFO, use its tractor beam to pick up energy and abduct vulnerable zombies, then spend that energy to build defenses. The core decision is where to fly next while enemies advance toward your base.

<img src="Docs/Portfolio/campaign.png" alt="UFO, tractor beam, minimap and base in the coastal campaign level" height="340"> <img src="Docs/Portfolio/galactic-hangar.png" alt="Galactic Hangar with a 3D saucer preview and collection grid" height="340"> <img src="Docs/Portfolio/galactic-mail.png" alt="Galactic Mail welcome message with category artwork" height="340">

*Unity development captures of the coastal campaign, Galactic Hangar and Galactic Mail (QA message).*

## How a run plays

1. **Collect.** Steer with a virtual joystick and use the tractor beam to gather energy and earn XP.
2. **Build.** Spend energy at a build node and choose one of three randomly offered towers. Blaster, Frost and Mortar cover direct fire, slowing and area damage.
3. **Adapt.** Upgrade towers during the run and choose UFO abilities as you level up. Survive enemy waves and defeat the boss before the base falls.
4. **Progress.** Use campaign rewards between runs to improve towers, equip the UFO and expand the base.

## Current development build

This repository contains the December 3, 2026 development snapshot, including all five campaign stages. Online features depend on the configured Unity Gaming Services environment.

| System | What is in the development build |
| --- | --- |
| Campaign | Five stages, from mountain and farm maps to a coastal town, an occupied city and the underwater Abyssal Nexus. Stages vary enemy routes, wave patterns and bosses. |
| Progression | Permanent tower upgrades, UFO equipment and evolution, a 3D base with construction and research, and a 15-saucer preview in Galactic Hangar. Saucer combat perks are in design. |
| Missions and events | Daily, weekly, campaign and achievement missions, plus development modes such as Endless, Boss Hunt, Daily Challenge and Gold Rush. |
| Online features | Campaign leaderboards and a development preview of social features, seasons and Galactic Mail. The latest UI passes update Rankings filters and standings, player profiles, and inbox banners and reward flows. |

## Engineering highlights

- **Data-driven gameplay.** ScriptableObject definitions hold level, tower and progression data. Match-time tower upgrades and permanent progression are managed separately. [Level definition](Assets/_Game/Scripts/Runtime/Data/LevelDefinition.cs) · [Tower definition](Assets/_Game/Scripts/Runtime/Towers/TowerDefinition.cs)
- **Application and battle lifecycles.** Composition roots wire shared services at startup and set up per-battle systems when a level loads. C# events connect gameplay state to UI presenters. [Application root](Assets/_Game/Scripts/Runtime/Core/ApplicationCompositionRoot.cs) · [Level root](Assets/_Game/Scripts/Runtime/Core/LevelCompositionRoot.cs)
- **Persistence and online services.** Versioned local JSON saves support migrations and backup recovery. The development build uses Unity Gaming Services and JavaScript Cloud Code for online features such as campaign score validation. [Save service](Assets/_Game/Scripts/Runtime/Save/SaveService.cs)
- **Tooling and tests.** Unity Editor tools build and configure scenes, UI and prefabs. Unity Test Framework covers Edit Mode and Play Mode, and Offline Node.js tests cover Cloud Code. [Unity tests](Assets/_Game/Scripts/Tests) · [Cloud Code tests](Backend/UGS/CloudCode/tests)

## Run in Unity

1. Install Git LFS and clone this repository. Run `git lfs pull` from the project folder to fetch the tracked 3D models.
2. Open the project in Unity Hub with **Unity 6000.3.21f1** and let Unity import the assets. Install **Android Build Support** if you plan to create an Android build.
3. Open [`Assets/_Game/Scenes/Bootstrap/Bootstrap.unity`](Assets/_Game/Scenes/Bootstrap/Bootstrap.unity), press **Play**, and start the first campaign level from the main menu.
4. Open **Window → General → Test Runner** to inspect and run the Unity test suites.
