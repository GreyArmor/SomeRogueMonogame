using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using NamelessRogue.Engine.Abstraction;
using NamelessRogue.Engine.Components.ChunksAndTiles;
using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.ItemComponents;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Components.UI;
using NamelessRogue.Engine.Generation.World;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Utility;
using NamelessRogue.shell;
using static Assimp.Metadata;
using Entity = NamelessRogue.Engine.Infrastructure.Entity;

namespace NamelessRogue.Engine.Factories
{
    public static class TerrainFurnitureFactory
    {
        private static Dictionary<string, Entity> FurnitureDictionary = new Dictionary<string,Entity>();
        private static Dictionary<string, Entity> AnimatedFurnitureDictionary = new Dictionary<string, Entity>();

        /// <summary>Number of registered templates; used for diagnostics and tests.</summary>
        public static int TemplateCount => FurnitureDictionary.Count + AnimatedFurnitureDictionary.Count;

        /// <summary>
        /// Drops every template reference. The template entities themselves become garbage
        /// along with the entity registry they were registered in.
        /// </summary>
        public static void ClearTemplates()
        {
            FurnitureDictionary.Clear();
            AnimatedFurnitureDictionary.Clear();
        }

        /// <summary>
        /// Drops stale template references and recreates templates against the current
        /// entity registry. Call once per load, after the registry has been cleared —
        /// templates from a previous session are no longer valid entities.
        /// </summary>
        public static void Rebuild(NamelessGame game)
        {
            ClearTemplates();
            CreateFurnitureEntities(game);
        }

        //we return and assign every furniture as a singleton object for terrain generation, then when interacted with we should create a clone
        //because it becomes a unique entity in our world
        public static Entity GetFurniture(string id, bool createClone = false)
        {
            if (createClone)
            {
                return (Entity)(FurnitureDictionary.TryGetValue(id, out var entity) ? entity.CloneEntity() : null);
            }
            else
            {
                return (Entity)(FurnitureDictionary.TryGetValue(id, out var entity) ? entity : null);
            }
        }
        public static Entity GetAnimatedFurniture(string id, bool createClone = false)
        {
            if (createClone)
            {
                return (Entity)(AnimatedFurnitureDictionary.TryGetValue(id, out var entity) ? entity.CloneEntity() : null);
            }
            else
            {
                return (Entity)(AnimatedFurnitureDictionary.TryGetValue(id, out var entity) ? entity : null);
            }
        }
        public static void CreateFurnitureEntities(NamelessGame game)
        {
            // Templates are process-wide singletons; a second creation pass would throw on
            // duplicate dictionary keys. Use Rebuild() to recreate them after the entity
            // registry has been cleared.
            if (TemplateCount > 0)
            {
                return;
            }

            Entity _addFurniture(string id, string descriptionName, bool occupiesTile, bool blocksVision)
            {
                Entity entity = new Entity();

                entity.AddComponent(new Drawable(id, new Engine.Utility.Color(1f)));

                entity.AddComponent(new Description(descriptionName, ""));
                if (occupiesTile)
                {
                    entity.AddComponent(new OccupiesTile());
                }
                if (blocksVision)
                {
                    entity.AddComponent(new BlocksVision());
                }
                entity.AddComponent(new Furniture());
                entity.AddComponent(new PhantomEntity());
                entity.AddComponent(new TerrainTemplateMarker());
                FurnitureDictionary.Add(id, entity);
                return entity;
            }

            Entity _addAnimatedFurniture(string id, string descriptionName, bool occupiesTile, bool blocksVision)
            {
                Entity entity = new Entity();
                entity.AddComponent(new Drawable(id, new Engine.Utility.Color(1f)));
                entity.AddComponent(new Description(descriptionName, ""));
                if (occupiesTile)
                {
                    entity.AddComponent(new OccupiesTile());
                }
                if (blocksVision)
                {
                    entity.AddComponent(new BlocksVision());
                }
                entity.AddComponent(new Furniture());
                entity.AddComponent(new TerrainTemplateMarker());
                entity.AddComponent(new AnimatedSpriteObject(SpriteLibrary.SpriteIdToPath[id], true));
                AnimatedFurnitureDictionary.Add(id, entity);
                return entity;
            }
            _addFurniture("tent_wall", "Wall", true, true);
            _addFurniture("chainlink", "Wall", true, false);
            _addFurniture("wall_brick", "Wall", true, true);
            _addFurniture("wall_glass", "Wall", true, false);
            _addFurniture("wall", "Wall", true, true);
            _addFurniture("window", "Window", true, false);
            _addFurniture("bed", "Bed", false, false);
            _addFurniture("toilet", "Toilet", false, false);
            _addFurniture("shower", "Shower", false, false);
            _addFurniture("barrel", "Barrel", false, false);
            _addFurniture("box", "Box", false, false);
            _addFurniture("table", "Table", true, false);
            _addFurniture("garbage", "Garbage", false, false);

            _addFurniture("railing_metal_lt", "Railing", false, false);
            _addFurniture("railing_metal_t", "Railing", false, false);
            _addFurniture("railing_metal_rt", "Railing", false, false);
            _addFurniture("railing_metal_l", "Railing", false, false);
            _addFurniture("railing_metal_r", "Railing", false, false);
            _addFurniture("railing_metal_rb", "Railing", false, false);
            _addFurniture("railing_metal_b", "Railing", false, false);
            _addFurniture("railing_metal_lb", "Railing", false, false);

            _addFurniture("sattelite_dish", "Sattelite dish", true, true);

            _addFurniture("antenna_1", "Antenna", true, false);
            _addFurniture("antenna_2", "Antenna", true, false);
            _addFurniture("antenna_3", "Antenna", true, false);
            _addFurniture("antenna_4", "Antenna", true, false);
            _addFurniture("antenna_5", "Antenna", true, false);
            _addFurniture("antenna_6", "Antenna", true, false);
            _addFurniture("antenna_7", "Antenna", true, false);

            _addFurniture("air_conditioner", "Air conditioner", true, true);

			_addFurniture("displayCaseWeapons_1", "Weapons display case", true, false);
			_addFurniture("displayCaseWeapons_2", "Weapons display case", true, false);
			_addFurniture("displayCaseWeapons_3", "Weapons display case", true, false);

			_addFurniture("displayCaseMedical_1", "Medical display case", true, false);
			_addFurniture("displayCaseMedical_2", "Medical display case", true, false);
			_addFurniture("displayCaseMedical_3", "Medical display case", true, false);

			var railingLadderDown = _addFurniture("railing_stairs_down", "Ladder down", false, false);
            railingLadderDown.AddComponent(new StairsComponent());
            var railingLadderUp =  _addFurniture("railing_stairs_up", "Ladder up", false, false);
            railingLadderUp.AddComponent(new StairsComponent());

            _addFurniture("floor_metal", "Metal floor", false, false);


            _addAnimatedFurniture("computer1", "Computer", true, false);


            var stairsDown = _addFurniture("stairs_down", "Stairs", false, false);
            stairsDown.AddComponent(new StairsComponent());
            var stairsUp = _addFurniture("stairs_up", "Stairs", false, false);
            stairsUp.AddComponent(new StairsComponent());
        }

