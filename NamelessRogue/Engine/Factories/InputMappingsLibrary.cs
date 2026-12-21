using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;
using log4net;
using Microsoft.Xna.Framework.Input;
using NamelessRogue.Engine.Input;

namespace NamelessRogue.Engine.Factories
{
    /// <summary>
    /// A single key binding: a physical key mapped to an intent, optionally
    /// gated on the character produced by the keystroke (e.g. shift-modified keys).
    /// </summary>
    public class IntentBinding
    {
        public Keys Key { get; set; }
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
                TextReader reader = new StreamReader(path);
                var data = (InputMappingsData)serializer?.Deserialize(reader);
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
                        if (!Enum.TryParse(binding.Key, ignoreCase: true, out Keys key))
                        {
                            Log.Warn($"Input mapping in set '{set.Name}': unknown key '{binding.Key}'; skipped.");
                            continue;
                        }
                        if (!Enum.TryParse(binding.Intent, ignoreCase: true, out IntentEnum intention))
                        {
                            Log.Warn($"Input mapping in set '{set.Name}' for key '{binding.Key}': unknown intent '{binding.Intent}'; skipped.");
                            continue;
                        }

                        char? requiredChar = null;
                        if (!string.IsNullOrEmpty(binding.Char))
                        {
                            if (binding.Char.Length != 1)
                            {
                                Log.Warn($"Input mapping in set '{set.Name}' for key '{binding.Key}': char modifier '{binding.Char}' is not a single character; skipped.");
                                continue;
                            }
                            requiredChar = binding.Char[0];
                        }

                        bindings.Add(new IntentBinding { Key = key, Intention = intention, RequiredChar = requiredChar });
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
        /// Resolves a key press to an intent. Bindings gated on a character are preferred;
        /// a plain binding (no character requirement) is used as fallback. Returns null when
        /// no binding matches, leaving the caller's intent unset (IntentEnum.None).
        /// </summary>
        public static IntentEnum? Resolve(List<IntentBinding> bindings, Keys key, char lastCommand)
        {
            foreach (var binding in bindings)
            {
                if (binding.Key == key && binding.RequiredChar == lastCommand)
                {
                    return binding.Intention;
                }
            }
            foreach (var binding in bindings)
            {
                if (binding.Key == key && binding.RequiredChar == null)
                {
                    return binding.Intention;
                }
            }
            return null;
        }
    }
}