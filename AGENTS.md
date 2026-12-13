# Codebase Tour: SomeRogueMonogame

Orientation guide for agents and newcomers. Verified against the code on the current branch.

## Big picture

This is a **Monogame-based 2D roguelike RPG** called *NamelessRogue*. The solution (`NamelessRogue.sln`) contains five projects:

| Project | What it is |
|---|---|
| **NamelessRogue** | The game itself — a `net8.0-windows` WinExe built on MonoGame 3.8 (WindowsDX), Gum UI, ImGui.NET, MonoGame.Extended, RogueSharp, TiledCSPlus, log4net, Newtonsoft.Json |
| **AstarNavigatorNetCore** | Vendored A* pathfinding library the game references |
| **VoronoiLib** | Vendored Voronoi diagram library (used by world generation) |
| **NamelessRogueDataEditor** | A separate WPF app (net8, CommunityToolkit.Mvvm, WPF-UI) for editing game content data — items, buffs, abilities, dialogs, characters |
| **NamelessRogueEditorDataTypes** | Shared data types for the editor |

The game architecture is essentially an **entity–component–system (ECS) design with a context/state-machine layer on top**: a global entity registry, signature-matched systems, and named "contexts" (screen bundles) that decide which systems run each frame.

## Entry point and startup flow

- `NamelessRogue/Program.cs` — the entry point. It just constructs `NamelessGame` and calls `Run()`. (There's also a standalone `NeonDemo` game in `src/shell/NeonDemo.cs`, unrelated to the main game.)
- `NamelessRogue/src/shell/NamelessGame.cs` (namespace `NamelessRogue.shell`) — the `Game` subclass and the real orchestrator:
  - `Initialize()` sets up HiDef graphics, log4net logging, `GameSettings` (window sized from a 20×15 character grid), initializes Gum UI (`GumScreens/GameScreens.gumx`), `SpriteLibrary`/`ModelsLibrary`/`UIContainer`, calls `ContextFactory.InitAllContexts(this)`, creates the camera/viewport entity, then loads content libraries: `BuffLibrary`, `ItemLibrary`, `DialogLibrary`, `BuildingLibrary`, `CharacterFactory` (characters from `Content/GameObjects/Characters/*.nrcf`), and finally enters the **main menu context**.
  - `Update()` / `Draw()` delegate entirely to `CurrentContext.Update(...)` / `CurrentContext.RenderingUpdate(...)`, plus deferred save/load hooks (`ScheduleSave`/`ScheduleLoad` → `SaveManager`).

## Core modules

**Engine/Infrastructure** — the ECS core:
- `Entity.cs` — plain GUID-identified container of components; constructing an entity auto-registers it.
- `EntityInfrastructureManager.cs` — static registry: a preallocated entity list with a free-index queue, a `Type → components` dictionary (components indexed by entity slot), and the list of registered systems. Adding a component auto-subscribes every system whose signature matches.
- `Commander.cs` — a typed command queue (`ICommand`) attached as a component; systems and screens enqueue commands (movement, abilities, sounds, chunk updates) that consumers dequeue later — this decouples intent from execution.

**Engine/System\*** — the systems. `BaseSystem` gives each system a component-type `Signature` used for automatic entity registration. Roughly 50 systems live in `Engine/Systems/Ingame` (chunk management, player movement, AI, combat, abilities, targeting, visibility/FOV, turn management, projectiles, fire, death, HUD, animations…). Separate folders hold main-menu, inventory, map, world-gen, editor, and pickup systems.

**Engine/Context + Engine/Systems/Contexts** — `GameContext` bundles logic systems + rendering systems + a screen + a music theme. `ContextFactory` builds the named contexts: `Ingame`, `WorldBoard`, `MainMenu`, `Inventory`, `AbilityScreen`, `PickUpItem`, `WorldGeneration`, plus editors (item/character/buff/dialog/quest/location/ability) and trade/options screens. Switching contexts is the game's screen state machine; `NamelessGame.ContextToSwitch` triggers a swap inside `Update`.

**Engine/Input** — key-to-`Intent` translators (`IngameKeyIntentTraslator`, `InventoryKeyIntentTraslator`, etc.). An `InputSystem` in the current context translates keyboard state into intents on a global `InputEntity`; context-specific intent systems (e.g. `IngameIntentSystem`) consume them and enqueue commands.

**Engine/UI** — Gum-based screens: `UIContainer` singleton holds HUD/Map/Inventory/Dialog/Editor screens; menus use Gum.Forms view models (`Content/GumScreens/GumViewModels`).

**World and rendering** — tile-based world in `Engine/Components/ChunksAndTiles` (`Chunk`, `ChunkData`, `Tile`, noise-interpreted tile properties); 3D components under `Engine/Components/_3D`; shaders in `Content/` (`ChunkShader3D.fx`, `Shader.fx`). Field of view lives in `FieldOfView/PermissiveVisibility.cs`.

**World generation** — `Engine/Generation`: terrain/biome generators, city and history generation, Markov-chain name generators (English, Eastern Slavic, Chinese). The generated world is persisted as a `WorldTemplate` — see `Worlds/Alpha World.nrwf`, copied to output by the csproj.

**Data and persistence** — `Engine/Serialization`:
- `SaveManager` — FlatSharp-backed saves (`.nrws` files), chunk persistence, autosave; schemas in `Schemas/*.fbs` (built via the `FlatSharpSchema` MSBuild item), generated types in the `NamelessRogue.Serialization` namespace (root `Serialization/` folder: `ComponentSerializer`, `ComplexPartsSerializer`, `ComponentMapper` with reflection + FlatSharp serializers).
- `OldSaveManager` — the legacy binary/XML approach, kept alongside.

**Content** — `Content/GameObjects` (characters, items) loaded at startup by the libraries above; this is the folder the WPF **DataEditor** app edits via its view models.

## Conventions and gotchas

- **Namespaces don't match folders strictly.** Most code is under `Engine/`, the game shell under `src/shell` (`NamelessRogue.shell`), and the root namespace is `NamelessRogue`.
- **Everything is statically registered**: systems self-register in their constructor via `EntityInfrastructureManager`, and entity/component registries are static. Wiping a game (`ClearGame`) clears entities, systems, and components — reload paths must rebuild contexts (`ContextFactory.ReleaseAllContexts` / `InitAllContexts`).
- **Command queue pattern**: don't execute UI/input actions inline; enqueue `ICommand`s through the `Commander`.
- The codebase is in flux: there are commented-out startup hooks in `Program.cs`, and two planning docs at the repo root (`SERIALIZATION_PLAN.md` — FlatSharp adoption, phases marked done; `PLAN.md` — a later "remove FlatSharp" plan). The current code uses FlatSharp 7.9.0, so treat both plans as history rather than truth.

## Where to start

- **To see the game boot**: `NamelessRogue/Program.cs` → `src/shell/NamelessGame.cs`.
- **To change gameplay**: look in `Engine/Systems/Ingame` (movement, combat, abilities) and `Engine/Components` for the data those systems operate on.
- **To change screens/UX**: `Engine/UI` and `Engine/Systems/Contexts` + `ContextFactory` for wiring.
- **To add content**: `Content/GameObjects`, loaded by `CharacterFactory`/`ItemLibrary` etc.; the DataEditor app is the tool for editing it.
- **To change saves**: `Engine/Serialization/SaveManager.cs` and `Schemas/*.fbs`.

This repo has no README beyond a stub ("test"), so this file is the primary onboarding reference. Verify claims against the active branch before building on any of them.
