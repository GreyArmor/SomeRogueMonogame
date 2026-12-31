using System;
using System.Collections.Generic;
using System.Linq;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using NamelessRogue.Engine.UI.GumScreens.Commands.MainMenu;
using NamelessRogue.shell;

namespace NamelessRogue.Engine.UI
{
    /// <summary>
    /// Builds the pause menu screen: a small centered window (dark backdrop with a
    /// centered column of buttons — Resume, Save game, Load game, Keybindings,
    /// Settings, Quit — plus a status line for save feedback) over the frozen game.
    /// Buttons only enqueue commands; the pause screen system acts on them.
    /// </summary>
    public class PauseScreenViewModel : Gum.Mvvm.ViewModel
    {
        const float WindowWidth = 340;
        const float WindowHeight = 480;

        readonly NamelessGame game;
        readonly Label statusLabel;

        public PauseScreenViewModel(NamelessGame game, Panel root)
        {
            this.game = game;

            // The window: a fixed-size dark backdrop centered on the screen.
            root.Width = WindowWidth;
            root.Height = WindowHeight;
            root.XUnits = GeneralUnitType.PixelsFromMiddle;
            root.X = 0;
            root.YUnits = GeneralUnitType.PixelsFromMiddle;
            root.Y = 0;
            root.XOrigin = HorizontalAlignment.Center;
            root.YOrigin = VerticalAlignment.Center;

            var backdrop = new ColoredRectangleRuntime
            {
                Color = new Color(12, 12, 24, 230),
                Width = WindowWidth,
                Height = WindowHeight,
                XUnits = GeneralUnitType.PixelsFromMiddle,
                X = 0,
                YUnits = GeneralUnitType.PixelsFromMiddle,
                Y = 0,
                XOrigin = HorizontalAlignment.Center,
                YOrigin = VerticalAlignment.Center,
            };
            root.AddChild(backdrop);

            // The menu itself: sized to its content and centered inside the window.
            var menu = new StackPanel();
            menu.Orientation = Orientation.Vertical;
            menu.Spacing = 10;
            menu.WidthUnits = DimensionUnitType.RelativeToChildren;
            menu.HeightUnits = DimensionUnitType.RelativeToChildren;
            menu.XUnits = GeneralUnitType.PixelsFromMiddle;
            menu.X = 0;
            menu.YUnits = GeneralUnitType.PixelsFromMiddle;
            menu.Y = 0;
            menu.XOrigin = HorizontalAlignment.Center;
            menu.YOrigin = VerticalAlignment.Center;
            root.AddChild(menu);

            var title = new Label { Text = "Game paused" };
            menu.AddChild(title);

            var resume = new Button { Text = "Resume" };
            resume.Click += (_, _) => game.Commander.EnqueueCommand(new PauseScreenResumeCommand());
            menu.AddChild(resume);

            var save = new Button { Text = "Save game" };
            save.Click += (_, _) => game.Commander.EnqueueCommand(new PauseScreenSaveCommand());
            menu.AddChild(save);

            var load = new Button { Text = "Load game" };
            load.Click += (_, _) => game.Commander.EnqueueCommand(new PauseScreenLoadCommand());
            menu.AddChild(load);

            var keyBindings = new Button { Text = "Keybindings" };
            keyBindings.Click += (_, _) => game.Commander.EnqueueCommand(new PauseScreenKeyBindingsCommand());
            menu.AddChild(keyBindings);

            var settings = new Button { Text = "Settings" };
            settings.Click += (_, _) => game.Commander.EnqueueCommand(new PauseScreenSettingsCommand());
            menu.AddChild(settings);

            var quit = new Button { Text = "Quit" };
            quit.Click += (_, _) => game.Commander.EnqueueCommand(new PauseScreenQuitCommand());
            menu.AddChild(quit);

            // Blank status line keeps the layout stable; ShowStatus fills it.
            statusLabel = new Label { Text = " " };
            menu.AddChild(statusLabel);
        }

        public void ShowStatus(string message)
        {
            statusLabel.Text = message;
        }
    }
}