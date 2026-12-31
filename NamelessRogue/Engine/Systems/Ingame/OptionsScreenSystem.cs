using Microsoft.Xna.Framework;
using NamelessRogue.Engine.Components;
using NamelessRogue.Engine.Context;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.UI.GumScreens.Commands.MainMenu;
using NamelessRogue.Screens;
using NamelessRogue.shell;
using System;
using System.Collections.Generic;

namespace NamelessRogue.Engine.Systems.Ingame
{
	public class OptionsScreenSystem : BaseSystem
	{
		public override HashSet<Type> Signature { get; } = new HashSet<Type>();

		public override void Update(GameTime gameTime, NamelessGame namelessGame)
		{
			while (namelessGame.Commander.DequeueCommand(out OptionsScreenBackCommand command))
			{
				namelessGame.ContextToSwitch = ResolveBackContext(namelessGame);
			}

			while (namelessGame.Commander.DequeueCommand(out OptionsScreenApplyCommand command))
			{
				if (namelessGame.CurrentContext?.GumScreen is OptionsScreen screen)
				{
					ReadControls(namelessGame.GetSettings(), screen);
				}
				namelessGame.ApplySettings();
			}
		}

		private static void ReadControls(GameSettings settings, OptionsScreen screen)
		{
			settings.IsFullScreen = screen.FullScreenCheckbox.IsChecked == true;
			settings.VSync = screen.VSyncCheckbox.IsChecked == true;
			settings.Multisampling = screen.MultisamplingCheckbox.IsChecked == true;
			settings.IsMuted = screen.MuteCheckbox.IsChecked == true;
			if (int.TryParse(screen.WidthBox.Text, out var width)) settings.PreferredWidth = width;
			if (int.TryParse(screen.HeightBox.Text, out var height)) settings.PreferredHeight = height;
			settings.MasterVolume = (float)screen.MasterVolumeSlider.Value;
			settings.MusicVolume = (float)screen.MusicSlider.Value;
			settings.SfxVolume = (float)screen.SFXSlider.Value;
		}

		/// <summary>
		/// Back returns to the pause menu when the screen was opened from it,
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
