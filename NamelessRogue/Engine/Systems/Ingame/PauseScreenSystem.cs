using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Serialization;
using NamelessRogue.Engine.UI;
using NamelessRogue.Engine.UI.GumScreens.Commands.MainMenu;
using NamelessRogue.shell;

namespace NamelessRogue.Engine.Systems.Ingame
{
    /// <summary>
    /// Drives the pause menu: Resume returns to the frozen Ingame context, Save
    /// quick-saves to the default slot (same path as the Quicksave intent),
    /// Load/Keybindings/Settings open the existing screens with the pause menu as
    /// their return context, and Quit quick-saves then returns to the main menu.
    /// </summary>
    public class PauseScreenSystem : BaseSystem
    {
        readonly PauseScreenViewModel viewModel;

        public PauseScreenSystem(PauseScreenViewModel viewModel)
        {
            this.viewModel = viewModel;
        }

        public override HashSet<Type> Signature { get; } = new HashSet<Type>();

        public override void Update(GameTime gameTime, NamelessGame namelessGame)
        {
            while (namelessGame.Commander.DequeueCommand(out PauseScreenResumeCommand _))
            {
                namelessGame.ContextToSwitch = ContextFactory.GetIngameContext(namelessGame);
            }

            while (namelessGame.Commander.DequeueCommand(out PauseScreenSaveCommand _))
            {
                SaveManager.SaveGame(SaveManager.CurrentDefaultSavePath + "\\test", namelessGame.CurrentGame);
                viewModel.ShowStatus("Game saved.");
            }

            while (namelessGame.Commander.DequeueCommand(out PauseScreenLoadCommand _))
            {
                ContextFactory.PendingReturnContext = ContextFactory.GetPauseContext(namelessGame);
                namelessGame.ContextToSwitch = ContextFactory.GetLoadGameScreenContext(namelessGame);
            }

            while (namelessGame.Commander.DequeueCommand(out PauseScreenKeyBindingsCommand _))
            {
                ContextFactory.PendingReturnContext = ContextFactory.GetPauseContext(namelessGame);
                namelessGame.ContextToSwitch = ContextFactory.GetKeyBindingEditorContext(namelessGame);
            }

            while (namelessGame.Commander.DequeueCommand(out PauseScreenSettingsCommand _))
            {
                ContextFactory.PendingReturnContext = ContextFactory.GetPauseContext(namelessGame);
                namelessGame.ContextToSwitch = ContextFactory.GetOptionsScreenContext(namelessGame);
            }

            while (namelessGame.Commander.DequeueCommand(out PauseScreenQuitCommand _))
            {
                // Quit quick-saves to the default slot, then returns to the main menu.
                SaveManager.SaveGame(SaveManager.CurrentDefaultSavePath + "\\test", namelessGame.CurrentGame);
                ContextFactory.PendingReturnContext = null;
                namelessGame.ContextToSwitch = ContextFactory.GetMainMenuContext(namelessGame);
            }
        }
    }
}