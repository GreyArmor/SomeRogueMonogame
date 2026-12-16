using FlatSharp;
using NamelessRogue.Engine.Components;
using NamelessRogue.Serialization.Schemas;
using System;
using System.Collections.Generic;

namespace NamelessRogue.Serialization;

/// <summary>
/// Read-side helper for save payloads: parses a .nrws byte array into typed
/// entity/component data without reconstructing a GameInstance. Cross-entity
/// references (equipment slots, parent/child links) are resolved once every
/// component is in place, so the returned components carry working links.
/// </summary>
public static class SaveReader
{
    /// <summary>A saved entity and its components, in save order.</summary>
    public sealed record SavedEntity(Guid Id, IReadOnlyList<SavedComponent> Components)
    {
        /// <summary>Returns the first component of type <typeparamref name="T"/>, or null.</summary>
        public T GetComponent<T>() where T : IComponent
        {
            foreach (var saved in Components)
            {
                if (saved.Component is T typed)
                    return typed;
            }
            return default;
        }
    }

    /// <summary>A single component with its runtime type.</summary>
    public sealed record SavedComponent(Type ComponentType, IComponent Component);

    /// <summary>
    /// Parses a save payload into its entities. Returns an empty list for a payload
    /// with no entities; throws on malformed payloads (FlatBuffers parse errors).
    /// </summary>
    public static IReadOnlyList<SavedEntity> ReadEntities(byte[] payload)
    {
        if (payload == null)
            throw new ArgumentNullException(nameof(payload));

        // Progressive parsing keeps the entity payload buffers as zero-copy views;
        // the parsed root must outlive DeserializeEntities, which it does here.
        var serializedGame = SerializedGame.Serializer.Parse(payload, FlatBufferDeserializationOption.Progressive);
        var context = new SerializationContext();
        var entities = ComponentSerializer.DeserializeEntities(serializedGame, context);

        var result = new List<SavedEntity>(entities.Count);
        for (int i = 0; i < entities.Count; i++)
        {
            var entity = entities[i];
            var saved = new List<SavedComponent>(entity.GetAllComponents().Count);
            foreach (var component in entity.GetAllComponents())
            {
                saved.Add(new SavedComponent(component.GetType(), (IComponent)component));
            }
            result.Add(new SavedEntity(entity.Id, saved));
        }

        return result;
    }
}