using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Serialization;
using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Abstraction;
using NamelessRogue.Engine.Components.ChunksAndTiles;
using NamelessRogue.Engine.Generation.World;
using NamelessRogue.Engine.Generation.World.TerrainFeatures;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Serialization;
using NamelessRogue.Serialization;
using NamelessRogue.Engine.Utility;
using SharpDX.DirectWrite;
using BoundingBox = Microsoft.Xna.Framework.BoundingBox;
using Color = Microsoft.Xna.Framework.Color;
using Point = Microsoft.Xna.Framework.Point;
using Vector3 = Microsoft.Xna.Framework.Vector3;
namespace NamelessRogue.Engine.Components.ChunksAndTiles
{
    public class Chunk : IBoundsProvider
    {
        
        public Point ChunkWorldMapLocationPoint { get; set; }
        
        private Point worldPositionBottomLeftCorner;
        private ChunkData chunkContainer;
        
        private Tile[][][] chunkTiles;
        
        private Microsoft.Xna.Framework.BoundingBox boundingBox;
        
        private bool isActive;
        private bool loaded = false;

        public Chunk()
        {
        }

        public Chunk(Point bottomLeftCornerWorld, Point chunkWorldMapLocationPoint, ChunkData chunkContainer)
        {
            ChunkWorldMapLocationPoint = chunkWorldMapLocationPoint;
            boundingBox = new BoundingBox(new Vector3(bottomLeftCornerWorld.X, bottomLeftCornerWorld.Y, 0),
               new Vector3(bottomLeftCornerWorld.X + Constants.ChunkSize,bottomLeftCornerWorld.Y + Constants.ChunkSize,0));
            worldPositionBottomLeftCorner = bottomLeftCornerWorld;
            this.chunkContainer = chunkContainer;
            chunkTiles = null;
            isActive = false;
        }

        public void FillWithTiles(TerrainGenerator generator, WorldMap board)
        {
            for (int x = 0; x < Constants.ChunkSize; x++)
            {
                for (int y = 0; y < Constants.ChunkSize; y++)
                {
                    //put land everywhere for the test world
                    EnsureColumn(x, y, 1)[0] = new Tile(TerrainTypes.Dirt, Biomes.None);
                        
                        //generator.GetTileWithoutTerrainFeatures(x + worldPositionBottomLeftCorner.X,
                        //y + worldPositionBottomLeftCorner.Y, Constants.ChunkSize);

                    if (ChunkTiles[x][y][0].Terrain != TerrainTypes.Water)
                    {
                        this.NonGroundPassable = false;
                    }
                    //if (x == 0 || y == 0 || x == Constants.ChunkSize - 1 || y == Constants.ChunkSize - 1)
                    //{
                    //	chunkTiles[x][y].Terrain = TerrainLibrary.Terrains[TerrainTypes.Nothingness];
                    //}
                }
            }


            var surroundingChunksWithRivers = new List<TileForPainting>();

            if (ChunkWorldMapLocationPoint.X > 0 && ChunkWorldMapLocationPoint.Y > 0 &&
                ChunkWorldMapLocationPoint.X < this.ChunkContainer.WorldSettings.WorldMapResolution-1 &&
                ChunkWorldMapLocationPoint.Y < this.ChunkContainer.WorldSettings.WorldMapResolution - 1)
            {
                for (int i = -1; i < 2; i++)
                {
                    for (int j = -1; j < 2; j++)
                    {
                        var tile = board.TerrainFeatures[this.ChunkWorldMapLocationPoint.X + i][this.ChunkWorldMapLocationPoint.Y + j];

                        if (tile.WaterBorderLines != null && tile.WaterBorderLines.Any())
                        {
                            surroundingChunksWithRivers.Add(tile);
                        }
                    }
                }
            }
            PaintWithRivers(surroundingChunksWithRivers);

            foreach (var terrainFeature in TerrainFeatures)
            {
                terrainFeature.Draw(this);
            }

       //     PaintWithRoads(surroundingChunksWithRoads);

        }

