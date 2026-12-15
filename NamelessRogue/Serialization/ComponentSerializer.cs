using FlatSharp;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Generation;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Serialization.Schemas;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NamelessRogue.Serialization;

/// <summary>
/// Core serialization engine — converts Entity and GameInstance objects to/from FlatBuffers byte arrays.
/// Uses FlatSharp 7.9.0 generated serializers for all serialization.
/// </summary>
public static class ComponentSerializer
{
    /// <summary>
    /// Serializes a single Entity and all its components into a FlatBuffers byte array.
    /// </summary>
    public static byte[] SerializeEntity(Entity entity, SerializationContext context)
    {
        if (entity == null)
            throw new ArgumentNullException(nameof(entity));
        if (context == null)
            throw new ArgumentNullException(nameof(context));

        return BufferedWriter.Write(SerializedEntity.Serializer, BuildSerializedEntity(entity, context));
    }

    /// <summary>
    /// Deserializes a single Entity from a FlatBuffers byte array.
    /// Reconstructs the Entity and attaches deserialized components.
    /// </summary>
    public static Entity DeserializeEntity(byte[] data, SerializationContext context)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));
        if (context == null)
            throw new ArgumentNullException(nameof(context));

        // Use FlatSharp 7.9.0 correct API: Parse(byte[])
        var serializedEntity = SerializedEntity.Serializer.Parse(data);

        // Convert two ulongs back to Guid
        var entityId = UlongsToGuid(serializedEntity.EntityIdLow, serializedEntity.EntityIdHigh);
        var entity = EntityInfrastructureManager.GetEntity(entityId);

        if (entity == null)
        {
            entity = new Entity(entityId);
            context.RegisterEntity(entity);
        }

        AttachComponents(serializedEntity, entity, context);

        // Resolve cross-entity references that need every component in place first
        // (e.g. equipped item components are restored after their owning entity).
        context.RunLinkFixups();

        return entity;
    }

    /// <summary>
    /// Builds the serialized form of an entity: component type hashes stay index-aligned
    /// with the byte ranges they describe.
    /// </summary>
    private static SerializedEntity BuildSerializedEntity(Entity entity, SerializationContext context)
    {
        var serializedEntity = new SerializedEntity();

        // Convert Guid to two ulongs (FlatSharp doesn't have Guid type)
        var bytes = entity.Id.ToByteArray();
        serializedEntity.EntityIdLow = BytesToUlong(bytes, 0);
        serializedEntity.EntityIdHigh = BytesToUlong(bytes, 8);

        var componentRefs = new List<ComponentRef>();
        var componentBytes = new List<byte>();
        var componentOffsets = new List<uint>();
        foreach (var component in entity.GetAllComponents())
        {
            var componentType = ComponentTypeRegistry.GetForType(component.GetType());
            if (componentType == ComponentType.None)
                continue; // Skip non-serializable types

            componentRefs.Add(new ComponentRef
            {
                TypeHash = ComponentTypeRegistry.GetHash(componentType)
            });

            // Serialize the actual component data and append it to the shared buffer.
            // Marker/unmappable components contribute zero bytes, so their slice is
            // empty — still index-aligned for deserialization.
            componentOffsets.Add((uint)componentBytes.Count);
            var componentData = ComponentMapper.SerializeComponent((Component)component, context);
            if (componentData != null && componentData.Length > 0)
                componentBytes.AddRange(componentData);
        }

        // FlatSharp 7 vector properties are null until assigned; assign whole lists.
        serializedEntity.Components = componentRefs;
        serializedEntity.ComponentBytes = componentBytes.ToArray();
        serializedEntity.ComponentOffsets = componentOffsets;

        return serializedEntity;
    }

    /// <summary>
    /// Attaches the saved components to a freshly reconstructed entity.
    /// </summary>
    private static void AttachComponents(SerializedEntity serializedEntity, Entity entity, SerializationContext context)
    {
        for (int i = 0; i < serializedEntity.Components.Count; i++)
        {
            var componentRef = serializedEntity.Components[i];
            var componentType = ComponentTypeRegistry.FromHash(componentRef.TypeHash);
            if (!componentType.HasValue)
                continue;

            var type = ComponentTypeRegistry.GetTypeForEnum(componentType.Value);
            if (type == null)
                continue;

            var componentData = GetComponentData(serializedEntity, i);
            var deserializedComponent = ComponentMapper.DeserializeComponent(componentData, type, context);
            if (deserializedComponent is IComponent component)
            {
                entity.AddComponent(component);
            }
        }
    }

    /// <summary>
    /// Returns the serialized bytes for component <paramref name="index"/>, which is always
    /// index-aligned with Components. Empty slices are valid (marker components).
    /// </summary>
    private static byte[] GetComponentData(SerializedEntity serializedEntity, int index)
    {
        var offsets = serializedEntity.ComponentOffsets;
        if (offsets == null || offsets.Count <= index || !serializedEntity.ComponentBytes.HasValue)
            return Array.Empty<byte>();

        var buffer = serializedEntity.ComponentBytes.Value;
        var start = offsets[index];
        var end = index + 1 < offsets.Count
            ? offsets[index + 1]
            : (uint)buffer.Length;
        return buffer.Slice((int)start, (int)(end - start)).ToArray();
    }

    /// <summary>
    /// Serializes a full GameInstance into a FlatBuffers byte array.
    /// </summary>
    public static byte[] SerializeGameInstance(object gameInstance, SerializationContext context)
    {
        // For now, serialize all entities in the infrastructure manager
        var serializedGame = new SerializedGame();
        serializedGame.SchemaVersion = CurrentPayloadSchemaVersion;
        serializedGame.Seed = 0; // Will be populated from GameInstance
        serializedGame.Turn = 0; // Will be populated from GameInstance

        var entities = EntityInfrastructureManager.Entities.Where(e => e != null).ToList();
        var serializedEntities = new List<SerializedEntity>();
        foreach (var entity in entities)
        {
            serializedEntities.Add(BuildSerializedEntity(entity, context));
        }

        // FlatSharp 7 vector properties are null until assigned; assign whole list.
        serializedGame.Entities = serializedEntities;

        return BufferedWriter.Write(SerializedGame.Serializer, serializedGame);
    }

    /// <summary>
    /// Deserializes a full GameInstance from a FlatBuffers byte array.
    /// </summary>
    public static object DeserializeGameInstance(byte[] data, SerializationContext context = null)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));

        // Use FlatSharp 7.9.0 correct API: Parse(byte[])
        var serializedGame = SerializedGame.Serializer.Parse(data);

        context ??= new SerializationContext();

        DeserializeEntities(serializedGame, context);

        // Restore game-level state from SerializedGame
        var gameInstance = new GameInstance(serializedGame.Seed)
        {
            Turn = serializedGame.Turn
        };

        // All entities and components now exist; resolve deferred cross-entity links.
        context.RunLinkFixups();

        return gameInstance;
    }

    /// <summary>
    /// Schema version written into the payload by this codebase. Bump when the layout of
    /// SerializedEntity changes.
    /// </summary>
    public const int CurrentPayloadSchemaVersion = 1;

    /// <summary>
    /// Reconstructs entities from a parsed payload (create-then-attach, so cross-entity
    /// references can be deferred until every component is in place). Shared by
    /// <see cref="DeserializeGameInstance"/> and <see cref="SaveReader"/>.
    /// </summary>
    internal static IReadOnlyList<Entity> DeserializeEntities(SerializedGame serializedGame, SerializationContext context)
    {
        var entities = new List<Entity>(serializedGame.Entities.Count);
        var entityMap = new Dictionary<Guid, Entity>();

        // First pass: create entities and register them
        foreach (var serializedEntity in serializedGame.Entities)
        {
            var entityId = UlongsToGuid(serializedEntity.EntityIdLow, serializedEntity.EntityIdHigh);
            var entity = new Entity(entityId);
            entityMap[entityId] = entity;
            entities.Add(entity);
            context.RegisterEntity(entity);
        }

        // Second pass: deserialize components
        foreach (var serializedEntity in serializedGame.Entities)
        {
            var entityId = UlongsToGuid(serializedEntity.EntityIdLow, serializedEntity.EntityIdHigh);
            if (!entityMap.TryGetValue(entityId, out var entity))
            {
                entity = new Entity(entityId);
                entityMap[entityId] = entity;
                entities.Add(entity);
                context.RegisterEntity(entity);
            }

            AttachComponents(serializedEntity, entity, context);
        }

        return entities;
    }

    /// <summary>
    /// Converts 8 bytes starting at offset to a ulong.
    /// </summary>
    internal static ulong BytesToUlong(byte[] bytes, int offset)
    {
        var bytes8 = new byte[8];
        Array.Copy(bytes, offset, bytes8, 0, 8);
        return BitConverter.ToUInt64(bytes8, 0);
    }

    /// <summary>
    /// Converts two ulongs back to a Guid.
    /// </summary>
    internal static Guid UlongsToGuid(ulong low, ulong high)
    {
        var bytes = new byte[16];
        var lowBytes = BitConverter.GetBytes(low);
        var highBytes = BitConverter.GetBytes(high);
        Array.Copy(lowBytes, 0, bytes, 0, 8);
        Array.Copy(highBytes, 0, bytes, 8, 8);
        return new Guid(bytes);
    }
}
