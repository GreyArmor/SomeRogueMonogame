using Microsoft.Xna.Framework;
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
        /// Maximum payload size in bytes of a single chunk frame written by
        /// SaveGame. Batching keeps the serialization buffer bounded so
        /// low-RAM machines never materialize the whole save at once.
        /// </summary>
        public const long ChunkSizeBytes = 500L * 1024 * 1024;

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
            SaveLoadFormat.WriteChunkedFrame(stream, data, compress: true);
            batch.Clear();

            if (data.Length > ChunkSizeBytes)
                return Math.Max(1, (int)(batchSize * ChunkSizeBytes / data.Length));
            if ((long)data.Length * 2 <= ChunkSizeBytes && batchSize < MaxEntityBatchSize)
                return Math.Min(MaxEntityBatchSize, batchSize * 2);
            return batchSize;
        }

        /// <summary>
        /// Loads a full game instance from a .nrws file. Frames are parsed one
        /// at a time through pooled buffers that are released after each frame,
        /// so peak memory stays near one chunk regardless of save size. The
        /// first pass registers every entity (so cross-entity references
        /// resolve by Guid), the second pass attaches components.
        /// </summary>
        public static GameInstance LoadGame(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path must not be null or empty", nameof(path));
            if (!SaveLoadFormat.IsValidSaveFile(path))
                throw new InvalidDataException($"Not a valid .nrws save file: {path}");

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var header = SaveLoadFormat.ReadChunkedHeader(stream);
            var context = new SerializationContext();

            // Pass 1: register all entities so Guid references resolve regardless of frame order.
            while (true)
            {
                var payload = SaveLoadFormat.ReadChunkedFrame(stream, header.Compressed);
                if (payload == null) break;
                ComponentSerializer.RegisterEntitiesInFrame(payload, context);
            }

            // Pass 2: attach saved components now that every entity exists.
            SaveLoadFormat.RewindChunkedFrames(stream);
            while (true)
            {
                var payload = SaveLoadFormat.ReadChunkedFrame(stream, header.Compressed);
                if (payload == null) break;
                ComponentSerializer.AttachComponentsInFrame(payload, context);
            }

            // Resolve deferred cross-entity links once everything is in place.
            context.RunLinkFixups();

            return new GameInstance(header.Seed)
            {
                Turn = header.Turn
            };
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
