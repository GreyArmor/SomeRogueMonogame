using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components.ChunksAndTiles;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Serialization;
using NamelessRogue.Serialization.Schemas;
using System;
using System.Collections.Generic;
using System.Reflection;
using BoundingBox = Microsoft.Xna.Framework.BoundingBox;
using Point = Microsoft.Xna.Framework.Point;
using Vector3 = Microsoft.Xna.Framework.Vector3;

namespace NamelessRogue.Engine.Serialization;

/// <summary>
/// Seam used when loading a world template: materializes the chunks that belong
/// to the world. The only implementation today (<see cref="EmbeddedChunkSource"/>)
/// parses the chunk tables embedded in the save payload eagerly - every chunk up
/// front, preserving the previous load behavior. A lazy provider that loads chunks
/// on demand from sidecar storage can be swapped in later without touching callers.
/// </summary>
public interface IChunkSource
{
    /// <summary>Materializes every chunk known to this source.</summary>
    IReadOnlyDictionary<Point, Chunk> LoadAllChunks();

    /// <summary>Materializes the chunk at the given world-map location, or null when absent.</summary>
    Chunk LoadChunk(Point mapLocation);
}

/// <summary>
/// Parses chunk tables embedded in the save payload. All chunks are materialized
/// eagerly in the constructor; lookups are served from the built index.
/// </summary>
internal sealed class EmbeddedChunkSource : IChunkSource
{
    private readonly Dictionary<Point, Chunk> chunks;

    public EmbeddedChunkSource(IEnumerable<ChunkTable> chunkTables)
    {
        chunks = new Dictionary<Point, Chunk>();
        if (chunkTables == null) return;

        foreach (var chunkTable in chunkTables)
        {
            chunks[new Point(chunkTable.ChunkMapX, chunkTable.ChunkMapY)] = Materialize(chunkTable);
        }
    }

    public IReadOnlyDictionary<Point, Chunk> LoadAllChunks() => chunks;

    public Chunk LoadChunk(Point mapLocation) =>
        chunks.TryGetValue(mapLocation, out var chunk) ? chunk : null;

    private static Chunk Materialize(ChunkTable chunkTable)
    {
        var chunk = new Chunk();
        var chunkTiles = ComplexPartsSerializer.MaterializeTiles(chunkTable);
        ComplexPartsSerializer.AttachTileEntities(chunkTable, chunkTiles);

        chunk.ChunkTiles = chunkTiles;
        chunk.WorldPositionBottomLeftCorner = new Point(chunkTable.WorldPositionBottomLeftX, chunkTable.WorldPositionBottomLeftY);
        chunk.Bounds = new BoundingBox(
            new Vector3(chunkTable.BoundingBoxMinX, chunkTable.BoundingBoxMinY, chunkTable.BoundingBoxMinZ),
            new Vector3(chunkTable.BoundingBoxMaxX, chunkTable.BoundingBoxMaxY, chunkTable.BoundingBoxMaxZ));
        chunk.ChunkWorldMapLocationPoint = new Point(chunkTable.ChunkMapX, chunkTable.ChunkMapY);
        chunk.JustCreated = chunkTable.JustCreated;
        chunk.Loaded = true;
        chunk.IsActive = false;
        chunk.IsAnyEntities = chunkTable.IsAnyEntities;

        var nonGroundProp = typeof(Chunk).GetProperty("NonGroundPassable", BindingFlags.Public | BindingFlags.Instance);
        nonGroundProp?.GetSetMethod(true)?.Invoke(chunk, new object[] { chunkTable.NonGroundPassable });

        return chunk;
    }
}