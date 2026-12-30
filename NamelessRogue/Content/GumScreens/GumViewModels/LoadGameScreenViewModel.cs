using Gum.Mvvm;
using NamelessRogue.Engine.Serialization;
using NamelessRogue.Engine.UI.GumScreens.Commands.MainMenu;
using NamelessRogue.Screens;
using NamelessRogue.shell;
using System.Collections.Generic;
using System.IO;

namespace NamelessRogue.Content.GumScreens.GumViewModels
{
	/// <summary>
	/// Builds the load-game list and wires the screen's buttons to commands:
	/// saves are listed newest-first from the save folder, Load and Delete act on
	/// the selected entry, Back returns to the main menu.
	/// </summary>
	public class LoadGameScreenViewModel : ViewModel
	{
		/// <summary>One save file: display name is the file name without extension.</summary>
		public sealed class SaveEntry
		{
			public SaveEntry(string path)
			{
				Path = path;
				Name = System.IO.Path.GetFileNameWithoutExtension(path);
			}
			public string Path { get; }
			public string Name { get; }
			public override string ToString() => Name;
		}

		readonly LoadGameScreen screen;

		internal LoadGameScreenViewModel(NamelessGame game, LoadGameScreen loadGameScreen)
		{
			screen = loadGameScreen;
			screen.LoadButton.Click += (_, _) =>
			{
				if (screen.SaveList.SelectedObject is SaveEntry entry)
					game.Commander.EnqueueCommand(new LoadGameScreenLoadSaveCommand(entry.Path));
			};
			screen.DeleteButton.Click += (_, _) =>
			{
				if (screen.SaveList.SelectedObject is SaveEntry entry)
					game.Commander.EnqueueCommand(new LoadGameScreenDeleteSaveCommand(entry.Path));
			};
			screen.BackButton.Click += (_, _) => game.Commander.EnqueueCommand(new LoadGameScreenBackCommand());
			RefreshSaves();
		}

		/// <summary>Re-reads the save folder into the list; used after a delete.</summary>
		public void RefreshSaves()
		{
			screen.SaveList.Items.Clear();
			foreach (var path in SaveManager.ListGameSaves(SaveManager.CurrentDefaultSavePath))
				screen.SaveList.Items.Add(new SaveEntry(path));
		}
	}
}