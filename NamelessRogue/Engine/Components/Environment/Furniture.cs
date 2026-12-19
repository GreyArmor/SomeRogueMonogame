using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NamelessRogue.Engine.Components.Environment
{
    public class Furniture : Component
    {
        public override IComponent Clone()
        {
            return new Furniture();
        }
    }

    public class PhantomEntity : Component
    {
        public override IComponent Clone()
        {
            return new PhantomEntity();
        }
    }

    /// <summary>
    /// Marks an entity as a terrain template singleton owned by TerrainFurnitureFactory.
    /// World generation clones templates into unique entities; the marker distinguishes
    /// the originals from their copies.
    /// </summary>
    public class TerrainTemplateMarker : Component
    {
        public override IComponent Clone()
        {
            return new TerrainTemplateMarker();
        }
    }
}
