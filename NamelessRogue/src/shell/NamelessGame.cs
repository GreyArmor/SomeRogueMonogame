using log4net;
using log4net.Config;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;
using NamelessRogue.Engine.Abstraction;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Components._3D;
using NamelessRogue.Engine.Components.AI.Pathfinder;
using NamelessRogue.Engine.Components.ChunksAndTiles;
using NamelessRogue.Engine.Components.Environment;
using NamelessRogue.Engine.Components.Interaction;
using NamelessRogue.Engine.Components.ItemComponents;
using NamelessRogue.Engine.Components.Physical;
using NamelessRogue.Engine.Components.Rendering;
using NamelessRogue.Engine.Context;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Generation;
using NamelessRogue.Engine.Generation.Editor;
using NamelessRogue.Engine.Generation.World;
using NamelessRogue.Engine.Infrastructure;
using NamelessRogue.Engine.PostProcessing;
using NamelessRogue.Engine.Serialization;
using NamelessRogue.Engine.Sounds;
using NamelessRogue.Engine.Systems;
using NamelessRogue.Engine.Systems.Ingame;
using NamelessRogue.Engine.Systems.Map;
using NamelessRogue.Engine.UI;
using NamelessRogue.Engine.Utility;
using RenderingLibrary;
using SharpDX.MediaFoundation;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Xml.Serialization;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.TrackBar;
using Color = Microsoft.Xna.Framework.Color;
using Gum;
using Gum.DataTypes;
using Gum.Forms;
using Gum.Forms.Controls;
using Gum.Managers;
using Gum.Mvvm;
using Gum.Wireframe;
namespace NamelessRogue.shell
{
	public class NamelessGame : Game
	{
		private static long serialVersionUID = 1L;

		//RenderTarget2D renderTarget = new RenderTarget2D(
		public GameInstance CurrentGame { get { return gameInstance; } set { gameInstance = value; } }

		public static GraphicsDevice DebugDevice;

		public Entity GetEntity(Guid id)
		{
			return EntityInfrastructureManager.GetEntity(id);
		}

		public void AddEntity(Entity entity)
		{
			EntityInfrastructureManager.AddEntity(entity);
		}

		public void RemoveEntity(Entity entity)
		{
			EntityInfrastructureManager.RemoveEntity(entity);
		}

		public Position TestMapPosition { get; private set; }
		public Entity PlayerEntity { get; set; }

        public Entity InputEntity { get; set; }
        public Entity WorldTemplateEntity { get; set; }

		public Entity FollowedByCameraEntity { get; set; }

		public Entity CameraEntity { get; set; }

		public Entity CursorEntity { get; set; }

        public Entity TargeterEntity { get; set; }

        public Entity WorldMapCameraEntity { get; set; }

		public Entity StreetLightsKeeper { get; set; }

		public Commander Commander { get; set; }

        public PathfindingController PathfindingController {get; private set; }
        public Entity MacroNavigatorEntity { get; set; }
        public MacroNavigator MacroNavigator => MacroNavigatorEntity?.GetComponentOfType<MacroNavigator>();
		// this lookup is very expensive, avoid using in loops
        public List<Entity> GetEntitiesByComponentClass<T>() where T : IComponent
		{
			// The entity list is a fixed-capacity array with null holes; skip them.
			List<Entity> results = EntityInfrastructureManager.Entities.Where(v => v != null && v.GetComponentOfType<T>() != null).ToList();
			return results;
		}

		//this lookup is very expensive, avoid using in loops
		public Entity GetEntityByComponentClass<T>() where T : IComponent
		{
			return GetEntitiesByComponentClass<T>().FirstOrDefault();
		}

