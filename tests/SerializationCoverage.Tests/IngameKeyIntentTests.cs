using System;
using System.IO;
using Microsoft.Xna.Framework.Input;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Input;
using Xunit;

namespace SerializationCoverage.Tests;

/// <summary>
/// Regression tests for the in-game key mapping. The Backspace key must route to the
/// temporary "unload game instance / return to main menu" intent so that the game can
/// schedule UnloadGameInstance from its update loop.
/// </summary>
public class IngameKeyIntentTests
{
    static IngameKeyIntentTraslator CreateTranslator()
    {
        InputMappingsLibrary.ClearData();
        InputMappingsLibrary.LoadData(Path.Combine(AppContext.BaseDirectory, "Content", "InputMappings", "InputMappings.xml"));
        return new IngameKeyIntentTraslator("Ingame");
    }

    [Fact]
    public void BackKey_TranslatesToReturnToMainMenu()
    {
        var translator = CreateTranslator();

        var intents = translator.Translate(new[] { Keys.Back }, char.MinValue, default(MouseState));

        Assert.Contains(intents, intent => intent.Intention == IntentEnum.ReturnToMainMenu);
    }

    [Fact]
    public void ExistingBindings_StillMapUnchanged()
    {
        var translator = CreateTranslator();

        var intents = translator.Translate(new[] { Keys.F9 }, char.MinValue, default(MouseState));

        Assert.Contains(intents, intent => intent.Intention == IntentEnum.Quickload);
        Assert.DoesNotContain(intents, intent => intent.Intention == IntentEnum.ReturnToMainMenu);
    }

    [Fact]
    public void CharacterGatedBindings_ResolveByKeystrokeCharacter()
    {
        var translator = CreateTranslator();

        var zoomOut = translator.Translate(new[] { Keys.Z }, 'z', default(MouseState));
        var zoomIn = translator.Translate(new[] { Keys.Z }, 'Z', default(MouseState));

        Assert.Contains(zoomOut, intent => intent.Intention == IntentEnum.ZoomOut);
        Assert.DoesNotContain(zoomOut, intent => intent.Intention == IntentEnum.ZoomIn);
        Assert.Contains(zoomIn, intent => intent.Intention == IntentEnum.ZoomIn);
        Assert.DoesNotContain(zoomIn, intent => intent.Intention == IntentEnum.ZoomOut);
    }
}