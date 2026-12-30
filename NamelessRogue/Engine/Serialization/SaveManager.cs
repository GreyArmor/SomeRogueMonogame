using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Generation;
using NamelessRogue.Engine.Generation.World;
using NamelessRogue.Engine.Generation.World.BoardPieces;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Serialization;
using NamelessRogue.Serialization.Schemas;
using NamelessRogue.shell;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TiledCSPlus;
using Point = Microsoft.Xna.Framework.Point;

namespace NamelessRogue.Engine.Serialization
{
    /// <summary>
    /// FlatSharp-backed save/load manager for the game.
    /// Handles full game saves (.nrws), chunk persistence, and auto-save hooks.
    /// </summary>
    public static class SaveManager
    {
        public const string SaveExtension = ".nrws";
		public const string DefaulSaveFolder = "Saves";
		public const string ChunkSaveSubfolder = "Chunks";
        private const string AutoSavePrefix = "autosave_";
        private const string MenuSavePrefix = "save_";

        public static string CurrentDefaultSavePath { get; private set; }

        static SaveManager()
        {
            var workDir = Environment.CurrentDirectory;
            Directory.CreateDirectory(workDir + $@"\{DefaulSaveFolder}");
            CurrentDefaultSavePath = workDir + $@"\{DefaulSaveFolder}";
		}

        /// <summary>
        /// Target payload size in bytes of a single chunk frame written by
        /// SaveGame. Entity batch sizes adapt toward this target, keeping the
        /// serialization buffer, gzip staging buffer, and disk write bounded
        /// to a few MB regardless of total save size, so low-RAM machines
        /// never materialize the whole save at once.
        /// </summary>
        public const long ChunkSizeBytes = 4L * 1024 * 1024;

        private const int InitialEntityBatchSize = 256;
        private const int MaxEntityBatchSize = 8192;

        /// <summary>
        /// Saves a full game instance to a .nrws file, streamed in bounded
        /// chunk frames. Each entity batch is serialized, gzipped, written,
        /// and its buffer released before the next batch is built, so peak
        /// memory stays near ChunkSizeBytes regardless of total save size.
        /// </summary>
        public static void SaveGame(string path, GameInstance game)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path must not be null or empty", nameof(path));
            if (game == null)
                throw new ArgumentNullException(nameof(game));

            var context = new SerializationContext();
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            SaveLoadFormat.WriteChunkedHeader(stream, game.Seed, game.Turn, compress: true);

            var batch = new List<SerializedEntity>(InitialEntityBatchSize);
            int batchSize = InitialEntityBatchSize;
            foreach (var entity in EntityInfrastructureManager.Entities)
            {
                if (entity == null) continue;
                batch.Add(ComponentSerializer.BuildSerializedEntity(entity, context));
                if (batch.Count >= batchSize)
                    batchSize = WriteChunk(stream, batch, context, batchSize);
            }
            if (batch.Count > 0)
                WriteChunk(stream, batch, context, batchSize);
        }

        /// <summary>
        /// Serializes, writes, and releases one chunk frame, then adapts the
        /// entity batch size toward ChunkSizeBytes from the measured payload.
        /// </summary>
        private static int WriteChunk(FileStream stream, List<SerializedEntity> batch, SerializationContext context, int batchSize)
        {
            var data = ComponentSerializer.SerializeEntityBatch(batch, context);
            // The frame payload is fully materialized, so the shared component
            // payload buffer can be recycled for the next batch.
            context.ResetPayload();
            SaveLoadFormat.WriteChunkedFrame(stream, data, compress: true);
            batch.Clear();

            if (data.Length > ChunkSizeBytes)
                return Math.Max(1, (int)(batchSize * ChunkSizeBytes / data.Length));
            if ((long)data.Length * 2 <= ChunkSizeBytes && batchSize < MaxEntityBatchSize)
                return Math.Min(MaxEntityBatchSize, batchSize * 2);
            return batchSize;
        }

        /// <summary>
        /// Loads a full game instance from a .nrws file. The file is streamed
        /// frame by frame from disk; each pass decompresses into one reusable
        /// scratch buffer, so allocations stay flat regardless of save size.
        /// Entities are registered before components are attached (two-pass
        /// load for cross-entity references).
        /// </summary>
        public static GameInstance LoadGame(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path must not be null or empty", nameof(path));
            return LoadSave(path);
        }

