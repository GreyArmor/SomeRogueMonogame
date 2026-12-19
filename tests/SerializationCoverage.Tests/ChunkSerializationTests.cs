using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Components.ChunksAndTiles;
using NamelessRogue.Engine.Generation.World;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Serialization;
using Xunit;
using TerrainTypes = NamelessRogue.Engine.Infrastructure.TerrainTypes;
using Biomes = NamelessRogue.Engine.Generation.World.Biomes;
using Entity = NamelessRogue.Engine.Infrastructure.Entity;

namespace SerializationCoverage.Tests;

/// <summary>
/// Regression tests for chunk tile persistence. Wall/tile variant rendering depends on the
/// per-tile <see cref="Tile.TilesetPosition"/> bitmask string; it was dropped on load because
/// <see cref="ComplexPartsSerializer.MaterializeTiles"/> ignored <see cref="ChunkTable.TilesetPositions"/>,
/// so every wall, door and window rendered as a blank "Nothingness" tile after loading a save.
/// </summary>
public class ChunkSerializationTests
{
    private const int ChunkSize = 16;

    [Fact]
    public void Chunk_RoundTrip_PreservesTileSetPositions()
    {
        var chunk = new Chunk(new Point(320, 160), new Point(20, 10), null);
        var tiles = new Tile[ChunkSize][][];
        for (var x = 0; x < ChunkSize; x++)
        {
            tiles[x] = new Tile[ChunkSize][];
        }
        chunk.ChunkTiles = tiles;
        chunk.ChunkTiles[1][2] = new[] { new Tile(TerrainTypes.Dirt, Biomes.None) { TilesetPosition = "010010010" } };
        chunk.ChunkTiles[3][4] = new[] { new Tile(TerrainTypes.AsphaultPoor, Biomes.None) };

        var context = new SerializationContext();
        var bytes = ComplexPartsSerializer.SerializeChunk(chunk, context);
        var restored = ComplexPartsSerializer.DeserializeChunk(bytes, typeof(Chunk), context);

        Assert.NotNull(restored);
        var wallTile = restored.ChunkTiles[1][2][0];
        Assert.Equal("010010010", wallTile.TilesetPosition);
        Assert.Equal(TerrainTypes.Dirt, wallTile.Terrain);

        // Tiles without a tileset position stay empty.
        Assert.Equal("", restored.ChunkTiles[3][4][0].TilesetPosition);
    }

    [Fact]
    public void WorldTemplate_RoundTrip_ReattachesTileEntitiesAndPositions()
    {
        var entity = new Entity();
        var chunkData = new ChunkData();
        var chunk = new Chunk(new Point(0, 0), new Point(0, 0), chunkData);
        var tiles = new Tile[ChunkSize][][];
        for (var x = 0; x < ChunkSize; x++)
        {
            tiles[x] = new Tile[ChunkSize][];
        }
        tiles[5][6] = new[] { new Tile(TerrainTypes.Dirt, Biomes.None) { TilesetPosition = "111000111" } };
        tiles[5][6][0].AddEntity(entity);
        chunk.ChunkTiles = tiles;
        chunkData.Chunks = new Dictionary<Point, Chunk> { [new Point(0, 0)] = chunk };

        var worldTemplate = new WorldTemplate(123)
        {
            Name = "test-world",
            WorldMap = new WorldMap(1) { Chunks = chunkData }
        };

        var context = new SerializationContext();
        var bytes = ComponentMapper.SerializeComponent(worldTemplate, context);
        var restored = (WorldTemplate)ComponentMapper.DeserializeComponent(bytes, typeof(WorldTemplate), context);

        Assert.NotNull(restored?.WorldMap?.Chunks);
        Assert.True(restored.WorldMap.Chunks.Chunks.TryGetValue(new Point(0, 0), out var restoredChunk));
        var restoredTile = restoredChunk.ChunkTiles[5][6][0];
        Assert.Equal("111000111", restoredTile.TilesetPosition);

        var restoredEntities = restoredTile.GetEntities();
        Assert.Single(restoredEntities);
        Assert.Equal(entity.Id, restoredEntities[0].Id);
    }
}