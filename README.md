# AlienDefense3D

**A 3D action tower defense game for portrait Android.**

Fly a UFO into a zombie wave, pull enemies and energy into its tractor beam, then turn that energy into defenses. Every trip across the map is a choice between collecting more cargo and getting back to a build site before the next wave reaches your base.

**Unity 6.3 · C# · Universal Render Pipeline · Unity Gaming Services**

| Campaign map | Tractor beam combat | Coastal headquarters |
| :---: | :---: | :---: |
| [<img src="Docs/Portfolio/campaign-map.jpg" width="205" alt="Campaign Level 3 selection with coastal map and three reward goals">](Docs/Portfolio/campaign-map.jpg) | [<img src="Docs/Portfolio/tractor-beam-combat.jpg" width="205" alt="UFO using its green tractor beam on a zombie-filled road with a full cargo warning">](Docs/Portfolio/tractor-beam-combat.jpg) | [<img src="Docs/Portfolio/coastal-headquarters.jpg" width="205" alt="UFO flying in front of the shielded headquarters on the coastal battlefield">](Docs/Portfolio/coastal-headquarters.jpg) |

*Screenshots from the Android development build. Select any image for the full-size capture.*

## How a battle plays

1. **Fly and collect.** Steer with a virtual joystick. The tractor beam captures vulnerable zombies and picks up energy, while battlefield actions earn XP for UFO ability upgrades.
2. **Build at fixed sites.** Deposit energy at a build node and choose from three randomized tower offers. Mix direct fire, slowing and area damage to suit the approaching enemies.
3. **Adapt under pressure.** When cargo fills up, head to a build site to spend it on new defenses or upgrades. Use the minimap to track the routes, keep the headquarters standing and defeat the boss.

## Between battles

| Tower collection | Base at night |
| :---: | :---: |
| [<img src="Docs/Portfolio/tower-collection.jpg" width="205" alt="Tower Collection screen with 13 tower designs, the UFO Base and upgrade cards">](Docs/Portfolio/tower-collection.jpg) | [<img src="Docs/Portfolio/base-at-night.jpg" width="205" alt="Buildable 3D base at night with illuminated streets and building upgrade indicators">](Docs/Portfolio/base-at-night.jpg) |

- **Build a loadout.** Collect tower cards for permanent upgrades, equip and evolve your UFO, and preview 15 saucers in the Galactic Hangar. The collection shown uses development unlocks.
- **Grow the base.** Queue construction, upgrade buildings and research bonuses in a 3D settlement whose lighting follows the device clock.

## What is playable and in development

- **Five campaign stages** span mountain terrain, farmland, a coastal town, an occupied city and the underwater Abyssal Nexus. Routes, enemy lineups and boss encounters change across the campaign.
- **Missions and events** include daily and weekly objectives and development modes such as Endless, Boss Hunt, Daily Challenge and Gold Rush.
- **Galactic services** include campaign rankings and development previews of friends, seasons and Galactic Mail with claimable rewards. Online availability depends on the configured Unity Gaming Services environment.

## Code walkthrough

| Area | Implementation |
| --- | --- |
| **Combat and tower choices** | The tractor beam handles target capture and pickups. The tower dealer builds randomized offers from the available pool, and attack strategies implement different tower behaviors. [Tractor beam](Assets/_Game/Scripts/Runtime/Player/UFOTractorBeamController.cs) · [Tower dealer](Assets/_Game/Scripts/Runtime/UI/TowerChoiceDealer.cs) · [Attack strategies](Assets/_Game/Scripts/Runtime/Towers/AttackStrategyFactory.cs) |
| **Architecture and authoring** | Composition roots wire application services and per-battle systems. ScriptableObjects define level content, and Unity Editor recipes assemble campaign scenes. [Application root](Assets/_Game/Scripts/Runtime/Core/ApplicationCompositionRoot.cs) · [Battle root](Assets/_Game/Scripts/Runtime/Core/LevelCompositionRoot.cs) · [Campaign builder](Assets/_Game/Scripts/Editor/Campaign/CampaignLevelBuilder.cs) |
| **Progression and online services** | Versioned JSON saves support migration and backup recovery. JavaScript Cloud Code validates campaign submissions before updating the leaderboard. [Save migration](Assets/_Game/Scripts/Runtime/Save/SaveMigrationPipeline.cs) · [Score submission](Assets/_Game/UGS/CloudCode/submit_campaign_run.js) |
| **Testing** | Unity Edit Mode and Play Mode suites cover client behavior. Offline Node.js tests exercise Cloud Code, including repeat submissions and mail reward claims. [Unity tests](Assets/_Game/Scripts/Tests) · [Cloud Code tests](Backend/UGS/CloudCode/tests) |

## Run locally

1. Install Git LFS, clone this repository and run `git lfs pull` in the project folder.
2. Open the project through Unity Hub with **Unity 6000.3.21f1**. Add **Android Build Support** to build for Android.
3. Open [`Bootstrap.unity`](Assets/_Game/Scenes/Bootstrap/Bootstrap.unity), press **Play**, and select the first campaign stage from the map.
4. Run the Unity suites with **Window → General → Test Runner**, or run `node --test Backend/UGS/CloudCode/tests` from the project root for the offline backend tests.
