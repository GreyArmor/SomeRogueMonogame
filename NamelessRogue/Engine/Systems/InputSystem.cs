using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using NamelessRogue.Engine.Abstraction;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Input;
using NamelessRogue.shell;
using Keys = Microsoft.Xna.Framework.Input.Keys;

namespace NamelessRogue.Engine.Systems
{

    enum DelayState
    {
        FirstDelay,
        SecondDelay,
        ThirdDelay,     
    }
    /// <summary>
    /// The single input system shared by all contexts (one instance lives in
    /// ContextFactory.GetInputSystem). Each context owns its own
    /// IKeyIntentTraslator (GameContext.KeyIntentTranslator), which is read from
    /// the current context every frame; key tracking state (held keys, repeat
    /// delay) is preserved across context switches.
    /// </summary>
    public class InputSystem : BaseSystem
    {

        private readonly NamelessGame namelessGame;

        public InputSystem(NamelessGame namelessGame)
        {
            this.namelessGame = namelessGame;
            namelessGame.Window.TextInput += WindowOnTextInput;
            namelessGame.Window.KeyDown += Window_KeyDown;
            Signature.Add(typeof(InputComponent));
            Signature.Add(typeof(InputReceiver));
        }

        private void Window_KeyDown(object sender, InputKeyEventArgs e)
        {
            if (!namelessGame.CurrentContext.Systems.Contains(this))
            {
                return;
            }
        }

        long currentgmatime = 0;
        private long previousGametimeForMove = 0;

        private int firstDelayTime = 0;
        private int secondDelayTime = 300;
        private int thirdDelayTime = 100;
        private int noDelayTime = 48;
        DelayState delayState = DelayState.FirstDelay;

        int inputsTimeLimit = 30;

        private char lastCommand = Char.MinValue;
        private KeyboardState lastState;
        private Keys[] lastKeys = Array.Empty<Keys>();
        int delayTime = 0;
        public override HashSet<Type> Signature { get; } = new HashSet<Type>();

        public override void Update(GameTime gameTime, NamelessGame namelessGame)
        {
            //firstDelayTime = 0;
            //secondDelayTime = 300;
            //thirdDelayTime = 100;     
            //noDelayTime = 48;
            var context = namelessGame.CurrentContext;

            lastState = Keyboard.GetState();
            var newKeys = lastState.GetPressedKeys();

            if (lastState.GetPressedKeyCount() == 0)
            {
                lastKeys = lastState.GetPressedKeys();
                delayState = DelayState.FirstDelay;
                delayTime = firstDelayTime;
                return;
            }

            // Keys newly pressed since the previous frame translate immediately, so a
            // quick tap (e.g. shift+> for stairs) fires on the first press instead of
            // waiting for the repeat-delay window; the window only throttles held keys.
            bool freshPress = newKeys.Any(key => !lastKeys.Contains(key));

            if (!freshPress && delayState>DelayState.ThirdDelay)
            {
                delayTime = noDelayTime;
            }

            lastKeys = lastState.GetPressedKeys();

            InputComponent inputComponent = namelessGame.InputEntity.GetComponentOfType<InputComponent>();
            var diffrence = gameTime.TotalGameTime.TotalMilliseconds - previousGametimeForMove;
            if (diffrence > delayTime || freshPress)
            {
               // Debug.WriteLine("diff:" + diffrence);
                inputComponent.IsDelayed = false;
                previousGametimeForMove = (long)gameTime.TotalGameTime.TotalMilliseconds;

                var translator = context.KeyIntentTranslator;
                if (inputComponent != null && translator != null)
                {
                    inputComponent.Intents.AddRange(translator.Translate(lastKeys, lastCommand, Mouse.GetState()));
                    lastCommand = Char.MinValue;
                }

                if (freshPress)
                {
                    delayState = DelayState.FirstDelay;
                }
                delayState++;

                switch (delayState)
                {
                    case DelayState.FirstDelay:
                        delayTime = firstDelayTime;
                        break;
                    case DelayState.SecondDelay:
                        delayTime = secondDelayTime;
                        break;
                    case DelayState.ThirdDelay:
                        delayTime = thirdDelayTime;
                        break;
                    default:
                        delayTime = noDelayTime;
                        break;
                }

            }
            else
            {
                inputComponent.IsDelayed = true;
            }
    

           // Debug.WriteLine(delayState);
            lastState = (default);

        }

        private void WindowOnTextInput(object sender, TextInputEventArgs e)
        {
            if (!namelessGame.CurrentContext.Systems.Contains(this))
            {
                return;
            }

            lastCommand = e.Character;
            lastState = Keyboard.GetState();
        }
    }
}
