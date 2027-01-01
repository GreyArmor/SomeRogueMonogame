using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using MonoGame.Extended.Timers;
using NamelessRogue.Engine.Abstraction;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Components._3D;
using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Generation.World;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.UI;
using NamelessRogue.Engine.Utility;
using NamelessRogue.shell;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Color = Microsoft.Xna.Framework.Color;
using Tile = NamelessRogue.Engine.Components.ChunksAndTiles.Tile;
using VertexBuffer = Microsoft.Xna.Framework.Graphics.VertexBuffer;

namespace NamelessRogue.Engine.Systems.Ingame
{

    internal class LightSource
    {
        //Texture2D shadowMap;
        RenderTarget2D shadowMapRenderTarget;
        Vector3 position;
        Vector3 lookAtPoint;
        Matrix lightsViewProjectionMatrix;
        Vector4 lightColor;
        int frustrumHeight;
        int frustrumWidth;
        float lightPower;
        float ambient;
        public LightSource(GraphicsDevice device, int frustrumWidth, int frustrumHeight, Vector3 position, Vector3 lookAtPoint, Vector4 lightColor)
        {
            shadowMapRenderTarget = new RenderTarget2D(device, frustrumWidth, frustrumHeight, true, SurfaceFormat.Bgr32SRgb, DepthFormat.Depth24);
            this.position = position;
            this.LookAtPoint = lookAtPoint;
            this.lightColor = lightColor;
            this.frustrumHeight = frustrumHeight;
            this.frustrumWidth = frustrumWidth;
            Matrix view = Matrix.CreateLookAt(position, lookAtPoint, new Vector3(0, 0, 1));
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(45f), 1f, 0.001f, 100f);
            lightsViewProjectionMatrix = view * projection;
        }

        public Vector3 Position { get => position; set => position = value; }
        public Vector3 LookAtPoint { get => lookAtPoint; set => lookAtPoint = value; }
        public RenderTarget2D ShadowMapRenderTarget { get => shadowMapRenderTarget; set => shadowMapRenderTarget = value; }
        public float LightPower { get => lightPower; set => lightPower = value; }
        public float Ambient { get => ambient; set => ambient = value; }
        public Matrix LightsViewProjectionMatrix { get => lightsViewProjectionMatrix; set => lightsViewProjectionMatrix = value; }
        public Vector4 LightColor { get => lightColor; set => lightColor = value; }

