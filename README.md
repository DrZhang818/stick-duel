# Stick Duel

Stick Duel is a 2D Active Ragdoll physics stickman duel game in early
development. It targets Android (landscape) as the primary runtime and
macOS/Windows Unity Editor for local dual-instance debugging, using Unity 2D URP
and Mirror for zero-server LAN multiplayer.

## Current status

The repository currently contains the project directory skeleton, Git and editor
configuration, project engineering conventions, and the v0.1 MVP design
blueprint.

Not implemented yet:

- Unity 2D URP project initialization (`Packages/`, `ProjectSettings/`, scenes).
- Active ragdoll rig, single-joystick input, weapons, and combat logic.
- JSON map data files and runtime `MapLoader`.
- Mirror LAN discovery, Host-Client state synchronization, and Android APK builds.

Locked v0.1 product decisions:

- **Control scheme**: single-joystick layout inspired by the original stickman
  duelist feel — one left virtual joystick drives both movement and weapon
  swing/aiming, paired with right-side Jump and Weapon Skill buttons (mapped to
  `WASD`/arrow keys, `Space`, and `J`/left mouse in the Unity Editor).
- **Multiplayer model**: LAN Host-Client (Mirror + KCP) with UDP broadcast room
  discovery and manual IP direct connect.
- **MVP scope**: Best-of-3 LAN 1v1 and local practice, 3 weapons (Light Blade,
  War Hammer, Energy Bow), and 3 JSON-driven arenas (Classic Cliff, Lava Bridge,
  Bounce Arena).

## Planned stack and prerequisites

- Unity 2022.3 LTS or Unity 6 (`2D URP` template)
- Mirror Networking (KCP transport + LAN UDP discovery)
- Android Build Support (IL2CPP + ARM64) for device builds

Clone the repository:

```sh
git clone https://github.com/DrZhang818/stick-duel.git
cd stick-duel
```

## Repository layout

```text
stick-duel/
├── .editorconfig
├── .gitattributes
├── .gitignore
├── AGENTS.md
├── LICENSE
├── README.md
├── docs/
│   └── design_blueprint_v1.md
└── Assets/
    ├── Plugins/
    │   └── Android/                  # Android LAN/multicast manifest permissions
    └── _Game/
        ├── Scenes/                   # MainMenu, Lobby, Battle scenes
        ├── Scripts/
        │   ├── Core/                 # Match state machine, constants, pooling, camera
        │   ├── Input/                # Single-joystick input abstraction, touch & PC debug
        │   ├── Ragdoll/              # 9-body active ragdoll, PD balance, limb collisions
        │   ├── Combat/               # Weapon configs, melee/ranged weapons, health & hit rules
        │   ├── Map/                  # JSON map schema, loader, moving/hazard arena elements
        │   ├── Network/              # Mirror Host-Client manager, UDP discovery, state sync
        │   ├── UI/                   # Virtual joystick, LAN lobby, battle HUD, result modal
        │   └── Editor/               # Unity Editor setup and validation utilities
        ├── ScriptableObjects/
        │   └── Weapons/              # WeaponConfig assets (LightBlade, WarHammer, EnergyBow)
        ├── Prefabs/
        │   ├── Characters/
        │   ├── Weapons/
        │   └── MapElements/
        └── Resources/
            └── Maps/                 # JSON arena definitions
```

## Roadmap

1. **M1 — Core feel prototype**: 9-body active ragdoll, single-joystick
   movement and weapon swing, velocity-gated hit detection, and basic hit feedback.
2. **M2 — Arenas and weapons**: `MapLoader`, 3 JSON maps, 3 starter weapons with
   active skills, and dynamic two-player framing camera.
3. **M3 — LAN multiplayer**: Mirror integration, UDP room discovery + manual IP
   join, 30 Hz compact ragdoll synchronization, and BO3 match loop.
4. **M4 — Android build and polish**: ARM64 IL2CPP APK export, mobile touch
   tuning, audio/VFX polish, and 60 FPS hotspot playtesting.

## Project documentation

- [Design blueprint (v0.1 MVP)](docs/design_blueprint_v1.md)
- [Agent and contributor conventions](AGENTS.md)

## License

Stick Duel is licensed under the MIT License. See [LICENSE](LICENSE) for details.
