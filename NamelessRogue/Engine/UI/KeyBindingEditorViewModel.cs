using System;
using System.Collections.Generic;
using System.Linq;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Wireframe;
using Microsoft.Xna.Framework.Input;
using RenderingLibrary.Graphics;
using NamelessRogue.Engine.Factories;
using NamelessRogue.Engine.Input;
using NamelessRogue.Engine.UI.GumScreens.Commands.MainMenu;
using NamelessRogue.shell;

namespace NamelessRogue.Engine.UI
{
    /// <summary>
    /// Builds the GUM key-binding editor screen and owns its interaction state:
    /// which mapping set is shown, which action is currently listening for a rebind,
    /// and persisting changes back to the input mappings config.
    /// </summary>
    public class KeyBindingEditorViewModel : Gum.Mvvm.ViewModel
    {
        readonly NamelessGame game;
        readonly StackPanel root;
        readonly TabControl tabs;
        readonly List<ScrollViewer> pages = new();
        readonly List<StackPanel> bindingRows = new();
        readonly Label statusLabel;

        string[] setNames;
        string listeningSet;
        IntentEnum listeningIntention;

        public bool IsListening => listeningSet != null;

        public KeyBindingEditorViewModel(NamelessGame game, StackPanel root)
        {
            this.game = game;
            this.root = root;
            setNames = InputMappingsLibrary.Sets.Keys.ToArray();

            root.Orientation = Orientation.Vertical;
            root.Spacing = 8;
            // Size the panel to its content and center it on the screen.
            root.WidthUnits = DimensionUnitType.RelativeToChildren;
            root.HeightUnits = DimensionUnitType.RelativeToChildren;
            root.XUnits = GeneralUnitType.PixelsFromMiddle;
            root.X = 0;
            root.YUnits = GeneralUnitType.PixelsFromMiddle;
            root.Y = 0;
            root.XOrigin = HorizontalAlignment.Center;
            root.YOrigin = VerticalAlignment.Center;

            var title = new Label { Text = "Key Bindings" };
            root.AddChild(title);

            // One tab per mapping set; each page holds that set's bindings in a
            // ScrollViewer. The TabControl raises SelectionChanged on tab clicks.
            tabs = new TabControl
            {
                // Wide enough that every set's tab header fits in the strip;
                // the strip does not wrap or scroll, so too-narrow clips tabs.
                Width = 720,
                Height = 600,
            };
            for (int i = 0; i < setNames.Length; i++)
            {
                var page = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                };
                page.InnerPanel.StackSpacing = 4;
                page.Dock(Gum.Wireframe.Dock.Fill);
                tabs.AddTab(setNames[i], page);
                pages.Add(page);
            }
            tabs.SelectedIndex = 0;
            tabs.SelectionChanged += (_, _) => OnTabSelected();
            root.AddChild(tabs);

            statusLabel = new Label { Text = "Click a key to rebind; press Esc to cancel." };
            root.AddChild(statusLabel);

            var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var reset = new Button { Text = "Reset to defaults" };
            reset.Click += (_, _) => ResetToDefaults();
            var back = new Button { Text = "Back" };
            back.Click += (_, _) => game.Commander.EnqueueCommand(new KeyBindingEditorBackCommand());
            footer.AddChild(back);
            footer.AddChild(reset);
            root.AddChild(footer);

            Rebuild();
        }

        void OnTabSelected()
        {
            listeningSet = null;
            statusLabel.Text = "Click a key to rebind; press Esc to cancel.";
            Rebuild();
        }

        void ResetToDefaults()
        {
            InputMappingsLibrary.RestoreDefaults();
            InputMappingsLibrary.Save();
            listeningSet = null;
            statusLabel.Text = "All bindings reset to defaults.";
            Rebuild();
        }

        public void BeginListening(string setName, IntentEnum intention)
        {
            listeningSet = setName;
            listeningIntention = intention;
            statusLabel.Text = $"Press a key to rebind {intention} (Esc cancels).";
        }

        public void CancelListening()
        {
            listeningSet = null;
            statusLabel.Text = "Rebind cancelled.";
        }

        public void ApplyRebind(Keys key)
        {
            if (!IsListening)
            {
                return;
            }

            var setName = listeningSet;
            var intention = listeningIntention;
            var keys = CollectKeys(key);

            var conflict = InputMappingsLibrary.FindConflict(setName, intention, keys);
            if (conflict != null)
            {
                statusLabel.Text = $"{FormatKeys(keys)} is already used by {conflict.Intention}; press another key.";
                return;
            }

            InputMappingsLibrary.SetBinding(setName, intention, keys);
            InputMappingsLibrary.Save();
            listeningSet = null;
            statusLabel.Text = $"{intention} rebound to {FormatKeys(keys)}.";
            Rebuild();
        }

        static Keys[] CollectKeys(Keys key)
        {
            var state = Keyboard.GetState();
            var keys = new System.Collections.Generic.List<Keys>();
            if (state.IsKeyDown(Keys.LeftControl)) keys.Add(Keys.LeftControl);
            if (state.IsKeyDown(Keys.LeftShift)) keys.Add(Keys.LeftShift);
            if (state.IsKeyDown(Keys.LeftAlt)) keys.Add(Keys.LeftAlt);
            keys.Add(key);
            return keys.ToArray();
        }

        static string FormatKeys(Keys[] keys) => string.Join(" + ", keys.Select(k => k.ToString()));

        void Rebuild()
        {
            if (setNames.Length == 0)
            {
                return;
            }

            var page = pages[tabs.SelectedIndex];
            foreach (var row in bindingRows)
            {
                page.RemoveChild(row);
            }
            bindingRows.Clear();

            var setName = setNames[tabs.SelectedIndex];

            foreach (var binding in InputMappingsLibrary.GetSet(setName))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };

                var name = new Label { Text = binding.Intention.ToString() };
                name.Width = 220;
                name.WidthUnits = DimensionUnitType.Absolute;

                var keyButton = new Button { Text = FormatKeys(binding.Keys) };
                keyButton.Width = 160;
                keyButton.WidthUnits = DimensionUnitType.Absolute;
                var intention = binding.Intention;
                keyButton.Click += (_, _) => BeginListening(setName, intention);

                row.AddChild(name);
                row.AddChild(keyButton);
                bindingRows.Add(row);
                page.AddChild(row);
            }
        }
    }
}