		/// <summary>
		/// Rebinds the shell's entity references to the entities restored by the most recent
		/// SaveManager.LoadGame call. Deserialization re-registers entities in
		/// EntityInfrastructureManager, but these properties still point at pre-load entities,
		/// so they must be rebound here (mirrors OldSaveManager.LoadGame).
		/// </summary>
		public void RestoreEntityReferences()
		{
			PlayerEntity = GetEntityByComponentClass<Player>();
			FollowedByCameraEntity = GetEntityByComponentClass<FollowedByCamera>() ?? PlayerEntity;
			CameraEntity = GetEntityByComponentClass<ConsoleCamera>();
			CursorEntity = GetEntityByComponentClass<Cursor>();
			TargeterEntity = GetEntityByComponentClass<TergeterComponent>();
			WorldMapCameraEntity = GetEntityByComponentClass<WorldMapCameraComponent>();
			StreetLightsKeeper = GetEntityByComponentClass<StreetlightsStatusKeeper>();
			WorldTemplateEntity = GetEntityByComponentClass<WorldTemplate>();
			MacroNavigatorEntity = GetEntityByComponentClass<MacroNavigator>();

			// TestMapPosition anchors the reality bubble and is runtime-only, so
			// restore it from the player's position after load.
			if (PlayerEntity != null)
			{
				var playerPosition = PlayerEntity.GetComponentOfType<Position>();
				if (playerPosition != null)
				{
					TestMapPosition = playerPosition;
				}
			}

			// Statically loaded chunks need a back-reference to the game instance.
			if (WorldTemplateEntity != null && CurrentGame != null)
			{
				var chunks = WorldTemplateEntity.GetComponentOfType<WorldTemplate>()?.WorldMap?.Chunks;
				if (chunks != null)
				{
					chunks.WorldSettings = CurrentGame;
				}
			}

			var commanderEntity = GetEntityByComponentClass<Commander>();
			if (commanderEntity != null)
			{
				Commander = commanderEntity.GetComponentOfType<Commander>();
			}

			// Keyboard state is runtime-only and never persisted; recreate the input entity.
			InputEntity = new Entity();
			InputEntity.AddComponent(new InputComponent());
		}

		public GameContext CurrentContext { get; private set; }
		public GameContext ContextToSwitch { get; set; } = null;

		private GameSettings settings;
		private const string SettingsPath = "GameSettings.json";

		GumService GumUI => GumService.Default;

		public IWorldProvider WorldProvider
		{
			get
			{
				return WorldTemplateEntity.GetComponentOfType<WorldTemplate>().WorldMap.Chunks;
			}
		}


		public NamelessGame()
		{
			graphics = new GraphicsDeviceManager(this);
			graphics.GraphicsProfile = GraphicsProfile.HiDef;
			Content.RootDirectory = "Content";
		}

		public int GetActualCharacterWidth()
		{
			return settings.GetWidth() * settings.GetFontSize();
		}

		public int GetActualCharacterHeight()
		{
			return settings.GetHeight() * settings.GetFontSize();
		}

		public int GetActualWidth()
		{
			return graphics.PreferredBackBufferWidth;
		}

		public int GetActualHeight()
		{
			return graphics.PreferredBackBufferHeight;
		}

		public GameSettings GetSettings()
		{
			return settings;
		}

		void SetSettings(GameSettings settings)
		{
			this.settings = settings;
		}

		/// <summary>
		/// Applies the current settings to the graphics device and viewport, then persists them.
		/// </summary>
		public void ApplySettings()
		{
			graphics.PreferredBackBufferWidth = settings.PreferredWidth;
			graphics.PreferredBackBufferHeight = settings.PreferredHeight;
			graphics.IsFullScreen = settings.IsFullScreen;
			graphics.ApplyChanges();

			var screen = CameraEntity?.GetComponentOfType<Screen>();
			if (screen != null)
			{
				screen.Width = settings.GetWidthZoomed();
				screen.Height = settings.GetHeightZoomed();
				screen.Resize();
			}

			settings.Save(SettingsPath);
		}

