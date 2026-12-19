using NamelessRogue.Engine.Infrastructure;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NamelessRogue.Serialization;

/// <summary>
/// Context for serialization/deserialization operations.
/// Provides entity GUID-to-index lookup tables, component type resolution, and object reuse pools.
/// </summary>
public class SerializationContext
{
    private readonly Dictionary<Guid, int> _entityIndexLookup = new();
    private readonly Dictionary<ulong, Type> _hashTypeLookup = new();
    private readonly List<Entity> _deserializedEntities = new();
    private readonly Stack<Entity> _entityReusePool = new();
    private readonly List<Action> _linkFixups = new();

    // Batched-save scratch: while serializing a save, every entity's component
    // payload bytes are appended into this one reusable buffer. The FlatSharp
    // batch serializer copies each slice into the frame payload before the next
    // batch resets the write position, so a full save allocates this single
    // doubling buffer here — not a List<byte> (plus its ToArray copy) per entity.
    internal byte[] PayloadBuffer = new byte[8192];
    internal int PayloadPosition;

    public SerializationContext()
    {
        // Build entity index lookup from current game state
        foreach (var entity in EntityInfrastructureManager.Entities.Where(e => e != null))
        {
            _entityIndexLookup[entity.Id] = entity.Index;
        }
    }

    /// <summary>
    /// Look up entity index by GUID. Returns -1 if not found.
    /// </summary>
    public int GetEntityIndex(Guid entityId)
    {
        if (_entityIndexLookup.TryGetValue(entityId, out var index))
            return index;
        return -1;
    }

    /// <summary>
    /// Look up entity by GUID. Returns null if not found.
    /// </summary>
    public Entity? GetEntity(Guid entityId)
    {
        var index = GetEntityIndex(entityId);
        if (index >= 0 && index < EntityInfrastructureManager.Entities.Count)
            return EntityInfrastructureManager.Entities[index];
        return null;
    }

    /// <summary>
    /// Register a newly deserialized entity for reference resolution.
    /// </summary>
    public void RegisterEntity(Entity entity)
    {
        _entityIndexLookup[entity.Id] = entity.Index;
        _deserializedEntities.Add(entity);
    }

    /// <summary>
    /// Get all deserialized entities in order.
    /// </summary>
    public IReadOnlyList<Entity> GetDeserializedEntities() => _deserializedEntities.AsReadOnly();

    /// <summary>
    /// Registers a callback to run once every entity/component has been deserialized.
    /// Use this for references that need all components (not just entities) to exist first.
    /// </summary>
    public void DeferLinkFixup(Action fixup)
    {
        if (fixup != null)
            _linkFixups.Add(fixup);
    }

    /// <summary>
    /// Runs and clears all deferred link fixups.
    /// </summary>
    public void RunLinkFixups()
    {
        if (_linkFixups.Count == 0)
            return;

        // Copy first so fixups can safely register additional fixups while we iterate.
        var pending = _linkFixups.ToArray();
        _linkFixups.Clear();
        foreach (var fixup in pending)
            fixup();
    }

    /// <summary>
    /// Push an entity onto the reuse pool to avoid GC pressure during repeated serialization.
    /// </summary>
    public void PoolEntity(Entity entity)
    {
        _entityReusePool.Push(entity);
    }

    /// <summary>
    /// Pop a reused entity from the pool, or create a new one if the pool is empty.
    /// </summary>
    public Entity GetPooledEntity()
    {
        if (_entityReusePool.Count > 0)
            return _entityReusePool.Pop();
        return new Entity();
    }

    /// <summary>
    /// Appends serialized component bytes to the shared payload buffer, growing
    /// it by doubling when needed. Growth replaces the buffer without touching
    /// the old instance, so slices handed out for earlier entities in the same
    /// batch remain valid until <see cref="ResetPayload"/>.
    /// </summary>
    internal void AppendPayload(byte[] data)
    {
        int required = PayloadPosition + data.Length;
        if (required > PayloadBuffer.Length)
        {
            var grown = new byte[Math.Max(PayloadBuffer.Length << 1, required)];
            Array.Copy(PayloadBuffer, 0, grown, 0, PayloadPosition);
            PayloadBuffer = grown;
        }
        Array.Copy(data, 0, PayloadBuffer, PayloadPosition, data.Length);
        PayloadPosition = required;
    }

    /// <summary>
    /// Returns the payload slice [start, current position) of the shared buffer
    /// for the entity whose first byte sits at <paramref name="start"/>.
    /// </summary>
    internal Memory<byte> TakePayloadSlice(int start) => PayloadBuffer.AsMemory(start, PayloadPosition - start);

    /// <summary>
    /// Resets the payload write position for the next batch. The buffer itself
    /// is retained for reuse; callers must have finished reading previously
    /// handed-out slices (the frame payload is fully materialized by then).
    /// </summary>
    internal void ResetPayload() => PayloadPosition = 0;

    /// <summary>
    /// Clear context state for reuse.
    /// </summary>
    public void Clear()
    {
        _entityIndexLookup.Clear();
        _deserializedEntities.Clear();
        _linkFixups.Clear();
        PayloadPosition = 0;
        while (_entityReusePool.Count > 0)
            _entityReusePool.Pop();
    }
}
