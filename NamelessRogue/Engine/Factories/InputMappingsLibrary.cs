using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using log4net;
using Microsoft.Xna.Framework.Input;
using NamelessRogue.Engine.Input;

namespace NamelessRogue.Engine.Factories
{
    /// <summary>
    /// A key binding: one or more physical keys mapped to an intent, optionally
    /// gated on the character produced by the keystroke (e.g. shift-modified keys).
    /// A single-element <see cref="Keys"/> array is a plain key binding; a longer
    /// array is a combination binding (e.g. Ctrl + W).
    /// </summary>
    public class IntentBinding
    {
        public Keys[] Keys { get; set; }
        public IntentEnum Intention { get; set; }
        /// <summary>When set, the binding only matches if lastCommand equals this character.</summary>
        public char? RequiredChar { get; set; }
    }

    [XmlRoot("InputMappings")]
    public class InputMappingsData
    {
        [XmlElement("MappingSet")]
        public List<MappingSetData> Sets = new List<MappingSetData>();
    }

    public class MappingSetData
    {
        [XmlAttribute("name")]
        public string Name { get; set; }
        [XmlElement("Binding")]
        public List<BindingData> Bindings = new List<BindingData>();
    }

    public class BindingData
    {
        [XmlAttribute("key")]
        public string Key { get; set; }
        [XmlAttribute("keys")]
        public string Keys { get; set; }
        [XmlAttribute("intent")]
        public string Intent { get; set; }
        [XmlAttribute("char")]
        public string Char { get; set; }
    }

    /// <summary>
    /// Loads key-to-intent mappings from Content/InputMappings/InputMappings.xml
    /// and serves them to the key intent translators. Missing sets or malformed
    /// entries are logged and skipped; the game starts with empty sets instead of crashing.
    /// </summary>
    public static class InputMappingsLibrary
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(InputMappingsLibrary));

        public static Dictionary<string, List<IntentBinding>> Sets = new Dictionary<string, List<IntentBinding>>();

        public static void LoadData()
        {
            LoadData(Path.Combine(Environment.CurrentDirectory, "Content", "InputMappings", "InputMappings.xml"));
        }

        public static void LoadData(string path)
        {
            if (!File.Exists(path))
            {
                Log.Warn($"Input mappings file not found: {path}; all input sets will be empty.");
                return;
            }

            try
            {
                XmlSerializer serializer = new XmlSerializer(typeof(InputMappingsData));
                InputMappingsData data;
                using (TextReader reader = new StreamReader(path))
                {
                    data = (InputMappingsData)serializer.Deserialize(reader);
                }
                if (data == null)
                {
                    Log.Warn($"Input mappings file {path} deserialized to null; all input sets will be empty.");
                    return;
                }

                foreach (var set in data.Sets)
                {
                    var bindings = new List<IntentBinding>();
                    foreach (var binding in set.Bindings)
                    {
                        // "keys" (a list, for combinations) takes precedence over "key" (a single key).
                        var keyAttribute = !string.IsNullOrWhiteSpace(binding.Keys) ? binding.Keys : binding.Key;
                        if (string.IsNullOrWhiteSpace(keyAttribute))
                        {
                            Log.Warn($"Input mapping in set '{set.Name}': binding has neither 'key' nor 'keys'; skipped.");
                            continue;
                        }

                        var tokens = keyAttribute.Split(new[] { ' ', ',', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        var keys = new List<Keys>();
                        var keysOk = true;
                        foreach (var token in tokens)
                        {
                            if (!Enum.TryParse(token, ignoreCase: true, out Keys key))
                            {
                                Log.Warn($"Input mapping in set '{set.Name}': unknown key '{token}'; skipped.");
                                keysOk = false;
                                break;
                            }
                            keys.Add(key);
                        }
                        if (!keysOk || keys.Count == 0)
                        {
                            continue;
                        }

                        if (!Enum.TryParse(binding.Intent, ignoreCase: true, out IntentEnum intention))
                        {
                            Log.Warn($"Input mapping in set '{set.Name}' for key(s) '{keyAttribute}': unknown intent '{binding.Intent}'; skipped.");
                            continue;
                        }

                        char? requiredChar = null;
                        if (!string.IsNullOrEmpty(binding.Char))
                        {
                            if (binding.Char.Length != 1)
                            {
                                Log.Warn($"Input mapping in set '{set.Name}' for key(s) '{keyAttribute}': char modifier '{binding.Char}' is not a single character; skipped.");
                                continue;
                            }
                            requiredChar = binding.Char[0];
                        }

                        bindings.Add(new IntentBinding { Keys = keys.ToArray(), Intention = intention, RequiredChar = requiredChar });
                    }
                    Sets[set.Name] = bindings;
                }
            }
            catch (Exception e)
            {
                Log.Error($"Failed to load input mappings from {path}; all input sets will be empty.", e);
            }
        }

        public static void ClearData()
        {
            Sets.Clear();
        }

        /// <summary>
        /// Returns the bindings for a named set, or an empty list (with a warning) if the set is missing.
        /// </summary>
        public static List<IntentBinding> GetSet(string name)
        {
            if (!Sets.TryGetValue(name, out var bindings))
            {
                Log.Warn($"No input mapping set named '{name}'; its keys will do nothing.");
                return new List<IntentBinding>();
            }
            return bindings;
        }

        /// <summary>
        /// Resolves a single key press to an intent using plain (single-key) bindings only.
        /// Bindings gated on a character are preferred; a plain binding (no character
        /// requirement) is used as fallback. Returns null when no binding matches, leaving
        /// the caller's intent unset (IntentEnum.None).
        /// </summary>
        public static IntentEnum? Resolve(List<IntentBinding> bindings, Keys key, char lastCommand)
        {
            foreach (var binding in bindings)
            {
                if (binding.Keys.Length == 1 && binding.Keys[0] == key && binding.RequiredChar == lastCommand)
                {
                    return binding.Intention;
                }
            }
            foreach (var binding in bindings)
            {
                if (binding.Keys.Length == 1 && binding.Keys[0] == key && binding.RequiredChar == null)
                {
                    return binding.Intention;
                }
            }
            return null;
        }

        /// <summary>
        /// Finds the best combination binding that matches the currently pressed keys: every
        /// key of the binding must be among the pressed keys (extra held keys are allowed).
        /// The longest matching combination wins; ties are broken by config order. Returns null
        /// when no combination matches.
        /// </summary>
        public static IntentBinding ResolveCombo(List<IntentBinding> bindings, Keys[] pressedKeys, char lastCommand)
        {
            IntentBinding best = null;
            foreach (var binding in bindings)
            {
                if (binding.Keys.Length < 2)
                {
                    continue;
                }
                if (binding.RequiredChar.HasValue && binding.RequiredChar.Value != lastCommand)
                {
                    continue;
                }

                var matches = true;
                foreach (var key in binding.Keys)
                {
                    if (!pressedKeys.Contains(key))
                    {
                        matches = false;
                        break;
                    }
                }
                if (!matches)
                {
                    continue;
                }

                if (best == null || binding.Keys.Length > best.Keys.Length)
                {
                    best = binding;
                }
            }
            return best;
        }
    }
}