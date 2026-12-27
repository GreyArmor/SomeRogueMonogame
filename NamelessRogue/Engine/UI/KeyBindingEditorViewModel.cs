using System;
using System.Collections.Generic;
using System.Linq;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Wireframe;
using Microsoft.Xna.Framework.Input;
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
        readonly ComboBox setSelector;
        readonly Label statusLabel;

        string[] setNames;
        int setIndex;
        bool updatingSelector;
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
            root.Width = 0;
            root.WidthUnits = DimensionUnitType.RelativeToParent;
            root.Height = 0;
            root.HeightUnits = DimensionUnitType.RelativeToParent;

            var title = new Label { Text = "Key Bindings" };
            root.AddChild(title);

            var nav = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            setSelector = new ComboBox { Width = 220, WidthUnits = DimensionUnitType.Absolute };
            updatingSelector = true;
            foreach (var setName in setNames)
            {
                setSelector.Items.Add(setName);
            }
            if (setNames.Length > 0)
            {
                setSelector.SelectedIndex = 0;
            }
            updatingSelector = false;
            setSelector.SelectionChanged += (_, _) => OnSetSelectionChanged();
            nav.AddChild(setSelector);
            root.AddChild(nav);

            // The bindings list can grow taller than the screen, so give it a
            // fixed share of the parent height and let the ScrollViewer handle overflow.
            bindingsContainer = new ScrollViewer
            {
                Width = 0,
                WidthUnits = DimensionUnitType.RelativeToParent,
                Height = 70,
                HeightUnits = DimensionUnitType.PercentageOfParent,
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

        void OnSetSelectionChanged()
        {
            if (updatingSelector)
            {
                return;
            }
            setIndex = setSelector.SelectedIndex;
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
            updatingSelector = true;
            setSelector.SelectedIndex = setIndex;
            updatingSelector = false;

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