using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Input;
using NamelessRogue.shell;

namespace NamelessRogue.Engine.Systems.Ingame
{
    public class AbilityTargetingIntentSystem : BaseSystem
    {
        public int AbilityIndex { get; set; } = 0;

        public AbilityTargetingIntentSystem()
        {
            Signature = new HashSet<Type>();
            Signature.Add(typeof(InputComponent));
        }

        public override HashSet<Type> Signature { get; }

        public List<IntentEnum> SingleKeyPressIntents { get; set; } = new List<IntentEnum>();

        // The digit press that opened the targeting context must not also activate
        // the ability: swallow that initiating QuickBarPress and wait for the key to
        // be released before the next one counts.
        private bool swallowInitiatingPress = false;
        private bool sawInitiatingPress = false;
        private int framesSinceEnteringTargeting = 0;
        private TargetingState previousTargetingState = TargetingState.NotTargeting;

        public override void Update(GameTime gameTime, NamelessGame namelessGame)
        {
            if (!namelessGame.IsActive) { return; }

            while (namelessGame.Commander.DequeueCommand(out AbilityTargetingCommand command))
            {
                AbilityIndex = command.AbilityIndex;
            }

            if (TargetingSystem.State != previousTargetingState)
            {
                previousTargetingState = TargetingSystem.State;
                if (previousTargetingState == TargetingState.Targeting)
                {
                    swallowInitiatingPress = true;
                    sawInitiatingPress = false;
                    framesSinceEnteringTargeting = 0;
                }
            }
            framesSinceEnteringTargeting++;

            InputComponent inputComponent = namelessGame.InputEntity.GetComponentOfType<InputComponent>();
            if (inputComponent != null && !inputComponent.IsDelayed)
            {
                foreach (Intent intent in inputComponent.Intents)
                {
                    if (SingleKeyPressIntents.Contains(intent.Intention))
                    {
                        continue;
                    }

                    if (swallowInitiatingPress && intent.Intention == IntentEnum.QuickBarPress)
                    {
                        sawInitiatingPress = true;
                        continue;
                    }

                    Process(namelessGame, intent);
                }

                // Unblock once the initiating press is released (key gone), or if it
                // never reached this context at all (very quick tap).
                if (swallowInitiatingPress &&
                    ((sawInitiatingPress && !inputComponent.Intents.Any(x => x.Intention == IntentEnum.QuickBarPress)) ||
                     (!sawInitiatingPress && framesSinceEnteringTargeting > 2)))
                {
                    swallowInitiatingPress = false;
                }

                inputComponent.Intents.Clear();
            }

            if (inputComponent != null)
            {
                foreach (var intent in SingleKeyPressIntents.ToList())
                {
                    if (!inputComponent.Intents.Any(x => x.Intention == intent))
                    {
                        SingleKeyPressIntents.Remove(intent);
                    }
                }
            }
        }

