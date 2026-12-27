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
        readonly ScrollViewer bindingsContainer;
        readonly List<StackPanel> bindingRows = new();
        readonly List<Button> setButtons = new();
        readonly Label statusLabel;

        string[] setNames;
        int setIndex;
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

            // Tab strip: one button per mapping set; StackPanel spacing keeps them
            // on a single row. The active set is marked with a "> " text prefix —
            // Gum's Selected visual state is unreliable (Focused/Highlighted states
            // override it on click/hover).
            var nav = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 5,
            };
            for (int i = 0; i < setNames.Length; i++)
            {
                var index = i;
                var button = new Button { Text = setNames[i] };
                button.Click += (_, _) => OnSetSelected(index);
                nav.AddChild(button);
                setButtons.Add(button);
            }
            root.AddChild(nav);
            UpdateSetLabels();

            // The bindings list can grow taller than the screen, so cap its height
            // and let the ScrollViewer handle overflow. Absolute sizes avoid
            // parent/child sizing cycles now that the root panel fits its children.
            bindingsContainer = new ScrollViewer
            {
                Width = 420,
                Height = 600,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            bindingsContainer.InnerPanel.StackSpacing = 4;
            root.AddChild(bindingsContainer);

            statusLabel = new Label { Text = "Click a key to rebind; press Esc to cancel." };
            root.AddChild(statusLabel);

            var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var reset = new Button { Text = "Reset to defaults" };
            reset.Click += (_, _) => ResetToDefaults();
            var back = new Button { Text = "Back" };
            back.Click += (_, _) => game.Commander.EnqueueCommand(new KeyBindingEditorBackCommand());
            footer.AddChild(reset);
            footer.AddChild(back);
            root.AddChild(footer);

            Rebuild();
        }

        void OnSetSelected(int index)
        {
            if (index == setIndex)
            {
                return;
            }
            setIndex = index;
            UpdateSetLabels();
            listeningSet = null;
            statusLabel.Text = "Click a key to rebind; press Esc to cancel.";
            Rebuild();
        }

        void UpdateSetLabels()
        {
            for (int i = 0; i < setButtons.Count; i++)
            {
                setButtons[i].Text = i == setIndex ? "> " + setNames[i] : setNames[i];
            }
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
            foreach (var row in bindingRows)
            {
                bindingsContainer.RemoveChild(row);
            }
            bindingRows.Clear();

            if (setNames.Length == 0)
            {
                return;
            }

            var setName = setNames[setIndex];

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
                bindingsContainer.AddChild(row);
            }
        }
    }
}