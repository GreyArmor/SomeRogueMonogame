using Microsoft.Xna.Framework.Input;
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
    [Fact]
    public void BackKey_TranslatesToReturnToMainMenu()
    {
        var translator = new IngameKeyIntentTraslator();

        var intents = translator.Translate(new[] { Keys.Back }, char.MinValue, default(MouseState));

        Assert.Contains(intents, intent => intent.Intention == IntentEnum.ReturnToMainMenu);
    }

    [Fact]
    public void ExistingBindings_StillMapUnchanged()
    {
        var translator = new IngameKeyIntentTraslator();

        var intents = translator.Translate(new[] { Keys.F9 }, char.MinValue, default(MouseState));

        Assert.Contains(intents, intent => intent.Intention == IntentEnum.Quickload);
        Assert.DoesNotContain(intents, intent => intent.Intention == IntentEnum.ReturnToMainMenu);
    }
}