        public void RecalculateMatrix()
        {
            var dir = -position;
            dir.Y = 2;
            dir.Normalize();
            Matrix view = Matrix.CreateLookAt(position, LookAtPoint, new Vector3(0, 0, 1));
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(45f), 1f, 0.001f, 100f);
            lightsViewProjectionMatrix = view * projection;
        }

    }

    public class RenderingSystem3D : BaseSystem
	{
		public override HashSet<Type> Signature { get; }

		public static readonly VertexDeclaration VertexDeclaration = new VertexDeclaration
		(
			new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
			new VertexElement(sizeof(float) * 3, VertexElementFormat.Vector4, VertexElementUsage.Color, 0),
			new VertexElement(sizeof(float) * 7, VertexElementFormat.Vector4, VertexElementUsage.Color, 1),
			new VertexElement(sizeof(float) * 11, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
			new VertexElement(sizeof(float) * 13, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0)
		);



        public static readonly VertexDeclaration TerrainVertexDeclaration = new VertexDeclaration
        (
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 1)
        );

        public static readonly VertexDeclaration VertexShaderInstanceInput = new VertexDeclaration
		(
			//this is 4x4 matrix, transferred as instructed in https://learn.microsoft.com/en-us/windows/win32/direct3d9/efficiently-drawing-multiple-instances-of-geometry
			new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1),
			new VertexElement(sizeof(float) * 4, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2),
			new VertexElement(sizeof(float) * 8, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 3),
			new VertexElement(sizeof(float) * 12, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 4)
		);

		public static readonly VertexDeclaration VertexShaderBillboardInstanceDataInput = new VertexDeclaration
		(
			new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1)
		);


		[StructLayout(LayoutKind.Sequential, Pack = 1)]
		public struct VertexShaderInstanceMatrix
		{
			// ReSharper disable NotAccessedField.Local
			private Vector4 row1;
			private Vector4 row2;
			private Vector4 row3;
			private Vector4 row4;

			public VertexShaderInstanceMatrix(Matrix matrix)
			{
				row1 = new Vector4(matrix[0, 0], matrix[0, 1], matrix[0, 2], matrix[0, 3]);
				row2 = new Vector4(matrix[1, 0], matrix[1, 1], matrix[1, 2], matrix[1, 3]);
				row3 = new Vector4(matrix[2, 0], matrix[2, 1], matrix[2, 2], matrix[2, 3]);
				row4 = new Vector4(matrix[3, 0], matrix[3, 1], matrix[3, 2], matrix[3, 3]);
			}
		}


		[StructLayout(LayoutKind.Sequential, Pack = 1)]
		public struct VertexShaderBillboardInstanceData
		{
			// ReSharper disable NotAccessedField.Local
			public Vector3 position;

			public VertexShaderBillboardInstanceData(Vector3 pos)
			{
				position = new Vector3(pos.X, pos.Y, pos.Z);
			}
		}



		Effect effect;
		Effect shadedInstancedEffect;

		SamplerState sampler = new SamplerState()
		{
			AddressU = TextureAddressMode.Clamp,
			AddressV = TextureAddressMode.Clamp,
			AddressW = TextureAddressMode.Clamp,
			Filter = TextureFilter.Anisotropic,
			FilterMode = TextureFilterMode.Default,
			MaxMipLevel = 0,
			MaxAnisotropy = 0,

		};

		LightSource sunLight;
		float angleRotation = 70;
		public RenderingSystem3D(GameSettings settings, NamelessGame game)
		{
			Signature = new HashSet<Type>
			{
				typeof(Drawable),
				typeof(Position),
				typeof(Model3DReference)
			};

			sunLight = new LightSource(game.GraphicsDevice, 2048, 2048, new Vector3(10, -10f, 5f), new Vector3(1, 0, 0), new Vector4(1, 1, 1, 1));
		}

		void CalculateSun(float angle, Vector3 landCentre)
		{
			float offset = 3;
			sunLight.Position = new Vector3(LandCenter.X + (MathF.Cos(angle) * offset), LandCenter.Y, LandCenter.Z + (MathF.Sin(angle) * offset));
			sunLight.LookAtPoint = LandCenter;
			sunLight.RecalculateMatrix();
		}


		class ModelInstance
		{
			public string modelId;
			public Matrix position;
		}
		//for test
		List<ModelInstance> objectsToDraw = new List<ModelInstance>();
		bool once = true;

		VertexBuffer hackBuffer;
		IndexBuffer hackBufferIndices;
		private void CreateshadowMapEdgeHackMesh(NamelessGame game)
		{
			List<Vector3> points = new List<Vector3>();
			var size = 10000f;
			points.Add(new Vector3(-size, -size, 0));
			points.Add(new Vector3(size, -size, 0));
			points.Add(new Vector3(size, size, 0));
			points.Add(new Vector3(-size, size, 0));

			List<int> indices = new List<int>() { 0, 1, 2, 2, 3, 1 };

			Queue<Vertex3D> vertices = new Queue<Vertex3D>();
			foreach (var point in points)
			{
				var vertex = new Systems.Ingame.Vertex3D(point,
				new Vector4(0, 0, 0, 1),
				new Vector4(0, 0, 0, 1), new Vector2(0, 0), Vector3.UnitZ);
				vertices.Enqueue(vertex);
			}
			hackBuffer = new Microsoft.Xna.Framework.Graphics.VertexBuffer(game.GraphicsDevice, RenderingSystem3D.VertexDeclaration, vertices.Count, Microsoft.Xna.Framework.Graphics.BufferUsage.None);
			hackBuffer.SetData<Vertex3D>(vertices.ToArray());
			hackBufferIndices = new Microsoft.Xna.Framework.Graphics.IndexBuffer(game.GraphicsDevice, Microsoft.Xna.Framework.Graphics.IndexElementSize.ThirtyTwoBits, indices.Count, Microsoft.Xna.Framework.Graphics.BufferUsage.None);
			hackBufferIndices.SetData<int>(indices.ToArray());
		}
		Vector3 LandCenter;
		public override void Update(GameTime gameTime, NamelessGame game)
		{
            game.GraphicsDevice.Clear(ClearOptions.DepthBuffer, Color.Transparent, 1.0f, 0);

            game.GraphicsDevice.BlendState = BlendState.Opaque;
			game.GraphicsDevice.SamplerStates[0] = sampler;
			game.GraphicsDevice.DepthStencilState = DepthStencilState.Default;
			game.GraphicsDevice.RasterizerState = RasterizerState.CullClockwise;
         

            Entity worldEntity = game.WorldTemplateEntity;
            IWorldProvider worldProvider = null;
            if (worldEntity != null)
            {
                worldProvider = worldEntity.GetComponentOfType<WorldTemplate>().WorldMap.Chunks;
            }
            if (once)
			{
				effect = game.Content.Load<Effect>("ChunkShader3D");
				shadedInstancedEffect = game.Content.Load<Effect>("ObjectsShader");
				
				//CreateshadowMapEdgeHackMesh(game);
				SetupDebugDraw(game.GraphicsDevice);
				once = false;
				//var chunkGeometries = game.ChunkGeometryEntiry.GetComponentOfType<Chunk3dGeometryHolder>();
				//var landBounds = Microsoft.Xna.Framework.BoundingBox.CreateFromPoints(chunkGeometries.ChunkGeometries.Values.Select(x => (x.Item1.Bounds.Max + x.Item1.Bounds.Min) / 2));
				//LandCenter = (landBounds.Max + landBounds.Min) / 2;
			}
            var cameraEntity = game.CameraEntity;
            ConsoleCamera consoleCamera = cameraEntity.GetComponentOfType<ConsoleCamera>();
            Screen screen = cameraEntity.GetComponentOfType<Screen>();
            Commander commander = game.Commander;
            screen = UpdateZoom(game, commander, cameraEntity, screen, out bool zoomUpdate);
            int fsz = game.Settings.GetFontSizeZoomed();

            objectsToDraw = Get3dObjects(game, screen, consoleCamera, game.Settings, gameTime);

            // Top-down view: camera directly above the origin, looking straight down.
            // Up = Backward keeps the look-at non-degenerate and makes the car's
            // length axis (Z) run screen-vertical, with the roof facing the camera.
            Vector3 _cameraPosition = new Vector3(0f, 15f, 0f);
			Vector3 _cameraTarget = Vector3.Zero;
			// Rotate around Y (the camera's view axis): rotation happens in the screen
			// plane, so the car's length/width swap with true proportions.
			// NOTE: xWorldViewProjection must stay in world * view * projection order —
			// the shader transforms row vectors (mul(pos, M)), so anything after the
			// projection distorts clip space (car squashed/disappearing).
			Matrix world = Matrix.CreateRotationY(MathHelper.ToRadians(45f));
            Matrix view = Matrix.CreateLookAt(_cameraPosition, _cameraTarget, Vector3.Backward);
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(
                MathHelper.ToRadians(45f),
                game.GraphicsDevice.Viewport.AspectRatio,
                0.1f,
                1000f);
            //BoundingFrustum cameraFrustrum = new BoundingFrustum(camera.View * camera.Projection);

            //	angleRotation += 0.01f;
            if (angleRotation > 360) angleRotation -= 360;
			CalculateSun(angleRotation, LandCenter);

		
			void _setParameters(Effect shader)
			{
				shader.Parameters["xViewProjection"].SetValue(view * projection);
				shader.Parameters["xWorldViewProjection"].SetValue(world * view * projection);
				shader.Parameters["xView"].SetValue(view);
				shader.Parameters["xProjection"].SetValue(projection);
				shader.Parameters["CameraPosition"].SetValue(new Vector3(0, 0, 1));
				shader.Parameters["xWorldMatrix"].SetValue(world);
				shader.Parameters["xLightPos"].SetValue(sunLight.Position);
				shader.Parameters["xLightPower"].SetValue(1f);
				shader.Parameters["xAmbient"].SetValue(0.2f);
				shader.Parameters["xLightsWorldViewProjection"].SetValue(sunLight.LightsViewProjectionMatrix);
			}

			_setParameters(effect);
			_setParameters(shadedInstancedEffect);
			shadedInstancedEffect.Parameters["xLightPower"].SetValue(1f);
			shadedInstancedEffect.Parameters["xAmbient"].SetValue(0.7f);
			// Test path: draw straight to whatever render target is currently bound
			// (back buffer, or the scene buffer when day/night post-processing is on).
			// No shadow-map ping-pong — ColorTech doesn't sample the shadow map.
			RenderTestModel(game);


        }

        private static Screen UpdateZoom(NamelessGame game, Commander commander, Entity cameraEntity, Screen screen, out bool zoomUpdate)
        {
            zoomUpdate = false;
            if (commander.DequeueCommand(out ZoomCommand zoom))
            {
                var settings = game.GetSettings();


                cameraEntity.RemoveComponent(screen);

                if (zoom.ZoomOut)
                {
                    if (settings.Zoom < 16)
                    {
                        settings.Zoom *= 2;
                    }
                    else
                    {
                        settings.Zoom = 1;
                    }
                }
                else
                {
                    if (settings.Zoom > 1)
                    {
                        settings.Zoom /= 2;
                    }
                    else
                    {
                        settings.Zoom = 16;
                    }
                }
                screen = new Screen(settings.GetWidthZoomed(), settings.GetHeightZoomed());
                cameraEntity.AddComponent(screen);
                zoomUpdate = true;
            }

            return screen;
        }

        LineDrawer debugDraw;
		protected void SetupDebugDraw(GraphicsDevice device)
		{
			debugDraw = new LineDrawer(device);
		}

		void DrawDebugAxis(GraphicsDevice device, Camera3D camera)
		{
			debugDraw.Begin(camera.View, camera.Projection);

			BoundingFrustum frustum = new BoundingFrustum(sunLight.LightsViewProjectionMatrix);

			debugDraw.DrawWireFrustum(frustum, Color.Red);

			debugDraw.End();


		}

        private List<ModelInstance> Get3dObjects(NamelessGame game, Screen screen, ConsoleCamera camera, GameSettings settings, GameTime gameTime)
        {
            var objects = new List<ModelInstance>();
            foreach (var entity in RegisteredEntities)
            {

                var playerPosition = game.PlayerEntity.GetComponentOfType<Position>();
				var playerPosZ = playerPosition.Z;
                var position = entity.GetComponentOfType<Position>();
                var distance = (position.Point.ToPoint() - playerPosition.Point.ToPoint()).ToVector2().Length();

                if (distance > Constants.DebugVisionRangePlusOne)
                { continue; }

                var geometry3d = entity.GetComponentOfType<Geometry3D>();


                if (position.Z != playerPosZ)
                { continue; }

                Point screenPoint = camera.PointToScreen(position.X, position.Y);

                if (screenPoint.X >= screen.Width || screenPoint.Y >= screen.Height || screenPoint.X < 0 || screenPoint.Y < 0)
                {
                    continue;
                }

                var isVisible = screen.ScreenBuffer[screenPoint.X, screenPoint.Y].isVisible;

                if (!isVisible)
                {
                    continue;
                }


                int tileHeight = game.GetSettings().GetFontSizeZoomed();
                int tileWidth = game.GetSettings().GetFontSizeZoomed();

                int height = tileHeight;
                int width = tileWidth;
                float rotation = 0f;

                var vehicle = entity.GetComponentOfType<Vehicle>();
                var modelId = entity.GetComponentOfType<Model3DReference>()?.ModelId;
                if (vehicle != null)
                {
                    height *= vehicle.Height;
                    width *= vehicle.Width;
                    rotation = vehicle.DirectionNormal.ToAngle();
                    //rotation = 1f;
                    vehicle.DirectionNormal = Vector2.Rotate(vehicle.DirectionNormal, 0.01f);

					objects.Add(new ModelInstance() { modelId = modelId, position = Matrix.Identity });//Matrix.CreateTranslation((screenPoint.X * tileWidth) + (tileWidth / 2), (screenPoint.Y * tileHeight) + (tileWidth / 2), 0) });

                }
            }
			return objects;
        }        
		private void RenderDebug(NamelessGame game)
		{
			/*var device = game.GraphicsDevice;
			var chunkGeometries = game.ChunkGeometryEntiry.GetComponentOfType<Chunk3dGeometryHolder>();
			effect.CurrentTechnique = effect.Techniques["ColorTech"];
			var geometry = ModelsLibrary.Models["cube"];

			foreach (EffectPass pass in effect.CurrentTechnique.Passes)
			{
				pass.Apply();

				device.SetVertexBuffer(geometry.Buffer);
				device.Indices = geometry.IndexBuffer;

				device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, geometry.TriangleCount);
			}*/
		}

		private void RenderChunks(NamelessGame game)
		{/*
			var device = game.GraphicsDevice;
			var chunkGeometries = game.ChunkGeometryEntiry.GetComponentOfType<Chunk3dGeometryHolder>();
			effect.CurrentTechnique = effect.Techniques["TerrrainTextureTechShadowMap"];
			foreach (var geometryTuple in chunkGeometries.ChunkGeometries.Values)
			{
				var geometry = geometryTuple.Item1;
				var terrainGeometry = geometryTuple.Item2;
				foreach (EffectPass pass in effect.CurrentTechnique.Passes)
				{
					pass.Apply();

					device.SetVertexBuffer(terrainGeometry.Buffer);
					device.Indices = geometry.IndexBuffer;

					device.DrawIndexedPrimitives(PrimitiveType.TriangleStrip, 0, 0, geometry.TriangleCount);
				}
			}*/
		}

		int terrainTriangleCount = ((Constants.ChunkSize * 2) + 4) * Constants.ChunkSize;
        private void RenderChunksToShadowMap(NamelessGame game, Camera3D camera)
        {
          /*  var device = game.GraphicsDevice;
            var chunkGeometries = game.ChunkGeometryEntiry.GetComponentOfType<Chunk3dGeometryHolder>();
            effect.CurrentTechnique = effect.Techniques["TerrrainTextureTechShadowMap"];

            foreach (var geometryTuple in chunkGeometries.ChunkGeometries.Values)
            {
                var geometry = geometryTuple.Item1;
                var terrainGeometry = geometryTuple.Item2;
                effect.Parameters["tileAtlas"].SetValue(geometry.Material);
                effect.Parameters["xWorldMatrix"].SetValue(Constants.ScaleDownMatrix * terrainGeometry.WorldOffset);

                device.SetVertexBuffer(terrainGeometry.Buffer);

                EffectPass pass = effect.CurrentTechnique.Passes[0];
                pass.Apply();
                device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, terrainTriangleCount);
            }

			*/
        }
		private void RenderChunksWithShadows(NamelessGame game, Camera3D camera)
		{/*
			var device = game.GraphicsDevice;
			var chunkGeometries = game.ChunkGeometryEntiry.GetComponentOfType<Chunk3dGeometryHolder>();
			effect.CurrentTechnique = effect.Techniques["TerrrainTextureTechShadowMap"];

			foreach (var geometryTuple in chunkGeometries.ChunkGeometries.Values)
			{
				var geometry = geometryTuple.Item1;
				var terrainGeometry = geometryTuple.Item2;
                effect.Parameters["tileAtlas"].SetValue(geometry.Material);
                effect.Parameters["xWorldMatrix"].SetValue(Constants.ScaleDownMatrix * terrainGeometry.WorldOffset);

                device.SetVertexBuffer(terrainGeometry.Buffer);

                EffectPass pass = effect.CurrentTechnique.Passes[1];
				pass.Apply();

            
                device.DrawPrimitives(PrimitiveType.TriangleStrip, 0, terrainTriangleCount);
			}*/
		}

		private void RenderHackBufferToShadowMap(NamelessGame game)
		{
			/*
			var device = game.GraphicsDevice;
			var chunkGeometries = game.ChunkGeometryEntiry.GetComponentOfType<Chunk3dGeometryHolder>();
			effect.CurrentTechnique = effect.Techniques["ColorTechShadowMap"];
			EffectPass pass = effect.CurrentTechnique.Passes[0];
			pass.Apply();

			device.SetVertexBuffer(hackBuffer);
			device.Indices = hackBufferIndices;

			device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, 2);*/

		}

		Dictionary<string, int> cacheCheckDictionary = new Dictionary<string, int>();
		Dictionary<string, VertexBuffer> instanceBufferCache = new Dictionary<string, VertexBuffer>();
		private void RenderObjects(NamelessGame game)
		{

			effect.GraphicsDevice.SamplerStates[0] = SamplerState.LinearClamp;
			effect.GraphicsDevice.BlendState = BlendState.AlphaBlend;

			var device = game.GraphicsDevice;
			effect.CurrentTechnique = effect.Techniques["ColorTechInstanced"];

			//avoid setting the same buffer a million times, only transform is changed
			var objectGroups = objectsToDraw.GroupBy(x => x.modelId);

			foreach (var group in objectGroups)
			{
				VertexBuffer instanceBuffer;
				var groupCount = group.Count();
				if (cacheCheckDictionary.TryGetValue(group.Key, out int numberOfInstances) && numberOfInstances == groupCount)
				{
					instanceBuffer = instanceBufferCache[group.Key];
				}
				else
				{
					var instanceTransforms = new List<VertexShaderInstanceMatrix>(group.Count());
					//create insatnce data buffer
					foreach (var gameObject in objectsToDraw)
					{
						instanceTransforms.Add(new VertexShaderInstanceMatrix(gameObject.position));
					}
					instanceBuffer = new VertexBuffer(device, VertexShaderInstanceInput, instanceTransforms.Count, BufferUsage.WriteOnly);
					instanceBuffer.SetData(instanceTransforms.ToArray());
					cacheCheckDictionary[group.Key] = groupCount;
					instanceBufferCache[group.Key] = instanceBuffer;
				}

				var geometry = ModelsLibrary.Models[group.First().modelId];

				var bindings = new VertexBufferBinding[2];
				bindings[0] = new VertexBufferBinding(geometry.Buffer);
				bindings[1] = new VertexBufferBinding(instanceBuffer, 0, 1);
				device.SetVertexBuffers(bindings);
				device.Indices = geometry.IndexBuffer;
				//Matrix.CreateBillboard
				foreach (EffectPass pass in effect.CurrentTechnique.Passes)
				{
					pass.Apply();
					device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, geometry.TriangleCount, groupCount);
				}
			}
		}

		private void RenderTestModel(NamelessGame game)
		{			
			var device = game.GraphicsDevice;

			// ModelTexTech: samples the model's palette texture via modelTexture + vertex UVs.
			effect.CurrentTechnique = effect.Techniques["ModelTexTech"];
			effect.Parameters["modelTexture"].SetValue(game.Content.Load<Texture2D>("Models/test_car_model"));

			Geometry3D geometry = ModelsLibrary.Models["test_car"];

			var oldRaster = device.RasterizerState;
			device.RasterizerState = RasterizerState.CullNone;

			EffectPass pass = effect.CurrentTechnique.Passes[0];
			pass.Apply();

			device.SetVertexBuffer(geometry.Buffer);
			device.Indices = geometry.IndexBuffer;

			device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, geometry.TriangleCount);

			device.RasterizerState = oldRaster;
		}

		#region debug
		RasterizerState ApplyWireframe(GraphicsDevice device)
		{
			var oldState = device.RasterizerState;
			RasterizerState rasterizerState = new RasterizerState();
			rasterizerState.FillMode = FillMode.WireFrame;
			device.RasterizerState = rasterizerState;
			return oldState;
		}

		void RestoreState(GraphicsDevice device, RasterizerState oldstate)
		{
			device.RasterizerState = oldstate;
		}
		#endregion
	}
}
