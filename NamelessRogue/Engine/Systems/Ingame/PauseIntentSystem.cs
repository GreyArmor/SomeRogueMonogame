using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Input;
using NamelessRogue.shell;

namespace NamelessRogue.Engine.Systems.Ingame
{
    /// <summary>
    /// Drives the pause menu: Esc closes the menu (toggling back to Ingame), all
    /// other intents are ignored. The pause context uses the shared InputSystem
    /// with its own "Pause" binding set (see ContextFactory.GetPauseContext):
    /// key tracking carries over from the context that opened the menu, so the
    /// still-held Esc is not a fresh press. Swallow the initiating Escape until
    /// the key is released (WeaponTargetingIntentSystem pattern) so a held Esc
    /// does not immediately close the menu again.
    /// </summary>
    public class PauseIntentSystem : BaseSystem
    {
        public PauseIntentSystem()
        {
            Signature = new HashSet<Type>();
            Signature.Add(typeof(InputComponent));
        }

        public override HashSet<Type> Signature { get; }
        public override void Update(GameTime gameTime, NamelessGame namelessGame)
        {
            if (!namelessGame.IsActive) { return; }
            InputComponent inputComponent = namelessGame.InputEntity.GetComponentOfType<InputComponent>();
            if (inputComponent != null && !inputComponent.IsDelayed)
            {
                foreach (Intent intent in inputComponent.Intents)
                {

                    if (intent.Intention == IntentEnum.Escape)
                    {
                        namelessGame.ContextToSwitch = ContextFactory.GetIngameContext(namelessGame);
                    }
                }
                inputComponent.Intents.Clear();
            }
        }
    }
}