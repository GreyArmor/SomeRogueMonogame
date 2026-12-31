using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Components.Stats;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Input;
using NamelessRogue.shell;

namespace NamelessRogue.Engine.Systems.Ingame
{
    public class WeaponTargetingIntentSystem : BaseSystem
    {
        public WeaponTargetingIntentSystem()
        {
            Signature = new HashSet<Type>();
            Signature.Add(typeof(InputComponent));
        }

        public override HashSet<Type> Signature { get; }

        public List<IntentEnum> SingleKeyPressIntents { get; set; } = new List<IntentEnum>();

        // The key press that opened the targeting context must not also fire:
        // the shared InputSystem carries key tracking across the context switch,
        // so the still-held initiating key is not treated as a fresh press and
        // flows through the repeat-delay window. Swallow that initiating Fire and
        // wait for the key to be released before the next one counts.
        private bool swallowInitiatingFire = false;
        private bool sawInitiatingFire = false;
        private int framesSinceEnteringTargeting = 0;
        private TargetingState previousTargetingState = TargetingState.NotTargeting;

        public override void Update(GameTime gameTime, NamelessGame namelessGame)
        {
            if (!namelessGame.IsActive) { return; }

            if (TargetingSystem.State != previousTargetingState)
            {
                previousTargetingState = TargetingSystem.State;
                if (previousTargetingState == TargetingState.Targeting)
                {
                    swallowInitiatingFire = true;
                    sawInitiatingFire = false;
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

                    if (swallowInitiatingFire && intent.Intention == IntentEnum.Fire)
                    {
                        sawInitiatingFire = true;
                        continue;
                    }

                    Process(namelessGame, intent);
                }

                // Unblock once the initiating press is released (key gone), or if it
                // never reached this context at all (very quick tap).
                if (swallowInitiatingFire &&
                    ((sawInitiatingFire && !inputComponent.Intents.Any(x => x.Intention == IntentEnum.Fire)) ||
                     (!sawInitiatingFire && framesSinceEnteringTargeting > 2)))
                {
                    swallowInitiatingFire = false;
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
                case IntentEnum.Fire:
                    {

                        var stats = namelessGame.PlayerEntity.GetComponentOfType<ModifiersCollection>().Accumulator.GetComponentOfType<CharacterStats>();
                        var range = 0;
                        if (stats.WeaponStats.Any())
                        {
                            range = stats.WeaponStats.Min(x => x.Range);
                        }

                        Position cursorPosition = namelessGame.CursorEntity.GetComponentOfType<Position>();
                        Position playerPosition = namelessGame.PlayerEntity.GetComponentOfType<Position>();
                        var targeter = namelessGame.TargeterEntity.GetComponentOfType<TergeterComponent>();

                        var distance = (cursorPosition.Point - playerPosition.Point).Length();
                        if (targeter.CurrentTargetingRange >= distance)
                        {
                            FireWeaponCommand command = new FireWeaponCommand(namelessGame.PlayerEntity, cursorPosition.Point, true);
                            namelessGame.Commander.EnqueueCommand(command);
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