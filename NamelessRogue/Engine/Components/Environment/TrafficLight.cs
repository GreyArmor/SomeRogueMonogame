using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NamelessRogue.Engine.Components.Environment
{
	/// <summary>
	/// Marks a pedestrian traffic light. Its red/green state is global
	/// (StreetlightsStatusKeeper), not per-entity.
	/// </summary>
	public class TrafficLight : Component
	{
		public override IComponent Clone()
		{
			return new TrafficLight();
		}
	}
}