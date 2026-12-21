using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework.Input;
using NamelessRogue.Engine.Factories;

namespace NamelessRogue.Engine.Input
{
    /// <summary>
    /// Base translator that maps key presses to intents using bindings loaded from
    /// the input mappings config file (see InputMappingsLibrary). One intent is
    /// produced per pressed key, matching the behavior of the hardcoded translators.
    /// </summary>
    public abstract class ConfigurableKeyIntentTraslator : IKeyIntentTraslator
    {
        private readonly List<IntentBinding> bindings;

        protected ConfigurableKeyIntentTraslator(string setName)
        {
            bindings = InputMappingsLibrary.GetSet(setName);
        }

        public virtual List<Intent> Translate(Keys[] keyCodes, char lastCommand, MouseState mouseState)
        {
            List<Intent> result = new List<Intent>();
            for (int i = 0; i < keyCodes.Length; i++)
            {
                var intent = new Intent(keyCodes.ToList(), lastCommand);
                result.Add(intent);
                var intention = InputMappingsLibrary.Resolve(bindings, keyCodes[i], lastCommand);
                if (intention.HasValue)
                {
                    intent.Intention = intention.Value;
                }
            }
            return result;
        }
    }
}