        private static GameInstance LoadSave(string path)
        {
            using var reader = SaveLoadFormat.OpenChunkedSave(path);
            var context = new SerializationContext();

            // Pass 1: register all entities so Guid references resolve regardless of frame order.
            while (reader.TryReadFrame(out var payload))
                ComponentSerializer.RegisterEntitiesInFrame(payload, context);

            // Pass 2: attach saved components now that every entity exists.
            reader.Rewind();
            while (reader.TryReadFrame(out var payload))
                ComponentSerializer.AttachComponentsInFrame(payload, context);

            // Resolve deferred cross-entity links once everything is in place.
            context.RunLinkFixups();

            return new GameInstance(reader.Seed)
            {
                Turn = reader.Turn
            };
        }

		// ----------------------------------------------------------------
		// Test / debug helpers
		// ----------------------------------------------------------------

		/// <summary>
		/// Test/debug helper: loads a full game save and returns the entity with
		/// the given id, with all its components attached and cross-entity
		/// references resolved (same two-pass load as <see cref="LoadGame"/>).
		/// Like LoadGame, this registers entities into the global static entity
		/// registry — debug-only; do not call mid-session without clearing game
		/// state first.
		/// </summary>
		/// <exception cref="InvalidOperationException">The save file contains no entity with this id.</exception>
		public static Entity LoadEntityFromSave(string path, Guid entityId)
		{
			if (string.IsNullOrWhiteSpace(path))
				throw new ArgumentException("Path must not be null or empty", nameof(path));
			LoadSave(path);

			var entity = EntityInfrastructureManager.GetEntity(entityId);
			if (entity == null)
				throw new InvalidOperationException($"Entity {entityId} not found in save file: {path}");
			return entity;
		}

		/// <summary>
		/// Test/debug helper: deserializes a single component of the given entity
		/// from a save file. The component is not attached to any entity and the
		/// global entity registry is untouched, so this is safe to call at any time.
		/// </summary>
		/// <exception cref="InvalidOperationException">The entity or component type was not found in the save.</exception>
		public static IComponent LoadComponentFromSave(string path, Guid entityId, Type componentType)
		{
			if (string.IsNullOrWhiteSpace(path))
				throw new ArgumentException("Path must not be null or empty", nameof(path));
			if (componentType == null)
				throw new ArgumentNullException(nameof(componentType));
			if (!SaveLoadFormat.IsValidSaveFile(path))
				throw new InvalidDataException($"Not a valid .nrws save file: {path}");

			var componentTypeEnum = ComponentTypeRegistry.GetForType(componentType);
			if (componentTypeEnum == ComponentType.None)
				throw new ArgumentException($"Component type {componentType.Name} is not serializable.", nameof(componentType));
			var typeHash = ComponentTypeRegistry.GetHash(componentTypeEnum);

			using var reader = SaveLoadFormat.OpenChunkedSave(path);

			// Locate the target entity in any frame. The matched entity keeps
			// zero-copy views into the reader's scratch buffer, which stays valid
			// because no further frames are read after the match.
			SerializedEntity target = null;
			while (target == null && reader.TryReadFrame(out var payload))
			{
				foreach (var serializedEntity in ComponentSerializer.EnumerateFrameEntities(payload))
				{
					var id = ComponentSerializer.UlongsToGuid(serializedEntity.EntityIdLow, serializedEntity.EntityIdHigh);
					if (id == entityId)
					{
						target = serializedEntity;
						break;
					}
				}
			}

			if (target == null)
				throw new InvalidOperationException($"Entity {entityId} not found in save file: {path}");

			for (int i = 0; i < target.Components.Count; i++)
			{
				if (target.Components[i].TypeHash != typeHash)
					continue;

				var data = ComponentSerializer.GetComponentData(target, i);
				var component = ComponentMapper.DeserializeComponent(data, componentType, new SerializationContext());
				if (component is IComponent typed)
					return typed;
				throw new InvalidOperationException($"Component of type {componentType.Name} in entity {entityId} did not deserialize to IComponent.");
			}

			throw new InvalidOperationException($"Entity {entityId} in save file {path} has no component of type {componentType.Name}.");
		}

		/// <summary>
		/// Generic convenience overload of <see cref="LoadComponentFromSave(string, Guid, Type)"/>.
		/// </summary>
		public static T LoadComponentFromSave<T>(string path, Guid entityId) where T : IComponent
		{
			return (T)LoadComponentFromSave(path, entityId, typeof(T));
		}

