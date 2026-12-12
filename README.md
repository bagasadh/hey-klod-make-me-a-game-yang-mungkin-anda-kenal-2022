# Hey klod, make me a game yang mungkin anda kenal

A 3D dark-fantasy Action RPG boss-rush game built in Unity `2022.3.62f3` (URP) and Blender `5.3` for the Computer Graphics Lab final project (`Kelompok 3IA08`, PTA `2026/2027`).

![Main Menu](docs/screenshots/main-menu.png)

## Core Features

- Dual-katana combat (`Rivers of Blood` and `Uchigatana`) with 3-hit combos, timed deflect, Crimson Vial heal, axial draw/sheathe, and 2-layer `Animator` (34 clips)
- 2-phase Minotaur boss (`Asterion, Lord of Bloodflame`) with `Rigidbody` locomotion, destructible pillars (`Rigidbody` rubble physics), oil amphoras, and critical riposte
- Enir-Ilim sky citadel (`Cloud Stairway`, `Erdtree` landmark, 3 southern islands, volumetric clouds) with Dual-Layer Stair Foot-IK, Narrow-Gap Auto-Sidle, and 3 URP graphics presets
- `SceneManager` flow (`MainMenuScene` -> `ColosseumArenaScene`) with keyboard/mouse (`WASD`, `LMB`, `RMB`, `Space`, `F`, `R`, `Q`, `Tab`) and gamepad support

| Combat Action | Boss Duel & HUD |
| :---: | :---: |
| ![Combat Action](docs/screenshots/combat-action.png) | ![Boss Duel](docs/screenshots/boss-duel.png) |

## Run

1. Clone this repository and open the folder in **Unity Hub** with Unity **`2022.3.62f3`**.
2. Open `Assets/Scenes/MainMenuScene.unity` and press **Play** (or build via `File -> Build Settings`).

## Team (`3IA08`)

- **Muhammad Bagas Adhyaksa** (`51424419`): Project Lead & Unity Integration
- **Keny Groban** (`50424617`): 3D Character & Weapon Modeler
- **Hilmi Muammar Dzakwan** (`50424541`): 3D Environment & Prop Modeler
- **Zaki Padantya Setiawan** (`51424401`): 3D Boss Modeler & QA Playtest
