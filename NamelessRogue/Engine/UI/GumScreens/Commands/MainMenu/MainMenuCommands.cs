using NamelessRogue.Engine.Abstraction;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NamelessRogue.Engine.UI.GumScreens.Commands.MainMenu
{
	internal class MainMenuExitCommand : ICommand{}
	internal class MainMenuNewGameCommand : ICommand{}
	internal class MainMenuOptionCommand : ICommand { }
	internal class MainMenuEditorsCommand : ICommand { }
	internal class MainMenuWorldGenCommand : ICommand { }
	internal class MainMenuLoadGameCommand : ICommand { }
	internal class MainMenuKeyBindingsCommand : ICommand { }

	internal class OptionsScreenBackCommand : ICommand { }
	internal class OptionsScreenApplyCommand : ICommand { }

	internal class CharacterStatsScreenBackCommand : ICommand { }

	internal class KeyBindingEditorBackCommand : ICommand { }

	internal class PauseScreenResumeCommand : ICommand { }
	internal class PauseScreenSaveCommand : ICommand { }
	internal class PauseScreenLoadCommand : ICommand { }
	internal class PauseScreenKeyBindingsCommand : ICommand { }
	internal class PauseScreenSettingsCommand : ICommand { }
	internal class PauseScreenQuitCommand : ICommand { }

	internal class LoadGameScreenBackCommand : ICommand { }
	internal class LoadGameScreenLoadSaveCommand : ICommand
	{
		internal LoadGameScreenLoadSaveCommand(string savePath) { SavePath = savePath; }
		internal string SavePath { get; }
	}
	internal class LoadGameScreenDeleteSaveCommand : ICommand
	{
		internal LoadGameScreenDeleteSaveCommand(string savePath) { SavePath = savePath; }
		internal string SavePath { get; }
	}
}
