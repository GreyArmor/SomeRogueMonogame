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

        var serializedEntity = new SerializedEntity();

        // Convert Guid to two ulongs (FlatSharp doesn't have Guid type)
        var bytes = entity.Id.ToByteArray();
        serializedEntity.EntityIdLow = BytesToUlong(bytes, 0);
        serializedEntity.EntityIdHigh = BytesToUlong(bytes, 8);

        var componentRefs = new List<ComponentRef>();
        var componentDataList = new List<string>();
        foreach (var component in entity.GetAllComponents())
        {
            var componentType = ComponentTypeRegistry.GetForType(component.GetType());
            if (componentType == ComponentType.None)
                continue; // Skip non-serializable types

            componentRefs.Add(new ComponentRef
            {
                 TypeHash = ComponentTypeRegistry.GetHash(componentType)
            });

            // Serialize the actual component data and store as base64 string.
            // Always add an entry (empty when unmappable/marker) so ComponentData stays
            // index-aligned with Components for deserialization.
            var componentData = ComponentMapper.SerializeComponent((Component)component, context);
            componentDataList.Add(
                componentData != null && componentData.Length > 0
                    ? Convert.ToBase64String(componentData)
                    : string.Empty);
        }

        // FlatSharp 7 vector properties are null until assigned; assign whole lists.
        serializedEntity.Components = componentRefs;
        serializedEntity.ComponentData = componentDataList;

        // Use FlatSharp 7.9.0 correct API: GetMaxSize + Write(buffer, item) + Parse(buffer)
        var maxSize = SerializedEntity.Serializer.GetMaxSize(serializedEntity);
        var buffer = new byte[maxSize];
        var bytesWritten = SerializedEntity.Serializer.Write(buffer, serializedEntity);
        return buffer.Take(bytesWritten).ToArray();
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

        for (int i = 0; i < serializedEntity.Components.Count; i++)
        {
            var componentRef = serializedEntity.Components[i];
            var componentType = ComponentTypeRegistry.FromHash(componentRef.TypeHash);
            if (!componentType.HasValue)
                continue;

            var type = ComponentTypeRegistry.GetTypeForEnum(componentType.Value);
            if (type == null)
                continue;

            // ComponentData is index-aligned with Components; empty entries are valid
            // (marker components serialize to empty data).
            var componentData = i < serializedEntity.ComponentData.Count &&
                                !string.IsNullOrEmpty(serializedEntity.ComponentData[i])
                ? Convert.FromBase64String(serializedEntity.ComponentData[i])
                : Array.Empty<byte>();

            var deserializedComponent = ComponentMapper.DeserializeComponent(componentData, type, context);
            if (deserializedComponent is IComponent component)
            {
                entity.AddComponent(component);
            }
        }

        return entity;
    }

    /// <summary>
    /// Serializes a full GameInstance into a FlatBuffers byte array.
    /// </summary>
    public static byte[] SerializeGameInstance(object gameInstance, SerializationContext context)
    {
        // For now, serialize all entities in the infrastructure manager
        var serializedGame = new SerializedGame();
        serializedGame.SchemaVersion = 1;
        serializedGame.Seed = 0; // Will be populated from GameInstance
        serializedGame.Turn = 0; // Will be populated from GameInstance

        var entities = EntityInfrastructureManager.Entities.Where(e => e != null).ToList();
        var serializedEntities = new List<SerializedEntity>();
        foreach (var entity in entities)
        {
            var serializedEntity = new SerializedEntity();

            // Convert Guid to two ulongs
            var bytes = entity.Id.ToByteArray();
            serializedEntity.EntityIdLow = BytesToUlong(bytes, 0);
            serializedEntity.EntityIdHigh = BytesToUlong(bytes, 8);

            var componentRefs = new List<ComponentRef>();
            var componentDataList = new List<string>();
            foreach (var component in entity.GetAllComponents())
            {
                var componentType = ComponentTypeRegistry.GetForType(component.GetType());
                if (componentType == ComponentType.None)
                    continue;

                componentRefs.Add(new ComponentRef
                {
                    TypeHash = ComponentTypeRegistry.GetHash(componentType)
                });

                // Serialize the actual component data and store as base64 string.
                // Always add an entry (empty when unmappable/marker) so ComponentData stays
                // index-aligned with Components for deserialization.
                var componentData = ComponentMapper.SerializeComponent((Component)component, context);
                componentDataList.Add(
                    componentData != null && componentData.Length > 0
                        ? Convert.ToBase64String(componentData)
                        : string.Empty);
            }

            // FlatSharp 7 vector properties are null until assigned; assign whole lists.
            serializedEntity.Components = componentRefs;
            serializedEntity.ComponentData = componentDataList;
            serializedEntities.Add(serializedEntity);
        }

        // FlatSharp 7 vector properties are null until assigned; assign whole list.
        serializedGame.Entities = serializedEntities;

        // Use FlatSharp 7.9.0 correct API: GetMaxSize + Write(buffer, item)
        var maxSize = SerializedGame.Serializer.GetMaxSize(serializedGame);
        var buffer = new byte[maxSize];
        var bytesWritten = SerializedGame.Serializer.Write(buffer, serializedGame);
        return buffer.Take(bytesWritten).ToArray();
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

        // First pass: create entities and register them
        var entityMap = new Dictionary<ulong, Entity>();
        foreach (var serializedEntity in serializedGame.Entities)
        {
            var entityId = UlongsToGuid(serializedEntity.EntityIdLow, serializedEntity.EntityIdHigh);
            var entity = new Entity(entityId);
            entityMap[serializedEntity.EntityIdLow] = entity;
            context.RegisterEntity(entity);
        }

        // Second pass: deserialize components from ComponentData
        foreach (var serializedEntity in serializedGame.Entities)
        {
            var entityId = UlongsToGuid(serializedEntity.EntityIdLow, serializedEntity.EntityIdHigh);
            if (!entityMap.TryGetValue(serializedEntity.EntityIdLow, out var entity))
            {
                entity = new Entity(entityId);
                context.RegisterEntity(entity);
            }

            for (int i = 0; i < serializedEntity.ComponentData.Count; i++)
            {
                var componentDataString = serializedEntity.ComponentData[i];

                // Empty entries are valid: marker components serialize to empty data and
                // must still be restored as fresh instances.
                var componentData = string.IsNullOrEmpty(componentDataString)
                    ? Array.Empty<byte>()
                    : Convert.FromBase64String(componentDataString);

                // Look up component type from the corresponding EntityRef
                if (i < serializedEntity.Components.Count)
                {
                    var componentRef = serializedEntity.Components[i];
                    var componentType = ComponentTypeRegistry.FromHash(componentRef.TypeHash);
                    if (componentType.HasValue)
                    {
                        var type = ComponentTypeRegistry.GetTypeForEnum(componentType.Value);
                        if (type != null)
                        {
                            var deserializedComponent = ComponentMapper.DeserializeComponent(componentData, type, context);
                            if (deserializedComponent is IComponent component)
                            {
                                entity.AddComponent(component);
                            }
                        }
                    }
                }
            }
        }

        // Restore game-level state from SerializedGame
        var gameInstance = new GameInstance(serializedGame.Seed)
        {
            Turn = serializedGame.Turn
        };

        return gameInstance;
    }

    /// <summary>
    /// Converts 8 bytes starting at offset to a ulong.
    /// </summary>
    private static ulong BytesToUlong(byte[] bytes, int offset)
    {
        var bytes8 = new byte[8];
        Array.Copy(bytes, offset, bytes8, 0, 8);
        return BitConverter.ToUInt64(bytes8, 0);
    }

    /// <summary>
    /// Converts two ulongs back to a Guid.
    /// </summary>
    private static Guid UlongsToGuid(ulong low, ulong high)
    {
        var bytes = new byte[16];
        var lowBytes = BitConverter.GetBytes(low);
        var highBytes = BitConverter.GetBytes(high);
        Array.Copy(lowBytes, 0, bytes, 0, 8);
        Array.Copy(highBytes, 0, bytes, 8, 8);
        return new Guid(bytes);
    }
}
