using AStarNavigator.Providers;
using Microsoft.Xna.Framework;
using MonoGame.Extended.Tiled;
using MonoGame.Extended.Tiled.Renderers;
using MonoGame.Extended.Timers;
using NamelessRogue.Engine.Abstraction;
using NamelessRogue.Engine.Components.AI.Pathfinder;
using NamelessRogue.Engine.Components.ChunksAndTiles;
using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Components.UI;
using NamelessRogue.Engine.Generation.Editor;
using NamelessRogue.Engine.Generation.Settlement;
using NamelessRogue.Engine.Generation.World;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Systems.Ingame;
using NamelessRogue.Engine.Utility;
using NamelessRogue.shell;
using RogueSharp.Random;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TiledCSPlus;
using TiledMap = TiledCSPlus.TiledMap;

namespace NamelessRogue.Engine.Factories
{
    public class BuildingFactory {
        const int tilemapTileSize = 32;
        static Dictionary<string, BuildingDataCache> buildingCreationCache = new Dictionary<string, BuildingDataCache>();
        static int _macroLocationCounter;

        // Building template ids are shared across every instance of the same template, so
        // macro locations need a per-instance suffix to stay uniquely addressable (the
        // pedestrian anchor resolves locations by id after load).
        public static string NextMacroLocationId(string templateId) => $"{templateId}_{_macroLocationCounter++}";

        public static Entity CreateDoor(int x, int y, int z, string objectId)
        {
            Entity door = new Entity();
            door.AddComponent(new Position(x, y, z));
            door.AddComponent(new Drawable("closed_" + objectId, new Engine.Utility.Color(1f, 1f, 1f)));
            door.AddComponent(new Description("Door", ""));
            door.AddComponent(new Door(objectId, false));
            door.AddComponent(new SimpleSwitch(true));
            door.AddComponent(new Interactable());
            door.AddComponent(new OccupiesTile());
            door.AddComponent(new BlocksVision());
            door.AddComponent(new Furniture());
            return door;
        }

        public static Entity CreateWindow(int x, int y, int z, string tileObjectType)
        {
            Entity window = new Entity();
            window.AddComponent(new Position(x, y, z));
            window.AddComponent(new Drawable(tileObjectType, new Engine.Utility.Color(1f, 1f, 1f), new Engine.Utility.Color()));
            window.AddComponent(new Description("Window", ""));
            window.AddComponent(new OccupiesTile());
            window.AddComponent(new Furniture());
            return window;
        }