		/// <summary>
		/// Test/debug helper: lists the ids of every entity stored in the save
		/// file, in save order. Does not load any component data.
		/// </summary>
		public static List<Guid> ListEntityIdsFromSave(string path)
		{
			if (string.IsNullOrWhiteSpace(path))
				throw new ArgumentException("Path must not be null or empty", nameof(path));
			if (!SaveLoadFormat.IsValidSaveFile(path))
				throw new InvalidDataException($"Not a valid .nrws save file: {path}");

			var ids = new List<Guid>();
			using var reader = SaveLoadFormat.OpenChunkedSave(path);
			while (reader.TryReadFrame(out var payload))
			{
				foreach (var serializedEntity in ComponentSerializer.EnumerateFrameEntities(payload))
				{
					ids.Add(ComponentSerializer.UlongsToGuid(serializedEntity.EntityIdLow, serializedEntity.EntityIdHigh));
				}
			}
			return ids;
		}

		/// <summary>
        /// Saves a single chunk to disk as an individual .nrws file.
        /// </summary>
        public static void SaveChunk(string directory, NamelessRogue.Engine.Components.ChunksAndTiles.Chunk chunk, string fileName)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("Directory must not be null or empty", nameof(directory));
            if (chunk == null)
                throw new ArgumentNullException(nameof(chunk));
            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentException("File name must not be null or empty", nameof(fileName));

