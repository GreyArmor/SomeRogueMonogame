using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NamelessRogue.Engine.Components.AI.Pathfinder
{


	public enum PedestrianAiState
	{
		Start, Wait, Move, WaitForCrossing, CrossingMove, Finished
	}
	public class FlowMoveComponent : Component
	{
		private int currentPathIndex;

		public FlowMoveComponent() { }

		public FlowMoveComponent(Point To)
		{
			this.To = To;
		}
		//this id is received after calculation
		public int CurrentPathIndex { get; set; }
		public List<int> PathChain {get; set;} = new List<int>();
		public List<MacroNode> NodeChain { get; set; } = new List<MacroNode>();
		public int PathId { get { return PathChain.Count > 0 && CurrentPathIndex < PathChain.Count ? PathChain[CurrentPathIndex] : -1; } }
        public Point To { get; set; }
        public MacroNode CurrentMacroNode { get; set; } = null;
		public PedestrianAiState CurrentState { get; set; } = PedestrianAiState.Start;
		public string Log { get; internal set; }

		// Persisted anchor for the current macro node. Path ids in the navigation graph are
		// recalculated per session, so the chain itself cannot survive a load; the anchor lets
		// it be rebuilt from the node the pedestrian was heading to.
		public string AnchorLocationId { get; set; }
		public Vector3Int AnchorNodePosition { get; set; }
		public NodeType AnchorNodeType { get; set; }

		public void SetCurrentMacroNode(MacroNode node)
		{
			CurrentMacroNode = node;
			if (node == null)
			{
				AnchorLocationId = null;
				return;
			}
			AnchorLocationId = node.ParentLocation?.Id;
			AnchorNodePosition = node.RealityPosition;
			AnchorNodeType = node.Type;
		}
	}
}
