using FlatSharp;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Components.AI.NonPlayerCharacter;
using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Engine.Components.Environment.Spawners;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.ItemComponents;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Components.Stats;
using NamelessRogue.Engine.Components.Status;
using NamelessRogue.Engine.Components.UI;
using NamelessRogue.Engine.Components.WorldBoardComponents;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Serialization;
using NamelessRogue.Serialization.Schemas;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

// Aliases to disambiguate runtime component types from generated FlatSharp schema types
using WorldTemplate = NamelessRogue.Engine.Generation.World.WorldTemplate;
using WeaponStatsComponent = NamelessRogue.Engine.Components.ItemComponents.WeaponStats;
using ArmorStatsComponent = NamelessRogue.Engine.Components.Stats.ArmorStats;
using ResistanceStatComponent = NamelessRogue.Engine.Components.Stats.ResistanceStat;
using StreetlightsStatusKeeper = NamelessRogue.Engine.Components.Environment.StreetlightsStatusKeeper;
using Position = NamelessRogue.Engine.Components.Physical.Position;
using Drawable = NamelessRogue.Engine.Components.Rendering.Drawable;
using ConsoleCamera = NamelessRogue.Engine.Components.Rendering.ConsoleCamera;
using FollowedByCamera = NamelessRogue.Engine.Components.Rendering.FollowedByCamera;
using LineToPlayer = NamelessRogue.Engine.Components.Rendering.LineToPlayer;
using UiIconComponent = NamelessRogue.Engine.Components.Rendering.UiIconComponent;
using Item = NamelessRogue.Engine.Components.ItemComponents.Item;
using Ammo = NamelessRogue.Engine.Components.ItemComponents.Ammo;
using Consumable = NamelessRogue.Engine.Components.ItemComponents.Consumable;
using Buff = NamelessRogue.Engine.Components.ItemComponents.Buff;
using ActionPoints = NamelessRogue.Engine.Components.Interaction.ActionPoints;
using AbilityParameters = NamelessRogue.Engine.Components.Interaction.AbilityParameters;
using SimpleSwitch = NamelessRogue.Engine.Components.Interaction.SimpleSwitch;
using Player = NamelessRogue.Engine.Components.Interaction.Player;
using Movable = NamelessRogue.Engine.Components.Interaction.Movable;
using Selectable = NamelessRogue.Engine.Components.Interaction.Selectable;
using Cursor = NamelessRogue.Engine.Components.Interaction.Cursor;
using Dead = NamelessRogue.Engine.Components.Status.Dead;
using Fire = NamelessRogue.Engine.Components.Environment.Fire;
using Door = NamelessRogue.Engine.Components.Environment.Door;
using TrafficLight = NamelessRogue.Engine.Components.Environment.TrafficLight;
using StreetlightsComponent = NamelessRogue.Engine.Components.Environment.StreetlightsComponent;
using WorldBoardPlayer = NamelessRogue.Engine.Components.WorldBoardComponents.WorldBoardPlayer;
using Description = NamelessRogue.Engine.Components.UI.Description;
using BlocksVision = NamelessRogue.Engine.Components.Physical.BlocksVision;
using OccupiesTile = NamelessRogue.Engine.Components.Physical.OccupiesTile;
using StairsComponent = NamelessRogue.Engine.Components.Physical.StairsComponent;
using WorldMapCameraComponent = NamelessRogue.Engine.Systems.Map.WorldMapCameraComponent;
using Screen = NamelessRogue.Engine.Components.Rendering.Screen;

namespace NamelessRogue.Serialization;

public static class ComponentMapper
{
    private static readonly Dictionary<Type, Type> _componentToTable = new();
    private static readonly Dictionary<string, Type> _tableNameToType = new();
    private static bool _initialized;
    private static readonly object _lock = new();

    private static void EnsureInitialized()
    {
        if (!_initialized)
        {
            lock (_lock)
            {
                if (!_initialized)
                {
                    // Phase 3 - Collection Components
                    Register<CharacterStats, Schemas.CharacterStatsCollection>();
                    Register<AssociatedBuffs, Schemas.AssociatedBuffsCollection>();
                    Register<ItemsHolder, Schemas.ItemsHolderCollection>();
                    Register<EquipmentSlots, Schemas.EquipmentSlotsCollection>();
                    Register<Equipment, Schemas.EquipmentCollection>();
                    Register<QuestHolder, Schemas.QuestHolderCollection>();
                    Register<Group, Schemas.GroupCollection>();
                    Register<GroupTag, Schemas.GroupTagCollection>();
                    Register<ModifiersCollection, Schemas.ModifiersCollectionTable>();
                    Register<TimedModifier, Schemas.TimedModifierTable>();
                    Register<ModifierComponent, Schemas.ModifierComponentTable>();
                    Register<Building, Schemas.BuildingCollection>();
                    Register<DroppedItemsComponent, Schemas.DroppedItemsComponentTable>();
                    Register<Character, Schemas.CharacterCollection>();

                    // Phase 2 - Simple Components (scalar/string/enum tables)
                    Register<Position, Schemas.Position>();
                    Register<Drawable, Schemas.Drawable>();
                    Register<Item, Schemas.Item>();
                    Register<WeaponStatsComponent, Schemas.WeaponStats>();
                    Register<ArmorStatsComponent, Schemas.ArmorStats>();
                    Register<ResistanceStatComponent, Schemas.ResistanceStat>();
                    Register<Ammo, Schemas.Ammo>();
                    Register<Consumable, Schemas.Consumable>();
                    Register<Buff, Schemas.Buff>();
                    Register<ActionPoints, Schemas.ActionPoints>();
                    Register<AbilityParameters, Schemas.AbilityParameters>();
                    Register<SimpleSwitch, Schemas.SimpleSwitch>();
                    Register<Fire, Schemas.Fire>();
                    Register<Door, Schemas.Door>();
                    Register<ConsoleCamera, Schemas.ConsoleCamera>();
                    Register<WorldMapCameraComponent, Schemas.WorldMapCameraComponent>();
                    Register<Screen, Schemas.Screen>();
                    Register<UiIconComponent, Schemas.UiIconComponent>();
                    Register<Description, Schemas.Description>();
                    Register<StreetlightsComponent, Schemas.StreetlightsComponent>();

                    // AI / Ability / Dialog components
                    Register<NamelessRogue.Engine.Components.AI.NonPlayerCharacter.AIControlled, Schemas.AIControlled>();
                    Register<NamelessRogue.Engine.Components.Interaction.AbilityHolder, Schemas.AbilityHolderCollection>();
                    Register<NamelessRogue.Engine.Components.Interaction.AbilityBinder, Schemas.AbilityBinderCollection>();
                    Register<NamelessRogue.Engine.Components.Interaction.DialogComponent, Schemas.DialogComponent>();

                    // Phase 4 - Complex Runtime Components
                    // These are serialized world objects, not ECS components; the Register
                    // constraint was removed so they can be mapped like the rest. Camera3D is
                    // intentionally left out: it has no parameterless constructor and needs a
                    // Game context to deserialize.
                    Register<NamelessRogue.Engine.Components.ChunksAndTiles.Tile, Schemas.TileTable>();
                    Register<NamelessRogue.Engine.Components.ChunksAndTiles.Chunk, Schemas.ChunkTable>();
                    Register<NamelessRogue.Engine.Components.ChunksAndTiles.ChunkData, Schemas.ChunkDataTable>();
                    Register<WorldTemplate, Schemas.WorldTemplateTable>();
                    Register<NamelessRogue.Engine.Components.AI.Pathfinder.MacroNavigator, Schemas.MacroNavigatorTable>();
                    Register<NamelessRogue.Engine.Components.AI.Pathfinder.FlowMoveComponent, Schemas.FlowMoveComponentTable>();
                    Register<StreetlightsStatusKeeper, Schemas.StreetlightsStatusKeeper>();
                    Register<NamelessRogue.Engine.Components.AI.Pathfinder.FlowPathTuple, Schemas.FlowPathTupleTable>();
                    Register<NamelessRogue.Engine.Components.AI.Pathfinder.AStarListPath, Schemas.AStarListPathTable>();
                    Register<NamelessRogue.Engine.Components.Physical.ProjectileComponent, Schemas.ProjectileComponentTable>();
                    Register<NamelessRogue.Engine.Components.Environment.AnimatedSpriteObject, Schemas.AnimatedSpriteObjectTable>();
                    Register<NamelessRogue.Engine.Components.Geometry3D, Schemas.Geometry3DTable>();
                    Register<NamelessRogue.Engine.Components._3D.Chunk3dGeometryHolder, Schemas.Chunk3dGeometryHolderTable>();
                    Register<NamelessRogue.Engine.Generation.GameInstance, Schemas.GameInstanceTable>();

                    _initialized = true;
                }
            }
        }
    }

    // No Component constraint: Phase 4 types (Tile, Chunk, ChunkData, path models, GameInstance)
    // are serialized world objects, not ECS components.
    private static void Register<TComponent, TTable>()
    {
        _componentToTable[typeof(TComponent)] = typeof(TTable);
        _tableNameToType[typeof(TTable).Name] = typeof(TComponent);
    }