		GraphicsDeviceManager graphics;
		SpriteBatch spriteBatch;
		GameInstance gameInstance;
		public ILog Log { get; private set; }
		/// <summary>
		/// Allows the game to perform any initialization it needs to before starting to run.
		/// This is where it can query for any required services and load any non-graphic
		/// related content.  Calling base.Initialize will enumerate through any components
		/// and initialize them as well.
		/// </summary>
		protected override void Initialize()
        {

			

			var assembly = Assembly.GetExecutingAssembly();
            var resourceName = "NamelessRogue.log4net.config";

            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            {
                XmlConfigurator.Configure(LogManager.CreateRepository("NamelessRogue"), stream);
            }

            Log = LogManager.GetLogger(typeof(NamelessGame));

            Log.Info("Application started");

            if (!Directory.Exists("Worlds"))
            {
                Directory.CreateDirectory("Worlds");
            }

            //SaveManager.Init();

            InputEntity = new Entity();
			InputEntity.AddComponent(new InputComponent());

            CurrentGame = new GameInstance();
            DebugDevice = this.GraphicsDevice;
            gameInstance = new GameInstance(6666666);

            Commander = new Commander();

			


			settings = GameSettings.Load(SettingsPath);

			graphics.PreferredBackBufferWidth = settings.PreferredWidth;
			graphics.PreferredBackBufferHeight = settings.PreferredHeight;

            graphics.IsFullScreen = settings.IsFullScreen;
            graphics.PreferMultiSampling = settings.Multisampling;
            graphics.SynchronizeWithVerticalRetrace = settings.VSync;

            RenderTarget = new RenderTarget2D(
                GraphicsDevice,
                GraphicsDevice.PresentationParameters.BackBufferWidth,
                GraphicsDevice.PresentationParameters.BackBufferHeight,
                false,
                GraphicsDevice.PresentationParameters.BackBufferFormat,
                DepthFormat.Depth24, 4, RenderTargetUsage.PlatformContents);


            graphics.ApplyChanges();


			GumUI.Initialize(this, $@"GumScreens/GameScreens.gumx");

			ModelsLibrary.Initialize(this);
            spriteBatch = new SpriteBatch(GraphicsDevice);
            SpriteLibrary.Initialize(this);
            new UIContainer(this);
            InputMappingsLibrary.ClearData();
            InputMappingsLibrary.LoadData();
            ContextFactory.InitAllContexts(this);
            var viewportEntity = RenderFactory.CreateViewport(settings);
            CameraEntity = viewportEntity;
            TerrainFurnitureFactory.CreateFurnitureEntities(this);

            BuffLibrary.ClearData();
            BuffLibrary.LoadData(this);

            ItemLibrary.ClearData();
            ItemLibrary.LoadItemData(this);

            DialogLibrary.ClearData();
            DialogLibrary.LoadData(this);

            BuildingLibrary.ClearData();
            BuildingLibrary.LoadData(this);

			CharacterFactory.ClearData();
			CharacterFactory.LoadCharacters();



            CurrentContext = ContextFactory.GetMainMenuContext(this);
			CurrentContext.GumScreen.AddToRoot();
			this.IsMouseVisible = true;

            InitSound();
            PlayMainMenuTheme();

            AbilityLogicLibrary.Init(this);

         

            IsInitialized = true;

            SaveManager.BuildAndSaveAlphaWorld(this);


        }

        protected override void OnExiting(object sender, ExitingEventArgs args)
        {
            settings?.Save(SettingsPath);
            base.OnExiting(sender, args);
        }

