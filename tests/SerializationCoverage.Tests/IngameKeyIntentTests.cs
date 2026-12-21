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

    static IngameKeyIntentTraslator CreateTranslatorFromTempSet(string setXml)
    {
        InputMappingsLibrary.ClearData();
        var path = Path.GetTempFileName();
        File.WriteAllText(path,
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<InputMappings>\n" + setXml + "\n</InputMappings>");
        InputMappingsLibrary.LoadData(path);
        File.Delete(path);
        return new IngameKeyIntentTraslator("ComboTest");
    }

    [Fact]
    public void Combination_OverridesSingleKey_AndAbsorbsIt()
    {
        var translator = CreateTranslatorFromTempSet(
            "  <MappingSet name=\"ComboTest\">\n" +
            "    <Binding key=\"W\" intent=\"MoveUp\" />\n" +
            "    <Binding keys=\"LeftControl W\" intent=\"Fire\" />\n" +
            "  </MappingSet>");

        var combo = translator.Translate(new[] { Keys.LeftControl, Keys.W }, char.MinValue, default(MouseState));

        Assert.Contains(combo, intent => intent.Intention == IntentEnum.Fire);
        Assert.DoesNotContain(combo, intent => intent.Intention == IntentEnum.MoveUp);

        var single = translator.Translate(new[] { Keys.W }, char.MinValue, default(MouseState));
        Assert.Contains(single, intent => intent.Intention == IntentEnum.MoveUp);
    }

    [Fact]
    public void UnconfiguredKeyCombination_ProducesNoIntents()
    {
        var translator = CreateTranslator();

        var diagonals = translator.Translate(new[] { Keys.NumPad7, Keys.NumPad9 }, char.MinValue, default(MouseState));
        var wasd = translator.Translate(new[] { Keys.W, Keys.D }, char.MinValue, default(MouseState));

        Assert.Empty(diagonals);
        Assert.Empty(wasd);
    }

    [Fact]
    public void ConfiguredCombinationWithExtraHeldKey_ProducesNoIntents()
    {
        var translator = CreateTranslatorFromTempSet(
            "  <MappingSet name=\"ComboTest\">\n" +
            "    <Binding key=\"W\" intent=\"MoveUp\" />\n" +
            "    <Binding keys=\"LeftControl W\" intent=\"Fire\" />\n" +
            "  </MappingSet>");

        var intents = translator.Translate(new[] { Keys.LeftControl, Keys.W, Keys.D }, char.MinValue, default(MouseState));

        Assert.Empty(intents);
    }

    [Fact]
    public void Combination_DoesNotFire_WhenOnlyPartOfKeysHeld()
    {
        var translator = CreateTranslatorFromTempSet(
            "  <MappingSet name=\"ComboTest\">\n" +
            "    <Binding key=\"W\" intent=\"MoveUp\" />\n" +
            "    <Binding keys=\"LeftControl W\" intent=\"Fire\" />\n" +
            "  </MappingSet>");

        var intents = translator.Translate(new[] { Keys.LeftControl }, char.MinValue, default(MouseState));

        Assert.DoesNotContain(intents, intent => intent.Intention == IntentEnum.Fire);
        Assert.DoesNotContain(intents, intent => intent.Intention == IntentEnum.MoveUp);
    }
}