    private static void SetTableField(Type tableType, object instance, string fieldName, object value, SerializationContext context)
    {
        var field = tableType.GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
        if (field != null) field.SetValue(instance, value);
    }

    private static byte[] WriteTableViaReflection(Type tableType, object instance)
    {
        var serializerProp = tableType.GetProperty("Serializer", BindingFlags.Public | BindingFlags.Static);
        if (serializerProp?.GetValue(null) is FlatSharp.ISerializer serializer)
            return BufferedWriter.Write(serializer, instance);
        return Array.Empty<byte>();
    }

    private static object ParseTable(Type tableType, ReadOnlyMemory<byte> data)
    {
        var serializerProp = tableType.GetProperty("Serializer", BindingFlags.Public | BindingFlags.Static);
        if (serializerProp?.GetValue(null) is FlatSharp.ISerializer serializer)
            return serializer.Parse(data);
        return null;
    }

    private static void MapTableToComponent(object table, Component component)
    {
        var props = component.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
        foreach (var prop in props)
        {
            var field = table.GetType().GetField(prop.Name, BindingFlags.Public | BindingFlags.Instance);
            if (field != null) prop.SetValue(component, field.GetValue(table));
        }
    }

    /// <summary>
    /// Builds an entity reference carrying the stable entity id (preferred) and the
    /// legacy registry index (fallback for older save files).
    /// </summary>
    private static Schemas.EntityRef MakeEntityRef(Entity entity)
    {
        if (entity == null) return new Schemas.EntityRef();
        var bytes = entity.Id.ToByteArray();
        return new Schemas.EntityRef
        {
            EntityIndex = (ulong)Math.Max(entity.Index, 0),
            EntityIdLow = ComponentSerializer.BytesToUlong(bytes, 0),
            EntityIdHigh = ComponentSerializer.BytesToUlong(bytes, 8),
            ComponentTypeHash = 0
        };
    }

    private static Entity ResolveEntityReference(Schemas.EntityRef ref2, SerializationContext context)
    {
        if (ref2 == null) return null;

        // New saves carry the entity Guid, so resolution is independent of registry
        // ordering and free-slot reuse. Fall back to the legacy slot index below.
        if (ref2.EntityIdLow != 0 || ref2.EntityIdHigh != 0)
        {
            var id = ComponentSerializer.UlongsToGuid(ref2.EntityIdLow, ref2.EntityIdHigh);
            var byId = context?.GetEntity(id) ?? EntityInfrastructureManager.GetEntity(id);
            if (byId != null) return byId;
        }

        // Legacy fallback: registry slot index. Zero historically means "no entity".
        if (ref2.EntityIndex == 0) return null;
        var index = (int)ref2.EntityIndex;
        if (index < 0 || index >= EntityInfrastructureManager.Entities.Count) return null;
        return EntityInfrastructureManager.Entities[index];
    }

    private static Entity GetEntityByItemId(Guid parentId, SerializationContext context)
    {
        foreach (var entity in EntityInfrastructureManager.Entities)
        {
            if (entity?.Id == parentId) return entity;
        }
        return null;
    }

    public static byte[] SerializeComponent(object component, SerializationContext context)
    {
        EnsureInitialized();
        var componentType = component.GetType();
        if (IsMarkerComponent(componentType)) return Array.Empty<byte>();
        if (!_componentToTable.TryGetValue(componentType, out var tableType))
            return null;
        var instance = Activator.CreateInstance(tableType);

        if (component is NamelessRogue.Engine.Components.Stats.CharacterStats cs) return SerializeCharacterStats(cs, instance, context);
        if (component is AssociatedBuffs ab) return SerializeAssociatedBuffs(ab, instance);
        if (component is ItemsHolder ih) return SerializeItemsHolder(ih, instance, context);
        if (component is EquipmentSlots es) return SerializeEquipmentSlots(es, instance, context);
        if (component is Equipment eq) return SerializeEquipment(eq, instance);
        if (component is QuestHolder qh) return SerializeQuestHolder(qh, instance, context);
        if (component is Group g) return SerializeGroup(g, instance, context);
        if (component is GroupTag gt) return SerializeGroupTag(gt, instance);
        if (component is ModifiersCollection mc) return SerializeModifiersCollection(mc, instance, context);
        if (component is TimedModifier tm) return SerializeTimedModifier(tm, instance);
        if (component is ModifierComponent mdc) return SerializeModifierComponent(mdc, instance);
        if (component is Building b) return SerializeBuilding(b, instance, context);
        if (component is DroppedItemsComponent dic) return SerializeDroppedItemsComponent(dic, instance);
        if (component is Character c) return SerializeCharacter(c, instance);

        // Phase 2 - Simple Components (scalar/string/enum + marker components)
        if (component is Position pos) return SerializePosition(pos);
        if (component is Drawable drawable) return SerializeDrawable(drawable);
        if (component is Item item) return SerializeItem(item);
        if (component is WeaponStatsComponent weaponStats) return SerializeWeaponStats(weaponStats);
        if (component is ArmorStatsComponent armorStats) return SerializeArmorStats(armorStats);
        if (component is ResistanceStatComponent resistanceStat) return SerializeResistanceStat(resistanceStat);
        if (component is Ammo ammo) return SerializeAmmo(ammo);
        if (component is Consumable consumable) return SerializeConsumable(consumable);
        if (component is Buff buff) return SerializeBuff(buff);
        if (component is ActionPoints actionPoints) return SerializeActionPoints(actionPoints);
        if (component is AbilityParameters abilityParams) return SerializeAbilityParameters(abilityParams);
        if (component is SimpleSwitch simpleSwitch) return SerializeSimpleSwitch(simpleSwitch);
        if (component is Fire fire) return SerializeFire(fire);
        if (component is Door door) return SerializeDoor(door);
        if (component is ConsoleCamera consoleCamera) return SerializeConsoleCamera(consoleCamera);
        if (component is UiIconComponent uiIcon) return SerializeUiIcon(uiIcon);
        if (component is Description description) return SerializeDescription(description);
        if (component is StreetlightsComponent streetlight) return SerializeStreetlightsComponent(streetlight);
        if (component is WorldMapCameraComponent worldMapCamera) return SerializeWorldMapCameraComponent(worldMapCamera);
        if (component is Screen screen) return SerializeScreen(screen);
        if (component is NamelessRogue.Engine.Components.AI.NonPlayerCharacter.AIControlled ai) return SerializeAIControlled(ai);
        if (component is NamelessRogue.Engine.Components.Interaction.AbilityHolder holder) return SerializeAbilityHolder(holder, context);
        if (component is NamelessRogue.Engine.Components.Interaction.AbilityBinder binder) return SerializeAbilityBinder(binder, context);
        if (component is NamelessRogue.Engine.Components.Interaction.DialogComponent dialog) return SerializeDialogComponent(dialog);

        // Phase 4 dispatch
        if (component is NamelessRogue.Engine.Components.ChunksAndTiles.Tile tile) return ComplexPartsSerializer.SerializeTile(tile, context);
        if (component is NamelessRogue.Engine.Components.ChunksAndTiles.Chunk chunk) return ComplexPartsSerializer.SerializeChunk(chunk, context);
        if (component is NamelessRogue.Engine.Components.ChunksAndTiles.ChunkData chunkData) return ComplexPartsSerializer.SerializeChunkData(chunkData, context);
        if (component is WorldTemplate worldTemplate) return ComplexPartsSerializer.SerializeWorldTemplate(worldTemplate, context);
        if (component is NamelessRogue.Engine.Components.AI.Pathfinder.MacroNavigator macroNavigator) return SerializeMacroNavigator(macroNavigator);
        if (component is StreetlightsStatusKeeper streetlightsKeeper) return SerializeStreetlightsStatusKeeper(streetlightsKeeper);
        if (component is NamelessRogue.Engine.Components.Physical.ProjectileComponent proj) return ComplexPartsSerializer.SerializeProjectileComponent(proj, context);
        if (component is NamelessRogue.Engine.Components.Environment.AnimatedSpriteObject sprite) return ComplexPartsSerializer.SerializeAnimatedSpriteObject(sprite, context);
        if (component is NamelessRogue.Engine.Components.Geometry3D geo) return ComplexPartsSerializer.SerializeGeometry3D(geo, context);
        if (component is NamelessRogue.Engine.Components._3D.Chunk3dGeometryHolder chunkGeo) return ComplexPartsSerializer.SerializeChunk3dGeometryHolder(chunkGeo, context);
        if (component is NamelessRogue.Engine.Components.AI.Pathfinder.FlowMoveComponent flow) return ComplexPartsSerializer.SerializeFlowMoveComponent(flow, context);
        if (component is NamelessRogue.Engine.Components.AI.Pathfinder.FlowPathTuple flowTuple) return ComplexPartsSerializer.SerializeFlowPathTuple(flowTuple, context);
        if (component is NamelessRogue.Engine.Components.AI.Pathfinder.AStarListPath aStar) return ComplexPartsSerializer.SerializeAStarListPath(aStar, context);
        if (component is NamelessRogue.Engine.Generation.GameInstance gameInst) return ComplexPartsSerializer.SerializeGameInstance(gameInst, context);

        var props = componentType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        foreach (var prop in props)
        {
            var value = prop.GetValue(component);
            SetTableField(tableType, instance, prop.Name, value, context);
        }

        return WriteTableViaReflection(tableType, instance);
    }