        private void PaintWithRivers(List<TileForPainting> surroundingChunksWithRivers)
        {
            if (surroundingChunksWithRivers.Any())
            // if(false)
            {
                var chunkWorldLocationVector = ChunkWorldMapLocationPoint.ToVector2();

                //TODO this part is really useful for plotting rivers/roads on map, should be moved to its own class
                // the point is: i must generate a chunk sized bitmap to detect which tiles are river tiles and which are not
                // in this bitmap, black pixels are ignored, white ones are river tiles 

                Pen whitePen = new Pen(System.Drawing.Color.White, Constants.ChunkSize);

                var waterBitmap = new Bitmap(Constants.ChunkSize, Constants.ChunkSize);

                var graphics = Graphics.FromImage(waterBitmap);

                foreach (var chunkWithRivers in surroundingChunksWithRivers)
                {
                    var riverLines = chunkWithRivers.WaterBorderLines;

                    foreach (var waterBorderLine in riverLines)
                    {
                        var chunkRiverPoints = waterBorderLine.Points;

                        var chunkPointIndex = chunkRiverPoints.FindIndex(p =>
                            p.X == chunkWithRivers.x && p.Y == chunkWithRivers.y);

                        var chHalf = Constants.ChunkSize / 2;
                        var halfV = new Microsoft.Xna.Framework.Vector2(chHalf);
                        Point ScalePoint(Vector2 p)
                        {
                            return ((p * Constants.ChunkSize) + halfV).ToPoint();
                        }

                        int curveLenght = 5;
                        int curveHalfLenght = curveLenght / 2;

                        System.Drawing.Point[] curvePoints = null;
                        List<System.Drawing.Point> endPoints = null;
                        if (chunkRiverPoints.Count >= curveLenght)
                        {
                            curvePoints = new System.Drawing.Point[curveLenght];
                            endPoints = new List<System.Drawing.Point>();
                            int rangeStart = 0, rangeEnd = 0;
                            int rangeIndex = chunkPointIndex;
                            if (chunkPointIndex >= curveHalfLenght && chunkPointIndex < chunkRiverPoints.Count - curveHalfLenght)
                            {
                                rangeStart = -curveHalfLenght;
                                rangeEnd = curveHalfLenght;
                            }

                            //this chunk is a first point in this water line
                            else if (chunkPointIndex <= curveHalfLenght)
                            {
                                rangeStart = 0;
                                rangeEnd = curveLenght - 1;

                                rangeIndex = 0;
                                endPoints.Add(ScalePoint(chunkRiverPoints[rangeStart] - chunkWorldLocationVector).ToPoint());
                            }

                            //this chunk is last
                            else if (chunkPointIndex > chunkRiverPoints.Count - curveHalfLenght - 1)
                            {
                                rangeStart = -curveLenght + 1;
                                rangeEnd = 0;

                                rangeIndex = chunkRiverPoints.Count - 1;

                                endPoints.Add(ScalePoint(chunkRiverPoints[rangeIndex] - chunkWorldLocationVector).ToPoint());
                            }


                            for (int i = rangeStart, pointsIndex = 0; i <= rangeEnd; i++, pointsIndex++)
                            {
                                curvePoints[pointsIndex] = ScalePoint(chunkRiverPoints[rangeIndex + i] - chunkWorldLocationVector).ToPoint();
                            }
                        }
                        else
                        {
                            var allpointsCount = chunkRiverPoints.Count;
                            curvePoints = new System.Drawing.Point[allpointsCount];

                            for (int i = 0; i < chunkRiverPoints.Count; i++)
                            {
                                curvePoints[i] = ScalePoint(chunkRiverPoints[i] - chunkWorldLocationVector).ToPoint();
                            }
                        }

                        graphics.DrawCurve(whitePen, curvePoints);
                        if (endPoints != null)
                        {
                            foreach (var point in endPoints)
                            {
                                graphics.FillEllipse(Brushes.White, point.X - chHalf, point.Y - chHalf, Constants.ChunkSize, Constants.ChunkSize);
                            }
                        }
                    }

                    //then we use the bitmap and fill the chunk
                    for (int x = 0; x < Constants.ChunkSize; x++)
                    {
                        for (int y = 0; y < Constants.ChunkSize; y++)
                        {
                            if (waterBitmap.GetPixel(x, y).R > 0)
                            {
                                EnsureColumn(x, y, 1)[0].Biome = Biomes.River;
                                EnsureColumn(x, y, 1)[0].Terrain = TerrainTypes.Water;
                            }
                        }
                    }
                }
            }
        }

