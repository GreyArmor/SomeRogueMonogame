using NamelessRogue.Engine.Generation.Editor;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace NamelessRogue.Engine.Components.Interaction
{


    public class DroppedItem
    {
        public string ItemId { get; set; } 
        public int Probability { get; set; } = 0;
    }
    public class DroppedItemsComponent : Component
    {
        private List<DroppedItem> _droppedItems = new List<DroppedItem>();

        public DroppedItemsComponent() { }

        public DroppedItemsComponent(IEnumerable<DroppedItem> droppedItems)
        {
            _droppedItems = droppedItems.ToList();
        }

        public IEnumerable<DroppedItem> DroppedItems => _droppedItems;

        public virtual IComponent Clone()
        {
            return new DroppedItemsComponent(DroppedItems);
        }
    }
}