        public void InitializeNewGameInstance(GameInstance gameInstance, WorldTemplate worldTemplate)
        {
			GameTime zero = new GameTime();
			this.CurrentGame = gameInstance;

         

            Entity worldTemplateEntity = new Entity();
            worldTemplateEntity.AddComponent(worldTemplate);
            WorldTemplateEntity = worldTemplateEntity; //TimelineFactory.CreateTimeline(this);       

            MacroNavigatorEntity = new Entity();
            MacroNavigatorEntity.AddComponent(new MacroNavigator());

            ChunkData chunkData = new ChunkData(CurrentGame, worldTemplate.WorldMap);
            worldTemplate.WorldMap.Chunks = chunkData;

            int x, y;
			//alpha world start zone
            x = 1;
            y = 1;



            var player = CharacterFactory.CreateSimplePlayerCharacter(x * Constants.ChunkSize, y * Constants.ChunkSize, 0, this);
            PlayerEntity = player;
            TestMapPosition = new Position(x * Constants.ChunkSize, y * Constants.ChunkSize, 0);
			var vehicle = VehicleFactory.CreateTestVehicle(x * Constants.ChunkSize, y * Constants.ChunkSize, 0, this);


            ChunkManagementSystem chunkManagementSystem = new ChunkManagementSystem();
            //initialize reality bubble
            chunkManagementSystem.Update(zero, this);

            //var characters = Directory.GetFiles(Environment.CurrentDirectory + Constants.GameObjectRelativePath + "\\Characters\\", "*.nrcf", SearchOption.AllDirectories);
            //Vector2 characterCreationOffset = new Vector2(0);

            //List<Entity> charaterEntities = new List<Entity>();

            //foreach (var charactersFile in characters)
            //{
            //    characterCreationOffset.Y--;
            //    characterCreationOffset.Y--;
            //    XmlSerializer serializer = new XmlSerializer(typeof(CharacterTemplateData));
            //    TextReader reader = new StreamReader(charactersFile);
            //    var data = (CharacterTemplateData)serializer.Deserialize(reader);
            //    var character = CharacterFactory.CreateCharacterFromData(this, new Vector3Int((int)(characterCreationOffset.X + (x * Constants.ChunkSize)), (int)(characterCreationOffset.Y + (y * Constants.ChunkSize)), 0), data);
            //    charaterEntities.Add(character);
            //}

            //foreach (var character in charaterEntities)
            //{
            //    var characterItems = character.GetComponentOfType<ItemsHolder>();
            //    for (int i = 0; i < 10; i++)
            //    {
            //        var numberOfItems = ItemLibrary.ItemData.Count;

            //        var randomItem = Random.Shared.Next(0, numberOfItems);

            //        var randomItemData = ItemLibrary.ItemData[randomItem];
            //        var item = ItemLibrary.CreateItemFromData(this, randomItemData);
            //        characterItems.Items.Add(item);
            //    }
            //}

            var itemsHolder = player.GetComponentOfType<ItemsHolder>();
            foreach (var itemData in ItemLibrary.ItemData)
            {
                if (itemData.ItemType == ItemType.Consumable)
                {
                    for (int i = 0; i < 10; i++)
                    {
                        var item = ItemLibrary.CreateItemFromData(this, itemData);
                        itemsHolder.Items.Add(item);
                    }
                }
                else
                {
                    var item = ItemLibrary.CreateItemFromData(this, itemData);
                    itemsHolder.Items.Add(item);
                }
            }

            AbilityFactory.ClearData();
            AbilityFactory.LoadData(this);

            var abilityHolder = PlayerEntity.GetComponentOfType<AbilityHolder>();
            var abilityBinder = PlayerEntity.GetComponentOfType<AbilityBinder>();

            int binding = 1;
            foreach (var abilityData in AbilityFactory.Data)
            {
                var ability = AbilityFactory.CreateFromData(this, abilityData);
                abilityHolder.Abilities.Add(ability);
                abilityBinder.AbilityBindings.Add(binding, ability);
                binding++;
            }



            PathfindingController = new PathfindingController(this, WorldProvider);
            for (int worldX = 0; worldX < worldTemplate.WorldSize.X; worldX++)
			{
				for (int worldY = 0; worldY < worldTemplate.WorldSize.Y; worldY++)
				{
					var worldTile = worldTemplate.WorldMap.WorldTiles[worldX, worldY];
                    foreach(var building in worldTile.Buildings)
					{
                        var buildingName = building.Name;
						
						var buildingData = BuildingLibrary.Data.FirstOrDefault(x=>x.Name == buildingName);
						if (buildingData!=null)
						{
							var buildingEntity = BuildingLibrary.CreateBuildingFromData(this, new System.Drawing.Point(worldX, worldY), buildingData);
                        }
                    }
                }
			}

            //foreach (var buildingData in BuildingLibrary.Data)
            //{
            //    for (int i = -4; i < 4; i++)
            //    {
            //        for (int j = -4; j < 4; j++)
            //        {
            //            BuildingLibrary.CreateBuildingFromData(this, new System.Drawing.Point(x + i, y + j), buildingData);
            //        }
            //    }
            //}
            var realChunks = WorldProvider.GetRealityBubbleChunks();
            foreach (var realityBubbleChunk in realChunks)
            {
                for (int z = 0; z < Constants.ChunkHeight; z++)
                {
                    var column = realityBubbleChunk.Value.ChunkTiles?[0]?[0];
                    var tile = column != null && z < column.Length ? column[z] : null;
                    if (tile != null)
                    {
                        Commander.EnqueueCommand(new UpdateVisualChunkCommand(new Engine.Utility.Vector3Int(realityBubbleChunk.Key.X, realityBubbleChunk.Key.Y, z)));
                    }
                }
            }

            FollowedByCameraEntity = player;
            CursorEntity = GameInitializer.CreateCursor();
            TargeterEntity = GameInitializer.CreateTargeter();
            WorldMapCameraEntity = GameInitializer.CreateWorldMapCamera();
			StreetLightsKeeper = GameInitializer.CreateStreetlightsStatusKeeper();
			MacroNavigator.AnalyzeAndConnectLocations(this);
        }

