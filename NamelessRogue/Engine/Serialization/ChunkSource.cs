using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components.ChunksAndTiles;
using NamelessRogue.Engine.Infrastructure;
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
        var chunkTiles = new Tile[chunkTable.ChunkSize][][];
        for (int x = 0; x < chunkTable.ChunkSize; x++)
        {
            chunkTiles[x] = new Tile[chunkTable.ChunkSize][];
            for (int y = 0; y < chunkTable.ChunkSize; y++)
            {
                chunkTiles[x][y] = new Tile[chunkTable.ChunkHeight];
            }
        }

        int tileIndex = 0;
        int guidIndex = 0;
        int tileCount = chunkTable.TileData?.Count ?? 0;
        for (int x = 0; x < chunkTable.ChunkSize; x++)
        {
            for (int y = 0; y < chunkTable.ChunkSize; y++)
            {
                for (int z = 0; z < chunkTable.ChunkHeight; z++)
                {
                    if (tileIndex >= tileCount)
                    {
                        chunkTiles[x][y][z] = new Tile(Engine.Infrastructure.TerrainTypes.Nothingness, Engine.Generation.World.Biomes.None);
                        continue;
                    }

                    uint encoded = chunkTable.TileData[tileIndex];
                    var tile = new Tile((Engine.Infrastructure.TerrainTypes)(encoded >> 8), (Engine.Generation.World.Biomes)(encoded & 0xFF));
                    if (chunkTable.TilesetPositions != null && tileIndex < chunkTable.TilesetPositions.Count)
                    {
                        tile.TilesetPosition = chunkTable.TilesetPositions[tileIndex] ?? string.Empty;
                    }
                    chunkTiles[x][y][z] = tile;

                    if (chunkTable.TileEntityCounts != null && tileIndex < chunkTable.TileEntityCounts.Count)
                    {
                        int entityCount = chunkTable.TileEntityCounts[tileIndex];
                        for (int e = 0; e < entityCount; e++)
                        {
                            if (guidIndex >= (chunkTable.TileEntityGuidLow?.Count ?? 0) || guidIndex >= (chunkTable.TileEntityGuidHigh?.Count ?? 0)) break;
                            var entityGuid = UlongsToGuid(chunkTable.TileEntityGuidLow[guidIndex], chunkTable.TileEntityGuidHigh[guidIndex]);
                            guidIndex++;
                            var entity = EntityInfrastructureManager.GetEntity(entityGuid);
                            if (entity != null)
                            {
                                tile.AddEntity(entity);
                            }
                        }
                    }
                    tileIndex++;
                }
            }
        }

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

    private static Guid UlongsToGuid(ulong low, ulong high)
    {
        var bytes = new byte[16];
        Array.Copy(BitConverter.GetBytes(low), 0, bytes, 0, 8);
        Array.Copy(BitConverter.GetBytes(high), 0, bytes, 8, 8);
        return new Guid(bytes);
    }
}