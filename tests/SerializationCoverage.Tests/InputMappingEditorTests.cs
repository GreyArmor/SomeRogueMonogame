using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework.Input;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Input;
using Xunit;

namespace SerializationCoverage.Tests;

/// <summary>
/// Regression tests for the key-binding editor persistence layer: mutating bindings,
/// conflict detection, default restore, and round-tripping the sets back to XML.
/// </summary>
public class InputMappingEditorTests
{
    static string ContentPath => Path.Combine(AppContext.BaseDirectory, "Content", "InputMappings", "InputMappings.xml");

    static void LoadContent()
    {
        InputMappingsLibrary.ClearData();
        InputMappingsLibrary.LoadData(ContentPath);
    }

    [Fact]
    public void SetBinding_ReplacesEveryExistingBindingForThatIntent()
    {
        LoadContent();

        // Ingame already maps several keys (Up, W, NumPad8) to MoveUp.
        InputMappingsLibrary.SetBinding("Ingame", IntentEnum.MoveUp, new[] { Keys.J });

        var moveUp = InputMappingsLibrary.GetSet("Ingame")
            .Where(b => b.Intention == IntentEnum.MoveUp)
            .ToList();

        Assert.Single(moveUp);
        Assert.Equal(Keys.J, moveUp[0].Keys[0]);
    }

    [Fact]
    public void FindConflict_DetectsKeyAlreadyUsedByAnotherIntent()
    {
        LoadContent();

        // W is already bound to MoveUp; binding it to SkipTurn should conflict.
        var conflict = InputMappingsLibrary.FindConflict("Ingame", IntentEnum.SkipTurn, new[] { Keys.W });

        Assert.NotNull(conflict);
        Assert.Equal(IntentEnum.MoveUp, conflict.Intention);
    }

    [Fact]
    public void RestoreDefaults_RevertsMutation()
    {
        LoadContent();
        InputMappingsLibrary.CaptureDefaults();

        InputMappingsLibrary.SetBinding("Ingame", IntentEnum.MoveUp, new[] { Keys.J });
        InputMappingsLibrary.RestoreDefaults();

        var moveUp = InputMappingsLibrary.GetSet("Ingame")
            .Where(b => b.Intention == IntentEnum.MoveUp)
            .Select(b => b.Keys[0])
            .ToList();

        Assert.Contains(Keys.W, moveUp);
        Assert.DoesNotContain(Keys.J, moveUp);
    }

    [Fact]
    public void Save_ThenReload_PreservesRebindAndOtherSets()
    {
        LoadContent();

        InputMappingsLibrary.SetBinding("Ingame", IntentEnum.MoveUp, new[] { Keys.J });
        var temp = Path.GetTempFileName();
        try
        {
            InputMappingsLibrary.Save(temp);

            InputMappingsLibrary.ClearData();
            InputMappingsLibrary.LoadData(temp);

            var moveUp = InputMappingsLibrary.GetSet("Ingame")
                .Where(b => b.Intention == IntentEnum.MoveUp)
                .Select(b => b.Keys[0])
                .ToList();
            Assert.Equal(new[] { Keys.J }, moveUp);

            // Untouched set survives the round trip.
            Assert.Contains(InputMappingsLibrary.GetSet("Inventory"),
                b => b.Intention == IntentEnum.Escape);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}