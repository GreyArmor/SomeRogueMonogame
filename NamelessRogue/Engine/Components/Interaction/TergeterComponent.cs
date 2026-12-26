using NamelessRogue.Engine.Abstraction;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NamelessRogue.Engine.Infrastructure;

namespace NamelessRogue.Engine.Components.Interaction
{
    public class TergeterComponent : Component
    {
        public int TabulationIndex { get; set; } = -1;
        public List<Entity> Targets { get; set; } = new List<Entity>();

        public int CurrentTargetingRange { get; set; } = 0;

        /// <summary>
        /// The entity the cursor currently points at, or null when there are no targets.
        /// The index is normalized into range so callers never index out of bounds.
        /// </summary>
        public Entity CurrentTarget
        {
            get
            {
                if (Targets.Count == 0)
                {
                    return null;
                }

                int index = Math.Clamp(TabulationIndex, 0, Targets.Count - 1);
                return Targets[index];
            }
        }

        internal void RemoveEntity(Entity entity)
        {
            int index = Targets.IndexOf(entity);
            if (index < 0)
            {
                return;
            }

            Targets.RemoveAt(index);

            if (index < TabulationIndex)
            {
                TabulationIndex--;
            }
            else if (index == TabulationIndex && TabulationIndex >= Targets.Count)
            {
                // The removed entity was the current target and the last one; clamp so the
                // cursor stays in range (-1 signals "no targets").
                TabulationIndex = Targets.Count - 1;
            }
        }
    }
}
