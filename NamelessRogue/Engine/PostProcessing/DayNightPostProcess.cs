using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NamelessRogue.Engine.Abstraction;
using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.Systems;
using NamelessRogue.shell;

namespace NamelessRogue.Engine.PostProcessing
{
    /// <summary>
    /// Standalone post-processing render system: samples the scene off-screen buffer
    /// (bound by NamelessGame before the world systems draw) and the street-light
    /// strength buffer in a pixel shader, and writes the graded result to the back
    /// buffer. Each pixel's light strength modulates the phase tint: lit pixels keep
    /// more of the scene color, dark pixels get the full tint plus a warm lamp glow.
    /// UI systems draw afterwards on top. Depth buffer is left untouched.
    /// </summary>
    public class DayNightPostProcess : BaseSystem
    {
        public override HashSet<Type> Signature { get; } = new HashSet<Type>() { typeof(Position), typeof(Streetlight) };

        private const int LightSpriteSize = 64;
        private const float StreetlightRadiusTiles = 2f; // lit circle radius, in tiles (zoom-adjusted via tile size)
        private static readonly Color StreetlightTint = new Color(128, 104, 75); // warm sodium-lamp glow, dimmed

        private readonly NamelessGame _game;
        private readonly DayNightState _state;
        private SpriteBatch _spriteBatch;
        private Texture2D _lightFalloff;      // radial strength sprite, drawn additively per street light
        private RenderTarget2D _lightBuffer;  // byte back buffer holding per-pixel light strength
        private Point _lightBufferSize = Point.Zero;
        private Effect _postEffect;
        private Vector3 _streetlightTintVector;

        private static readonly BlendState AdditiveBlend = new BlendState
        {
            ColorSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.One,
            AlphaSourceBlend = Blend.One,
            AlphaDestinationBlend = Blend.One
        };

        public DayNightPostProcess(NamelessGame game, DayNightState state)
        {
            _game = game;
            _state = state;
        }

        public override void Update(GameTime gameTime, NamelessGame namelessGame)
        {
            if (!_state.Enabled)
            {
                return;
            }

            _state.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
            var grade = _state.Current;

            EnsureResources(namelessGame.GraphicsDevice);

            var screen = new Rectangle(0, 0, namelessGame.GetActualWidth(), namelessGame.GetActualHeight());
            RenderStreetLights(namelessGame, screen);
            ApplyGrade(namelessGame, screen, grade);

            // Leave blend/depth in a neutral state for the UI systems.
            namelessGame.GraphicsDevice.BlendState = BlendState.AlphaBlend;
            namelessGame.GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        }

        private void EnsureResources(GraphicsDevice device)
        {
            _spriteBatch ??= new SpriteBatch(device);
            _lightFalloff ??= CreateLightFalloff(device);

            if (_postEffect == null)
            {
                _postEffect = _game.Content.Load<Effect>("DayNightPostProcess");
                _streetlightTintVector = new Vector3(StreetlightTint.R / 255f, StreetlightTint.G / 255f, StreetlightTint.B / 255f);
            }
        }

        /// <summary>
        /// Builds the radial strength sprite procedurally: white at the center,
        /// fading to black at the rim. The shader samples the red channel, so the
        /// gradient is written to all channels.
        /// </summary>
        private Texture2D CreateLightFalloff(GraphicsDevice device)
        {
            var texture = new Texture2D(device, LightSpriteSize, LightSpriteSize, false, SurfaceFormat.Color);
            var data = new Color[LightSpriteSize * LightSpriteSize];
            var center = new Vector2((LightSpriteSize - 1) / 2f, (LightSpriteSize - 1) / 2f);
            var maxDist = (LightSpriteSize - 1) / 2f;

            for (int y = 0; y < LightSpriteSize; y++)
            {
                for (int x = 0; x < LightSpriteSize; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center) / maxDist;
                    float strength = Math.Clamp(1f - dist, 0f, 1f);
                    strength *= strength; // soften the rim
                    data[y * LightSpriteSize + x] = new Color(strength, strength, strength, strength);
                }
            }

            texture.SetData(data);
            return texture;
        }

