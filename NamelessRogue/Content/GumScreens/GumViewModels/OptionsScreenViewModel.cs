using Gum.Mvvm;
using NamelessRogue.Engine.UI.GumScreens.Commands.MainMenu;
using NamelessRogue.Screens;
using NamelessRogue.shell;

namespace NamelessRogue.Content.GumScreens.GumViewModels
{
	public class OptionsScreenViewModel : ViewModel
	{
		internal OptionsScreenViewModel(NamelessGame game, OptionsScreen optionsScreen)
		{
			var settings = game.GetSettings();
			optionsScreen.FullScreenCheckbox.IsChecked = settings.IsFullScreen;
			optionsScreen.VSyncCheckbox.IsChecked = settings.VSync;
			optionsScreen.MultisamplingCheckbox.IsChecked = settings.Multisampling;
			optionsScreen.MuteCheckbox.IsChecked = settings.IsMuted;
			optionsScreen.WidthBox.Text = settings.PreferredWidth.ToString();
			optionsScreen.HeightBox.Text = settings.PreferredHeight.ToString();
			optionsScreen.FontSizeSlider.Value = settings.FontSize;
			optionsScreen.ZoomSlider.Value = settings.Zoom;
			optionsScreen.HudWidthSlider.Value = settings.HudWidth;
			optionsScreen.MasterVolumeSlider.Value = settings.MasterVolume;
			optionsScreen.MusicSlider.Value = settings.MusicVolume;
			optionsScreen.SFXSlider.Value = settings.SfxVolume;

			optionsScreen.BackButton.Click += (_, _) => { game.Commander.EnqueueCommand(new OptionsScreenBackCommand()); };
			optionsScreen.ApplyButton.Click += (_, _) => { game.Commander.EnqueueCommand(new OptionsScreenApplyCommand()); };
		}
	}
}