        public static Entity GetExteriorEntities(NamelessGame game, Tile terrainTile)
        {
            var random = game.WorldSettings.GlobalRandom;
            Entity result = null;
            //switch (terrainTile.Biome)
            //{
            //    case Biomes.Beach:
            //        {
            //            var randomValue = random.Next(0, 10000);
            //            if (randomValue > 9997)
            //            {
            //                result = starfishEntity;
            //            }
            //            else if (randomValue > 9996)
            //            {
            //                result = shellEntity;
            //            }
            //            else if (randomValue > 9995)
            //            {
            //                result = rockEntity;
            //            }

            //            break;
            //        }
            //    case Biomes.Forest:
            //        {
            //            var randomValue = random.Next(0, 100) / 100d;
            //            if (randomValue > 0.80)
            //            {
            //                result = treeEntity;
            //            }
            //            else if (randomValue > 0.75)
            //            {
            //                result = smallTreeEntity;
            //            }
            //            else if (randomValue > 0.74)
            //            {
            //                result = treeStumpEntity;
            //            }

            //            break;
            //        }
            //    case Biomes.Desert:
            //        {
            //            var randomValue = random.Next(0, 100) / 100d;
            //            if (randomValue > 0.98)
            //            {
            //                result = rockEntity;
            //            }

            //        }
            //        break;
            //    default:
            //        break; ;
            //}


            switch (terrainTile.Terrain)
            {
                case TerrainTypes.SidewalkPoor:
                case TerrainTypes.AsphaultPoor:
                case TerrainTypes.PaintedAsphault:
                    {
                        var randomValue = random.Next(0, 100) / 100d;
                        if (randomValue > 0.97)
                        {
                            var garbage = new Entity();

                            var randomGarbageNumber = random.Next(1, 21);

                            //to get a random sprite
                            garbage.AddComponent(new Description("Garbage", ""));
                            garbage.AddComponent(new Drawable(@$"garbage{randomGarbageNumber}", new Engine.Utility.Color(255, 255, 255)));
                           // garbage.AddComponent(new SpritedObject(true));
                            result = garbage;
                        }
                    }
                    break;
                default:
                    break;
            }
            if (result == null)
            {
                return null;
            }

            return (Entity)result.CloneEntity();
        }
    }
}