        MusicPack musicPack;
		public void InitSound()
		{
			var packPath = @$"Content\MusicPack\PackConfig.xml";
			if (File.Exists(packPath))
			{
				var musicPackSerializer = XmlSerializer.FromTypes(new Type[] { typeof(MusicPack) }).First();
				musicPack = (MusicPack)musicPackSerializer.Deserialize(File.OpenRead(packPath));
				foreach (var track in musicPack.Tracks)
				{
					var trackPath = @$"Content\MusicPack\" + track.File;
					if (File.Exists(trackPath))
					{
						var song = Song.FromUri(trackPath, new Uri(trackPath, UriKind.Relative));
						SoundsHolder.SongDictionary.Add(track.ThemeId, song);
					}
				}
			}
			//TODO: automate the loading
			SoundsHolder.SoundDictionary.Add("ButtonClick", Content.Load<SoundEffect>("sounds\\annabloom_click1"));
            SoundsHolder.SoundDictionary.Add("DoorOpen", Content.Load<SoundEffect>("sounds\\171705__peepholecircus__sci-fi-door"));
        }

		public void PlayMainMenuTheme()
		{
			_lastMusicThemeId = CurrentContext.MusicThemeId;
			Commander.EnqueueCommand(new PlaySoundCommand(CurrentContext.MusicThemeId, true, 0.0f, true));
		}

		// Music theme last started by a context switch, so switching between
		// contexts with the same theme doesn't restart the track.
		string _lastMusicThemeId;


		bool saveScheduled = false;
		internal void ScheduleSave()
		{
			saveScheduled = true;
		}

		bool loadScheduled = false;
		internal void ScheduleLoad()
		{
			loadScheduled = true;
		}

		bool unloadScheduled = false;
		internal void ScheduleUnload()
		{
			unloadScheduled = true;
		}

		/// <summary>
		/// Tears down the current game instance so a new one can be initialized from the
		/// main menu: wipes the entity registry, rebuilds contexts, and restores the
		/// runtime-only shell state (entity references, input entity, viewport, terrain
		/// templates). Mirrors the load path minus everything load-specific.
		/// </summary>
		public void UnloadGameInstance()
		{
			EntityInfrastructureManager.ClearGame();

			ContextFactory.ReleaseAllContexts(this);
			ContextFactory.InitAllContexts(this);

			// Runtime-only state was wiped with the old registry; drop the stale references.
			PlayerEntity = null;
			WorldTemplateEntity = null;
			FollowedByCameraEntity = null;
			CursorEntity = null;
			TargeterEntity = null;
			WorldMapCameraEntity = null;
			StreetLightsKeeper = null;
			PathfindingController = null;
			MacroNavigatorEntity = null;

			// Keyboard state is runtime-only and never persisted; recreate the input entity.
			InputEntity = new Entity();
			InputEntity.AddComponent(new InputComponent());

			// The viewport entity was destroyed with the old registry; recreate it so the
			// next game session renders (InitializeNewGameInstance does not rebind it).
			CameraEntity = RenderFactory.CreateViewport(settings);

			// Terrain templates were cleared together with the old registry; recreate them
			// against the fresh one so world generation can clone new instances.
			TerrainFurnitureFactory.Rebuild(this);

			// Screens may still hold item entities from the old session.
			UIContainer.Instance?.TradeScreen?.ReleaseTables();
			UIContainer.Instance?.PickOptionDialogScreen?.Options?.Clear();

			ContextToSwitch = ContextFactory.GetMainMenuContext(this);
		}

