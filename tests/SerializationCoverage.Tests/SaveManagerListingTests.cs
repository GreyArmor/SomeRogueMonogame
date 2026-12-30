using System;
using System.IO;
using System.Reflection;
using NamelessRogue.Engine.Generation;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Serialization;
using Xunit;

namespace SerializationCoverage.Tests;

/// <summary>
/// Tests for listing full-game saves for the Load Game screen: valid .nrws files in the
/// save folder root, newest first, ignoring chunk files in subfolders and corrupt files.
/// </summary>
public class SaveManagerListingTests
{
    [Fact]
    public void ListGameSaves_ReturnsValidSavesNewestFirst()
    {
        var dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        ClearGame();
        try
        {
            var older = Path.Combine(dir, "save_old.nrws");
            var newer = Path.Combine(dir, "save_new.nrws");
            SaveManager.SaveGame(older, new GameInstance(1234) { Turn = 1 });
            SaveManager.SaveGame(newer, new GameInstance(5678) { Turn = 2 });
            File.SetLastWriteTime(older, new DateTime(2020, 1, 1));
            File.SetLastWriteTime(newer, new DateTime(2021, 1, 1));

            // Chunk files in a subfolder and corrupt files must not appear.
            Directory.CreateDirectory(Path.Combine(dir, "Chunks"));
            File.WriteAllText(Path.Combine(dir, "Chunks", "chunk.nrws"), "junk");
            var corrupt = Path.Combine(dir, "corrupt.nrws");
            File.WriteAllText(corrupt, "not a save");
            File.SetLastWriteTime(corrupt, new DateTime(2022, 1, 1));

            var saves = SaveManager.ListGameSaves(dir);

            Assert.Equal(new[] { newer, older }, saves);
        }
        finally
        {
            ClearGame();
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ListGameSaves_MissingDirectory_ReturnsEmpty()
    {
        var dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Assert.Empty(SaveManager.ListGameSaves(dir));
    }

    /// <summary>
    /// The clear method is internal to the game assembly; reflection keeps the test project
    /// from needing InternalsVisibleTo just to reset static registry state.
    /// </summary>
    private static void ClearGame()
    {
        typeof(EntityInfrastructureManager)
            .GetMethod("ClearGame", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, null);
    }
}