        //copypaste for now, refactor later
        private void PaintWithRoads(List<TileForPainting> surroundingChunksWithRoads)
        {
            if(surroundingChunksWithRoads.Any())
            {
                var chunkWorldLocationVector = ChunkWorldMapLocationPoint.ToVector2();

               

                Pen asphaultPen = new Pen(System.Drawing.Color.Green, Constants.ChunkSize);

                float[] dashValues = { 5, 3 };
                Pen paintedAsphaultPen = new Pen(System.Drawing.Color.Red, 2);
                paintedAsphaultPen.DashPattern = dashValues;

                var asphaultBitmap = new Bitmap(Constants.ChunkSize, Constants.ChunkSize);

                var graphicsAsphault = Graphics.FromImage(asphaultBitmap);

                foreach (var chunkWithRoads in surroundingChunksWithRoads)
                {
                    var roadLines = chunkWithRoads.Roads;

                    foreach (var road in roadLines)
                    {
                        var roadPoints = road.Points;

                        var chunkPointIndex = roadPoints.FindIndex(p =>
                            p.X == chunkWithRoads.x && p.Y == chunkWithRoads.y);


                        var chHalf = Constants.ChunkSize / 2;
                        var halfV = new Microsoft.Xna.Framework.Vector2(chHalf);
                        Point ScalePoint(Vector2 p)
                        {
                            return ((p * Constants.ChunkSize) + halfV).ToPoint();
                        }

                        graphicsAsphault.DrawLine(asphaultPen, ScalePoint(road.Points.First() - chunkWorldLocationVector).ToPoint(), ScalePoint(road.Points.Last() - chunkWorldLocationVector).ToPoint());
                        graphicsAsphault.DrawLine(paintedAsphaultPen, ScalePoint(road.Points.First() - chunkWorldLocationVector).ToPoint(), ScalePoint(road.Points.Last() - chunkWorldLocationVector).ToPoint());

                    }

                    //then we use the bitmap and fill the chunk
                    for (int x = 0; x < Constants.ChunkSize; x++)
                    {
                        for (int y = 0; y < Constants.ChunkSize; y++)
                        {
                            if (asphaultBitmap.GetPixel(x, y).G > 0)
                            {
                                EnsureColumn(x, y, 1)[0].Biome = Biomes.None;
                                EnsureColumn(x, y, 1)[0].Terrain = TerrainTypes.AsphaultPoor;
                            }
                            if (asphaultBitmap.GetPixel(x, y).R > 0)
                            {
                                EnsureColumn(x, y, 1)[0].Biome = Biomes.None;
                                EnsureColumn(x, y, 1)[0].Terrain = TerrainTypes.PaintedAsphault;
                            }
                        }
                    }
                }
            }
        }

        public void FillWithDebugTiles(TerrainGenerator generator)
        {

            for (int x = 0; x < Constants.ChunkSize; x++)
            {
                for (int y = 0; y < Constants.ChunkSize; y++)
                {
                    EnsureColumn(x, y, 1)[0] = new Tile(TerrainTypes.Dirt, Biomes.None);
                }
            }
        }

        public Tile[][][] GetChunkTiles()
        {
            return ChunkTiles;
        }

        public void SetChunkTiles(Tile[][][] chunkTiles)
        {
            this.ChunkTiles = chunkTiles;
        }

        public bool IsPointInside(Point p)
        {
            return IsPointInside(p.X, p.Y);
        }

        public bool IsPointInside(int x, int y)
        {
            return x >= boundingBox.Min.X && x < boundingBox.Max.X && y >= boundingBox.Min.Y && y < boundingBox.Max.Y;
        }

        public Tile GetTile(Point p)
        {
            return GetTile(p.X, p.Y);
        }

        public Tile GetTile(int x, int y, int z = 0)
        {

            if (!isActive)
            {
                Activate();
            }

            int bottomLeftX = worldPositionBottomLeftCorner.X;
            int bottomLeftY = worldPositionBottomLeftCorner.Y;

            int localX = x - bottomLeftX;
            int localY = y - bottomLeftY;

            if(localX<0 || localY < 0)
            {
                return new Tile(TerrainTypes.Nothingness, Biomes.None);
            }

            // Lazy Z-layers: a column only materializes the layers that were written to.
            var column = ChunkTiles[localX][localY];
            if (column == null || z < 0 || z >= column.Length)
            {
                return null;
            }

            return column[z];
        }

        public void Activate()
        {
           // System.out.print("Activate\n");
            isActive = true;
            if (!loaded)
            {
                // Only the X/Y grid is allocated; Z-columns are materialized lazily
                // (see EnsureColumn), so empty layers cost no RAM.
                ChunkTiles = new Tile[Constants.ChunkSize][][];
                for (var index = 0; index < Constants.ChunkSize; index++)
                {
                    ChunkTiles[index] = new Tile[Constants.ChunkSize][];
                }

                if (!LoadFromDisk(out var deserializedChunk))
                {
                    FillWithTiles(chunkContainer.GetWorldGenerator(),chunkContainer.WorldMap);
                    this.JustCreated = true;
                }
                loaded = true;
            }

        }

