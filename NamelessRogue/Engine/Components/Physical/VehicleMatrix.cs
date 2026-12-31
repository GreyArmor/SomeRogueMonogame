using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NamelessRogue.Engine.Components.Physical
{
    public class Vehicle : Component
    {        
        public Vehicle() { }
        public Vehicle(Vector2 position, Vector2 directionNormal, int width, int height, Point pivot, int fuel, int maxSpeed, int acceleration)
        {
            Position = position;
            DirectionNormal = directionNormal;
            Width = width;
            Height = height;
            Pivot = pivot;
            Fuel = fuel;
            MaxSpeed = maxSpeed;
            Acceleration = acceleration;
            OccupationMatrix = new Point[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    OccupationMatrix[y * width + x] = new Point(x, y);
                }
            }
        }
        public Vector2 Position { get; set; }
        public Vector2 DirectionNormal { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public Point Pivot { get; set; }
        public int Fuel { get; set; }
        public int MaxSpeed { get; set; }
        public int Acceleration { get; set; }
        public Point[] OccupationMatrix { get; set; }
    }
}