    public static object DeserializeComponent(ReadOnlyMemory<byte> data, Type componentType, SerializationContext context)
    {
        EnsureInitialized();
        if (IsMarkerComponent(componentType)) return (Component)Activator.CreateInstance(componentType);
        if (data.IsEmpty) return null;
        if (!_componentToTable.TryGetValue(componentType, out var tableType)) return null;
        // Phase 4 types are constructed directly by their dedicated helpers.
        if (componentType == typeof(NamelessRogue.Engine.Components.ChunksAndTiles.Tile)) return ComplexPartsSerializer.DeserializeTile(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Components.ChunksAndTiles.Chunk)) return ComplexPartsSerializer.DeserializeChunk(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Components.ChunksAndTiles.ChunkData)) return ComplexPartsSerializer.DeserializeChunkData(data, componentType, context);
        if (componentType == typeof(WorldTemplate)) return ComplexPartsSerializer.DeserializeWorldTemplate(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Components.AI.Pathfinder.MacroNavigator)) return DeserializeMacroNavigator(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Components.AI.Pathfinder.FlowMoveComponent)) return ComplexPartsSerializer.DeserializeFlowMoveComponent(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Components.AI.Pathfinder.FlowPathTuple)) return ComplexPartsSerializer.DeserializeFlowPathTuple(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Components.AI.Pathfinder.AStarListPath)) return ComplexPartsSerializer.DeserializeAStarListPath(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Components.Physical.ProjectileComponent)) return ComplexPartsSerializer.DeserializeProjectileComponent(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Components.Environment.AnimatedSpriteObject)) return ComplexPartsSerializer.DeserializeAnimatedSpriteObject(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Components.Geometry3D)) return ComplexPartsSerializer.DeserializeGeometry3D(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Components._3D.Chunk3dGeometryHolder)) return ComplexPartsSerializer.DeserializeChunk3dGeometryHolder(data, componentType, context);
        if (componentType == typeof(NamelessRogue.Engine.Generation.GameInstance)) return ComplexPartsSerializer.DeserializeGameInstance(data, componentType, context);
        var table = ParseTable(tableType, data);
        if (table == null) return null;

        // WorldMapCameraComponent has no parameterless constructor (Position is ctor-only).
        if (componentType == typeof(WorldMapCameraComponent))
        {
            var camera = (Schemas.WorldMapCameraComponent)table;
            return new WorldMapCameraComponent(new System.Numerics.Vector2(camera.PositionX, camera.PositionY), camera.Zoom)
            {
                ZoomIndex = camera.ZoomIndex
            };
        }

        // Screen's buffer is derived state rebuilt each frame; restore size via the
        // (width, height) ctor so ScreenBuffer is allocated (parameterless ctor leaves it null).
        if (componentType == typeof(Screen))
        {
            var screen = (Schemas.Screen)table;
            return new Screen(screen.Width, screen.Height);
        }

        // UiIconComponent.IconId is ctor-only (read-only property); build via the constructor.
        if (componentType == typeof(UiIconComponent))
        {
            var icon = (Schemas.UiIconComponent)table;
            return new UiIconComponent(icon.IconId);
        }

        // Drawable's CharColor and IsFlying are ctor-only; build via the constructor so they survive load.
        if (componentType == typeof(Drawable))
        {
            var drawable = (Schemas.Drawable)table;
            return new Drawable(
                drawable.ObjectID,
                new Engine.Utility.Color(drawable.CharColorR / 255f, drawable.CharColorG / 255f, drawable.CharColorB / 255f, drawable.CharColorA / 255f),
                new Engine.Utility.Color(drawable.BackgroundColorR / 255f, drawable.BackgroundColorG / 255f, drawable.BackgroundColorB / 255f, drawable.BackgroundColorA / 255f),
                drawable.CastsShadow,
                drawable.IsFlying)
            {
                Visible = drawable.Visible
            };
        }

        var instance = (Component)Activator.CreateInstance(componentType);

        if (componentType == typeof(NamelessRogue.Engine.Components.Stats.CharacterStats)) MapCharacterStats(table, instance, context);
        else if (componentType == typeof(AssociatedBuffs)) MapAssociatedBuffs(table, instance);
        else if (componentType == typeof(ItemsHolder)) MapItemsHolder(table, instance, context);
        else if (componentType == typeof(EquipmentSlots)) MapEquipmentSlots(table, instance, context);
        else if (componentType == typeof(Equipment)) MapEquipment(table, instance);
        else if (componentType == typeof(QuestHolder)) MapQuestHolder(table, instance, context);
        else if (componentType == typeof(Group)) MapGroup(table, instance, context);
        else if (componentType == typeof(GroupTag)) MapGroupTag(table, instance);
        else if (componentType == typeof(ModifiersCollection)) MapModifiersCollection(table, instance, context);
        else if (componentType == typeof(TimedModifier)) MapTimedModifier(table, instance);
        else if (componentType == typeof(ModifierComponent)) MapModifierComponent(table, instance);
        else if (componentType == typeof(Building)) MapBuilding(table, instance, context);
        else if (componentType == typeof(DroppedItemsComponent)) MapDroppedItemsComponent(table, instance);
        else if (componentType == typeof(Character)) MapCharacter(table, instance);
        else if (componentType == typeof(Position)) MapPosition(table, instance);
        else if (componentType == typeof(Item)) MapItem(table, instance);
        else if (componentType == typeof(WeaponStatsComponent)) MapWeaponStats(table, instance);
        else if (componentType == typeof(ArmorStatsComponent)) MapArmorStats(table, instance);
        else if (componentType == typeof(ResistanceStatComponent)) MapResistanceStat(table, instance);
        else if (componentType == typeof(Ammo)) MapAmmo(table, instance);
        else if (componentType == typeof(Consumable)) MapConsumable(table, instance);
        else if (componentType == typeof(Buff)) MapBuff(table, instance);
        else if (componentType == typeof(ActionPoints)) MapActionPoints(table, instance);
        else if (componentType == typeof(AbilityParameters)) MapAbilityParameters(table, instance);
        else if (componentType == typeof(SimpleSwitch)) MapSimpleSwitch(table, instance);
        else if (componentType == typeof(Fire)) MapFire(table, instance);
        else if (componentType == typeof(Door)) MapDoor(table, instance);
        else if (componentType == typeof(ConsoleCamera)) MapConsoleCamera(table, instance);
        else if (componentType == typeof(Description)) MapDescription(table, instance);
        else if (componentType == typeof(StreetlightsComponent)) MapStreetlightsComponent(table, instance);
        else if (componentType == typeof(StreetlightsStatusKeeper)) MapStreetlightsStatusKeeper(table, instance);
        else if (componentType == typeof(NamelessRogue.Engine.Components.AI.NonPlayerCharacter.AIControlled)) MapAIControlled(table, instance);
        else if (componentType == typeof(NamelessRogue.Engine.Components.Interaction.AbilityHolder)) MapAbilityHolder(table, instance, context);
        else if (componentType == typeof(NamelessRogue.Engine.Components.Interaction.AbilityBinder)) MapAbilityBinder(table, instance, context);
        else if (componentType == typeof(NamelessRogue.Engine.Components.Interaction.DialogComponent)) MapDialogComponent(table, instance);
        else MapTableToComponent(table, instance);

        return instance;
    }


    private static byte[] SerializeCharacterStats(NamelessRogue.Engine.Components.Stats.CharacterStats component, object instance, SerializationContext context)
    {
        var table = (Schemas.CharacterStatsCollection)instance;
        table.Health = new Schemas.SimpleStat { Value = component.Health.Value, MinValue = component.Health.MinValue, MaxValue = component.Health.MaxValue };
        table.Energy = new Schemas.SimpleStat { Value = component.Energy.Value, MinValue = component.Energy.MinValue, MaxValue = component.Energy.MaxValue };
        table.Speed = new Schemas.SimpleStat { Value = component.Speed.Value, MinValue = component.Speed.MinValue, MaxValue = component.Speed.MaxValue };
        table.MovementSpeed = new Schemas.SimpleStat { Value = component.MovementSpeed.Value, MinValue = component.MovementSpeed.MinValue, MaxValue = component.MovementSpeed.MaxValue };
        table.VisionRange = new Schemas.SimpleStat { Value = component.VisionRange.Value, MinValue = component.VisionRange.MinValue, MaxValue = component.VisionRange.MaxValue };
        table.Weight = new Schemas.SimpleStat { Value = component.Weight.Value, MinValue = component.Weight.MinValue, MaxValue = component.Weight.MaxValue };
        table.NeuralLoad = new Schemas.SimpleStat { Value = component.NeuralLoad.Value, MinValue = component.NeuralLoad.MinValue, MaxValue = component.NeuralLoad.MaxValue };
        table.Money = component.Money;
        table.Immobile = component.Immobile;
        table.FactionId = component.FactionId ?? string.Empty;

        table.WeaponStatsList = component.WeaponStats.Select(ws => new Schemas.WeaponStats { MinimumDamage = ws.MinimumDamage, MaximumDamage = ws.MaximumDamage, Range = ws.Range, AttackType = (Schemas.AttackType)ws.AttackType, DamageType = (Schemas.DamageType)ws.DamageType, AmmoType = (Schemas.AmmoType)ws.AmmoType, AmmoInClip = ws.AmmoInClip, CurrentAmmo = ws.CurrentAmmo }).ToList();
        table.ResistancesList = component.Resistances.Select(rs => new Schemas.ResistanceStat { DamageType = (Schemas.DamageType)rs.DamageType, Value = new Schemas.SimpleStat { Value = rs.Value.Value, MinValue = rs.Value.MinValue, MaxValue = rs.Value.MaxValue } }).ToList();
        table.ArmorList = component.Armor.Select(as2 => new Schemas.ArmorStats { DamageType = (Schemas.DamageType)as2.DamageType, Value = new Schemas.SimpleStat { Value = as2.Value.Value, MinValue = as2.Value.MinValue, MaxValue = as2.Value.MaxValue } }).ToList();

        return BufferedWriter.Write(Schemas.CharacterStatsCollection.Serializer, table);
    }

    private static byte[] SerializeAssociatedBuffs(AssociatedBuffs component, object instance)
    {
        var table = (Schemas.AssociatedBuffsCollection)instance;
        table.BuffIds = component.BuffIds?.ToList() ?? new List<string>();
        return BufferedWriter.Write(Schemas.AssociatedBuffsCollection.Serializer, table);
    }

    private static byte[] SerializeItemsHolder(ItemsHolder component, object instance, SerializationContext context)
    {
        var table = (Schemas.ItemsHolderCollection)instance;
        table.ItemRefs = (component.Items ?? new List<Entity>()).Select(MakeEntityRef).ToList();
        return BufferedWriter.Write(Schemas.ItemsHolderCollection.Serializer, table);
    }

    private static byte[] SerializeEquipmentSlots(EquipmentSlots component, object instance, SerializationContext context)
    {
        var table = (Schemas.EquipmentSlotsCollection)instance;
        var slots = new List<Schemas.EquipmentSlot>();
        foreach (var tuple in component.Slots)
        {
            var slot = new Schemas.EquipmentSlot { SlotType = (Schemas.Slot)tuple.Item1 };
            if (tuple.Item2?.Equipment != null)
            {
                var eqEntity = GetEntityByItemId(tuple.Item2.Equipment.ParentEntityId, context);
                if (eqEntity != null)
                    slot.EquipmentEntityRef = MakeEntityRef(eqEntity);
            }
            slots.Add(slot);
        }
        table.Slots = slots;
        table.HolderRef = new Schemas.EntityRef { EntityIndex = 0, ComponentTypeHash = 0 };
        return BufferedWriter.Write(Schemas.EquipmentSlotsCollection.Serializer, table);
    }

    private static byte[] SerializeEquipment(Equipment component, object instance)
    {
        var table = (Schemas.EquipmentCollection)instance;
        table.PossibleSlots = component.PossibleSlots?.Select(slot => (Schemas.Slot)slot).ToList() ?? new List<Schemas.Slot>();
        return BufferedWriter.Write(Schemas.EquipmentCollection.Serializer, table);
    }

    private static byte[] SerializeQuestHolder(QuestHolder component, object instance, SerializationContext context)
    {
        var table = (Schemas.QuestHolderCollection)instance;
        if (component.Quests == null)
        {
            return BufferedWriter.Write(Schemas.QuestHolderCollection.Serializer, table);
        }
        var quests = new List<Schemas.Quest>();
        foreach (var quest in component.Quests)
        {
            var q = new Schemas.Quest { Status = (Schemas.QuestStatus)quest.Status };
            if (quest.Milestones != null) q.Milestones = quest.Milestones.ToList();
            if (quest.RooNode != null) q.RootNode = SerializeQuestNode(quest.RooNode, context);
            if (quest.CurrentNode != null) q.CurrentNode = SerializeQuestNode(quest.CurrentNode, context);
            quests.Add(q);
        }
        table.Quests = quests;
        return BufferedWriter.Write(Schemas.QuestHolderCollection.Serializer, table);
    }

    private static Schemas.QuestNode SerializeQuestNode(Engine.Components.Interaction.QuestNode node, SerializationContext context)
    {
        var qn = new Schemas.QuestNode { Id = node.Id ?? string.Empty, Name = node.Name ?? string.Empty, DescriptionText = node.Description ?? string.Empty, ProgressCondition = (Schemas.QuestType)node.ProgressCondition };
        if (node.ChildNodes != null) qn.ChildNodes = node.ChildNodes.Select(child => SerializeQuestNode(child, context)).ToList();
        if (node.Items != null) qn.Items = node.Items.Select(MakeEntityRef).ToList();
        if (node.NPCs != null) qn.NPCs = node.NPCs.Select(MakeEntityRef).ToList();
        if (node.Locations != null) qn.Locations = node.Locations.Select(MakeEntityRef).ToList();
        return qn;
    }

    private static byte[] SerializeGroup(Group component, object instance, SerializationContext context)
    {
        var table = (Schemas.GroupCollection)instance;
        table.TextId = component.TextId ?? string.Empty;
        table.FormationMaintained = component.FormationMaintained;
        table.EntitiesInGroup = component.EntitiesInGroup.Select(MakeEntityRef).ToList();
        if (component.FlagbearerId != null)
            table.FlagbearerId = MakeEntityRef(component.FlagbearerId);
        return BufferedWriter.Write(Schemas.GroupCollection.Serializer, table);
    }

    private static byte[] SerializeGroupTag(GroupTag component, object instance)
    {
        var table = (Schemas.GroupTagCollection)instance;
        table.GroupId = component.GroupId ?? string.Empty;
        table.IsInFormation = component.IsInFormation;
        table.FormationPositionDisplacementX = component.FormationPositionDisplacement.X;
        table.FormationPositionDisplacementY = component.FormationPositionDisplacement.Y;
        return BufferedWriter.Write(Schemas.GroupTagCollection.Serializer, table);
    }

    private static byte[] SerializeModifiersCollection(ModifiersCollection component, object instance, SerializationContext context)
    {
        var table = (Schemas.ModifiersCollectionTable)instance;
        if (component.Accumulator != null)
            table.AccumulatorRef = MakeEntityRef(component.Accumulator);
        table.ModifierEntities = component.ModifierEntities.Select(MakeEntityRef).ToList();
        return BufferedWriter.Write(Schemas.ModifiersCollectionTable.Serializer, table);
    }

    private static byte[] SerializeTimedModifier(TimedModifier component, object instance)
    {
        var table = (Schemas.TimedModifierTable)instance;
        table.TurnsToLast = component.TurnsToLast;
        return BufferedWriter.Write(Schemas.TimedModifierTable.Serializer, table);
    }

    private static byte[] SerializeModifierComponent(ModifierComponent component, object instance)
    {
        var table = (Schemas.ModifierComponentTable)instance;
        return BufferedWriter.Write(Schemas.ModifierComponentTable.Serializer, table);
    }

    private static byte[] SerializeBuilding(Building component, object instance, SerializationContext context)
    {
        var table = (Schemas.BuildingCollection)instance;
        var parts = component.getBuildingParts();
        table.BuildingParts = parts.Select(MakeEntityRef).ToList();
        return BufferedWriter.Write(Schemas.BuildingCollection.Serializer, table);
    }

    private static byte[] SerializeDroppedItemsComponent(DroppedItemsComponent component, object instance)
    {
        var table = (Schemas.DroppedItemsComponentTable)instance;
        table.DroppedItems = component.DroppedItems.Select(di => new Schemas.DroppedItem { ItemId = di.ItemId ?? string.Empty, Probability = di.Probability }).ToList();
        return BufferedWriter.Write(Schemas.DroppedItemsComponentTable.Serializer, table);
    }

    private static byte[] SerializeCharacter(Character component, object instance)
    {
        var table = (Schemas.CharacterCollection)instance;
        table.FactionId = component.FactionId ?? string.Empty;
        if (component.FactionRelations != null)
        {
            table.FactionRelationsKeys = component.FactionRelations.Keys.ToList();
            table.FactionRelationsValues = component.FactionRelations.Values.ToList();
        }
        return BufferedWriter.Write(Schemas.CharacterCollection.Serializer, table);
    }
    private static void MapCharacterStats(object table, Component component, SerializationContext context)
    {
        var t = (Schemas.CharacterStatsCollection)table;
        var cs = (NamelessRogue.Engine.Components.Stats.CharacterStats)component;
        cs.Health = new NamelessRogue.Engine.Components.Stats.SimpleStat(t.Health.Value, t.Health.MinValue, t.Health.MaxValue);
        cs.Energy = new NamelessRogue.Engine.Components.Stats.SimpleStat(t.Energy.Value, t.Energy.MinValue, t.Energy.MaxValue);
        cs.Speed = new NamelessRogue.Engine.Components.Stats.SimpleStat(t.Speed.Value, t.Speed.MinValue, t.Speed.MaxValue);
        cs.MovementSpeed = new NamelessRogue.Engine.Components.Stats.SimpleStat(t.MovementSpeed.Value, t.MovementSpeed.MinValue, t.MovementSpeed.MaxValue);
        cs.VisionRange = new NamelessRogue.Engine.Components.Stats.SimpleStat(t.VisionRange.Value, t.VisionRange.MinValue, t.VisionRange.MaxValue);
        cs.Weight = new NamelessRogue.Engine.Components.Stats.SimpleStat(t.Weight.Value, t.Weight.MinValue, t.Weight.MaxValue);
        cs.NeuralLoad = new NamelessRogue.Engine.Components.Stats.SimpleStat(t.NeuralLoad.Value, t.NeuralLoad.MinValue, t.NeuralLoad.MaxValue);
        cs.Money = t.Money; cs.Immobile = t.Immobile; cs.FactionId = t.FactionId;
        cs.WeaponStats.Clear();
        foreach (var ws in t.WeaponStatsList ?? Enumerable.Empty<Schemas.WeaponStats>())
            cs.WeaponStats.Add(new NamelessRogue.Engine.Components.ItemComponents.WeaponStats { MinimumDamage = ws.MinimumDamage, MaximumDamage = ws.MaximumDamage, Range = ws.Range, AttackType = (NamelessRogue.Engine.Components.ItemComponents.AttackType)ws.AttackType, DamageType = (NamelessRogue.Engine.Components.Stats.DamageType)ws.DamageType, AmmoType = (NamelessRogue.Engine.Components.ItemComponents.AmmoType)ws.AmmoType, AmmoInClip = ws.AmmoInClip, CurrentAmmo = ws.CurrentAmmo });
        cs.Resistances.Clear();
        foreach (var rs in t.ResistancesList ?? Enumerable.Empty<Schemas.ResistanceStat>())
            cs.Resistances.Add(new NamelessRogue.Engine.Components.Stats.ResistanceStat { DamageType = (NamelessRogue.Engine.Components.Stats.DamageType)rs.DamageType, Value = new NamelessRogue.Engine.Components.Stats.SimpleStat(rs.Value.Value, rs.Value.MinValue, rs.Value.MaxValue) });
        cs.Armor.Clear();
        foreach (var as2 in t.ArmorList ?? Enumerable.Empty<Schemas.ArmorStats>())
            cs.Armor.Add(new NamelessRogue.Engine.Components.Stats.ArmorStats { DamageType = (NamelessRogue.Engine.Components.Stats.DamageType)as2.DamageType, Value = new NamelessRogue.Engine.Components.Stats.SimpleStat(as2.Value.Value, as2.Value.MinValue, as2.Value.MaxValue) });
    }

    private static void MapAssociatedBuffs(object table, Component component)
    {
        var t = (Schemas.AssociatedBuffsCollection)table;
        var ab = (AssociatedBuffs)component;
        ab.BuffIds.Clear();
        foreach (var id in t.BuffIds ?? Enumerable.Empty<string>()) ab.BuffIds.Add(id);
    }

    private static void MapItemsHolder(object table, Component component, SerializationContext context)
    {
        var t = (Schemas.ItemsHolderCollection)table;
        var ih = (ItemsHolder)component;
        ih.Items.Clear();
        foreach (var itemRef in t.ItemRefs ?? Enumerable.Empty<Schemas.EntityRef>())
        {
            var item = ResolveEntityReference(itemRef, context);
            if (item != null)
                ih.Items.Add(item);
        }
    }

    private static void MapEquipmentSlots(object table, Component component, SerializationContext context)
    {
        var t = (Schemas.EquipmentSlotsCollection)table;
        var es = (EquipmentSlots)component;
        es.Slots.Clear();
        foreach (var slot in t.Slots ?? Enumerable.Empty<Schemas.EquipmentSlot>())
        {
            var slotType = (NamelessRogue.Engine.Components.ItemComponents.Slot)slot.SlotType;
            var equipmentSlot = new NamelessRogue.Engine.Components.ItemComponents.EquipmentSlot(slotType);
            es.Slots.Add(new Tuple<NamelessRogue.Engine.Components.ItemComponents.Slot, NamelessRogue.Engine.Components.ItemComponents.EquipmentSlot>(slotType, equipmentSlot));

            // Equipment is a component on the item entity, which may be serialized after
            // its owner. Defer resolution until every component has been restored.
            var equipmentRef = slot.EquipmentEntityRef;
            if (equipmentRef != null &&
                (equipmentRef.EntityIdLow != 0 || equipmentRef.EntityIdHigh != 0 || equipmentRef.EntityIndex != 0))
            {
                var targetRef = new Schemas.EntityRef
                {
                    EntityIndex = equipmentRef.EntityIndex,
                    EntityIdLow = equipmentRef.EntityIdLow,
                    EntityIdHigh = equipmentRef.EntityIdHigh
                };
                context.DeferLinkFixup(() =>
                {
                    var itemEntity = ResolveEntityReference(targetRef, context);
                    equipmentSlot.Equipment = itemEntity?.GetComponentOfType<Equipment>();
                });
            }
        }

        // The parameterless ctor leaves these runtime links null; rebind them once the
        // owner entity's ItemsHolder / ModifiersCollection components are in place.
        context.DeferLinkFixup(() =>
        {
            var owner = EntityInfrastructureManager.GetEntity(es.ParentEntityId);
            if (owner != null)
            {
                es.BindRuntimeReferences(
                    owner.GetComponentOfType<ItemsHolder>(),
                    owner.GetComponentOfType<ModifiersCollection>());
            }
        });
    }

    private static void MapEquipment(object table, Component component)
    {
        var t = (Schemas.EquipmentCollection)table;
        var eq = (Equipment)component;
        eq.PossibleSlots.Clear();
        foreach (var slot in t.PossibleSlots ?? Enumerable.Empty<Schemas.Slot>()) eq.PossibleSlots.Add((NamelessRogue.Engine.Components.ItemComponents.Slot)slot);
    }

    private static void MapQuestHolder(object table, Component component, SerializationContext context)
    {
        var t = (Schemas.QuestHolderCollection)table;
        var qh = (QuestHolder)component;
        qh.Quests = new List<Engine.Components.Interaction.Quest>();
        foreach (var q in t.Quests ?? Enumerable.Empty<Schemas.Quest>())
        {
            var quest = new Engine.Components.Interaction.Quest { Status = (Engine.Components.Interaction.QuestStatus)q.Status, Milestones = q.Milestones?.ToList() ?? new List<string>(), RooNode = DeserializeQuestNode(q.RootNode, context), CurrentNode = DeserializeQuestNode(q.CurrentNode, context) };
            qh.Quests.Add(quest);
        }
    }

    private static Engine.Components.Interaction.QuestNode DeserializeQuestNode(Schemas.QuestNode tableNode, SerializationContext context)
    {
        if (tableNode == null) return null;
        var node = new Engine.Components.Interaction.QuestNode { Id = tableNode.Id, Name = tableNode.Name, Description = tableNode.DescriptionText, ProgressCondition = (Engine.Components.Interaction.QuestType)tableNode.ProgressCondition, ChildNodes = new List<Engine.Components.Interaction.QuestNode>(), Items = new List<Engine.Infrastructure.Entity>(), NPCs = new List<Engine.Infrastructure.Entity>(), Locations = new List<Engine.Infrastructure.Entity>() };
        foreach (var child in tableNode.ChildNodes ?? Enumerable.Empty<Schemas.QuestNode>()) node.ChildNodes.Add(DeserializeQuestNode(child, context));
        foreach (var ref2 in tableNode.Items ?? Enumerable.Empty<Schemas.EntityRef>()) { var e = ResolveEntityReference(ref2, context); if (e != null) node.Items.Add(e); }
        foreach (var ref2 in tableNode.NPCs ?? Enumerable.Empty<Schemas.EntityRef>()) { var e = ResolveEntityReference(ref2, context); if (e != null) node.NPCs.Add(e); }
        foreach (var ref2 in tableNode.Locations ?? Enumerable.Empty<Schemas.EntityRef>()) { var e = ResolveEntityReference(ref2, context); if (e != null) node.Locations.Add(e); }
        return node;
    }

    private static void MapGroup(object table, Component component, SerializationContext context)
    {
        var t = (Schemas.GroupCollection)table;
        var g = (Group)component;
        g.TextId = t.TextId; g.FormationMaintained = t.FormationMaintained;
        g.EntitiesInGroup.Clear();
        foreach (var ref2 in t.EntitiesInGroup ?? Enumerable.Empty<Schemas.EntityRef>()) { var e = ResolveEntityReference(ref2, context); if (e != null) g.EntitiesInGroup.Add(e); }
        if (t.FlagbearerId.EntityIndex > 0) { var fb = ResolveEntityReference(t.FlagbearerId, context); if (fb != null) { var flagProp = typeof(Group).GetProperty("FlagbearerId", BindingFlags.NonPublic | BindingFlags.Instance); if (flagProp != null) flagProp.SetValue(g, fb); } }
    }

    private static void MapGroupTag(object table, Component component)
    {
        var t = (Schemas.GroupTagCollection)table;
        var gt = (GroupTag)component;
        gt.GroupId = t.GroupId; gt.IsInFormation = t.IsInFormation;
        gt.FormationPositionDisplacement = new Microsoft.Xna.Framework.Point(t.FormationPositionDisplacementX, t.FormationPositionDisplacementY);
    }

    private static void MapModifiersCollection(object table, Component component, SerializationContext context)
    {
        var t = (Schemas.ModifiersCollectionTable)table;
        var mc = (ModifiersCollection)component;
        if (t.AccumulatorRef.EntityIndex > 0) { var a = ResolveEntityReference(t.AccumulatorRef, context); if (a != null) mc.Accumulator = a; }
        mc.ModifierEntities.Clear();
        foreach (var ref2 in t.ModifierEntities ?? Enumerable.Empty<Schemas.EntityRef>()) { var e = ResolveEntityReference(ref2, context); if (e != null) mc.ModifierEntities.Add(e); }
    }

    private static void MapTimedModifier(object table, Component component)
    {
        var t = (Schemas.TimedModifierTable)table;
        var tm = (TimedModifier)component;
        tm.TurnsToLast = t.TurnsToLast;
    }

    private static void MapModifierComponent(object table, Component component) { }

    private static void MapBuilding(object table, Component component, SerializationContext context)
    {
        var t = (Schemas.BuildingCollection)table;
        var b = (Building)component;
        var parts = new List<Entity>();
        foreach (var ref2 in t.BuildingParts ?? Enumerable.Empty<Schemas.EntityRef>()) { var e = ResolveEntityReference(ref2, context); if (e != null) parts.Add(e); }
        b.setBuildingParts(parts);
    }

    private static void MapDroppedItemsComponent(object table, Component component)
    {
        var t = (Schemas.DroppedItemsComponentTable)table;
        var dic = (DroppedItemsComponent)component;
        var items = t.DroppedItems.Select(di => new NamelessRogue.Engine.Components.Interaction.DroppedItem { ItemId = di.ItemId, Probability = di.Probability }).ToList();
        var field = typeof(DroppedItemsComponent).GetField("_droppedItems", BindingFlags.NonPublic | BindingFlags.Instance);
        if (field != null) field.SetValue(dic, items);
    }

    private static void MapCharacter(object table, Component component)
    {
        var t = (Schemas.CharacterCollection)table;
        var c = (Character)component;
        c.FactionId = t.FactionId;
        c.FactionRelations = new Dictionary<string, int>();
        for (int i = 0; i < t.FactionRelationsKeys.Count; i++)
            c.FactionRelations[t.FactionRelationsKeys[i]] = t.FactionRelationsValues[i];
    }

    // ========================================================================
    // Phase 2 - Simple Components
    // ========================================================================

    /// <summary>
    /// Returns registered component types that have neither a serialization table nor a
    /// marker entry — i.e. types that would silently lose their data on save/load. Used as a
    /// regression guard: it must stay empty.
    /// </summary>
    public static IReadOnlyList<Type> GetUncoveredComponentTypes()
    {
        EnsureInitialized();
        var uncovered = new List<Type>();
        foreach (var type in ComponentTypeRegistry.AllTypes)
        {
            var concreteType = ComponentTypeRegistry.GetTypeForEnum(type);
            if (concreteType == null) continue;
            if (_componentToTable.ContainsKey(concreteType)) continue;
            if (IsMarkerComponent(concreteType)) continue;
            uncovered.Add(concreteType);
        }
        return uncovered;
    }

    private static bool IsMarkerComponent(Type componentType)
    {
        return componentType == typeof(Player)
            || componentType == typeof(Movable)
            || componentType == typeof(Selectable)
            || componentType == typeof(Cursor)
            || componentType == typeof(Dead)
            || componentType == typeof(FollowedByCamera)
            || componentType == typeof(LineToPlayer)
            || componentType == typeof(BlocksVision)
            || componentType == typeof(OccupiesTile)
            || componentType == typeof(StairsComponent)
            || componentType == typeof(TrafficLight)
            || componentType == typeof(WorldBoardPlayer)
            // Transient targeting state (Targets/TabulationIndex/range) is rebuilt when
            // targeting resumes; only the component's presence must survive a load.
            || componentType == typeof(TergeterComponent)
            // Stateless markers: only their presence on the entity matters.
            || componentType == typeof(NamelessRogue.Engine.Components.Interaction.Interactable)
            || componentType == typeof(NamelessRogue.Engine.Components.Interaction.AbilityComponent)
            || componentType == typeof(NamelessRogue.Engine.Components.Environment.Furniture)
            || componentType == typeof(NamelessRogue.Engine.Components.Environment.PhantomEntity)
            // Distinguishes terrain template singletons from cloned world copies; presence only.
            || componentType == typeof(NamelessRogue.Engine.Components.Environment.TerrainTemplateMarker)
            || componentType == typeof(NamelessRogue.Engine.Components.AI.NonPlayerCharacter.HostileTurretAI)
            || componentType == typeof(NamelessRogue.Engine.Components.AI.NonPlayerCharacter.FollowPlayerAi)
            || componentType == typeof(NamelessRogue.Engine.Components.AI.NonPlayerCharacter.FollowShootPlayerAi)
            || componentType == typeof(NamelessRogue.Engine.Components.AI.NonPlayerCharacter.PedestrianMovementAi);
    }

    private static byte[] WriteTable<T>(FlatSharp.ISerializer<T> serializer, T table) where T : class
        => BufferedWriter.Write(serializer, table);

    private static byte[] SerializePosition(Position component)
    {
        var point = component.Point;
        return WriteTable(Schemas.Position.Serializer, new Schemas.Position
        {
            X = point.X,
            Y = point.Y,
            Z = point.Z
        });
    }

    private static void MapPosition(object table, Component component)
    {
        var t = (Schemas.Position)table;
        var p = (Position)component;
        p.Point = new Engine.Utility.Vector3Int(t.X, t.Y, t.Z);
    }

    private static byte[] SerializeScreen(Screen component)
    {
        // ScreenBuffer is transient render state; persist dimensions only.
        return WriteTable(Schemas.Screen.Serializer, new Schemas.Screen
        {
            Width = component.Width,
            Height = component.Height
        });
    }

    private static byte[] SerializeWorldMapCameraComponent(WorldMapCameraComponent component)
    {
        return WriteTable(Schemas.WorldMapCameraComponent.Serializer, new Schemas.WorldMapCameraComponent
        {
            ZoomIndex = component.zoomIndex,
            PositionX = component.Position.X,
            PositionY = component.Position.Y,
            Zoom = component.Zoom
        });
    }

    private static byte[] SerializeAIControlled(NamelessRogue.Engine.Components.AI.NonPlayerCharacter.AIControlled component)
    {
        return WriteTable(Schemas.AIControlled.Serializer, new Schemas.AIControlled
        {
            Affinity = (sbyte)component.Affinity
        });
    }

    private static void MapAIControlled(object table, Component component)
    {
        var t = (Schemas.AIControlled)table;
        ((NamelessRogue.Engine.Components.AI.NonPlayerCharacter.AIControlled)component).Affinity =
            (NamelessRogue.Engine.Components.AI.NonPlayerCharacter.Affinity)t.Affinity;
    }

    private static byte[] SerializeAbilityHolder(NamelessRogue.Engine.Components.Interaction.AbilityHolder component, SerializationContext context)
    {
        var table = new Schemas.AbilityHolderCollection();
        table.AbilityRefs = component.Abilities.Select(MakeEntityRef).ToList();
        return BufferedWriter.Write(Schemas.AbilityHolderCollection.Serializer, table);
    }

    private static void MapAbilityHolder(object table, Component component, SerializationContext context)
    {
        var t = (Schemas.AbilityHolderCollection)table;
        var holder = (NamelessRogue.Engine.Components.Interaction.AbilityHolder)component;
        holder.Abilities.Clear();
        foreach (var reference in t.AbilityRefs ?? Enumerable.Empty<Schemas.EntityRef>())
        {
            var entity = ResolveEntityReference(reference, context);
            if (entity != null) holder.Abilities.Add(entity);
        }
    }

    private static byte[] SerializeAbilityBinder(NamelessRogue.Engine.Components.Interaction.AbilityBinder component, SerializationContext context)
    {
        var table = new Schemas.AbilityBinderCollection();
        table.BindingKeys = component.AbilityBindings.Keys.ToList();
        table.BindingRefs = component.AbilityBindings.Values.Select(MakeEntityRef).ToList();
        return BufferedWriter.Write(Schemas.AbilityBinderCollection.Serializer, table);
    }

    private static void MapAbilityBinder(object table, Component component, SerializationContext context)
    {
        var t = (Schemas.AbilityBinderCollection)table;
        var binder = (NamelessRogue.Engine.Components.Interaction.AbilityBinder)component;
        binder.AbilityBindings.Clear();
        for (int i = 0; i < t.BindingKeys.Count && i < t.BindingRefs.Count; i++)
        {
            var entity = ResolveEntityReference(t.BindingRefs[i], context);
            if (entity != null) binder.AbilityBindings[t.BindingKeys[i]] = entity;
        }
    }

    private static byte[] SerializeDialogComponent(NamelessRogue.Engine.Components.Interaction.DialogComponent component)
    {
        return WriteTable(Schemas.DialogComponent.Serializer, new Schemas.DialogComponent
        {
            DialogLibraryId = component.DialogLibraryId ?? string.Empty
        });
    }

    private static void MapDialogComponent(object table, Component component)
    {
        ((NamelessRogue.Engine.Components.Interaction.DialogComponent)component).DialogLibraryId =
            ((Schemas.DialogComponent)table).DialogLibraryId;
    }

    private static byte[] SerializeStreetlightsStatusKeeper(StreetlightsStatusKeeper component)
    {
        var table = new Schemas.StreetlightsStatusKeeper { VerticalMovementAllowed = component.VerticalMovementAllowed };
        return WriteTable(Schemas.StreetlightsStatusKeeper.Serializer, table);
    }

    private static void MapStreetlightsStatusKeeper(object table, Component component)
    {
        ((StreetlightsStatusKeeper)component).VerticalMovementAllowed = ((Schemas.StreetlightsStatusKeeper)table).VerticalMovementAllowed;
    }

    private static byte[] SerializeMacroNavigator(NamelessRogue.Engine.Components.AI.Pathfinder.MacroNavigator component)
    {
        var table = new Schemas.MacroNavigatorTable
        {
            Locations = component.Locations.Select(SerializeMacroLocationSeed).ToList(),
            CrossingSeeds = component.CrossingSeeds.Select(SerializeMacroLocationSeed).ToList(),
        };
        return WriteTable(Schemas.MacroNavigatorTable.Serializer, table);
    }

    private static Schemas.MacroLocationSeed SerializeMacroLocationSeed(NamelessRogue.Engine.Components.AI.Pathfinder.MacroLocation location)
    {
        return new Schemas.MacroLocationSeed
        {
            Id = location.Id ?? string.Empty,
            ChunkPositionX = location.ChunkPosition.X,
            ChunkPositionY = location.ChunkPosition.Y,
            ChunkPositionZ = location.ChunkPosition.Z,
            RealityPositionX = location.RealityPosition.X,
            RealityPositionY = location.RealityPosition.Y,
            RealityPositionZ = location.RealityPosition.Z,
            BuildingPositionX = location.BuildingPosition.X,
            BuildingPositionY = location.BuildingPosition.Y,
            BuildingPositionZ = location.BuildingPosition.Z,
            BoxMinX = location.BoundingBox?.Min.X ?? 0,
            BoxMinY = location.BoundingBox?.Min.Y ?? 0,
            BoxMaxX = location.BoundingBox?.Max.X ?? 0,
            BoxMaxY = location.BoundingBox?.Max.Y ?? 0,
            CrossingBoxMinX = location.CrossingBox?.Min.X ?? 0,
            CrossingBoxMinY = location.CrossingBox?.Min.Y ?? 0,
            CrossingBoxMaxX = location.CrossingBox?.Max.X ?? 0,
            CrossingBoxMaxY = location.CrossingBox?.Max.Y ?? 0,
            Type = (byte)location.Type,
            InternalNodes = location.InternalNodes.Select(node => new Schemas.MacroNodeSeed
            {
                Id = node.Id ?? string.Empty,
                RealityPositionX = node.RealityPosition.X,
                RealityPositionY = node.RealityPosition.Y,
                RealityPositionZ = node.RealityPosition.Z,
                Type = (byte)node.Type,
            }).ToList(),
        };
    }

    private static object DeserializeMacroNavigator(ReadOnlyMemory<byte> data, Type componentType, SerializationContext context)
    {
        var navigator = (NamelessRogue.Engine.Components.AI.Pathfinder.MacroNavigator)Activator.CreateInstance(componentType);
        var table = ParseTable(typeof(Schemas.MacroNavigatorTable), data);
        if (table == null) return null;

        var t = (Schemas.MacroNavigatorTable)table;
        navigator.Locations = (t.Locations ?? Enumerable.Empty<Schemas.MacroLocationSeed>()).Select(DeserializeMacroLocationSeed).ToList();
        navigator.Crossings = (t.CrossingSeeds ?? Enumerable.Empty<Schemas.MacroLocationSeed>()).Select(DeserializeMacroLocationSeed).ToList();
        navigator.CrossingSeeds = (t.CrossingSeeds ?? Enumerable.Empty<Schemas.MacroLocationSeed>()).Select(DeserializeMacroLocationSeed).ToList();
        return navigator;
    }

    private static NamelessRogue.Engine.Components.AI.Pathfinder.MacroLocation DeserializeMacroLocationSeed(Schemas.MacroLocationSeed seed)
    {
        var location = new NamelessRogue.Engine.Components.AI.Pathfinder.MacroLocation
        {
            Id = seed.Id,
            ChunkPosition = new NamelessRogue.Engine.Utility.Vector3Int(seed.ChunkPositionX, seed.ChunkPositionY, seed.ChunkPositionZ),
            RealityPosition = new NamelessRogue.Engine.Utility.Vector3Int(seed.RealityPositionX, seed.RealityPositionY, seed.RealityPositionZ),
            BuildingPosition = new NamelessRogue.Engine.Utility.Vector3Int(seed.BuildingPositionX, seed.BuildingPositionY, seed.BuildingPositionZ),
            BoundingBox = new NamelessRogue.Engine.Utility.BoundingBox(
                new Microsoft.Xna.Framework.Point(seed.BoxMinX, seed.BoxMinY),
                new Microsoft.Xna.Framework.Point(seed.BoxMaxX, seed.BoxMaxY)),
            CrossingBox = new NamelessRogue.Engine.Utility.BoundingBox(
                new Microsoft.Xna.Framework.Point(seed.CrossingBoxMinX, seed.CrossingBoxMinY),
                new Microsoft.Xna.Framework.Point(seed.CrossingBoxMaxX, seed.CrossingBoxMaxY)),
            Type = (NamelessRogue.Engine.Components.AI.Pathfinder.LocationType)seed.Type,
        };
        location.InternalNodes = (seed.InternalNodes ?? Enumerable.Empty<Schemas.MacroNodeSeed>())
            .Select(node => new NamelessRogue.Engine.Components.AI.Pathfinder.MacroNode(location)
            {
                Id = node.Id,
                RealityPosition = new NamelessRogue.Engine.Utility.Vector3Int(node.RealityPositionX, node.RealityPositionY, node.RealityPositionZ),
                Type = (NamelessRogue.Engine.Components.AI.Pathfinder.NodeType)node.Type,
            })
            .ToList();
        return location;
    }

    private static byte[] SerializeStreetlightsComponent(StreetlightsComponent component)
    {
        var color = component.Color;
        return WriteTable(Schemas.StreetlightsComponent.Serializer, new Schemas.StreetlightsComponent
        {
            ColorR = color.R,
            ColorG = color.G,
            ColorB = color.B,
        });
    }

    private static void MapStreetlightsComponent(object table, Component component)
    {
        var mapped = (Schemas.StreetlightsComponent)table;
        ((StreetlightsComponent)component).Color = new Microsoft.Xna.Framework.Color(mapped.ColorR, mapped.ColorG, mapped.ColorB);
    }

    private static byte[] SerializeDrawable(Drawable component)
    {
        var background = component.BackgroundColor;
        var character = component.CharColor;
        return WriteTable(Schemas.Drawable.Serializer, new Schemas.Drawable
        {
            BackgroundColorR = ToByte255(background?.Red),
            BackgroundColorG = ToByte255(background?.Green),
            BackgroundColorB = ToByte255(background?.Blue),
            BackgroundColorA = ToByte255(background?.Alpha),
            ObjectID = component.ObjectID ?? string.Empty,
            Visible = component.Visible,
            CharColorR = ToByte255(character?.Red),
            CharColorG = ToByte255(character?.Green),
            CharColorB = ToByte255(character?.Blue),
            CharColorA = ToByte255(character?.Alpha),
            CastsShadow = component.CastsShadow,
            IsFlying = component.IsFlying
        });
    }

    private static byte[] SerializeItem(Item component)
    {
        return WriteTable(Schemas.Item.Serializer, new Schemas.Item
        {
            Weight = component.Weight,
            Type = (Schemas.ItemType)component.Type,
            Quality = (Schemas.ItemQuality)component.Quality,
            Amount = component.Amount,
            Level = component.Level,
            Author = component.Author ?? string.Empty,
            Price = component.Price
        });
    }

    private static void MapItem(object table, Component component)
    {
        var t = (Schemas.Item)table;
        var item = (Item)component;
        item.Weight = t.Weight;
        item.Type = (Engine.Components.ItemComponents.ItemType)t.Type;
        item.Quality = (Engine.Components.ItemComponents.ItemQuality)t.Quality;
        item.Level = t.Level;
        item.Author = t.Author;
        item.Price = t.Price;
        item.Amount = Math.Max(1, t.Amount);
    }

    private static byte[] SerializeWeaponStats(WeaponStatsComponent component)
    {
        return WriteTable(Schemas.WeaponStats.Serializer, new Schemas.WeaponStats
        {
            MinimumDamage = component.MinimumDamage,
            MaximumDamage = component.MaximumDamage,
            Range = component.Range,
            AttackType = (Schemas.AttackType)component.AttackType,
            DamageType = (Schemas.DamageType)component.DamageType,
            AmmoType = (Schemas.AmmoType)component.AmmoType,
            AmmoInClip = component.AmmoInClip,
            CurrentAmmo = component.CurrentAmmo
        });
    }

    private static void MapWeaponStats(object table, Component component)
    {
        var t = (Schemas.WeaponStats)table;
        var weapon = (WeaponStatsComponent)component;
        weapon.MinimumDamage = t.MinimumDamage;
        weapon.MaximumDamage = t.MaximumDamage;
        weapon.Range = t.Range;
        weapon.AttackType = (Engine.Components.ItemComponents.AttackType)t.AttackType;
        weapon.DamageType = (Engine.Components.Stats.DamageType)t.DamageType;
        weapon.AmmoType = (Engine.Components.ItemComponents.AmmoType)t.AmmoType;
        weapon.AmmoInClip = t.AmmoInClip;
        weapon.CurrentAmmo = t.CurrentAmmo;
    }

    private static byte[] SerializeArmorStats(ArmorStatsComponent component)
    {
        return WriteTable(Schemas.ArmorStats.Serializer, new Schemas.ArmorStats
        {
            DamageType = (Schemas.DamageType)component.DamageType,
            Value = SerializeSimpleStat(component.Value)
        });
    }

    private static void MapArmorStats(object table, Component component)
    {
        var t = (Schemas.ArmorStats)table;
        var armor = (ArmorStatsComponent)component;
        armor.DamageType = (Engine.Components.Stats.DamageType)t.DamageType;
        armor.Value = MapSimpleStat(t.Value);
    }

    private static byte[] SerializeResistanceStat(ResistanceStatComponent component)
    {
        return WriteTable(Schemas.ResistanceStat.Serializer, new Schemas.ResistanceStat
        {
            DamageType = (Schemas.DamageType)component.DamageType,
            Value = SerializeSimpleStat(component.Value)
        });
    }

    private static void MapResistanceStat(object table, Component component)
    {
        var t = (Schemas.ResistanceStat)table;
        var resistance = (ResistanceStatComponent)component;
        resistance.DamageType = (Engine.Components.Stats.DamageType)t.DamageType;
        resistance.Value = MapSimpleStat(t.Value);
    }

    private static Schemas.SimpleStat SerializeSimpleStat(NamelessRogue.Engine.Components.Stats.SimpleStat stat)
    {
        if (stat == null) return new Schemas.SimpleStat();
        return new Schemas.SimpleStat
        {
            Value = stat.Value,
            MinValue = stat.MinValue,
            MaxValue = stat.MaxValue
        };
    }

    private static NamelessRogue.Engine.Components.Stats.SimpleStat MapSimpleStat(Schemas.SimpleStat stat)
    {
        return stat == null
            ? new NamelessRogue.Engine.Components.Stats.SimpleStat(0, 0, 0)
            : new NamelessRogue.Engine.Components.Stats.SimpleStat(stat.Value, stat.MinValue, stat.MaxValue);
    }

    private static byte[] SerializeAmmo(Ammo component)
    {
        return WriteTable(Schemas.Ammo.Serializer, new Schemas.Ammo
        {
            Type = (Schemas.AmmoType)component.Type
        });
    }

    private static void MapAmmo(object table, Component component)
    {
        var t = (Schemas.Ammo)table;
        ((Ammo)component).Type = (Engine.Components.ItemComponents.AmmoType)t.Type;
    }

    private static byte[] SerializeConsumable(Consumable component)
    {
        var table = new Schemas.Consumable();
        if (component.BuffIds != null)
            table.BuffIds = component.BuffIds.ToList();
        return WriteTable(Schemas.Consumable.Serializer, table);
    }

    private static void MapConsumable(object table, Component component)
    {
        var t = (Schemas.Consumable)table;
        var consumable = (Consumable)component;
        consumable.BuffIds.Clear();
        foreach (var id in t.BuffIds ?? Enumerable.Empty<string>()) consumable.BuffIds.Add(id);
    }

    private static byte[] SerializeBuff(Buff component)
    {
        return WriteTable(Schemas.Buff.Serializer, new Schemas.Buff
        {
            Health = component.Health,
            Energy = component.Energy,
            Damage = component.Damage,
            Armor = component.Armor,
            Resistance = component.Resistance,
            Duration = component.Duration,
            PermanentModifier = component.PermanentModifier,
            IsAppliedImmediately = component.IsAppliedImmediately,
            IsDamageOverTime = component.IsDamageOverTime
        });
    }

    private static void MapBuff(object table, Component component)
    {
        var t = (Schemas.Buff)table;
        var buff = (Buff)component;
        buff.Health = t.Health;
        buff.Energy = t.Energy;
        buff.Damage = t.Damage;
        buff.Armor = t.Armor;
        buff.Resistance = t.Resistance;
        buff.Duration = t.Duration;
        buff.PermanentModifier = t.PermanentModifier;
        buff.IsAppliedImmediately = t.IsAppliedImmediately;
        buff.IsDamageOverTime = t.IsDamageOverTime;
    }

    private static byte[] SerializeActionPoints(ActionPoints component)
    {
        return WriteTable(Schemas.ActionPoints.Serializer, new Schemas.ActionPoints
        {
            Points = component.Points
        });
    }

    private static void MapActionPoints(object table, Component component)
    {
        var t = (Schemas.ActionPoints)table;
        ((ActionPoints)component).Points = t.Points;
    }

    private static byte[] SerializeAbilityParameters(AbilityParameters component)
    {
        return WriteTable(Schemas.AbilityParameters.Serializer, new Schemas.AbilityParameters
        {
            TargetMode = (Schemas.TargetMode)component.TargetMode,
            ActivationMode = (Schemas.ActivationMode)component.ActivationMode,
            AreaOfEffect = component.AreaOfEffect,
            IsActive = component.IsActive,
            Range = component.Range,
            CooldownTurns = component.CooldownTurns,
            CooldownTurnsRemaining = component.CooldownTurnsRemaining,
            EnergyCost = component.EnergyCost,
            ActionPointsCost = component.ActionPointsCost
        });
    }

    private static void MapAbilityParameters(object table, Component component)
    {
        var t = (Schemas.AbilityParameters)table;
        var p = (AbilityParameters)component;
        p.TargetMode = (Engine.Components.Interaction.TargetMode)t.TargetMode;
        p.ActivationMode = (Engine.Components.Interaction.ActivationMode)t.ActivationMode;
        p.AreaOfEffect = t.AreaOfEffect;
        p.IsActive = t.IsActive;
        p.Range = t.Range;
        p.CooldownTurns = t.CooldownTurns;
        p.CooldownTurnsRemaining = t.CooldownTurnsRemaining;
        p.EnergyCost = t.EnergyCost;
        p.ActionPointsCost = t.ActionPointsCost;
    }

    private static byte[] SerializeSimpleSwitch(SimpleSwitch component)
    {
        return WriteTable(Schemas.SimpleSwitch.Serializer, new Schemas.SimpleSwitch
        {
            SwitchActive = component.isSwitchActive()
        });
    }

    private static void MapSimpleSwitch(object table, Component component)
    {
        var t = (Schemas.SimpleSwitch)table;
        ((SimpleSwitch)component).setSwitchActive(t.SwitchActive);
    }

    private static byte[] SerializeFire(Fire component)
    {
        return WriteTable(Schemas.Fire.Serializer, new Schemas.Fire
        {
            StartTurn = component.StartTurn,
            Duration = component.Duration
        });
    }

    private static void MapFire(object table, Component component)
    {
        var t = (Schemas.Fire)table;
        var fire = (Fire)component;
        fire.StartTurn = t.StartTurn;
        fire.Duration = t.Duration;
    }

    private static byte[] SerializeDoor(Door component)
    {
        return WriteTable(Schemas.Door.Serializer, new Schemas.Door
        {
            DoorId = component.DoorId ?? string.Empty,
            IsTranslucent = component.IsTranslucent
        });
    }

    private static void MapDoor(object table, Component component)
    {
        var t = (Schemas.Door)table;
        var door = (Door)component;
        door.DoorId = t.DoorId;
        door.IsTranslucent = t.IsTranslucent;
    }

    private static byte[] SerializeConsoleCamera(ConsoleCamera component)
    {
        return WriteTable(Schemas.ConsoleCamera.Serializer, new Schemas.ConsoleCamera
        {
            PositionX = component.Position.X,
            PositionY = component.Position.Y
        });
    }

    private static void MapConsoleCamera(object table, Component component)
    {
        var t = (Schemas.ConsoleCamera)table;
        ((ConsoleCamera)component).setPosition(t.PositionX, t.PositionY);
    }

    private static byte[] SerializeUiIcon(UiIconComponent component)
    {
        return WriteTable(Schemas.UiIconComponent.Serializer, new Schemas.UiIconComponent
        {
            IconId = component.IconId ?? string.Empty
        });
    }

    private static byte[] SerializeDescription(Description component)
    {
        return WriteTable(Schemas.Description.Serializer, new Schemas.Description
        {
            Name = component.Name ?? string.Empty,
            Text = component.Text ?? string.Empty
        });
    }

    private static void MapDescription(object table, Component component)
    {
        var t = (Schemas.Description)table;
        var description = (Description)component;
        description.Name = t.Name;
        description.Text = t.Text;
    }

    private static byte ToByte255(float? value)
    {
        if (value is null || float.IsNaN(value.Value)) return 0;
        var scaled = (int)Math.Round(Math.Clamp(value.Value, 0f, 1f) * 255f);
        return (byte)scaled;
    }

}
