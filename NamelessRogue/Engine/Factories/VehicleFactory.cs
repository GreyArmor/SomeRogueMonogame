using NamelessRogue.Engine.Components.AI.NonPlayerCharacter;
using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.ItemComponents;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Components.Stats;
using NamelessRogue.Engine.Components.UI;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.shell;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NamelessRogue.Engine.Factories
{
    internal class VehicleFactory
    {
        public static Entity CreateTestVehicle(int x, int y, int z, NamelessGame game)
        {
            var position = new Position(x, y, z);
            Entity vehicle = new Entity();

            vehicle.AddComponent(new Vehicle(new Microsoft.Xna.Framework.Vector2(x, y), new Microsoft.Xna.Framework.Vector2(0, 1), 3, 5, new Microsoft.Xna.Framework.Point(2, 3), 100, 10, 5));
            vehicle.AddComponent(new Drawable("test_car", new Engine.Utility.Color(1), null, true));
            vehicle.AddComponent(new Position(x, y, z));
            vehicle.AddComponent(new OccupiesTile());
            vehicle.AddComponent(new AnimatedSpriteObject(SpriteLibrary.SpriteIdToPath["test_car"]));
            vehicle.AddComponent(new Description("Test car", ""));
            vehicle.AddComponent(new Model3DReference() { ModelId = "test_car" });
            var holder = new ItemsHolder();
            var stats = new CharacterStats();
            stats.Health.Value = 100;
            stats.Health.MaxValue = 100;
            stats.Energy.Value = 100;
            stats.Energy.MaxValue = 100;

            vehicle.AddComponent(new ActionPoints() { Points = 100 });
           // game.WorldProvider.MoveEntity(vehicle, position.Point);

            return vehicle;
        }
    }
}