        private void Process(NamelessGame namelessGame, Intent intent)
        {
            var playerEntity = namelessGame.PlayerEntity;
            switch (intent.Intention)
            {
                case IntentEnum.MoveUp:
                case IntentEnum.MoveDown:
                case IntentEnum.MoveLeft:
                case IntentEnum.MoveRight:
                case IntentEnum.MoveTopLeft:
                case IntentEnum.MoveTopRight:
                case IntentEnum.MoveBottomLeft:
                case IntentEnum.MoveBottomRight:
                case IntentEnum.MoveAscent:
                case IntentEnum.MoveDescent:
                    {
                        var cursorReceiver = namelessGame.CursorEntity.GetComponentOfType<InputReceiver>();

                        Entity entityToMove = null;

                        Position position = null;
                        if (cursorReceiver != null)
                        {
                            position = namelessGame.CursorEntity.GetComponentOfType<Position>();
                            entityToMove = namelessGame.CursorEntity;
                        }

                        MovementDirection newX =
                            intent.Intention == IntentEnum.MoveLeft || intent.Intention == IntentEnum.MoveBottomLeft ||
                            intent.Intention == IntentEnum.MoveTopLeft ? MovementDirection.Left :
                            intent.Intention == IntentEnum.MoveRight || intent.Intention == IntentEnum.MoveBottomRight ||
                            intent.Intention == IntentEnum.MoveTopRight ? MovementDirection.Right :
                            MovementDirection.None;
                        MovementDirection newY =
                            intent.Intention == IntentEnum.MoveDown || intent.Intention == IntentEnum.MoveBottomLeft ||
                            intent.Intention == IntentEnum.MoveBottomRight ? MovementDirection.Bottom :
                            intent.Intention == IntentEnum.MoveUp || intent.Intention == IntentEnum.MoveTopLeft ||
                            intent.Intention == IntentEnum.MoveTopRight ? MovementDirection.Top :
                           MovementDirection.None;

                        MovementDirection newZ = intent.Intention == IntentEnum.MoveAscent ? MovementDirection.Up :
                                   intent.Intention == IntentEnum.MoveDescent ? MovementDirection.Down : MovementDirection.None;

                        var directions = new List<MovementDirection>() { newX, newY, newZ };
                        directions.RemoveAll(x => x == MovementDirection.None);

                        var movementCommand = new CursorMovementCommand(directions);
                        namelessGame.Commander.EnqueueCommand(movementCommand);

                    }
                    break;
                case IntentEnum.ZoomIn:
                    var zoomCommand = new ZoomCommand(false);
                    namelessGame.Commander.EnqueueCommand(zoomCommand);
                    break;
                case IntentEnum.ZoomOut:
                    var zoomOutCommand = new ZoomCommand();
                    namelessGame.Commander.EnqueueCommand(zoomOutCommand);
                    break;
                case IntentEnum.MouseChanged:
                    break;
                case IntentEnum.QuickBarPress:
                    SingleKeyPressIntents.Add(IntentEnum.QuickBarPress);
                    var parsed = int.TryParse(intent.PressedChar.ToString(), out int abilityIndex);
                    if (parsed && abilityIndex == this.AbilityIndex)
                    {
                        //fall through explicitly, apparently this is how its done in c#;
                        goto case IntentEnum.Fire;
                    }
                    break;                  
                case IntentEnum.Fire:
                    {          
                        Position cursorPosition = namelessGame.CursorEntity.GetComponentOfType<Position>();
                        Position playerPosition = namelessGame.PlayerEntity.GetComponentOfType<Position>();
                        var targeter = namelessGame.TargeterEntity.GetComponentOfType<TergeterComponent>();

                        var distance = (cursorPosition.Point - playerPosition.Point).Length();

                        if (targeter.CurrentTargetingRange >= distance)
                        {
                            var abilityBinder = playerEntity.GetComponentOfType<AbilityBinder>();
                            var ability = abilityBinder.AbilityBindings[AbilityIndex];
                            var activateAbility = new ActivateTargetedAbilityCommand(playerEntity, ability);
                            namelessGame.Commander.EnqueueCommand(activateAbility);

                            if (TargetingSystem.State == TargetingState.Targeting)
                            {
                                var endTargetingCommand = new EndTargetingCommand();
                                namelessGame.Commander.EnqueueCommand(endTargetingCommand);
                            }

                            namelessGame.ContextToSwitch = ContextFactory.GetIngameContext(namelessGame);

                            SingleKeyPressIntents.Add(IntentEnum.Fire);
                        }
                    }
                    break;
                case IntentEnum.Escape:
                    {
                        if (TargetingSystem.State == TargetingState.Targeting)
                        {
                            var endTargetingCommand = new EndTargetingCommand();
                            namelessGame.Commander.EnqueueCommand(endTargetingCommand);
                        }

                        namelessGame.ContextToSwitch = ContextFactory.GetIngameContext(namelessGame);
                    }
                    break;
                case IntentEnum.SwitchTarget:
                    {
                        if (TargetingSystem.State == TargetingState.Targeting)
                        {
                            var tabCommand = new TabTargetingCommand();
                            namelessGame.Commander.EnqueueCommand(tabCommand);
                        }
                    }
                    break;
                default:
                    break;
            }
        }
    }
}