		/// <summary>
		/// Loads a saved game from a .nrws file: wipes the current registry, restores
		/// entities from the save, rebinds runtime-only shell state, rebuilds the
		/// reality bubble, and switches to the in-game context. Mirrors
		/// <see cref="UnloadGameInstance"/> on the load side.
		/// </summary>
		public void LoadGameInstance(string savePath)
		{
			EntityInfrastructureManager.ClearGame();

			ContextFactory.ReleaseAllContexts(this);
			ContextFactory.InitAllContexts(this);

			var loadedGame = SaveManager.LoadGame(savePath);
			if (loadedGame != null)
			{
				CurrentGame = loadedGame;
			}

			// Deserialization re-registers entities in EntityInfrastructureManager,
			// but the shell still holds pre-load references; rebind them now.
			RestoreEntityReferences();

			// Terrain templates were cleared together with the old registry; recreate them
			// against the fresh one so world generation can clone new instances. The
			// pathfinder and macro navigator still reference the previous session's world
			// graph — rebind both to the loaded world. Saves without a usable world
			// (null entity, or missing map/chunks) skip the binding instead of crashing.
			TerrainFurnitureFactory.Rebuild(this);
			var chunks = GetEntityByComponentClass<WorldTemplate>()?.GetComponentOfType<WorldTemplate>()?.WorldMap?.Chunks;
			if (chunks != null)
			{
				PathfindingController = new PathfindingController(this, WorldProvider);
			}

			// Screens may still hold item entities from the old session.
			UIContainer.Instance?.TradeScreen?.ReleaseTables();
			UIContainer.Instance?.PickOptionDialogScreen?.Options?.Clear();

			ContextToSwitch = ContextFactory.GetIngameContext(this);

			ChunkManagementSystem chunkManagementSystem = new ChunkManagementSystem();
			//initialize reality bubble
			chunkManagementSystem.Update(new GameTime(), this);

			if (chunks != null)
			{
				// Rebind the macro graph only after the bubble is populated, so flow
				// field ids are computed against real chunks; then rebuild each
				// pedestrian path chain from its persisted node anchor.
				MacroNavigator?.AnalyzeAndConnectLocations(this);
				PedestrianAiProcessor.RebuildPedestrianPaths(this);

				var realChunks = WorldProvider.GetRealityBubbleChunks();
				foreach (var realityBubbleChunk in realChunks)
				{
					for (int z = 0; z < Constants.ChunkHeight; z++)
					{
						var column = realityBubbleChunk.Value.ChunkTiles?[0]?[0];
						var tile = column != null && z < column.Length ? column[z] : null;
						if (tile != null)
						{
							Commander.EnqueueCommand(new UpdateVisualChunkCommand(new Engine.Utility.Vector3Int(realityBubbleChunk.Key.X, realityBubbleChunk.Key.Y, z)));
						}
					}
				}
			}

			skipNextFrame = true;
		}

		public RenderTarget2D RenderTarget { get; set; }

		public SpriteBatch Batch
		{
			get { return spriteBatch; }
		}

		public GameInstance WorldSettings
		{
			get { return gameInstance; }
			set { gameInstance = value; }
		}
		public bool IsInitialized { get; internal set; }
		public GameSettings Settings { get => settings; set => settings = value; }
        public bool TurnUpdated { get; internal set; }

        //public List<Entity> EntitiesToAdd { get => entitiesToAdd; set => entitiesToAdd = value; }
        //public List<Entity> EntitiesToRemove { get => entitiesToRemove; set => entitiesToRemove = value; }


        /// <summary>
        /// LoadContent will be called once per game and is the place to load
        /// all of your content.
        /// </summary>
        protected override void LoadContent()
		{

		}

		/// <summary>
		/// UnloadContent will be called once per game and is the place to unload
		/// game-specific content.
		/// </summary>
		protected override void UnloadContent()
		{

		}

