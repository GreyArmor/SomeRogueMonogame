using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Generation;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Serialization;
using NamelessRogue.Serialization.Schemas;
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
		public const string ChunkSaveSubfolder = "Chunks";
        private const string AutoSavePrefix = "autosave_";
        private const string MenuSavePrefix = "save_";

        /// <summary>
        /// Saves a full game instance to a .nrws file.
        /// </summary>
        public static void SaveGame(string path, GameInstance game)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path must not be null or empty", nameof(path));
            if (game == null)
                throw new ArgumentNullException(nameof(game));

            var context = new SerializationContext();
            var payload = ComponentSerializer.SerializeGameInstance(game, context);
            SaveLoadFormat.WriteGameFile(path, payload, compress: true);
        }

        /// <summary>
        /// Loads a full game instance from a .nrws file.
        /// </summary>
        public static GameInstance LoadGame(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path must not be null or empty", nameof(path));
            if (!SaveLoadFormat.IsValidSaveFile(path))
                throw new InvalidDataException($"Not a valid .nrws save file: {path}");

            var payload = SaveLoadFormat.ReadGameFile(path);
            var context = new SerializationContext();
            var result = ComponentSerializer.DeserializeGameInstance(payload);
            return result as GameInstance;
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
    }
}