        public bool JustCreated { get; set; }
		public Point WorldPositionBottomLeftCorner { get => worldPositionBottomLeftCorner; set => worldPositionBottomLeftCorner = value; }
		public BoundingBox Bounds { get => boundingBox; set => boundingBox = value; }
		public ChunkData ChunkContainer { get => chunkContainer; set => chunkContainer = value; }
		public bool Loaded { get => loaded; set => loaded = value; }
		public bool IsActive { get => isActive; set => isActive = value; }
        public bool NonGroundPassable { get; private set; } = true;
		public bool IsAnyEntities { get; set; } = false;
        public List<ITerrainFeature> TerrainFeatures { get; internal set; } = new List<ITerrainFeature>();
        public Tile[][][] ChunkTiles { get => chunkTiles; set => chunkTiles = value; }

        //TODO: serialization
        private bool LoadFromDisk(out Chunk deserializedChunk)
        {
			deserializedChunk = null;
            return false;
			var appPath = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
            var chunkDir = Path.Combine(appPath, "NamelessRogue", "Chunks");
			
			var fileName = $"{worldPositionBottomLeftCorner.Y}_{worldPositionBottomLeftCorner.X}";
            var fullPath = Path.Combine(chunkDir, fileName + SaveLoadFormat.Magic.ToLower());

            if (!SaveLoadFormat.IsValidSaveFile(Path.ChangeExtension(fullPath, ".nrws")))
            {
               return false;
            }
            try
            {
                var payload = SaveLoadFormat.ReadGameFile(Path.ChangeExtension(fullPath, ".nrws"));
                var context = new SerializationContext();
                var deserialized = ComplexPartsSerializer.DeserializeChunk(payload, typeof(Chunk), context);
                if (deserialized is Chunk loadedChunk)
                {
                    deserializedChunk = deserialized;
					return true;
                }
            }
            catch (Exception)
            {
                // Fall through to generate new tiles
            }

            return false;
        }


        public void FindIfAnyEntitiesOnChunk()
        {
            foreach (var arr0 in ChunkTiles)
            {
                foreach (var arr1 in arr0)
                {
                    if (arr1 == null)
                    {
                        continue;
                    }
                    foreach (var tile in arr1)
                    {
                        if (tile != null && tile.AnyEntities())
                        {
                            IsAnyEntities = true;
                            return;
                        }
                    }
                }
            }
            IsAnyEntities = false;
		}


        public void Deactivate()
        { 
            isActive = false;
            return;
            // Save chunk to disk before deactivating
            var appPath = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
            var chunkDir = Path.Combine(appPath, "NamelessRogue", "Chunks");
            Directory.CreateDirectory(chunkDir);

            var fileName = $"{worldPositionBottomLeftCorner.Y}_{worldPositionBottomLeftCorner.X}";
            try
            {
                var context = new SerializationContext();
                var payload = ComplexPartsSerializer.SerializeChunk(this, context);
                var fullPath = Path.Combine(chunkDir, fileName + SaveManager.SaveExtension);
                SaveLoadFormat.WriteChunkFile(fullPath, payload, compress: true);
            }
            catch (Exception)
            {
                // Ignore chunk save failures — chunk still deactivates
            }

           
        }

        public void SetTile(int x, int y, int z, Tile tile)
        {
            int bottomLeftX = worldPositionBottomLeftCorner.X;
            int bottomLeftY = worldPositionBottomLeftCorner.Y;

            int localX = Math.Abs(bottomLeftX - x);
            int localY = Math.Abs(bottomLeftY - y);
            SetTileLocal(localX, localY, z, tile);
		}

        public void SetTileLocal(int localX, int localY, int z, Tile tile)
        {
			if (z < 0 || z >= Constants.ChunkHeight)
			{
				return;
			}
			EnsureColumn(localX, localY, z + 1)[z] = tile;
		}

		public Tile GetTileLocal(int localX, int localY, int z)
		{
			var column = ChunkTiles[localX][localY];
			if (column == null || z < 0 || z >= column.Length)
			{
				return null;
			}
			return column[z];
		}

		/// <summary>
		/// Returns the Z-column at (localX, localY), creating it when absent and
		/// growing it to hold at least <paramref name="minLayers"/> layers. Layers
		/// that are never written to are never allocated, so surface-only chunks
		/// stay cheap in RAM.
		/// </summary>
		private Tile[] EnsureColumn(int localX, int localY, int minLayers)
		{
			var column = ChunkTiles[localX][localY];
			if (column == null)
			{
				column = new Tile[minLayers];
				ChunkTiles[localX][localY] = column;
			}
			else if (column.Length < minLayers)
			{
				Array.Resize(ref column, minLayers);
				ChunkTiles[localX][localY] = column;
			}
			return column;
		}

	}
}
