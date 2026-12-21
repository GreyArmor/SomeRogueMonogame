---
name: component-serialization-pipeline
description: Serialize and restore NamelessRogue game components through FlatBuffers (SerializedGame) in the Serialization folder. Use this skill when working on ComponentMapper, ComponentSerializer, SaveManager, SaveLoadFormat, .fbs schemas under Schemas/, or any task involving saving/loading entities and their components, adding a new component type to save files, or debugging null/empty serialized component data. Pairs with the flatsharp skill for FlatSharp 7.9.0 API details.
---

# Component Serialization Pipeline (NamelessRogue)

This skill covers the project-specific pipeline that maps game `Component` classes to FlatBuffers schema tables and back, so a full `GameInstance` can be saved to a `.nrws` file and restored into live entities. For FlatSharp 7.9.0 API basics (`fs_serializer`, `Serializer.GetMaxSize/Write/Parse`), use the `flatsharp` skill; this one documents the wiring, the pitfalls actually hit in this codebase, and how to verify changes.

## Architecture at a glance

- `Schemas/SimpleComponentsSchema.fbs` — one table per simple component (Position, Drawable, Item, Ammo, Consumable, Buff, ActionPoints, AbilityParameters, SimpleSwitch, Fire, Door, ConsoleCamera, UiIconComponent, Description, plus marker tables). Every table must carry `(fs_serializer)`.
- `Schemas/ComplexComponentsSchema.fbs` — collection/complex tables (TileTable, ChunkTable, GameInstanceTable, etc.), currently Phase 4 / commented out.
- `Serialization/ComponentType.cs` — `ComponentTypeRegistry`: maps runtime `Type` ↔ `ComponentType` enum ↔ stable FNV1a hash. Hashes are what get written into `ComponentRef.TypeHash`; never renumber the enum casually (old saves break).
- `Serialization/ComponentMapper.cs` — the central dispatch: `SerializeComponent(Component, context)` and `DeserializeComponent(byte[], Type, context)`, backed by `_componentToTable` / `_tableNameToType` dictionaries populated in `EnsureInitialized()`.
- `Serialization/ComponentSerializer.cs` — builds `SerializedEntity` (Guid split into `EntityIdLow`/`EntityIdHigh` ulongs, parallel `Components` + `ComponentData` vectors) and `SerializedGame`.
- `Engine/Serialization/SaveManager.cs` — `.nrws` file entry points; `LoadGame` passes a `SerializationContext` into `ComponentSerializer.DeserializeGameInstance`.

## The four rules that prevent silent data loss

1. **Register every component in `_componentToTable`.** `SerializeComponent` does a dictionary lookup *before* dispatch and returns `null` for unregistered types — the dedicated helper methods are never reached. When adding a new simple component, add `Register<RuntimeType, Schemas.TableType>()` in `EnsureInitialized()` **and** the dispatch/helper methods. Missing registration fails silently (null data), not at compile time.
2. **Marker components serialize to empty `byte[]`.** Types like Player, Movable, Selectable, Cursor, Dead, FollowedByCamera, LineToPlayer, BlocksVision, OccupiesTile, StairsComponent, TrafficLight, WorldBoardPlayer carry no state. They must be listed in `IsMarkerComponent`, checked *before* the dictionary gate on serialize, and deserialized via `Activator.CreateInstance` (requires a parameterless constructor). Empty data entries are valid — never skip them during load or markers vanish from restored entities.
3. **FlatSharp 7 vector properties are null until assigned.** Generated tables expose `IList<T>?` vectors that throw NRE on `.Add()` against a fresh instance. Always build a `List<T>` and assign it wholesale: `entity.Components = refs; entity.ComponentData = data; game.Entities = entities;`. This was the cause of runtime NullReferenceExceptions in `ComponentSerializer`.
4. **Keep `Components` and `ComponentData` index-aligned.** Every `ComponentRef` added must have a matching entry in `ComponentData` (empty string when the component is unmappable or a marker). Deserialization pairs them by index; misalignment silently attaches the wrong component types.

## Schema/type gotchas observed in this codebase

- **Schema `byte` maps to C# `sbyte`** (signed, −128..127). Color channels and any 0–255 quantity must use schema `uint8` (maps to C# `byte`). Signed `byte` wrapped 0.8 green → −0.2 after round-trip.
- **Runtime types collide with generated `Schemas.*` types** in ComponentMapper.cs (Position, Item, Drawable, etc.). Disambiguate with `using` aliases at the top of the file; add a new alias whenever a collision appears (CS0104).
- **Some components have constructor-only or read-only state** (Drawable.CharColor/IsFlying, UiIconComponent.IconId, SimpleSwitch's private field). Deserialize by rebuilding via the constructor and copying writable properties with the `CopyState` reflection helper — don't expect property setters to exist.
- **Schema fields may not exist on the runtime class** (AbilityParameters has no `Category`). Leave such fields at default; don't invent mappings that fail to compile.

## Verification workflow

There is no unit-test project for serialization, so verify with a throwaway console harness:

1. Create `session-state\rttest` (console app, net8.0-windows) with a `ProjectReference` to `NamelessRogue.csproj`.
2. Round-trip checks that have proven valuable:
   - `SerializedGame` level: seed/turn/entities + base64 `ComponentData` survive `Serializer.GetMaxSize` → `Write` → `Parse`.
   - Individual components through `ComponentMapper.SerializeComponent`/`DeserializeComponent` (Position, Item, Drawable with colors, a marker type).
   - Full `ComponentSerializer.SerializeEntity` → `DeserializeEntity` cycle asserting `GetComponentOfType<T>()` returns restored values.
3. Remember: FlatSharp's `Write`/`Parse` convenience overloads are extension methods — the harness needs `using FlatSharp;`. Generated vector properties must be assigned, not added to (rule 3 above).
4. Delete the harness when done and finish with `dotnet build NamelessRogue\NamelessRogue.csproj` (0 errors expected).

## Adding a new component type — checklist

1. Add the table to `SimpleComponentsSchema.fbs` with `(fs_serializer)`; use `uint8` for 0–255 values, never `byte`.
2. Add a using-alias in ComponentMapper.cs if the name collides with a generated schema type.
3. `Register<RuntimeType, Schemas.Table>()` in `EnsureInitialized()`.
4. Add dispatch entries in both `SerializeComponent` (pattern match) and `DeserializeComponent` (type check), plus `SerializeX`/`MapX` helpers; use constructor-rebuild + `CopyState` for read-only state.
5. If the component is a pure marker, add it to `IsMarkerComponent` instead of steps 3–4.
6. Extend the rttest harness with a round-trip for the new type, run it, then clean up and rebuild.