        public static Entity CreateBuilding(int worldSpaceX, int worldSpaceY, BuildingTemplateData data, NamelessGame namelessGame)
        {
            var realSpaceX = Constants.ChunkSize * worldSpaceX;
            var realSpaceY = Constants.ChunkSize * worldSpaceY;

            var diagonalNeighbors = new DiagonalNeighborProviderSelfIncluded();
            var straightNeighbors = new StraightNeighborProviderSelfIncluded();

            Entity worldEntity = namelessGame.WorldTemplateEntity;
            IWorldProvider worldProvider = null;
            if (worldEntity != null)
            {
                worldProvider = worldEntity.GetComponentOfType<WorldTemplate>().WorldMap.Chunks;
            }
            var macroLocation = new MacroLocation()
            {
                Id = NextMacroLocationId(data.Id),
                ChunkPosition = new Vector3Int(worldSpaceX, worldSpaceY, 0),
                RealityPosition = new Vector3Int(realSpaceX, realSpaceY, 0),
                BoundingBox = new Utility.BoundingBox(new Point(realSpaceX, realSpaceY), new Point((int)(realSpaceX + data.Size.X), (int)(realSpaceY + data.Size.Y))),
            };
            namelessGame.MacroNavigator.Locations.Add(macroLocation);

            Entity building = new Entity();

            building.AddComponent(new Description(data.Name, data.Description));
            building.AddComponent(new Position(realSpaceX, realSpaceY, 0));

            Building buildingComponent = new Building();
            var tileset = new TiledTileset("Content\\Buildings\\tileset2.tsx");
            foreach (var buildingfloor in data.TiledFilePaths)
            {
                //var map = new TiledMap("Content\\Buildings\\ApartmentBlockFloor.tmx");

                var floorZ = buildingfloor.Floor;
                Vector3Int floorChunkPosition = new Vector3Int(worldSpaceX, worldSpaceY, floorZ);
                var mapPath = "Content\\" + buildingfloor.TiledFilePath.Path;
                var map = new TiledMap(mapPath);

                // Retrieving objects or layers can be done using Linq or a for loop
                var mainLayer = map.Layers.First(l => l.Name == "main");
                var animatedLayer = map.Layers.First(l => l.Name == "animated");
                var terrainLayer = map.Layers.FirstOrDefault(l => l.Name == "terrain");
                var objects = map.Layers.FirstOrDefault(l => l.Name == "objects")?.Objects;
                var lockedTilesLayer = map.Layers.FirstOrDefault(l => l.Name == "lockedTiles");
				int buildingSize = map.Width;

                bool hasCache = buildingCreationCache.TryGetValue(mapPath, out var buildingCache);

                if (!hasCache)
                {
                    var newCache = new BuildingDataCache();
                    newCache.CalculateCache(buildingSize, realSpaceX, realSpaceY, floorZ, worldProvider, mainLayer, tileset);
                    buildingCreationCache.Add(mapPath, newCache);
                    buildingCache = newCache;
                }
                ////first determine which walls are corners and intersections

                for (int loopY = 0; loopY < buildingSize; loopY++)
                {
                    for (int loopX = 0; loopX < buildingSize; loopX++)
                    {
                        var gameTile = worldProvider.GetTile(realSpaceX + loopX, realSpaceY + loopY, floorZ);

                        if (terrainLayer != null)
                        {
                            var tileId = terrainLayer.Data[loopX + (loopY * buildingSize)];
                            if (tileId != 0)
                            {
                                var tile = tileset.Tiles.First(x => x.Id == tileId - 1);
                                var tileObjectType = tile.Properties[0].Value;
                                var terrainType = Enum.Parse<TerrainTypes>(tileObjectType);
                                gameTile = new Tile(terrainType, Biomes.None);
                                worldProvider.SetTile(realSpaceX + loopX, realSpaceY + loopY, floorZ, gameTile);
                            }
                        }

                        if (gameTile == null)
                        {
                            gameTile = new Tile(TerrainTypes.AsphaultPoor, Biomes.None);
                            worldProvider.SetTile(realSpaceX + loopX, realSpaceY + loopY, floorZ, gameTile);
                        }


                        //add static objects
                        {
                            var tileId = mainLayer.Data[loopX + (loopY * buildingSize)];
                            if (tileId != 0)
                            {
                                var tile = tileset.Tiles.First(x => x.Id == tileId - 1);
                                var tileObjectType = tile.Properties[0].Value;

                                gameTile.TilesetPosition = buildingCache.tilesetPositions[loopY, loopX];
                                switch (tileObjectType)
                                {
                                    case "nothingness":
                                        gameTile.Terrain = TerrainTypes.Nothingness;
                                        gameTile.Biome = Biomes.None;
                                        break;
                                    default:
                                        {
                                            if (tileObjectType.Contains("window"))
                                            {
                                                var entity = CreateWindow(realSpaceX + loopX, realSpaceY + loopY, floorZ, tileObjectType);
                                                gameTile.AddEntity(entity);
                                            }
                                            else if (tileObjectType.Contains("door"))
                                            {
                                                var entity = CreateDoor(realSpaceX + loopX, realSpaceY + loopY, floorZ, tileObjectType);
                                                gameTile.AddEntity(entity);

                                                if (tileObjectType.Contains("chainlink"))
                                                {
                                                    entity.RemoveComponentOfType<BlocksVision>();
                                                    entity.GetComponentOfType<Door>().IsTranslucent = true;
                                                }
                                            }
                                            else
                                            {
                                                var entity = TerrainFurnitureFactory.GetFurniture(tileObjectType);
                                                if (entity != null)
                                                {
                                                    gameTile.AddEntity(entity);
                                                }
                                            }
                                        }
                                        break;
                                }
                            }

                            if (tileId == 62)
                            {
                                gameTile.Terrain = TerrainTypes.AsphaultPoor;
                            }
                            if (tileId == 63)
                            {
                                gameTile.Terrain = TerrainTypes.PaintedAsphault;
                            }
                            gameTile.Biome = Biomes.None;
                        }
                        //add animated objects
                        {
                            var tileId = animatedLayer.Data[loopX + (loopY * buildingSize)];
                            if (tileId != 0)
                            {
                                var tile = tileset.Tiles.First(x => x.Id == tileId - 1);
                                var tileObjectType = tile.Properties[0].Value;

                                var entity = TerrainFurnitureFactory.GetAnimatedFurniture(tileObjectType);
                                if (entity != null)
                                {
                                    gameTile.AddEntity(entity);
                                    namelessGame.AddEntity(entity);
                                };
                            }
                        }
                    }
                }

                List<Point> lockedTiles = new List<Point>();
                if (lockedTilesLayer != null)
                {
                    for (int loopY = 0; loopY < buildingSize; loopY++)
                    {
                        for (int loopX = 0; loopX < buildingSize; loopX++)
                        {
							var tileId = lockedTilesLayer.Data[loopX + (loopY * buildingSize)];
                            if (tileId != 0)
                            {
								lockedTiles.Add(new Point(realSpaceX + loopX, realSpaceY + loopY));
							}
						}
                    }
                }


				var apartmentBlockShopsRandomizer = new ApartmentShopsTerrainRandomizer();
                if (objects != null)
                {             
					foreach (var tileObject in objects)
                    {
                        var tilePosition = tileObject.Position / tilemapTileSize;

                        if (tileObject.Type == TiledObjectType.Polygon && tileObject.Class == "pedestrianMovementPolygon")
                        {
                            //  macroLocation.Type = LocationType.Building;
                            // if (onlyOnePath)
                            {
                                //   onlyOnePath = false;
                                List<MacroNode> waypoinMacroNodetList = new List<MacroNode>();
                                for (int i = 0; i < tileObject.Polygon.Points.Count(); i++)
                                {
                                    var point = (tileObject.Polygon.Points[i] + tileObject.Position) / tilemapTileSize;


                                    waypoinMacroNodetList.Add(new MacroNode(macroLocation)
                                    {
                                        Id = $@"pedestrianWaypoint{i}_x{realSpaceX}_y{realSpaceY}",
                                        RealityPosition = new Vector3Int(realSpaceX + (int)point.X, realSpaceY + (int)point.Y, floorZ),
                                    });
                                }
                                macroLocation.InternalNodes.AddRange(waypoinMacroNodetList);
                            }
                        }

                        if (tileObject.Type == TiledObjectType.Point)
                        {
                            if(tileObject.Class == "trafficlight")
							{
								var trafficLight = new Entity();
								trafficLight.AddComponent(new Position(realSpaceX + (int)tilePosition.X, realSpaceY + (int)tilePosition.Y, floorZ));
								trafficLight.AddComponent(new Drawable("streetlight", new Engine.Utility.Color(1f, 1f, 1f)));
								trafficLight.AddComponent(new Description("Traffic light", ""));
                                trafficLight.AddComponent(new TrafficLight());
								var tile = worldProvider.GetTile(realSpaceX + (int)tilePosition.X, realSpaceY + (int)tilePosition.Y, floorZ);
								tile.AddEntity(trafficLight);
							}

							if(tileObject.Class == "streetlight")
						{
							var lamp = new Entity();
							lamp.AddComponent(new Position(realSpaceX + (int)tilePosition.X, realSpaceY + (int)tilePosition.Y, floorZ));
							lamp.AddComponent(new Drawable("streetlight", new Engine.Utility.Color(1f, 1f, 1f)));
							lamp.AddComponent(new Description("Streetlight", ""));
							lamp.AddComponent(new StreetlightsComponent(ReadLightColor(tileObject)));
							var tile = worldProvider.GetTile(realSpaceX + (int)tilePosition.X, realSpaceY + (int)tilePosition.Y, floorZ);
							tile.AddEntity(lamp);
						}

						if (tileObject.Class == "waypoint")
                            {

                            }
                            if (tileObject.Class == "random_npc")
                            //if(false)
                            {
                                var npc_id = tileObject.Properties[0].Value;
                                var hasCharacter = CharacterFactory.CharacterDataById.TryGetValue(npc_id, out var characterData);

                                if (hasCharacter)
                                {
                                    var gameTile = worldProvider.GetTile(realSpaceX + (int)tilePosition.X, realSpaceY + (int)tilePosition.Y, floorZ);

                                    if (characterData.RandomName)
                                    {
                                   //   if (BuildingFactory.onlyOne)
                                        {
                                           // BuildingFactory.onlyOne = false;
                                            var randomValue = namelessGame.CurrentGame.GlobalRandom.Next(0, 100);
                                            if (randomValue < 50)
                                            {
                                                var character = CharacterFactory.CreateCharacterFromData(namelessGame, new Vector3Int(realSpaceX + (int)tilePosition.X, realSpaceY + (int)tilePosition.Y, 0), characterData);
                                            }
                                        }
                                    }
                                    else
                                    {
                                        var character = CharacterFactory.CreateCharacterFromData(namelessGame, new Vector3Int(realSpaceX + (int)tilePosition.X, realSpaceY + (int)tilePosition.Y, 0), characterData);
                                        namelessGame.AddEntity(character);
                                        gameTile.AddEntity(character);
                                    }
                                }
                            }
                        }
                        else if (tileObject.Type == TiledObjectType.Rectangular)
                        {
                            List<MacroNode> waypointMacroNodesList = new List<MacroNode>();

                            var rectZise = tileObject.Size / tilemapTileSize;
                            var isRandomizer = tileObject.Name == "TerrainRandomizer";
                            if (isRandomizer)
                            {
                                var randomizerRect = new Rectangle((int)tilePosition.X + realSpaceX, (int)tilePosition.Y + realSpaceY, (int)rectZise.X, (int)rectZise.Y);
                                apartmentBlockShopsRandomizer.Randomize(namelessGame, worldProvider, randomizerRect, lockedTiles, floorZ, namelessGame.CurrentGame.GlobalRandom);
                            }
                            //if(false)
                            else if (tileObject.Class == "pedestrian_crossing")
                            {                               

                                var rect = new Rectangle(
                                    Convert.ToInt32((tileObject.Position.X / tilemapTileSize + realSpaceX)), 
                                    Convert.ToInt32((tileObject.Position.Y / tilemapTileSize + realSpaceY)), 
                                    Convert.ToInt32((tileObject.Size.X / tilemapTileSize)), 
                                    Convert.ToInt32((tileObject.Size.Y / tilemapTileSize)));

                                namelessGame.MacroNavigator.Crossings.Add(macroLocation);
                                namelessGame.MacroNavigator.Locations.Remove(macroLocation);
                                macroLocation.CrossingBox = new Utility.BoundingBox(
                                    new Point(rect.X, rect.Y),
                                    new Point((int)(rect.X + rect.Width), (int)(rect.Y + rect.Height)));
                                bool vertical = tileObject.Properties.FirstOrDefault(x=>x.Name == "direction").Value == "vertical";
                                if (vertical)
                                {
                                    macroLocation.Type = LocationType.CrossingVertical;
                                }
                                else
                                {                                  
                                    macroLocation.Type = LocationType.CrossingHorizontal;
                                }                              
                            }
                        }                     

                    }
                }
            }
            building.AddComponent(buildingComponent);
            return building;

        }   

