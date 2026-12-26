using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

using NamelessRogue.Engine.Abstraction;
using NamelessRogue.Engine.Components.AI.NonPlayerCharacter;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Components.Status;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.shell;

namespace NamelessRogue.Engine.Systems.Ingame
{
    public enum TargetingState
    {
        NotTargeting,
        Targeting
    }
    public class TargetingSystem : BaseSystem
    {
        public static TargetingState State { get; set; } = TargetingState.NotTargeting;
     
        public override HashSet<Type> Signature { get; } = new HashSet<Type>() { typeof(AIControlled) };

        Entity AttachedTarget { get; set; }
        bool IsAttached { get; set; }

        public override void Update(GameTime gameTime, NamelessGame namelessGame)
        {
            var targeter = namelessGame.TargeterEntity.GetComponentOfType<TergeterComponent>();
            while (namelessGame.Commander.DequeueCommand(out StartTargetingCommand command))
            {
                if (State == TargetingState.NotTargeting)
                {
                    var playerEntity = namelessGame.PlayerEntity;
                    State = TargetingState.Targeting;
                    targeter.TabulationIndex = 0;
                    IsAttached = false;
                    AttachedTarget = null;
                    InputReceiver receiver = new InputReceiver();

                    Entity cursorEntity = namelessGame.CursorEntity;

                    var playerReceiver = playerEntity.GetComponentOfType<InputReceiver>();
                    playerEntity.RemoveComponentOfType<InputReceiver>();

                    if (playerReceiver != null)
                    {
                        cursorEntity.AddComponent(receiver);
                        Drawable cursorDrawable = cursorEntity.GetComponentOfType<Drawable>();
                        cursorDrawable.Visible = true;
                        Position cursorPosition = cursorEntity.GetComponentOfType<Position>();
                        Position playerPosition = playerEntity.GetComponentOfType<Position>();
                        targeter.CurrentTargetingRange = command.Range;
                        namelessGame.FollowedByCameraEntity = cursorEntity;
                        playerEntity.RemoveComponent(playerReceiver);

                        switch (command.TargetingMode)
                        {
                            case TargetingMode.Enemies:
                                List<Entity> hostileEntities = new List<Entity>();
                                foreach (var npc in RegisteredEntities)
                                {
                                    var aiControlled = npc.GetComponentOfType<AIControlled>();
                                    var position = npc.GetComponentOfType<Position>();
                                    var tile = namelessGame.WorldProvider.GetTile(position.X, position.Y, position.Z);
                                    var dead = npc.GetComponentOfType<Dead>();

                                    var distance = (position.Point - playerPosition.Point).Length();
                                    if (dead == null && aiControlled.Affinity == Affinity.Hostile && tile.IsVisible && distance<=command.Range)
                                    {
                                        hostileEntities.Add(npc);
                                    }
                                }

                                hostileEntities = hostileEntities.OrderBy(entity => (entity.GetComponentOfType<Position>().Point - playerPosition.Point).Length()).ToList();

                                targeter.Targets.AddRange(hostileEntities);
                                break;
                            case TargetingMode.Friends:
                                //TODO: copypaste, can be steamlined with proper filtering;
                                List<Entity> friendlyEntities = new List<Entity>();
                                foreach (var npc in RegisteredEntities)
                                {
                                    var aiControlled = npc.GetComponentOfType<AIControlled>();
                                    var position = npc.GetComponentOfType<Position>();
                                    var tile = namelessGame.WorldProvider.GetTile(position.X, position.Y, position.Z);
                                    var dead = npc.GetComponentOfType<Dead>();
                                    var distance = (position.Point - playerPosition.Point).Length();
                                    if (dead == null && aiControlled.Affinity == Affinity.Hostile && tile.IsVisible && distance <= command.Range)
                                    {                                
                                        friendlyEntities.Add(npc);
                                    }
                                }

                                friendlyEntities = friendlyEntities.OrderBy(entity => (entity.GetComponentOfType<Position>().Point - playerPosition.Point).Length()).ToList();

                                targeter.Targets.AddRange(friendlyEntities);

                                break;
                            case TargetingMode.None:
                                break;
                        }


                        var initialTarget = targeter.CurrentTarget;
                        if (initialTarget != null)
                        {
                            var targetPosition = initialTarget.GetComponentOfType<Position>();
                            cursorPosition.Point = targetPosition.Point;
                        }
                        else
                        {
                            cursorPosition.Point = playerPosition.Point;
                        }
                    }
                }
            }

            while (namelessGame.Commander.DequeueCommand(out TabTargetingCommand command))
            {
                TabTargeting(namelessGame, targeter);
            }

            while (namelessGame.Commander.DequeueCommand(out EndTargetingCommand command))
            {
                if (State == TargetingState.Targeting)
                {
                    targeter.Targets.Clear();
                    targeter.TabulationIndex = 0;
                    IsAttached = false;
                    AttachedTarget = null;
                    var playerEntity = namelessGame.PlayerEntity;
                    State = TargetingState.NotTargeting;
                    InputReceiver receiver = new InputReceiver();
                    Entity cursorEntity = namelessGame.CursorEntity;
                    var playerReceiver = playerEntity.GetComponentOfType<InputReceiver>();
                    var cursorReceiver = namelessGame.CursorEntity.GetComponentOfType<InputReceiver>();
                    playerEntity.RemoveComponentOfType<InputReceiver>();
                    if (cursorReceiver != null)
                    {
                        playerEntity.AddComponent(receiver);
                        Drawable cursorDrawable = cursorEntity.GetComponentOfType<Drawable>();
                        cursorDrawable.Visible = false;
                        cursorEntity.RemoveComponent(cursorReceiver);
                        namelessGame.FollowedByCameraEntity = playerEntity;
                    }
                }
            }



            while (namelessGame.Commander.DequeueCommand(out DetachFromToTargetCommand command))
            {
                AttachedTarget = null;
                IsAttached = false;
            }

            while (namelessGame.Commander.DequeueCommand(out AttachToTargetCommand command))
            {
                var characterComponent = command.TileEntity.GetComponentOfType<Character>();
                if (characterComponent != null)
                {
                    AttachedTarget = command.TileEntity;
                    IsAttached = true;
                }
            }

            while (namelessGame.Commander.DequeueCommand(out RemoveFromTargetingAndSwitchTargetCommand command))
            {
                targeter.RemoveEntity(command.TileEntity);
                if(IsAttached)
                {
                    var nextTarget = targeter.CurrentTarget;
                    if (nextTarget == null)
                    {
                        AttachedTarget = null;
                        IsAttached = false;
                    }
                    else
                    {
                        AttachedTarget = nextTarget;
                    }
                }
            }


            if (IsAttached)
            {

                var isAttachedTargetDead = AttachedTarget.GetComponentOfType<Dead>()!=null;

                if(isAttachedTargetDead)
                {
                    TabTargeting(namelessGame, targeter);
                }

                Entity cursorEntity = namelessGame.CursorEntity;
                Position cursorPosition = cursorEntity.GetComponentOfType<Position>();
                
                var targetPosition = AttachedTarget.GetComponentOfType<Position>();
                if (cursorPosition.Point != targetPosition.Point)
                {
                    cursorPosition.Point = targetPosition.Point;
                }
            }
        }

        private void TabTargeting(NamelessGame namelessGame, TergeterComponent targeter)
        {
            if (targeter.Targets.Count > 0)
            {
                Entity cursorEntity = namelessGame.CursorEntity;
                Position cursorPosition = cursorEntity.GetComponentOfType<Position>();
                targeter.TabulationIndex++;
                if (targeter.TabulationIndex >= targeter.Targets.Count)
                {
                    targeter.TabulationIndex = 0;
                }
                var target = targeter.CurrentTarget;
                var targetPosition = target.GetComponentOfType<Position>();
                cursorPosition.Point = targetPosition.Point;
                this.AttachedTarget = target;
            }
        }
    }
}
