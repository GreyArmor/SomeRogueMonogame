using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using NamelessRogue.Engine.Context;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Systems;
using NamelessRogue.Engine.UI;
using NamelessRogue.Engine.UI.GumScreens.Commands.MainMenu;
using NamelessRogue.shell;

namespace NamelessRogue.Engine.Systems.Ingame
{
    /// <summary>
    /// Drives the key-binding editor: polls raw keyboard state while an action is
    /// listening, applies the captured key as a rebind (or cancels on Esc), and
    /// handles the back-to-main-menu command queued by the screen's Back button.
    /// </summary>
    public class KeyBindingEditorSystem : BaseSystem
    {
        readonly KeyBindingEditorViewModel viewModel;
        Keys[] lastPressed = Array.Empty<Keys>();

        public KeyBindingEditorSystem(KeyBindingEditorViewModel viewModel)
        {
            this.viewModel = viewModel;
        }

        public override HashSet<Type> Signature { get; } = new HashSet<Type>();

        public override void Update(GameTime gameTime, NamelessGame namelessGame)
        {
            while (namelessGame.Commander.DequeueCommand(out KeyBindingEditorBackCommand _))
            {
                namelessGame.ContextToSwitch = ResolveBackContext(namelessGame);
            }

            var pressed = Keyboard.GetState().GetPressedKeys();
            var fresh = pressed.Where(key => !lastPressed.Contains(key)).ToArray();
            lastPressed = pressed;

            if (fresh.Length == 0)
            {
                return;
            }

            if (fresh.Contains(Keys.Escape))
            {
                if (viewModel.IsListening)
                {
                    viewModel.CancelListening();
                }
                else
                {
                    namelessGame.ContextToSwitch = ResolveBackContext(namelessGame);
                }
                return;
            }

            if (viewModel.IsListening)
            {
                var key = fresh.FirstOrDefault(candidate => !IsModifier(candidate));
                if (key != Keys.None)
                {
                    viewModel.ApplyRebind(key);
                }
            }
        }

        static bool IsModifier(Keys key) =>
            key is Keys.LeftControl or Keys.RightControl
                or Keys.LeftShift or Keys.RightShift
                or Keys.LeftAlt or Keys.RightAlt;

        /// <summary>
        /// Back/Esc returns to the pause menu when the editor was opened from it,
        /// otherwise to the main menu.
        /// </summary>
        static GameContext ResolveBackContext(NamelessGame namelessGame)
        {
            var returnContext = ContextFactory.PendingReturnContext;
            ContextFactory.PendingReturnContext = null;
            return returnContext ?? ContextFactory.GetMainMenuContext(namelessGame);
        }
    }
}