using FlatSharp;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Generation;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Serialization.Schemas;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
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

        // Progressive parsing keeps the component byte payload as zero-copy views.
        var serializedEntity = SerializedEntity.Serializer.Parse(data, FlatBufferDeserializationOption.Progressive);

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
    internal static SerializedEntity BuildSerializedEntity(Entity entity, SerializationContext context)
    {
        var serializedEntity = new SerializedEntity();

        // Convert Guid to two ulongs (FlatSharp doesn't have Guid type)
        var bytes = entity.Id.ToByteArray();
        serializedEntity.EntityIdLow = BytesToUlong(bytes, 0);
        serializedEntity.EntityIdHigh = BytesToUlong(bytes, 8);

        var componentRefs = new List<ComponentRef>();
        var componentOffsets = new List<uint>();

        // Append this entity's component payload into the context's shared, reusable
        // buffer. Slices stay valid because the batch serializer fully materializes
        // the frame payload before SaveManager resets the write position for the
        // next batch — so a whole save reuses one doubling buffer here.
        int payloadStart = context.PayloadPosition;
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
            componentOffsets.Add((uint)(context.PayloadPosition - payloadStart));
            var componentData = ComponentMapper.SerializeComponent((Component)component, context);
            if (componentData != null && componentData.Length > 0)
                context.AppendPayload(componentData);
        }

        // FlatSharp 7 vector properties are null until assigned; assign whole lists.
        serializedEntity.Components = componentRefs;
        serializedEntity.ComponentBytes = context.TakePayloadSlice(payloadStart);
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

            //using (Process currentProcess = Process.GetCurrentProcess())
            //{

            //    // Call Refresh() if you are reusing an existing Process instance
            //    currentProcess.Refresh();

            //    // Physical RAM currently used by the process (Working Set)
            //    long physicalMemoryBytes = currentProcess.WorkingSet64;

            //    // Private memory allocated exclusively to this process (matches VS Diagnostic Tools)
            //    long privateMemoryBytes = currentProcess.PrivateMemorySize64;

            //    Debug.WriteLine($@"type = {type} memory mb =  {privateMemoryBytes / 1024f}");
            //}

        }
    }

    /// <summary>
    /// Returns a zero-copy slice of the serialized bytes for component <paramref name="index"/>,
    /// which is always index-aligned with Components. Empty slices are valid (marker components).
    /// The slice views the payload buffer, so it must not outlive the parsed entity.
    /// </summary>
    internal static Memory<byte> GetComponentData(SerializedEntity serializedEntity, int index)
    {
        var offsets = serializedEntity.ComponentOffsets;
        if (offsets == null || offsets.Count <= index || !serializedEntity.ComponentBytes.HasValue)
            return Memory<byte>.Empty;

        var buffer = serializedEntity.ComponentBytes.Value;
        var start = offsets[index];
        var end = index + 1 < offsets.Count
            ? offsets[index + 1]
            : (uint)buffer.Length;
        return buffer.Slice((int)start, (int)(end - start));
    }

    /// <summary>
    /// Serializes one bounded batch of entities into a frame payload. Frame
    /// size is controlled by the caller's batching policy so serialization
    /// memory stays flat regardless of total save size.
    /// </summary>
    public static byte[] SerializeEntityBatch(List<SerializedEntity> entities, SerializationContext context)
    {
        var batch = new SerializedEntityBatch();
        // FlatSharp 7 vector properties are null until assigned; assign whole list.
        // The caller's list is adopted as-is (no copy) and must not be mutated
        // until the returned payload has been written.
        batch.Entities = entities;
        return BufferedWriter.Write(SerializedEntityBatch.Serializer, batch);
    }

    /// <summary>
    /// Pass 1 of a chunked load: registers every entity in the frame so
    /// cross-entity references resolve by Guid regardless of frame order.
    /// Components are attached only in pass 2, once all entities exist.
    /// </summary>
    public static void RegisterEntitiesInFrame(Memory<byte> data, SerializationContext context)
    {
        foreach (var serializedEntity in EnumerateFrameEntities(data))
        {
            var entityId = UlongsToGuid(serializedEntity.EntityIdLow, serializedEntity.EntityIdHigh);
            var entity = new Entity(entityId);
            context.RegisterEntity(entity);
        }
    }

    /// <summary>
    /// Pass 2 of a chunked load: attaches each frame's saved components. Every
    /// entity already exists (pass 1), so eager cross-entity resolution works.
    /// </summary>
    public static void AttachComponentsInFrame(Memory<byte> data, SerializationContext context)
    {
        foreach (var serializedEntity in EnumerateFrameEntities(data))
        {
            var entityId = UlongsToGuid(serializedEntity.EntityIdLow, serializedEntity.EntityIdHigh);
            var entity = EntityInfrastructureManager.GetEntity(entityId);
            AttachComponents(serializedEntity, entity, context);

        }
    }

    internal static IEnumerable<SerializedEntity> EnumerateFrameEntities(Memory<byte> data)
    {
        // Progressive parsing keeps the component byte payloads as zero-copy
        // views; callers must attach components before the frame buffer is reused
        // (the save reader recycles one scratch buffer across frames).
        var batch = SerializedEntityBatch.Serializer.Parse(data, FlatBufferDeserializationOption.Progressive);
        return batch.Entities ?? Enumerable.Empty<SerializedEntity>();
    }

    /// <summary>
    /// Schema version written into the payload by this codebase. Bump when the layout of
    /// SerializedEntity changes.
    /// </summary>
    public const int CurrentPayloadSchemaVersion = 1;

    /// <summary>
    /// Reconstructs entities from a parsed payload (create-then-attach, so cross-entity
    /// references can be deferred until every component is in place). Shared by
    /// <see cref="SaveReader"/> and the chunked save loader in SaveManager.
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
        => BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(offset, 8));

    /// <summary>
    /// Converts two ulongs back to a Guid.
    /// </summary>
    internal static Guid UlongsToGuid(ulong low, ulong high)
    {
        Span<byte> bytes = stackalloc byte[16];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.Slice(0, 8), low);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.Slice(8, 8), high);
        return new Guid(bytes.ToArray());
    }
}