		/// <summary>
		/// Allows the game to run logic such as updating the world,
		/// checking for collisions, gathering input, and playing audio.
		/// </summary>
		/// <param name="gameTime">Provides a snapshot of timing values.</param>
		protected override void Update(GameTime gameTime)
		{
			UpdateDayTimeHotkeys();

			if (ContextToSwitch != null)
			{
				CurrentContext.GumScreen?.RemoveFromRoot();
				CurrentContext = ContextToSwitch;
				// Don't restart the track when switching between contexts that share
				// the same music theme (e.g. Ingame <-> pause menu): the song would
				// stop and fade in again on every pause toggle.
				if (_lastMusicThemeId != CurrentContext.MusicThemeId)
				{
					_lastMusicThemeId = CurrentContext.MusicThemeId;
					Commander.EnqueueCommand(new PlaySoundCommand(CurrentContext.MusicThemeId, true, 0, true));
				}
				CurrentContext.GumScreen?.AddToRoot();
				ContextToSwitch = null;
			}

			CurrentContext.Update(gameTime, this);

			if (saveScheduled)
			{
				saveScheduled = false;
				SaveManager.SaveGame(SaveManager.CurrentDefaultSavePath+"\\test", gameInstance);
			}

			if (loadScheduled)
			{
				loadScheduled = false;
				LoadGameInstance(SaveManager.CurrentDefaultSavePath + "\\test");
			}

			if (unloadScheduled)
			{
				unloadScheduled = false;
				UnloadGameInstance();
				skipNextFrame = true;
			}
		}

		private FrameCounter _frameCounter = new FrameCounter();
		//Label fpsLabel;
		private bool skipNextFrame;

		private readonly DayNightState _dayNight = new DayNightState();
		private KeyboardState _prevKeyboardState;

		public DayNightState DayNight => _dayNight;

		private void UpdateDayTimeHotkeys()
		{
			var current = Keyboard.GetState();
			if (current.IsKeyDown(Keys.Add) && !_prevKeyboardState.IsKeyDown(Keys.Add))
				_dayNight.CycleForward();
			if (current.IsKeyDown(Keys.Subtract) && !_prevKeyboardState.IsKeyDown(Keys.Subtract))
				_dayNight.CycleBackward();
			if (current.IsKeyDown(Keys.Multiply) && !_prevKeyboardState.IsKeyDown(Keys.Multiply))
				_dayNight.Enabled = !_dayNight.Enabled;
			_prevKeyboardState = current;
		}

		/// <summary>
		/// This is called when the game should draw itself.
		/// </summary>
		/// <param name="gameTime">Provides a snapshot of timing values.</param>

		//byte[] data;
		protected override void Draw(GameTime gameTime)
		{
			//if (!this.IsActive) //Pause Game when minimized
			//	return;

			if (skipNextFrame)
			{
				skipNextFrame = false;
				return;
			}

			var deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
			_frameCounter.Update(deltaTime);

			IngameScreen.FPS = ((int)_frameCounter.AverageFramesPerSecond).ToString();

			GraphicsDevice.Clear(Color.Black);

			bool renderToSceneBuffer = _dayNight.Enabled
				&& GetActualHeight() > 0
				&& CurrentContext.RenderingSystems.Any(system => system is DayNightPostProcess);
			if (renderToSceneBuffer)
			{
				EnsureRenderTarget();
				GraphicsDevice.SetRenderTarget(RenderTarget);
				GraphicsDevice.Clear(Color.Black);
			}
			CurrentContext.RenderingUpdate(gameTime, this);
			if (renderToSceneBuffer)
			{
				GraphicsDevice.SetRenderTarget(null);
			}
		}

		private void EnsureRenderTarget()
		{
			var parameters = GraphicsDevice.PresentationParameters;
			if (RenderTarget == null || RenderTarget.Width != parameters.BackBufferWidth || RenderTarget.Height != parameters.BackBufferHeight)
			{
				RenderTarget?.Dispose();
				RenderTarget = new RenderTarget2D(
					GraphicsDevice,
					parameters.BackBufferWidth,
					parameters.BackBufferHeight,
					false,
					SurfaceFormat.Color,
					DepthFormat.Depth24,
					parameters.MultiSampleCount,
					RenderTargetUsage.DiscardContents);
			}
		}
	}
}