        private static Microsoft.Xna.Framework.Color ReadLightColor(TiledCSPlus.TiledObject tileObject)
        {
            var property = tileObject.Properties?.FirstOrDefault(p => p.Name.Equals("lightcolor", StringComparison.OrdinalIgnoreCase));
            if (property == null || string.IsNullOrWhiteSpace(property.Value))
            {
                return StreetlightsComponent.DefaultColor;
            }

            var value = property.Value.Trim();
            try
            {
                if (value.Contains(","))
                {
                    var parts = value.Split(',');
                    if (parts.Length == 3)
                    {
                        return new Microsoft.Xna.Framework.Color(
                            (byte)Math.Clamp(int.Parse(parts[0].Trim()), 0, 255),
                            (byte)Math.Clamp(int.Parse(parts[1].Trim()), 0, 255),
                            (byte)Math.Clamp(int.Parse(parts[2].Trim()), 0, 255));
                    }
                }
                else
                {
                    var hex = value.StartsWith("#") ? value.Substring(1) : value;
                    if (hex.Length == 8)
                    {
                        int rgba = Convert.ToInt32(hex, 16);
                        return new Microsoft.Xna.Framework.Color((byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba, (byte)(rgba >> 24));
                    }
                }
            }
            catch (Exception e) when (e is FormatException or OverflowException)
            {
                Debug.WriteLine($"Unparsable lightcolor value '{property.Value}' on streetlight; using default.");
            }

            return StreetlightsComponent.DefaultColor;
        }

        public static bool onlyOne = true;
        //public static bool onlyOnePath = true;
    }
}