        /// <summary>
        /// Renders one additive radial-gradient circle per street light into the
        /// half-resolution strength buffer. The buffer is rebuilt every frame since
        /// lights are static in world space but the camera moves.
        /// </summary>
        private void RenderStreetLights(NamelessGame game, Rectangle screen)
        {
            var device = game.GraphicsDevice;
            var camera = game.CameraEntity.GetComponentOfType<ConsoleCamera>();
            if (camera == null)
            {
                return;
            }

            int tile = game.GetSettings().GetFontSizeZoomed();
            int bufferWidth = Math.Max(1, screen.Width / 2);
            int bufferHeight = Math.Max(1, screen.Height / 2);
            if (_lightBuffer == null || _lightBufferSize.X != bufferWidth || _lightBufferSize.Y != bufferHeight)
            {
                _lightBuffer?.Dispose();
                _lightBuffer = new RenderTarget2D(device, bufferWidth, bufferHeight, false, SurfaceFormat.Color, DepthFormat.None);
                _lightBufferSize = new Point(bufferWidth, bufferHeight);
            }

            // Buffer is half screen resolution, so world-pixel radii are halved here.
            float radius = StreetlightRadiusTiles * tile / 2f;
            var lightRect = new Rectangle(0, 0, (int)(radius * 2f), (int)(radius * 2f));
            var halfTile = new Vector2(tile / 2f, tile / 2f);

            device.SetRenderTarget(_lightBuffer);
            device.Clear(Color.Black);
            _spriteBatch.Begin(SpriteSortMode.Deferred, AdditiveBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);
            foreach (Entity entity in RegisteredEntities)
            {
                var position = entity.GetComponentOfType<Position>();
                if (position == null)
                {
                    continue;
                }

                var screenPoint = new Vector2((position.X - camera.Position.X) * tile, (position.Y - camera.Position.Y) * tile) + halfTile;
                if (screenPoint.X < -radius || screenPoint.X > screen.Width + radius ||
                    screenPoint.Y < -radius || screenPoint.Y > screen.Height + radius)
                {
                    continue; // light is fully off-screen
                }

                lightRect.X = (int)(screenPoint.X / 2f - radius);
                lightRect.Y = (int)(screenPoint.Y / 2f - radius);
                _spriteBatch.Draw(_lightFalloff, lightRect, Color.White);
            }
            _spriteBatch.End();
            device.SetRenderTarget(null);
        }

        /// <summary>
        /// Grades the scene buffer through the pixel shader onto the back buffer.
        /// The world systems already drew into the scene buffer bound by NamelessGame;
        /// here we only sample it, resolve to the back buffer, and let UI systems
        /// draw on top of the result.
        /// </summary>
        private void ApplyGrade(NamelessGame game, Rectangle screen, DayGrade grade)
        {
            var sceneBuffer = game.RenderTarget;
            if (sceneBuffer == null || _lightBuffer == null)
            {
                return;
            }

            var device = game.GraphicsDevice;
            device.SetRenderTarget(null);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;

            _postEffect.CurrentTechnique = _postEffect.Techniques["PostProcess"];
            _postEffect.Parameters["SceneTexture"].SetValue(sceneBuffer);
            _postEffect.Parameters["LightTexture"].SetValue(_lightBuffer);
            _postEffect.Parameters["Tint"].SetValue(grade.Tint);
            _postEffect.Parameters["Glow"].SetValue(grade.Glow);
            _postEffect.Parameters["StreetlightTint"].SetValue(_streetlightTintVector);
            _postEffect.Parameters["StreetlightIntensity"].SetValue(DarknessOf(grade));

            foreach (EffectPass pass in _postEffect.CurrentTechnique.Passes)
            {
                pass.Apply();
            }

            device.DrawUserPrimitives(PrimitiveType.TriangleList, FullscreenQuad, 0, 2);
        }

        /// <summary>
        /// How much of the phase tint should be applied: night (dark tint) keeps
        /// lamps strong, daytime (white tint) fades them out completely.
        /// </summary>
        private static float DarknessOf(DayGrade grade)
        {
            return Math.Max(1f - grade.Tint.X, Math.Max(1f - grade.Tint.Y, 1f - grade.Tint.Z));
        }

        // Clip-space fullscreen quad (independent of resolution and viewport).
        private static readonly VertexPositionTexture[] FullscreenQuad =
        {
            new VertexPositionTexture(new Vector3(-1, 1, 0), new Vector2(0, 0)),
            new VertexPositionTexture(new Vector3(-1, -1, 0), new Vector2(0, 1)),
            new VertexPositionTexture(new Vector3(1, 1, 0), new Vector2(1, 0)),
            new VertexPositionTexture(new Vector3(-1, -1, 0), new Vector2(0, 1)),
            new VertexPositionTexture(new Vector3(1, -1, 0), new Vector2(1, 1)),
            new VertexPositionTexture(new Vector3(1, 1, 0), new Vector2(1, 0)),
        };
    }
}