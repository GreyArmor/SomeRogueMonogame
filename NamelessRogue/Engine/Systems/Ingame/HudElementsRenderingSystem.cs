using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Components.Stats;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.UI;
using NamelessRogue.shell;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NamelessRogue.Engine.Systems.Ingame
{
    internal class HudElementsRenderingSystem : RenderingSystem
    {
        AnimatedSpriteNR healthBar = null;
        AnimatedSpriteNR energyBar = null;
        AnimatedSpriteNR actionPointsBar = null;
        int healthValue = 0;
        string haealthBarAnimation = "h0";
        public static Vector2 HealthPosition = new Vector2(20, 20) { };

        public static Vector2 EnergyPosition = new Vector2(150, 20) { };

        public static Vector2 ActionPointsPosition = new Vector2(280, 20) { };

        public static Vector2 BuffsPosition = new Vector2(20, 100) { };

        const float BarGap = 24; // vertical space between stacked bars, leaving room for the value text above each one

        public HudElementsRenderingSystem(GameSettings settings) : base(settings)
        {
            healthBar = SpriteLibrary.SpritesAnimated["healthbar"];
            energyBar = SpriteLibrary.SpritesAnimated["energybar"];
            actionPointsBar = SpriteLibrary.SpritesAnimated["actionpointbar"];

            // stack the bars vertically, top to bottom
            HealthPosition = new Vector2(20, 20);
            EnergyPosition = HealthPosition + new Vector2(0, healthBar.Size.Y + BarGap);
            ActionPointsPosition = EnergyPosition + new Vector2(0, energyBar.Size.Y + BarGap);
        }

        public override void Update(GameTime gameTime, NamelessGame game)
        {
            Player player = game.PlayerEntity.GetComponentOfType<Player>();
            var stats = game.PlayerEntity.GetComponentOfType<CharacterStats>();
            var actionPoints = game.PlayerEntity.GetComponentOfType<ActionPoints>();


            var turn = game.CurrentGame.Turn;

            var healthValue = stats.Health.Value;

            float healthRatio = stats.Health.Value / (float)stats.Health.MaxValue;
            float energyRatio = stats.Energy.Value / (float)stats.Energy.MaxValue;
            float actionPointsRatio = Math.Clamp(actionPoints.Points / 100f, 0f, 1f);

            var haealthBarAnimation = healthRatio < 0.1 ? "h0" : healthRatio < 0.2 ? "h1" : healthRatio < 0.3 ? "h2" : healthRatio < 0.4 ? "h3" : healthRatio < 0.5 ? "h4" : healthRatio < 0.6 ? "h5" : healthRatio < 0.7 ? "h6" : healthRatio < 0.8 ? "h7" : healthRatio < 0.9 ? "h8" : healthRatio < 1 ? "h9" : "idle";
            var energyBarAnimation = energyRatio < 0.1 ? "e0" : energyRatio < 0.2 ? "e1" : energyRatio < 0.3 ? "e2" : energyRatio < 0.4 ? "e3" : energyRatio < 0.5 ? "e4" : energyRatio < 0.6 ? "e5" : energyRatio < 0.7 ? "e6" : energyRatio < 0.8 ? "e7" : energyRatio < 0.9 ? "e8" : energyRatio < 1 ? "e9" : "idle";
            var actionPointsBarAnimation = actionPointsRatio < 0.1 ? "a0" : actionPointsRatio < 0.2 ? "a1" : actionPointsRatio < 0.3 ? "a2" : actionPointsRatio < 0.4 ? "a3" : actionPointsRatio < 0.5 ? "a4" : actionPointsRatio < 0.6 ? "a5" : actionPointsRatio < 0.7 ? "a6" : actionPointsRatio < 0.8 ? "a7" : actionPointsRatio < 0.9 ? "a8" : actionPointsRatio < 1 ? "a9" : "idle";

            if (Keyboard.GetState().IsKeyDown(Keys.K))
            {
                stats.Energy.Value--;
            }
            else if ((Keyboard.GetState().IsKeyDown(Keys.I)))
            {
                stats.Energy.Value++;
            }               

            healthBar.SetCurrentLoop(haealthBarAnimation);
            energyBar.SetCurrentLoop(energyBarAnimation);
            if (actionPointsBar._animations.ContainsKey(actionPointsBarAnimation))
            {
                actionPointsBar.SetCurrentLoop(actionPointsBarAnimation);
            }
            game.Batch.Begin();
            healthBar.Draw(game, gameTime, HealthPosition, healthBar.Size, new Vector2(1, 1f), Vector2.Zero, 0f, Microsoft.Xna.Framework.Color.White);
            energyBar.Draw(game, gameTime, EnergyPosition, energyBar.Size, new Vector2(1, 1f), Vector2.Zero, 0f, Microsoft.Xna.Framework.Color.White);
            actionPointsBar.Draw(game, gameTime, ActionPointsPosition, actionPointsBar.Size, new Vector2(1, 1f), Vector2.Zero, 0f, Microsoft.Xna.Framework.Color.White);
            game.Batch.End();
        }
    }
}
