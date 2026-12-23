using NamelessRogue.Engine.Abstraction;
using NamelessRogue.Engine.Components.AI.NonPlayerCharacter;
using NamelessRogue.Engine.Components.AI.Pathfinder;
using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Utility;
using NamelessRogue.shell;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace NamelessRogue.Engine.Systems.Ingame
{
	public class PedestrianAiProcessor
    {
        public void ProcessPedestrianAi(Entity entity, NamelessGame game)
        {
            var flowMoveComponent = entity.GetComponentOfType<FlowMoveComponent>();
            if (flowMoveComponent != null)
            {
                if (pedestrianAiStateActions.TryGetValue(flowMoveComponent.CurrentState, out var action))
                {
                    action(entity, flowMoveComponent, game);
                }
                else
                {
                }
            }
        }
        Dictionary<PedestrianAiState, Action<Entity, FlowMoveComponent, NamelessGame>> pedestrianAiStateActions = new Dictionary<PedestrianAiState, Action<Entity, FlowMoveComponent, NamelessGame>>()
        {
            { PedestrianAiState.Start, HandleStartState },
            { PedestrianAiState.Wait, HandleWaitState },
            { PedestrianAiState.Move, HandleMoveState },
            { PedestrianAiState.WaitForCrossing, HandleWaitForCrossingState },
            { PedestrianAiState.CrossingMove, HandleCrossingMoveState },
            { PedestrianAiState.Finished, HandleFinishedState }
        };

		private static void HandleStartState(Entity entity, FlowMoveComponent flowMoveComponent, NamelessGame game)
		{
			flowMoveComponent.Log += "start->";
			var entityPos = entity.GetComponentOfType<Position>().Point;
			var chunkPos = new Vector3Int(entityPos.X / Constants.ChunkSize, entityPos.Y / Constants.ChunkSize, 0);
			var closestLocation = game.MacroNavigator.Locations.Where(l => l.BoundingBox.IsPointInside(entityPos.X, entityPos.Y)).
									 FirstOrDefault(x => x.InternalNodes.Any());

			if (closestLocation == null || closestLocation.InternalNodes.Count == 0)
			{
				entity.RemoveComponentOfType<AIControlled>();
				return;
			}
			var waypoints = closestLocation.InternalNodes;

			flowMoveComponent.SetCurrentMacroNode(waypoints.ToList()[Random.Shared.Next(waypoints.Count)]);			

			CalcultePath(flowMoveComponent);

			flowMoveComponent.CurrentState = PedestrianAiState.Move;
			

		}

		private static void CalcultePath(FlowMoveComponent flowMoveComponent)
		{
			var closestWaypoint = flowMoveComponent.CurrentMacroNode;

			if (flowMoveComponent.CurrentMacroNode.IsCrossingNode())
			{
				var closestWaypointRealityPosition = closestWaypoint.RealityPosition;
				var nextCrossingConnection = closestWaypoint.GetCrossingConnections().FirstOrDefault();
				var pathChain = new List<int>() { closestWaypoint.LocationPathId, nextCrossingConnection.PathId };
				var nodeChain = new List<MacroNode>() { closestWaypoint, nextCrossingConnection.Node };
				flowMoveComponent.To = closestWaypoint.RealityPosition.ToPoint();
				flowMoveComponent.PathChain = pathChain;
				flowMoveComponent.NodeChain = nodeChain;
				flowMoveComponent.CurrentPathIndex = 0;
			}
			else
			{
				var pathId = closestWaypoint.LocationPathId;
				if (pathId > -1)
				{
					flowMoveComponent.To = closestWaypoint.RealityPosition.ToPoint();
					flowMoveComponent.PathChain = new List<int>() { pathId };
					flowMoveComponent.NodeChain = new List<MacroNode>() { closestWaypoint };	
					flowMoveComponent.CurrentPathIndex = 0;
				}
				else
				{
					// No usable path for this waypoint; drop stale chains so the pedestrian
					// finishes the leg instead of walking dead path ids.
					flowMoveComponent.To = closestWaypoint.RealityPosition.ToPoint();
					flowMoveComponent.PathChain = new List<int>();
					flowMoveComponent.NodeChain = new List<MacroNode>() { closestWaypoint };
				}
			}
		}

		/// <summary>
		/// Rebuilds pedestrian path chains after the macro graph was rebuilt on load, when every
		/// precalculated path id is stale. Resolves each pedestrian's persisted anchor node
		/// (location id + node position + type) against the fresh graph and re-derives chains with
		/// the same rules as runtime path computation.
		/// </summary>
		internal static void RebuildPedestrianPaths(NamelessGame namelessGame)
		{
			var navigator = namelessGame.MacroNavigator;
			if (navigator == null || !navigator.Locations.Any())
				return;

			foreach (var entity in namelessGame.GetEntitiesByComponentClass<FlowMoveComponent>())
			{
				var flow = entity.GetComponentOfType<FlowMoveComponent>();
				if (flow.CurrentState != PedestrianAiState.Move &&
					flow.CurrentState != PedestrianAiState.WaitForCrossing &&
					flow.CurrentState != PedestrianAiState.CrossingMove)
					continue;

				var node = ResolveSavedNode(navigator, flow, entity.GetComponentOfType<Position>()?.Point);
				if (node == null)
				{
					entity.RemoveComponentOfType<AIControlled>();
					continue;
				}

				flow.SetCurrentMacroNode(node);
				CalcultePath(flow);
				// Saved mid-path progress indexes stale path ids; restart the leg from scratch.
				flow.CurrentPathIndex = 0;

				if (flow.CurrentState == PedestrianAiState.WaitForCrossing &&
					flow.NodeChain.All(n => !n.IsCrossingNode()))
					flow.CurrentState = PedestrianAiState.Move;
			}
		}

		/// <summary>
		/// Resolves a pedestrian's persisted anchor node against the current navigation graph:
		/// prefers an exact match (location id, node type, position) and falls back to the node
		/// closest to the destination within the location containing the pedestrian. Returns null
		/// when neither resolution succeeds.
		/// </summary>
		public static MacroNode ResolveSavedNode(MacroNavigator navigator, FlowMoveComponent flow, Vector3Int? entityPosition)
		{
			if (!string.IsNullOrEmpty(flow.AnchorLocationId))
			{
				var location = navigator.Locations.FirstOrDefault(l => l.Id == flow.AnchorLocationId);
				if (location != null)
				{
					var anchored = location.InternalNodes
						.Where(n => n.Type == flow.AnchorNodeType)
						.OrderBy(n => Vector3Int.Distance(n.RealityPosition, flow.AnchorNodePosition))
						.FirstOrDefault();
					if (anchored != null)
						return anchored;
				}

            }

			if (entityPosition == null)
				return null;

			var containing = navigator.Locations
				.Where(l => l.BoundingBox.IsPointInside(entityPosition.Value.X, entityPosition.Value.Y))
				.FirstOrDefault(x => x.InternalNodes.Any());
			if (containing == null)
				return null;

			var destination = new Vector3Int(flow.To.X, flow.To.Y, 0);
			return containing.InternalNodes
				.OrderBy(n => Vector3Int.Distance(n.RealityPosition, destination))
				.FirstOrDefault();
		}

		private static void HandleFinishedState(Entity entity, FlowMoveComponent flowMoveComponent, NamelessGame game)
        {
			flowMoveComponent.Log += "finished->";
			var entityPos = entity.GetComponentOfType<Position>().Point;
			var chunkPos = new Vector3Int(entityPos.X / Constants.ChunkSize, entityPos.Y / Constants.ChunkSize, 0);
			var closestLocation = game.MacroNavigator.Locations.Where(l => l.BoundingBox.IsPointInside(entityPos.X, entityPos.Y)).
									 FirstOrDefault(x => x.InternalNodes.Any());

			if (closestLocation == null || closestLocation.InternalNodes.Count == 0)
			{
				entity.RemoveComponentOfType<AIControlled>();
				return;
			}
			var waypoints = closestLocation.InternalNodes;

			flowMoveComponent.SetCurrentMacroNode(waypoints.ToList()[Random.Shared.Next(waypoints.Count)]);

			CalcultePath(flowMoveComponent);

			flowMoveComponent.CurrentState = PedestrianAiState.Move;
		}

        private static void HandleCrossingMoveState(Entity entity, FlowMoveComponent flowMoveComponent, NamelessGame game)
        {
			flowMoveComponent.Log += "crossingmove->";
			var entityPos = entity.GetComponentOfType<Position>().Point;
			try
			{
				var hasNext = game.PathfindingController.GetNextPoint(flowMoveComponent.PathId, entityPos.ToPoint(), out Microsoft.Xna.Framework.Point? nextPoint);
				if (hasNext && nextPoint.HasValue)
				{
					if (flowMoveComponent.To == nextPoint.Value)
					{
						flowMoveComponent.CurrentPathIndex++;
						if (flowMoveComponent.PathId == -1)
						{
							flowMoveComponent.CurrentState = PedestrianAiState.Finished;
							flowMoveComponent.SetCurrentMacroNode(null);
						}
						else
						{
							flowMoveComponent.To = game.PathfindingController.GetPathEndPoint(flowMoveComponent.PathChain[flowMoveComponent.CurrentPathIndex]);

							if (flowMoveComponent.NodeChain[flowMoveComponent.CurrentPathIndex].IsCrossingNode())
							{
								flowMoveComponent.CurrentState = PedestrianAiState.CrossingMove;
							}
							else
							{
								flowMoveComponent.CurrentState = PedestrianAiState.Move;
							}
						}
					}
					var moved = game.WorldProvider.MoveEntityIgnoreCharacters(entity,
					nextPoint.Value.X, nextPoint.Value.Y, 0);
					if (!moved)
					{
						// Next tile is impassable; abort the leg so a new waypoint is picked next tick.
						flowMoveComponent.CurrentState = PedestrianAiState.Finished;
						flowMoveComponent.SetCurrentMacroNode(null);
					}


				}
				else
				{
					flowMoveComponent.CurrentState = PedestrianAiState.Finished;
					flowMoveComponent.SetCurrentMacroNode(null);
				}
			}
			catch (Exception ex)
			{
				Debug.WriteLine($"Error moving entity {entity.Id}: {ex.Message}");
				Debug.WriteLine($"entityPos {entityPos}");
				Debug.WriteLine($"flowMoveComponent.To {flowMoveComponent.To}");
				Debug.WriteLine($"flowMoveComponent.CurrentMacroNode.FlowFieldId {flowMoveComponent.CurrentMacroNode.LocationPathId}");
				Debug.WriteLine($"flowMoveComponent.CurrentMacroNode.RealityPosition {flowMoveComponent.CurrentMacroNode.RealityPosition}");
				flowMoveComponent.CurrentState = PedestrianAiState.Finished;
				flowMoveComponent.SetCurrentMacroNode(null);
			}
			entity.GetComponentOfType<ActionPoints>().Points = -200;
		}

        private static void HandleWaitForCrossingState(Entity entity, FlowMoveComponent flowMoveComponent, NamelessGame game)
        {
			flowMoveComponent.Log += "crossingwait->";
			var verticalCrossingEnabled = game.StreetLightsKeeper.GetComponentOfType<StreetlightsStatusKeeper>().VerticalMovementAllowed;
			var waitingForVertical = flowMoveComponent.NodeChain[flowMoveComponent.CurrentPathIndex].IsCrossingNodeVertical();
			if (verticalCrossingEnabled)
			{
				if (waitingForVertical)
				{
					flowMoveComponent.CurrentState = PedestrianAiState.CrossingMove;
					return;
				}
			}
			else
			{
				if (!waitingForVertical)
				{
					flowMoveComponent.CurrentState = PedestrianAiState.CrossingMove;
					return;
				}
			}
			entity.GetComponentOfType<ActionPoints>().Points = -200;
		}

        private static void HandleMoveState(Entity entity, FlowMoveComponent flowMoveComponent, NamelessGame game)
        {
			flowMoveComponent.Log += "move->";
			var entityPos = entity.GetComponentOfType<Position>().Point;
			try
			{
				var hasNext = game.PathfindingController.GetNextPoint(flowMoveComponent.PathId, entityPos.ToPoint(), out Microsoft.Xna.Framework.Point? nextPoint);
				if (hasNext && nextPoint.HasValue)
				{
					if (flowMoveComponent.To == nextPoint.Value)
					{
						flowMoveComponent.CurrentPathIndex++;
						if (flowMoveComponent.PathId == -1)
						{
							flowMoveComponent.CurrentState = PedestrianAiState.Finished;
							flowMoveComponent.SetCurrentMacroNode(null);
						}
						else
						{
							flowMoveComponent.To = game.PathfindingController.GetPathEndPoint(flowMoveComponent.PathChain[flowMoveComponent.CurrentPathIndex]);
							if (flowMoveComponent.NodeChain[flowMoveComponent.CurrentPathIndex].IsCrossingNode())
							{
								flowMoveComponent.CurrentState = PedestrianAiState.WaitForCrossing;
							}
						}
					}
					//MoveEntitySwapCharacters(entity, worldProvider, namelessGame,
					//  nextPoint.Value.X, nextPoint.Value.Y, 0);
					var moved = game.WorldProvider.MoveEntityIgnoreCharacters(entity,
					nextPoint.Value.X, nextPoint.Value.Y, 0);
					if (!moved)
					{
						// Next tile is impassable; abort the leg so a new waypoint is picked next tick.
						flowMoveComponent.CurrentState = PedestrianAiState.Finished;
						flowMoveComponent.SetCurrentMacroNode(null);
					}

				

				}
				else
				{
					flowMoveComponent.CurrentState = PedestrianAiState.Finished;
					flowMoveComponent.SetCurrentMacroNode(null);
				}
			}
			catch (Exception ex)
			{
				Debug.WriteLine($"Error moving entity {entity.Id}: {ex.Message}");
				Debug.WriteLine($"entityPos {entityPos}");
				Debug.WriteLine($"flowMoveComponent.To {flowMoveComponent.To}");
				Debug.WriteLine($"flowMoveComponent.CurrentMacroNode.FlowFieldId {flowMoveComponent.CurrentMacroNode.LocationPathId}");
				Debug.WriteLine($"flowMoveComponent.CurrentMacroNode.RealityPosition {flowMoveComponent.CurrentMacroNode.RealityPosition}");
				flowMoveComponent.CurrentState = PedestrianAiState.Finished;
				flowMoveComponent.SetCurrentMacroNode(null);
			}
			entity.GetComponentOfType<ActionPoints>().Points = -200;
		}

        private static void HandleWaitState(Entity entity, FlowMoveComponent flowMoveComponent, NamelessGame game)
        {
            throw new NotImplementedException();
        }
    
    }
}




   