            var context = new SerializationContext();
            var payload = ComplexPartsSerializer.SerializeChunk(chunk, context);
            var fullPath = Path.Combine(directory, ChunkSaveSubfolder, fileName + SaveExtension);

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            SaveLoadFormat.WriteChunkFile(fullPath, payload, compress: true);
        }

        /// <summary>
        /// Loads a single chunk from disk.
        /// </summary>
        public static NamelessRogue.Engine.Components.ChunksAndTiles.Chunk LoadChunk(string directory, string fileName, ChunkDataTable chunkContainer)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("Directory must not be null or empty", nameof(directory));
            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentException("File name must not be null or empty", nameof(fileName));

            var fullPath = Path.Combine(directory, ChunkSaveSubfolder, fileName + SaveExtension);
            if (!File.Exists(fullPath))
                return null;

            var payload = SaveLoadFormat.ReadChunkFile(fullPath);
            var context = new SerializationContext();
            var chunk = ComplexPartsSerializer.DeserializeChunk(payload, typeof(NamelessRogue.Engine.Components.ChunksAndTiles.Chunk), context);
            return chunk as NamelessRogue.Engine.Components.ChunksAndTiles.Chunk;
        }

        /// <summary>
        /// Saves an auto-save file with a timestamp-based name.
        /// </summary>
        public static string SaveAutoGame(string directory, GameInstance game)
        {
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var path = Path.Combine(directory, AutoSavePrefix + timestamp + SaveExtension);
            SaveGame(path, game);
            return path;
        }

        /// <summary>
        /// Saves a named game file (for menu saves).
        /// </summary>
        public static string SaveNamedGame(string directory, string saveName, GameInstance game)
        {
            var safeName = string.Join("_", saveName.Split(Path.GetInvalidFileNameChars()));
            var path = Path.Combine(directory, MenuSavePrefix + safeName + SaveExtension);
            SaveGame(path, game);
            return path;
        }

        /// <summary>
        /// Lists all available save files in the given directory.
        /// </summary>
        public static IEnumerable<string> ListSaves(string directory)
        {
            if (!Directory.Exists(directory))
                yield break;

            var saveDir = Path.Combine(directory, ChunkSaveSubfolder);
            if (Directory.Exists(saveDir))
            {
                var files = Directory.GetFiles(saveDir, "*" + SaveExtension, SearchOption.TopDirectoryOnly);
                foreach (var file in files)
                {
                    if (SaveLoadFormat.IsValidSaveFile(file))
                        yield return file;
                }
            }
        }

        /// <summary>
        /// Lists full game saves (*.nrws) at the top level of the given folder,
        /// newest first. Chunk files in subfolders and corrupt files are ignored.
        /// </summary>
        public static List<string> ListGameSaves(string directory)
        {
            if (!Directory.Exists(directory))
                return new List<string>();

            return Directory.GetFiles(directory, "*" + SaveExtension, SearchOption.TopDirectoryOnly)
                .Where(f => SaveLoadFormat.IsValidSaveFile(f))
                .OrderByDescending(f => File.GetLastWriteTime(f))
                .ToList();
        }

        /// <summary>
        /// Deletes a save file by path.
        /// </summary>
        public static void DeleteSave(string path)
        {
            if (File.Exists(path))
                File.Delete(path);
        }

        /// <summary>
        /// Cleans up old auto-save files, keeping only the N most recent.
        /// </summary>
        public static void CleanupAutoSaves(string directory, int keepCount = 5)
        {
            var autoSaves = ListSaves(directory)
                .Where(f => Path.GetFileName(f).StartsWith(AutoSavePrefix))
                .OrderByDescending(f => File.GetLastWriteTime(f))
                .Skip(keepCount);

            foreach (var save in autoSaves)
            {
                try { File.Delete(save); }
                catch { /* Ignore cleanup failures */ }
            }
        }

		/// <summary>
		/// Saves a world template to disk as an .nrwf file.
		/// </summary>
		public static void SaveWorldTemplate(string directory, string fileName, NamelessRogue.Engine.Generation.World.WorldTemplate worldTemplate)
		{
			if (string.IsNullOrWhiteSpace(directory))
				throw new ArgumentException("Directory must not be null or empty", nameof(directory));
			if (worldTemplate == null)
				throw new ArgumentNullException(nameof(worldTemplate));
			if (string.IsNullOrWhiteSpace(fileName))
				throw new ArgumentException("File name must not be null or empty", nameof(fileName));

			var context = new SerializationContext();
			var payload = ComplexPartsSerializer.SerializeWorldTemplate(worldTemplate, context);
			var fullPath = Path.Combine(directory, fileName);

			Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
			SaveLoadFormat.WriteGameFile(fullPath, payload, compress: true);
		}

		/// <summary>
		/// Loads a world template from disk. Returns null if the file does not exist.
		/// </summary>
		public static NamelessRogue.Engine.Generation.World.WorldTemplate LoadWorldTemplate(string directory, string fileName)
		{
			if (string.IsNullOrWhiteSpace(directory))
				throw new ArgumentException("Directory must not be null or empty", nameof(directory));
			if (string.IsNullOrWhiteSpace(fileName))
				throw new ArgumentException("File name must not be null or empty", nameof(fileName));

			var fullPath = Path.Combine(directory, fileName);
			if (!File.Exists(fullPath))
				return null;

			var payload = SaveLoadFormat.ReadGameFile(fullPath);
			var context = new SerializationContext();
			var template = ComplexPartsSerializer.DeserializeWorldTemplate(payload, typeof(NamelessRogue.Engine.Generation.World.WorldTemplate), context);
			return template as NamelessRogue.Engine.Generation.World.WorldTemplate;
		}

		public static void BuildAndSaveAlphaWorld(NamelessGame game)
		{
			const string worldFolder = "Worlds";
			const string worldFileName = "Alpha World.nrwf";
			const int mapSize = 30;
            
            
            
            var worldTemplate = new NamelessRogue.Engine.Generation.World.WorldTemplate(0)
            {
            	Name = "Alpha World"
            };
            worldTemplate.WorldMap = new NamelessRogue.Engine.Generation.World.WorldMap(mapSize);
            
            
            
            worldTemplate.WorldMap = new NamelessRogue.Engine.Generation.World.WorldMap(
            	Math.Max(mapSize, worldTemplate.WorldMap?.Resolution ?? 0));

            WorldBoardGenerator.PopulateWithInitialData(worldTemplate.WorldMap, game);

            worldTemplate.WorldSize = new System.Numerics.Vector2(mapSize, mapSize);
            var tileset = new TiledTileset("Content\\Buildings\\worldMapTileset.tsx");
			var map = new TiledMap("Content\\WorldMaps\\AlphaWorldMap.tmx");

			var mainLayer = map.Layers.First(l => l.Name == "main");

			for (int loopY = 0; loopY < mapSize; loopY++)
			{
				for (int loopX = 0; loopX < mapSize; loopX++)
				{
					var tileId = mainLayer.Data[loopX + (loopY * mapSize)];
					if (tileId != 0)
					{
						var tile = tileset.Tiles.First(x => x.Id == tileId - 1);
						var tileObjectType = tile.Properties[0].Value;

						var worldTile = worldTemplate.WorldMap.WorldTiles[loopX, loopY];
			
						worldTile = new NamelessRogue.Engine.Generation.World.WorldTile(new Point(loopX, loopY));
						worldTemplate.WorldMap.WorldTiles[loopX, loopY] = worldTile;

                        var buildingList = new List<MapBuilding>();
						buildingList.Add(new MapBuilding() { Name = tileObjectType });
						worldTile.Buildings = buildingList.ToArray();
					}
				}
			}

			SaveWorldTemplate(worldFolder, worldFileName, worldTemplate);
		}

	}
}
