using FlatSharp;
using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Components._3D;
using NamelessRogue.Engine.Components.AI.Pathfinder;
using NamelessRogue.Engine.Components.ChunksAndTiles;
using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Generation;
using NamelessRogue.Engine.Generation.World.BoardPieces;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Utility;
using NamelessRogue.Serialization.Schemas;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BoundingBox = Microsoft.Xna.Framework.BoundingBox;
using Point = Microsoft.Xna.Framework.Point;
using Vector3 = Microsoft.Xna.Framework.Vector3;

namespace NamelessRogue.Serialization;

/// <summary>
/// Phase 4 serialization helpers for complex runtime components.
/// Handles Chunk, Tile, ChunkData, ProjectileComponent, AnimatedSpriteObject,
/// Camera3D, Geometry3D, Chunk3dGeometryHolder, Flow components, AStarPath, and GameInstance.
/// </summary>
public static class ComplexPartsSerializer
{
	// ========================================================================
	// Tile Serialization
	// ========================================================================

	public static byte[] SerializeTile(NamelessRogue.Engine.Components.ChunksAndTiles.Tile component, SerializationContext context)
	{
		var table = new TileTable
		{
			Terrain = (Schemas.TerrainTypes)component.Terrain,
			Biome = (Biomes)component.Biome,
			IsVisible = component.IsVisible,
			IsRemembered = component.IsRemembered,
			TilesetPosition = component.TilesetPosition
		};

		var maxSize = TileTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = TileTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	public static Tile DeserializeTile(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = TileTable.Serializer.Parse(data);
		var tile = new Tile((Engine.Infrastructure.TerrainTypes)table.Terrain, (Engine.Generation.World.Biomes)table.Biome)
		{
			IsVisible = table.IsVisible,
			IsRemembered = table.IsRemembered,
			TilesetPosition = table.TilesetPosition
		};
		return tile;
	}

	// ========================================================================
	// Chunk Serialization (excludes Graphics/Bitmap runtime state)
	// ========================================================================

	public static byte[] SerializeChunk(NamelessRogue.Engine.Components.ChunksAndTiles.Chunk component, SerializationContext context)
	{
		var table = new ChunkTable
		{
			ChunkSize = component.ChunkTiles?.Length ?? 16,
			ChunkHeight = component.ChunkTiles?.Length > 0 && component.ChunkTiles[0]?.Length > 0 ? component.ChunkTiles[0][0]?.Length ?? 32 : 32,
			WorldPositionBottomLeftX = component.WorldPositionBottomLeftCorner.X,
			WorldPositionBottomLeftY = component.WorldPositionBottomLeftCorner.Y,
			BoundingBoxMinX = component?.Bounds.Min.X ?? 0,
			BoundingBoxMinY = component?.Bounds.Min.Y ?? 0,
			BoundingBoxMinZ = component?.Bounds.Min.Z ?? 0,
			BoundingBoxMaxX = component?.Bounds.Max.X ?? 0,
			BoundingBoxMaxY = component?.Bounds.Max.Y ?? 0,
			BoundingBoxMaxZ = component?.Bounds.Max.Z ?? 0,
			NonGroundPassable = component.NonGroundPassable,
			IsAnyEntities = component.IsAnyEntities,
			JustCreated = component.JustCreated
		};

		// Serialize tile data as flat array (flatten 3D array to 1D)
		if (component.ChunkTiles != null)
		{
			int sizeX = component.ChunkTiles.Length;
			int sizeY = component.ChunkTiles[0]?.Length ?? 0;
			int sizeZ = component.ChunkTiles[0]?.Length > 0 ? component.ChunkTiles[0][0]?.Length ?? 0 : 0;

			var tileData = new List<uint>();
			for (int x = 0; x < sizeX; x++)
			{
				for (int y = 0; y < sizeY; y++)
				{
					for (int z = 0; z < sizeZ; z++)
					{
						var tile = component.ChunkTiles[x][y][z];
						// Encode terrain (byte) and biome (byte) into a single uint
						uint encoded = ((uint)tile.Terrain << 8) | (uint)tile.Biome;
						tileData.Add(encoded);
					}
				}
			}
			table.TileData = tileData;
		}

		var maxSize = ChunkTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = ChunkTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	public static Chunk DeserializeChunk(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = ChunkTable.Serializer.Parse(data);

		// Recreate the 3D tile array
		int sizeX = table.ChunkSize;
		int sizeY = table.ChunkSize; // Square
		int sizeZ = table.ChunkHeight;

		var chunkTiles = new Tile[sizeX][][];
		for (int x = 0; x < sizeX; x++)
		{
			chunkTiles[x] = new Tile[sizeY][];
			for (int y = 0; y < sizeY; y++)
			{
				chunkTiles[x][y] = new Tile[sizeZ];
			}
		}

		// Decode flat array back to 3D
		int tileIndex = 0;
		for (int x = 0; x < sizeX; x++)
		{
			for (int y = 0; y < sizeY; y++)
			{
				for (int z = 0; z < sizeZ; z++)
				{
					if (tileIndex < table.TileData.Count)
					{
						uint encoded = table.TileData[tileIndex];
						var terrain = (Engine.Infrastructure.TerrainTypes)(encoded >> 8);
						var biome = (Engine.Generation.World.Biomes)(encoded & 0xFF);
						chunkTiles[x][y][z] = new Tile(terrain, biome);
						tileIndex++;
					}
					else
					{
						chunkTiles[x][y][z] = new Tile(Engine.Infrastructure.TerrainTypes.Nothingness, Engine.Generation.World.Biomes.None);
					}
				}
			}
		}

		var chunk = (Chunk)Activator.CreateInstance(componentType);
		var tilesProp = componentType.GetProperty("ChunkTiles", BindingFlags.Public | BindingFlags.Instance);
		tilesProp?.SetValue(chunk, chunkTiles);

		var worldPosProp = componentType.GetProperty("WorldPositionBottomLeftCorner", BindingFlags.Public | BindingFlags.Instance);
		worldPosProp?.SetValue(chunk, new Point(table.WorldPositionBottomLeftX, table.WorldPositionBottomLeftY));

		var boundsProp = componentType.GetProperty("Bounds", BindingFlags.Public | BindingFlags.Instance);
		boundsProp?.SetValue(chunk, new BoundingBox(
			new Vector3(table.BoundingBoxMinX, table.BoundingBoxMinY, table.BoundingBoxMinZ),
			new Vector3(table.BoundingBoxMaxX, table.BoundingBoxMaxY, table.BoundingBoxMaxZ)));

		var nonGroundProp = componentType.GetProperty("NonGroundPassable", BindingFlags.Public | BindingFlags.Instance);
		nonGroundProp?.SetValue(chunk, table.NonGroundPassable);

		var anyEntitiesProp = componentType.GetProperty("IsAnyEntities", BindingFlags.Public | BindingFlags.Instance);
		anyEntitiesProp?.SetValue(chunk, table.IsAnyEntities);

		var justCreatedProp = componentType.GetProperty("JustCreated", BindingFlags.Public | BindingFlags.Instance);
		justCreatedProp?.SetValue(chunk, table.JustCreated);

		var loadedProp = componentType.GetProperty("Loaded", BindingFlags.Public | BindingFlags.Instance);
		loadedProp?.SetValue(chunk, true);

		var activeProp = componentType.GetProperty("IsActive", BindingFlags.Public | BindingFlags.Instance);
		activeProp?.SetValue(chunk, true);

		return chunk;
	}

	// ========================================================================
	// ChunkData Deserialization (excludes runtime Chunk dictionaries, InternalRandom, TerrainGenerator)
	// ========================================================================

	public static ChunkData DeserializeChunkData(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = ChunkDataTable.Serializer.Parse(data);
		var chunkData = (ChunkData)Activator.CreateInstance(componentType);

		var resolutionProp = componentType.GetProperty("WorldMapResolution", BindingFlags.Public | BindingFlags.Instance);
		resolutionProp?.SetValue(chunkData, table.WorldMapResolution);

		// Reconstruct chunk coordinate pairs
		var chunksDict = new Dictionary<Point, Chunk>();
		for (int i = 0; i < table.ChunkCoordinates.Count; i += 2)
		{
			var key = new Point(table.ChunkCoordinates[i], table.ChunkCoordinates[i + 1]);
			// Chunks will be populated during game load from entity references
			chunksDict[key] = null;
		}
		var chunksProp = componentType.GetProperty("Chunks", BindingFlags.Public | BindingFlags.Instance);
		chunksProp?.SetValue(chunkData, chunksDict);

		return chunkData;
	}

	// ========================================================================
	// ChunkData Serialization
	// ========================================================================

	public static byte[] SerializeChunkData(NamelessRogue.Engine.Components.ChunksAndTiles.ChunkData component, SerializationContext context)
	{
		var table = new ChunkDataTable
		{
			IdLow = GuidToUlongLow(component.GetId()),
			IdHigh = GuidToUlongHigh(component.GetId()),
			WorldMapResolution = component.ChunkResolution
		};

		if (component.Chunks != null)
		{
			var chunkCoordinates = new List<int>();
			foreach (var key in component.Chunks.Keys)
			{
				chunkCoordinates.Add(key.X);
				chunkCoordinates.Add(key.Y);
			}
			table.ChunkCoordinates = chunkCoordinates;
		}

		var maxSize = ChunkDataTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = ChunkDataTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	// ========================================================================
	// Chunk3dGeometryHolder Deserialization
	// ========================================================================

	public static Component DeserializeChunk3dGeometryHolder(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = Chunk3dGeometryHolderTable.Serializer.Parse(data);
		var holder = (Chunk3dGeometryHolder)Activator.CreateInstance(componentType);

		var geometries = new Dictionary<Point, Tuple<Geometry3D, TerrainGeometry3D>>();
		for (int i = 0; i < table.ChunkGeometriesKeysX.Count; i++)
		{
			var key = new Point(table.ChunkGeometriesKeysX[i], table.ChunkGeometriesKeysY[i]);
			var terrainGeoName = i < table.TerrainGeometryIds.Count ? table.TerrainGeometryIds[i] : string.Empty;
			geometries[key] = new Tuple<Geometry3D, TerrainGeometry3D>(null, null);
		}
		holder.ChunkGeometries = geometries;
		return holder;
	}

	// ========================================================================
	// FlowPathTuple Deserialization (excludes FlowFieldPathModel runtime state)
	// ========================================================================

	public static FlowPathTuple DeserializeFlowPathTuple(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = FlowPathTupleTable.Serializer.Parse(data);
		var tuple = (FlowPathTuple)Activator.CreateInstance(componentType);

		var calculatedProp = componentType.GetProperty("IsCalculated", BindingFlags.Public | BindingFlags.Instance);
		calculatedProp?.SetValue(tuple, table.IsCalculated);

		// Final points are stored; actual path models are regenerated on load
		return tuple;
	}

	// ========================================================================
	// FlowNode Deserialization
	// ========================================================================

	public static byte[] SerializeFlowNodeList(List<FlowNode> nodes, SerializationContext context)
	{
		var result = new List<byte[]>();
		if (nodes == null) return Array.Empty<byte>();

		foreach (var node in nodes)
		{
			var table = new FlowNodeTable
			{
				CoordinateX = node.Coordinate.X,
				CoordinateY = node.Coordinate.Y,
				Occupied = node.Occupied,
				IntegrationValue = node.IntegrationValue,
				Cost = node.Cost
			};

			if (node.Next != null)
			{
				table.NextCoordinateX = node.Next.Coordinate.X;
				table.NextCoordinateY = node.Next.Coordinate.Y;
			}

			var maxSize = FlowNodeTable.Serializer.GetMaxSize(table);
			var buffer = new byte[maxSize];
			var bytesWritten = FlowNodeTable.Serializer.Write(buffer, table);
			result.Add(buffer.Take(bytesWritten).ToArray());
		}

		return result.Count > 0 ? result[0] : Array.Empty<byte>();
	}

	// ========================================================================
	// ProjectileComponent Serialization
	// ========================================================================

	public static byte[] SerializeProjectileComponent(ProjectileComponent component, SerializationContext context)
	{
		var table = new ProjectileComponentTable
		{
			FromX = component.From.X,
			FromY = component.From.Y,
			FromZ = component.From.Z,
			ToX = component.To.X,
			ToY = component.To.Y,
			ToZ = component.To.Z,
			Speed = component.Speed,
			FramesToReachDestination = component.FramesToReachDestination,
			CurrentFrame = component.CurrentFrame
		};

		var maxSize = ProjectileComponentTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = ProjectileComponentTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	public static Component DeserializeProjectileComponent(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = ProjectileComponentTable.Serializer.Parse(data);
			var proj = new ProjectileComponent(
			new Engine.Utility.Vector3Int(table.FromX, table.FromY, table.FromZ),
			new Engine.Utility.Vector3Int(table.ToX, table.ToY, table.ToZ),
			table.Speed);
		proj.FramesToReachDestination = table.FramesToReachDestination;
		proj.CurrentFrame = table.CurrentFrame;

		return proj;
	}

	// ========================================================================
	// AnimatedSpriteObject Serialization (excludes AnimatedSpriteNR runtime state)
	// ========================================================================

	public static byte[] SerializeAnimatedSpriteObject(AnimatedSpriteObject component, SerializationContext context)
	{
		var table = new AnimatedSpriteObjectTable
		{
			SpritePath = component.SpritePath,
			InfiniteAnimation = component.InfinteAnimation,
			CurrentAnimation = component.CurrentAnimation ?? string.Empty,
			CurrentAnimationTimeLeft = component.CurrentAnimationTimeLeft,
			IdleAnimationType = (Schemas.AnimationType)component.IdleAnimationType
		};

		var maxSize = AnimatedSpriteObjectTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = AnimatedSpriteObjectTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	public static Component DeserializeAnimatedSpriteObject(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = AnimatedSpriteObjectTable.Serializer.Parse(data);
			var sprite = new AnimatedSpriteObject(table.SpritePath ?? string.Empty, table.InfiniteAnimation, (NamelessRogue.Engine.Infrastructure.AnimationType)table.IdleAnimationType);
		sprite.InfinteAnimation = table.InfiniteAnimation;
		sprite.CurrentAnimation = table.CurrentAnimation;
		sprite.CurrentAnimationTimeLeft = table.CurrentAnimationTimeLeft;
		sprite.IdleAnimationType = (NamelessRogue.Engine.Infrastructure.AnimationType)table.IdleAnimationType;

		return sprite;
	}

	// ========================================================================
	// Camera3D Serialization (excludes Matrix Projection/View - regenerated on load)
	// ========================================================================

	public static byte[] SerializeCamera3D(Camera3D component, SerializationContext context)
	{
		var table = new Camera3DTable
		{
			PositionX = component.Position.X,
			PositionY = component.Position.Y,
			PositionZ = component.Position.Z,
			LookX = component.Look.X,
			LookY = component.Look.Y,
			LookZ = component.Look.Z,
			UpX = component.Up.X,
			UpY = component.Up.Y,
			UpZ = component.Up.Z,
			LeftrightRot = component.LeftrightRot,
			UpdownRot = component.UpdownRot,
			RotationSpeed = component.RotationSpeed,
			MoveSpeed = component.MoveSpeed
		};

		var maxSize = Camera3DTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = Camera3DTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	public static Component DeserializeCamera3D(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = Camera3DTable.Serializer.Parse(data);
		var camera = (Camera3D)Activator.CreateInstance(componentType);

		var posProp = componentType.GetProperty("Position", BindingFlags.Public | BindingFlags.Instance);
		posProp?.SetValue(camera, new Vector3(table.PositionX, table.PositionY, table.PositionZ));

		var lookProp = componentType.GetProperty("Look", BindingFlags.Public | BindingFlags.Instance);
		lookProp?.SetValue(camera, new Vector3(table.LookX, table.LookY, table.LookZ));

		var upProp = componentType.GetProperty("Up", BindingFlags.Public | BindingFlags.Instance);
		upProp?.SetValue(camera, new Vector3(table.UpX, table.UpY, table.UpZ));

		var leftRotProp = componentType.GetProperty("LeftrightRot", BindingFlags.Public | BindingFlags.Instance);
		leftRotProp?.SetValue(camera, table.LeftrightRot);

		var upRotProp = componentType.GetProperty("UpdownRot", BindingFlags.Public | BindingFlags.Instance);
		upRotProp?.SetValue(camera, table.UpdownRot);

		var rotSpeedProp = componentType.GetProperty("RotationSpeed", BindingFlags.Public | BindingFlags.Instance);
		rotSpeedProp?.SetValue(camera, table.RotationSpeed);

		var moveSpeedProp = componentType.GetProperty("MoveSpeed", BindingFlags.Public | BindingFlags.Instance);
		moveSpeedProp?.SetValue(camera, table.MoveSpeed);

		return camera;
	}

	// ========================================================================
	// Geometry3D Serialization (excludes Texture2D, VertexBuffer, IndexBuffer)
	// ========================================================================

	public static byte[] SerializeGeometry3D(Geometry3D component, SerializationContext context)
	{
		var table = new Geometry3DTable
		{
			TriangleCount = component.TriangleCount
		};

		// Serialize vertices as Vector3 arrays
		if (component.Vertices != null)
		{
			var vertices = new List<Schemas.Vector3>();
			foreach (var v in component.Vertices)
				vertices.Add(new Schemas.Vector3 { X = v.X, Y = v.Y, Z = v.Z });
			table.Vertices = vertices;
		}

		// Serialize indices
		if (component.Indices != null)
		{
			var indices = new List<int>();
			foreach (var idx in component.Indices)
				indices.Add(idx);
			table.Indices = indices;
		}

		// Serialize bounding box
		if (component.Bounds != null)
		{
			table.BoundsMinX = component.Bounds.Min.X;
			table.BoundsMinY = component.Bounds.Min.Y;
			table.BoundsMinZ = component.Bounds.Min.Z;
			table.BoundsMaxX = component.Bounds.Max.X;
			table.BoundsMaxY = component.Bounds.Max.Y;
			table.BoundsMaxZ = component.Bounds.Max.Z;
		}

		var maxSize = Geometry3DTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = Geometry3DTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	public static Component DeserializeGeometry3D(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = Geometry3DTable.Serializer.Parse(data);
		var geo = (Geometry3D)Activator.CreateInstance(componentType);

		// Reconstruct vertices
		var vertices = new List<Vector3>();
		foreach (var v in table.Vertices)
			vertices.Add(new Vector3(v.X, v.Y, v.Z));
		var vertProp = componentType.GetProperty("Vertices", BindingFlags.Public | BindingFlags.Instance);
		vertProp?.SetValue(geo, vertices);

		// Reconstruct indices
		var indices = new List<int>();
		foreach (var idx in table.Indices)
			indices.Add(idx);
		var idxProp = componentType.GetProperty("Indices", BindingFlags.Public | BindingFlags.Instance);
		idxProp?.SetValue(geo, indices);

		geo.TriangleCount = table.TriangleCount;

		// Reconstruct bounding box
		if (table.BoundsMaxX > table.BoundsMinX || table.BoundsMaxY > table.BoundsMinY || table.BoundsMaxZ > table.BoundsMinZ)
		{
			var bounds = new BoundingBox(
				new Vector3(table.BoundsMinX, table.BoundsMinY, table.BoundsMinZ),
				new Vector3(table.BoundsMaxX, table.BoundsMaxY, table.BoundsMaxZ));
			var boundsProp = componentType.GetProperty("Bounds", BindingFlags.Public | BindingFlags.Instance);
			boundsProp?.SetValue(geo, bounds);
		}

		return geo;
	}

	// ========================================================================
	// Chunk3dGeometryHolder Serialization
	// ========================================================================

	public static byte[] SerializeChunk3dGeometryHolder(Chunk3dGeometryHolder component, SerializationContext context)
	{
		var table = new Chunk3dGeometryHolderTable();

		// Serialize dictionary keys and terrain geometry IDs
		var keysX = new List<int>();
		var keysY = new List<int>();
		var terrainGeometryIds = new List<string>();
		foreach (var kvp in component.ChunkGeometries)
		{
			keysX.Add(kvp.Key.X);
			keysY.Add(kvp.Key.Y);
			terrainGeometryIds.Add(kvp.Value?.Item2?.GetType().Name ?? string.Empty);
		}
		table.ChunkGeometriesKeysX = keysX;
		table.ChunkGeometriesKeysY = keysY;
		table.TerrainGeometryIds = terrainGeometryIds;

		var maxSize = Chunk3dGeometryHolderTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = Chunk3dGeometryHolderTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	// ========================================================================
	// FlowNode Serialization
	// ========================================================================

	public static byte[] SerializeFlowNode(FlowNode component, SerializationContext context)
	{
		var table = new FlowNodeTable
		{
			CoordinateX = component.Coordinate.X,
			CoordinateY = component.Coordinate.Y,
			Occupied = component.Occupied,
			IntegrationValue = component.IntegrationValue,
			Cost = component.Cost
		};

		if (component.Next != null)
		{
			table.NextCoordinateX = component.Next.Coordinate.X;
			table.NextCoordinateY = component.Next.Coordinate.Y;
		}

		var maxSize = FlowNodeTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = FlowNodeTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	// ========================================================================
	// FlowMoveComponent Serialization (excludes MacroNode chain - runtime only)
	// ========================================================================

	public static byte[] SerializeFlowMoveComponent(FlowMoveComponent component, SerializationContext context)
	{
		var table = new FlowMoveComponentTable
		{
			CurrentPathIndex = component.CurrentPathIndex,
			PathChain = component.PathChain,
			PathId = component.PathId,
			ToX = component.To.X,
			ToY = component.To.Y,
			CurrentState = (Schemas.PedestrianAiState)component.CurrentState
		};

		var maxSize = FlowMoveComponentTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = FlowMoveComponentTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	public static Component DeserializeFlowMoveComponent(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = FlowMoveComponentTable.Serializer.Parse(data);
		var flow = (FlowMoveComponent)Activator.CreateInstance(componentType);

		var pathIndexProp = componentType.GetProperty("CurrentPathIndex", BindingFlags.Public | BindingFlags.Instance);
		pathIndexProp?.SetValue(flow, table.CurrentPathIndex);

		var pathChainProp = componentType.GetProperty("PathChain", BindingFlags.Public | BindingFlags.Instance);
		pathChainProp?.SetValue(flow, table.PathChain);

		var toProp = componentType.GetProperty("To", BindingFlags.Public | BindingFlags.Instance);
		toProp?.SetValue(flow, new Point(table.ToX, table.ToY));

		var stateProp = componentType.GetProperty("CurrentState", BindingFlags.Public | BindingFlags.Instance);
		stateProp?.SetValue(flow, (Engine.Components.AI.Pathfinder.PedestrianAiState)table.CurrentState);

		return flow;
	}

	// ========================================================================
	// FlowPathTuple Serialization (excludes FlowFieldPathModel runtime state)
	// ========================================================================

	public static byte[] SerializeFlowPathTuple(FlowPathTuple component, SerializationContext context)
	{
		var table = new FlowPathTupleTable
		{
			IsCalculated = component.IsCalculated
		};

		if (component.FullPath?.IsCalculated == true)
		{
			table.FullPathFinalX = component.FullPath.FinalPoint.X;
			table.FullPathFinalY = component.FullPath.FinalPoint.Y;
		}
		if (component.ShortPath?.IsCalculated == true)
		{
			table.ShortPathFinalX = component.ShortPath.FinalPoint.X;
			table.ShortPathFinalY = component.ShortPath.FinalPoint.Y;
		}

		var maxSize = FlowPathTupleTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = FlowPathTupleTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	// ========================================================================
	// AStarListPath Serialization (excludes internal Nodes dictionary)
	// ========================================================================

	public static byte[] SerializeAStarListPath(AStarListPath component, SerializationContext context)
	{
		var table = new AStarListPathTable
		{
			FromX = component.From.X,
			FromY = component.From.Y,
			ToX = component.To.X,
			ToY = component.To.Y,
			IsCalculated = component.IsCalculated
		};

		if (component.Points != null)
		{
			var pointsX = new List<int>();
			var pointsY = new List<int>();
			foreach (var p in component.Points)
			{
				pointsX.Add(p.X);
				pointsY.Add(p.Y);
			}
			table.PointsX = pointsX;
			table.PointsY = pointsY;
		}

		var maxSize = AStarListPathTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = AStarListPathTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	public static AStarListPath DeserializeAStarListPath(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = AStarListPathTable.Serializer.Parse(data);
			var path = new AStarListPath(new Microsoft.Xna.Framework.Point(table.FromX, table.FromY), null, null);

		var points = new List<Point>();
		for (int i = 0; i < table.PointsX.Count; i++)
			points.Add(new Point(table.PointsX[i], table.PointsY[i]));

		var pointsProp = componentType.GetProperty("Points", BindingFlags.Public | BindingFlags.Instance);
		pointsProp?.SetValue(path, points);

		var fromProp = componentType.GetProperty("From", BindingFlags.Public | BindingFlags.Instance);
		fromProp?.SetValue(path, new Point(table.FromX, table.FromY));

		var toProp = componentType.GetProperty("To", BindingFlags.Public | BindingFlags.Instance);
		toProp?.SetValue(path, new Point(table.ToX, table.ToY));

		var calculatedProp = componentType.GetProperty("IsCalculated", BindingFlags.Public | BindingFlags.Instance);
		calculatedProp?.SetValue(path, table.IsCalculated);

		return path;
	}

	// ========================================================================
	// GameInstance Serialization (excludes InternalRandom, TerrainGenerator)
	// ========================================================================

	public static byte[] SerializeGameInstance(GameInstance component, SerializationContext context)
	{
		var table = new GameInstanceTable
		{
			Seed = component.Seed,
			Turn = component.Turn,
			WorldMapResolution = component.WorldMapResolution,
			CultureTemplateName = component.CyberpunkTemplate?.TemplateName ?? string.Empty
		};

		if (component.CyberpunkTemplate?.TownNames != null)
		{
			table.CultureCityNames = component.CyberpunkTemplate.TownNames
				.Split(' ', StringSplitOptions.RemoveEmptyEntries)
				.ToList();
		}

		var maxSize = GameInstanceTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = GameInstanceTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	public static Component DeserializeGameInstance(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = GameInstanceTable.Serializer.Parse(data);
		var instance = (GameInstance)Activator.CreateInstance(componentType);

		var seedProp = componentType.GetProperty("Seed", BindingFlags.Public | BindingFlags.Instance);
		seedProp?.SetValue(instance, table.Seed);

		var turnProp = componentType.GetProperty("Turn", BindingFlags.Public | BindingFlags.Instance);
		turnProp?.SetValue(instance, table.Turn);

		var resolutionProp = componentType.GetProperty("WorldMapResolution", BindingFlags.Public | BindingFlags.Instance);
		resolutionProp?.SetValue(instance, table.WorldMapResolution);

		return instance;
	}

	// ========================================================================
	// WorldTemplate Serialization (board pieces / buildings)
	// ========================================================================

	public static byte[] SerializeWorldTemplate(NamelessRogue.Engine.Generation.World.WorldTemplate component, SerializationContext context)
	{
		var table = new WorldTemplateTable
		{
			IdLow = GuidToUlongLow(component.Id),
			IdHigh = GuidToUlongHigh(component.Id),
			Seed = component.Seed,
			Name = component.Name ?? string.Empty,
			WorldSizeName = (Schemas.WorldSizeName)component.WorldSizeName,
			WorldSizeX = component.WorldSize.X,
			WorldSizeY = component.WorldSize.Y,
			WaterType = (Schemas.WaterLevel)component.WaterType,
			NeighbouringCityCount = component.NeighbouringCityCount,
			CurrentTimeTicks = component.CurrentTime.Ticks,
			CitySizeX = component.CitySize.X,
			CitySizeY = component.CitySize.Y
		};

		table.WorldTiles = new List<WorldTileTable>();

		var worldMap = component.WorldMap;
		if (worldMap != null)
		{
			table.Resolution = worldMap.Resolution;

			if (worldMap.WorldTiles != null)
			{
				for (int y = 0; y < worldMap.Resolution; y++)
				{
					for (int x = 0; x < worldMap.Resolution; x++)
					{
						var tile = worldMap.WorldTiles[x, y];
						if (tile == null) continue;

						var tileTable = new WorldTileTable
						{
							Terrain = (Schemas.TerrainTypes)tile.Terrain,
							Biome = (Biomes)tile.Biome,
							Elevation = tile.Elevation,
							RiverMapValue = tile.RiverMapValue,
							RiverMapBorderValue = tile.RiverMapBorderValue,
							RoadMapValue = tile.RoadMapValue,
							WorldBoardPositionX = tile.WorldBoardPosiiton.X,
							WorldBoardPositionY = tile.WorldBoardPosiiton.Y
						};

						var buildings = new List<MapBuildingTable>();
						if (tile.Buildings != null)
						{
							foreach (var building in tile.Buildings)
							{
								buildings.Add(new MapBuildingTable
								{
									IdLow = GuidToUlongLow(building.Id),
									IdHigh = GuidToUlongHigh(building.Id),
									Name = building.Name ?? string.Empty,
									PositionX = building.Position.X,
									PositionY = building.Position.Y,
									Representation = building.Representation,
									CharColorRed = building.CharColor?.Red ?? 1f,
									CharColorGreen = building.CharColor?.Green ?? 1f,
									CharColorBlue = building.CharColor?.Blue ?? 1f,
									CharColorAlpha = building.CharColor?.Alpha ?? 1f
								});
							}
							}
							tileTable.Buildings = buildings;

						table.WorldTiles.Add(tileTable);
					}
				}
			}

			table.RiverBorderLines = WriteWaypoints(worldMap.RiverBorderLines);
			table.Roads = WriteWaypoints(worldMap.Roads);

			if (worldMap.TerrainFeatures != null)
			{
				var rows = new List<TerrainFeatureRowTable>(worldMap.TerrainFeatures.Length);
				foreach (var row in worldMap.TerrainFeatures)
				{
					var cells = new List<TileForPaintingTable>();
					if (row != null)
					{
						foreach (var cell in row)
						{
							if (cell == null)
							{
								cells.Add(new TileForPaintingTable { IsNull = true });
								continue;
							}
							cells.Add(new TileForPaintingTable
							{
								X = cell.X,
								Y = cell.Y,
								IsWater = cell.IsWater,
								WaterBorderLines = WriteWaypoints(cell.WaterBorderLines),
								Roads = WriteWaypoints(cell.Roads)
							});
						}
					}
					rows.Add(new TerrainFeatureRowTable { Cells = cells });
				}
				table.TerrainFeatures = rows;
			}
		}

		// Embed chunk payloads (tiles included) so loaded chunks can be restored
		// statically instead of regenerated.
		var chunks = worldMap.Chunks?.Chunks;
		if (chunks != null && chunks.Count > 0)
		{
			var chunkTables = new List<ChunkTable>(chunks.Count);
			foreach (var kvp in chunks)
			{
				var chunk = kvp.Value;
				if (chunk == null) continue;

				var chunkTable = new ChunkTable
				{
					ChunkSize = chunk.ChunkTiles?.Length ?? 16,
					ChunkHeight = chunk.ChunkTiles?.Length > 0 && chunk.ChunkTiles[0]?.Length > 0 ? chunk.ChunkTiles[0][0]?.Length ?? 32 : 32,
					WorldPositionBottomLeftX = chunk.WorldPositionBottomLeftCorner.X,
					WorldPositionBottomLeftY = chunk.WorldPositionBottomLeftCorner.Y,
					ChunkMapX = chunk.ChunkWorldMapLocationPoint.X,
					ChunkMapY = chunk.ChunkWorldMapLocationPoint.Y,
					BoundingBoxMinX = chunk.Bounds.Min.X,
					BoundingBoxMinY = chunk.Bounds.Min.Y,
					BoundingBoxMinZ = chunk.Bounds.Min.Z,
					BoundingBoxMaxX = chunk.Bounds.Max.X,
					BoundingBoxMaxY = chunk.Bounds.Max.Y,
					BoundingBoxMaxZ = chunk.Bounds.Max.Z,
					NonGroundPassable = chunk.NonGroundPassable,
					IsAnyEntities = chunk.IsAnyEntities,
					JustCreated = chunk.JustCreated
				};

				if (chunk.ChunkTiles != null)
				{
					int sizeX = chunk.ChunkTiles.Length;
					int sizeY = chunk.ChunkTiles[0]?.Length ?? 0;
					int sizeZ = chunk.ChunkTiles[0]?.Length > 0 ? chunk.ChunkTiles[0][0]?.Length ?? 0 : 0;

					var tileData = new List<uint>();
					var tilesetPositions = new List<string>();
					var entityCounts = new List<int>();
					var entityGuidLow = new List<ulong>();
					var entityGuidHigh = new List<ulong>();

					for (int x = 0; x < sizeX; x++)
					{
						for (int y = 0; y < sizeY; y++)
						{
							for (int z = 0; z < sizeZ; z++)
							{
								var tile = chunk.ChunkTiles[x][y][z];
								if(tile == null)
                                {
                                    tileData.Add(0);
                                    tilesetPositions.Add(string.Empty);
                                    entityCounts.Add(0);
                                    continue;
                                }
                                tileData.Add(((uint)tile.Terrain << 8) | (uint)tile.Biome);
								tilesetPositions.Add(tile.TilesetPosition ?? string.Empty);

								var entities = tile.GetEntities();
								entityCounts.Add(entities.Count);
								foreach (var entity in entities)
								{
									if (entity == null) continue;
									entityGuidLow.Add(GuidToUlongLow(entity.Id));
									entityGuidHigh.Add(GuidToUlongHigh(entity.Id));
								}
							}
						}
					}
					chunkTable.TileData = tileData;
					chunkTable.TilesetPositions = tilesetPositions;
					chunkTable.TileEntityCounts = entityCounts;
					chunkTable.TileEntityGuidLow = entityGuidLow;
					chunkTable.TileEntityGuidHigh = entityGuidHigh;
				}

				chunkTables.Add(chunkTable);
			}
			table.Chunks = chunkTables;
		}
		var maxSize = WorldTemplateTable.Serializer.GetMaxSize(table);
		var buffer = new byte[maxSize];
		var bytesWritten = WorldTemplateTable.Serializer.Write(buffer, table);
		return buffer.Take(bytesWritten).ToArray();
	}

	public static NamelessRogue.Engine.Generation.World.WorldTemplate DeserializeWorldTemplate(byte[] data, Type componentType, SerializationContext context)
	{
		if (data == null || data.Length == 0) return null;
		var table = WorldTemplateTable.Serializer.Parse(data);

		var template = new NamelessRogue.Engine.Generation.World.WorldTemplate(table.Seed)
		{
			Name = table.Name,
			WorldSizeName = (NamelessRogue.Engine.Generation.World.WorldSizeName)table.WorldSizeName,
			WorldSize = new System.Numerics.Vector2(table.WorldSizeX, table.WorldSizeY),
			WaterType = (NamelessRogue.Engine.Generation.World.WaterLevel)table.WaterType,
			NeighbouringCityCount = table.NeighbouringCityCount,
			CurrentTime = new DateTime(table.CurrentTimeTicks),
			CitySize = new System.Numerics.Vector2(table.CitySizeX, table.CitySizeY)
		};

		if (table.Resolution > 0)
		{
			var worldMap = new NamelessRogue.Engine.Generation.World.WorldMap(table.Resolution);
			// Restore chunks statically from the embedded payloads: tiles come
			// from the save (no procedural regeneration) and chunks are marked
			// loaded, so ChunkManagementSystem's reality bubble activates them
			// without regenerating tiles.
			if (table.Chunks != null && table.Chunks.Count > 0)
			{
				var chunks = new Dictionary<Point, Chunk>();
				foreach (var chunkTable in table.Chunks)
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
					for (int x = 0; x < chunkTable.ChunkSize; x++)
					{
						for (int y = 0; y < chunkTable.ChunkSize; y++)
						{
							for (int z = 0; z < chunkTable.ChunkHeight; z++)
							{
								if (tileIndex >= chunkTable.TileData.Count)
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
										if (guidIndex >= chunkTable.TileEntityGuidLow.Count || guidIndex >= chunkTable.TileEntityGuidHigh.Count) break;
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

					chunks.Add(new Point(chunkTable.ChunkMapX, chunkTable.ChunkMapY), chunk);
				}

				var chunkData = new ChunkData();
				chunkData.Chunks = chunks;
				chunkData.RealityBubbleChunks = new Dictionary<Point, Chunk>();
				chunkData.WorldMap = worldMap;
				worldMap.Chunks = chunkData;
			}

			var index = 0;
			for (int y = 0; y < table.Resolution; y++)
			{
				for (int x = 0; x < table.Resolution; x++)
				{
					if (index >= table.WorldTiles.Count) break;
					var tileTable = table.WorldTiles[index++];

					var tile = new NamelessRogue.Engine.Generation.World.WorldTile(
						new Microsoft.Xna.Framework.Point(tileTable.WorldBoardPositionX, tileTable.WorldBoardPositionY))
					{
						Terrain = (NamelessRogue.Engine.Infrastructure.TerrainTypes)tileTable.Terrain,
						Biome = (NamelessRogue.Engine.Generation.World.Biomes)tileTable.Biome,
						Elevation = tileTable.Elevation,
						RiverMapValue = tileTable.RiverMapValue,
						RiverMapBorderValue = tileTable.RiverMapBorderValue,
						RoadMapValue = tileTable.RoadMapValue
					};

					if (tileTable.Buildings != null && tileTable.Buildings.Count > 0)
					{
						var buildings = new List<MapBuilding>(tileTable.Buildings.Count);
						foreach (var buildingTable in tileTable.Buildings)
						{
							buildings.Add(new MapBuilding
							{
								Id = UlongsToGuid(buildingTable.IdLow, buildingTable.IdHigh),
								Name = buildingTable.Name,
								Position = new Microsoft.Xna.Framework.Vector2(buildingTable.PositionX, buildingTable.PositionY),
								Representation = (char)buildingTable.Representation,
								CharColor = new NamelessRogue.Engine.Utility.Color(
									(double)buildingTable.CharColorRed, (double)buildingTable.CharColorGreen,
									(double)buildingTable.CharColorBlue, (double)buildingTable.CharColorAlpha)
							});
						}
						tile.Buildings = buildings.ToArray();
					}

					worldMap.WorldTiles[x, y] = tile;
				}
			}

			worldMap.RiverBorderLines = ReadWaypoints(table.RiverBorderLines);
			worldMap.Roads = ReadWaypoints(table.Roads);

			if (table.TerrainFeatures != null)
			{
				var rows = new NamelessRogue.Engine.Generation.World.TileForPainting[worldMap.Resolution][];
				for (int i = 0; i < rows.Length; i++)
				{
					var cells = new NamelessRogue.Engine.Generation.World.TileForPainting[worldMap.Resolution];
					if (i < table.TerrainFeatures.Count && table.TerrainFeatures[i].Cells != null)
					{
						var rowCells = table.TerrainFeatures[i].Cells;
						for (int j = 0; j < cells.Length && j < rowCells.Count; j++)
						{
							var cellTable = rowCells[j];
							if (cellTable.IsNull)
							{
								cells[j] = null;
								continue;
							}
							cells[j] = new NamelessRogue.Engine.Generation.World.TileForPainting
							{
								X = cellTable.X,
								Y = cellTable.Y,
								IsWater = cellTable.IsWater,
								WaterBorderLines = ReadWaypoints(cellTable.WaterBorderLines),
								Roads = ReadWaypoints(cellTable.Roads)
							};
						}
					}
					rows[i] = cells;
				}
				worldMap.TerrainFeatures = rows;
			}

			template.WorldMap = worldMap;
		}

		return template;
	}

	private static List<WaypointsTable> WriteWaypoints(List<NamelessRogue.Engine.Generation.World.Waypoints> waypoints)
	{
		var result = new List<WaypointsTable>();
		if (waypoints == null) return result;

		foreach (var waypointsSource in waypoints)
		{
			var points = new List<Schemas.Vector2>();
			if (waypointsSource?.Points != null)
			{
				foreach (var point in waypointsSource.Points)
				{
					points.Add(new Schemas.Vector2 { X = point.X, Y = point.Y });
				}
			}
			result.Add(new WaypointsTable { Points = points });
		}
		return result;
	}

	private static List<NamelessRogue.Engine.Generation.World.Waypoints> ReadWaypoints(System.Collections.Generic.IList<WaypointsTable> waypointsTables)
	{
		var result = new List<NamelessRogue.Engine.Generation.World.Waypoints>();
		if (waypointsTables == null) return result;

		foreach (var waypointsTable in waypointsTables)
		{
			var waypoints = new NamelessRogue.Engine.Generation.World.Waypoints();
			if (waypointsTable?.Points != null)
			{
				foreach (var point in waypointsTable.Points)
				{
					waypoints.Points.Add(new Microsoft.Xna.Framework.Vector2(point.X, point.Y));
				}
			}
			result.Add(waypoints);
		}
		return result;
	}

	private static ulong GuidToUlongLow(Guid guid)
	{
		var bytes = guid.ToByteArray();
		return BitConverter.ToUInt64(bytes, 0);
	}

	private static ulong GuidToUlongHigh(Guid guid)
	{
		var bytes = guid.ToByteArray();
		return BitConverter.ToUInt64(bytes, 8);
	}

	private static Guid UlongsToGuid(ulong low, ulong high)
	{
		var bytes = new byte[16];
		Array.Copy(BitConverter.GetBytes(low), 0, bytes, 0, 8);
		Array.Copy(BitConverter.GetBytes(high), 0, bytes, 8, 8);
		return new Guid(bytes);
	}
}
