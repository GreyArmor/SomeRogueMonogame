using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended.Content;
using MonoGame.Extended.Graphics;
using MonoGame.Extended.Serialization;
using MonoGame.Extended.Serialization.Json;
using NamelessRogue.shell;
using SharpDX.Direct3D9;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Sprite = MonoGame.Extended.Graphics.Sprite;
using AsepriteDotNet.Aseprite;
using AsepriteDotNet.IO;
using MonoGame.Aseprite;
using System.IO;
using AsepriteDotNet.Processors;
using AnimatedSprite = MonoGame.Aseprite.AnimatedSprite;
using RogueSharp;
using Path = System.IO.Path;

namespace NamelessRogue.Engine.Infrastructure
{

	internal class SpriteLibrary
	{
        public static readonly Dictionary<string, string> SpriteIdToPath = new Dictionary<string, string>();
        public static readonly Dictionary<string, AnimatedSpriteNR> SpritesAnimated = new Dictionary<string, AnimatedSpriteNR>();
        public static readonly Dictionary<string, Sprite> SpritesStatic = new Dictionary<string, Sprite>();
        static NamelessGame game;

        public static void AddAnimatedSprite(string id, string path)
        {
            var sprite = CreateSprite(path);
            SpritesAnimated.Add(id, sprite);
        }

        public static void RemoveAnimatedSprite(string id)
        {
            SpritesAnimated.Remove(id);
        }

        public static void RemoveStaticSprite(string id)
        {
            SpritesStatic.Remove(id);
        }

        public static void AddStaticSprite(string id, string path)
        {
            AddStaticSprite(id, game.Content.Load<Texture2D>(path));
        }

        public static void AddStaticSprite(string id, Texture2D texture)
        {
            var sprite = new Sprite(texture);
            SpritesStatic.Add(id, sprite);
        }

        public static AnimatedSpriteNR CreateSprite(string path)
        {
            AsepriteFile aseFile;
            using (Stream stream = File.OpenRead(path))
            {
                aseFile = AsepriteFileLoader.FromStream(Path.GetFileName(path), stream, preMultiplyAlpha: true);
            }

            AnimatedSpriteNR sprite = new AnimatedSpriteNR(aseFile.CanvasWidth, aseFile.CanvasHeight);

            //todo: update this line and remove legacy method as mention in the method description
            var spriteSheet = aseFile.CreateSpriteSheet(game.GraphicsDevice, null);

            var firstAnimation = "";

            foreach (var animTag in spriteSheet.GetAnimationTagNames())
            {
                if (firstAnimation == "")
                {
                    firstAnimation = animTag;
                }
                var animation = spriteSheet.CreateAnimatedSprite(animTag);
                var tag = spriteSheet.GetAnimationTag(animTag);
                var duration = tag.Frames.ToArray().Sum(frame => frame.Duration.Milliseconds);
                sprite.Add(animTag, animation, duration);
            }

            sprite.SetCurrentLoop(firstAnimation);
            return sprite;
        }

        public static void Initialize(NamelessGame namelessGame)
        {

            //TODO: AUTOMATE THE LOADING
            game = namelessGame;

            SpriteIdToPath.Add("ZeroAndOne", "Content\\Sprites\\ZeroAndOne.ase");
            SpriteIdToPath.Add("ZeroAndOne2", "Content\\Sprites\\ZeroAndOne2.ase");
            SpriteIdToPath.Add("computer1", "Content\\Sprites\\AnimatedFurniture\\computer1.ase");
            SpriteIdToPath.Add("healthbar", "Content\\Sprites\\healthbar.ase");
            SpriteIdToPath.Add("energybar", "Content\\Sprites\\energybar.ase");
            SpriteIdToPath.Add("actionpointbar", "Content\\Sprites\\actionpointbar.ase");
            SpriteIdToPath.Add("drone_recon", "Content\\Sprites\\drone_recon.ase");
            SpriteIdToPath.Add("Xelanoi", "Content\\Sprites\\Xelanoi.ase");
            SpriteIdToPath.Add("fire1", "Content\\Sprites\\Fire\\fire1.ase");
            SpriteIdToPath.Add("fire2", "Content\\Sprites\\Fire\\fire2.ase");
            SpriteIdToPath.Add("fire3", "Content\\Sprites\\Fire\\fire3.ase");
            SpriteIdToPath.Add("box", "Sprites\\box");
            SpriteIdToPath.Add("boxMetal", "Sprites\\boxMetal");
            SpriteIdToPath.Add("barrel", "Sprites\\barrel");
            SpriteIdToPath.Add("bullet", "Sprites\\bullet");
            SpriteIdToPath.Add("test_car", "Content\\Sprites\\test_car_sprite.ase");

            AddAnimatedSprite("ZeroAndOne", "Content\\Sprites\\ZeroAndOne.ase");
            AddAnimatedSprite("ZeroAndOne2", "Content\\Sprites\\ZeroAndOne2.ase");
            AddAnimatedSprite("computer1", "Content\\Sprites\\AnimatedFurniture\\computer1.ase");
            AddAnimatedSprite("healthbar", "Content\\Sprites\\healthbar.ase");
            AddAnimatedSprite("energybar", "Content\\Sprites\\energybar.ase");
            AddAnimatedSprite("actionpointbar", "Content\\Sprites\\actionpointbar.ase");
            AddAnimatedSprite("drone_recon", "Content\\Sprites\\drone_recon.ase");
            AddAnimatedSprite("Xelanoi", "Content\\Sprites\\Xelanoi.ase");

            AddAnimatedSprite("fire1", "Content\\Sprites\\Fire\\fire1.ase");
            AddAnimatedSprite("fire2", "Content\\Sprites\\Fire\\fire2.ase");
            AddAnimatedSprite("fire3", "Content\\Sprites\\Fire\\fire3.ase");

            AddAnimatedSprite("test_car", "Content\\Sprites\\test_car_sprite.ase");

            AddStaticSprite("box", "Sprites\\box");
            AddStaticSprite("boxMetal", "Sprites\\boxMetal");
            AddStaticSprite("barrel", "Sprites\\barrel");
            AddStaticSprite("bullet", "Sprites\\bullet");

            for (int i = 1; i <= 21; i++)
            {
                AddStaticSprite($@"garbage{i}", $@"Sprites\\Garbage\\garbage{i}");
            }
        }       
    }
}
