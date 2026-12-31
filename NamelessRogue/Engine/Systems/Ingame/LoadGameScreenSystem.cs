using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using NamelessRogue.Engine.Context;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Serialization;
using NamelessRogue.Engine.Systems;
using NamelessRogue.Engine.UI.GumScreens.Commands.MainMenu;
using NamelessRogue.Content.GumScreens.GumViewModels;
using NamelessRogue.shell;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NamelessRogue.Engine.Systems.Ingame
{
	/// <summary>
	/// Drives the load-game screen: Back/Esc return to the main menu, Load runs the
	/// full load sequence on the selected save, Delete removes it and refreshes the
	/// list. Keys are polled raw because the screen has no input translator.
	/// </summary>
	public class LoadGameScreenSystem : BaseSystem
	{
		readonly LoadGameScreenViewModel viewModel;
		Keys[] lastPressed = Array.Empty<Keys>();

		public LoadGameScreenSystem(LoadGameScreenViewModel viewModel)
		{
			this.viewModel = viewModel;
		}

		public override HashSet<Type> Signature { get; } = new HashSet<Type>();

		public override void Update(GameTime gameTime, NamelessGame namelessGame)
		{
			while (namelessGame.Commander.DequeueCommand(out LoadGameScreenBackCommand _))
			{
				namelessGame.ContextToSwitch = ResolveBackContext(namelessGame);
			}

			while (namelessGame.Commander.DequeueCommand(out LoadGameScreenLoadSaveCommand load))
			{
				namelessGame.LoadGameInstance(load.SavePath);
			}

			while (namelessGame.Commander.DequeueCommand(out LoadGameScreenDeleteSaveCommand delete))
			{
				SaveManager.DeleteSave(delete.SavePath);
				viewModel.RefreshSaves();
			}

			var pressed = Keyboard.GetState().GetPressedKeys();
			var fresh = pressed.Where(key => !lastPressed.Contains(key)).ToArray();
			lastPressed = pressed;

			if (fresh.Contains(Keys.Escape))
			{
				namelessGame.ContextToSwitch = ResolveBackContext(namelessGame);
			}
		}

		/// <summary>
		/// Back/Esc returns to the pause menu when the screen was opened from it,
		/// otherwise to the main menu.
		/// </summary>
		static GameContext ResolveBackContext(NamelessGame namelessGame)
		{
			var returnContext = ContextFactory.PendingReturnContext;
			ContextFactory.PendingReturnContext = null;
			return returnContext ?? ContextFactory.GetMainMenuContext(namelessGame);
		}
	}
}