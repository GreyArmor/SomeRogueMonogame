using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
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

        /// <summary>Path the editor saves to; also where <see cref="LoadData()" /> reads from.</summary>
        public static string DefaultPath => Path.Combine(Environment.CurrentDirectory, "Content", "InputMappings", "InputMappings.xml");

        public static void LoadData()
        {
            LoadData(DefaultPath);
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
                CaptureDefaults();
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

        static Dictionary<string, List<IntentBinding>> defaults = new Dictionary<string, List<IntentBinding>>();

        /// <summary>Copies the current sets into the defaults snapshot; called after every successful load.</summary>
        public static void CaptureDefaults()
        {
            defaults = Sets.ToDictionary(set => set.Key, set => set.Value.Select(Clone).ToList());
        }

        /// <summary>Restores the snapshot taken at load time, mutating live lists in place so running translators keep seeing updates.</summary>
        public static void RestoreDefaults()
        {
            foreach (var set in defaults)
            {
                if (Sets.TryGetValue(set.Key, out var live))
                {
                    live.Clear();
                    live.AddRange(set.Value.Select(Clone));
                }
                else
                {
                    Sets[set.Key] = set.Value.Select(Clone).ToList();
                }
            }
        }

        /// <summary>Gets the live binding list for a set, creating an empty one when the set is unknown.</summary>
        public static List<IntentBinding> EnsureSet(string name)
        {
            if (!Sets.TryGetValue(name, out var bindings))
            {
                bindings = new List<IntentBinding>();
                Sets[name] = bindings;
            }
            return bindings;
        }

        /// <summary>Finds a binding for a different intent that already uses any of the given keys.</summary>
        public static IntentBinding FindConflict(string setName, IntentEnum intention, Keys[] keys)
        {
            foreach (var binding in EnsureSet(setName))
            {
                if (binding.Intention != intention && binding.Keys.Any(keys.Contains))
                {
                    return binding;
                }
            }
            return null;
        }

        /// <summary>Replaces every binding for <paramref name="intention" /> in the set with a single binding on the given keys.</summary>
        public static void SetBinding(string setName, IntentEnum intention, Keys[] keys)
        {
            var bindings = EnsureSet(setName);
            bindings.RemoveAll(binding => binding.Intention == intention);
            bindings.Add(new IntentBinding { Keys = keys, Intention = intention, RequiredChar = null });
        }

        /// <summary>Removes all bindings for an intent in the set.</summary>
        public static void ClearBinding(string setName, IntentEnum intention)
        {
            EnsureSet(setName).RemoveAll(binding => binding.Intention == intention);
        }

        /// <summary>Serializes the current sets back to the input mappings XML file.</summary>
        public static void Save()
        {
            Save(DefaultPath);
        }

        public static void Save(string path)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var data = new InputMappingsData();
            foreach (var set in Sets)
            {
                var setData = new MappingSetData { Name = set.Key };
                foreach (var binding in set.Value)
                {
                    if (binding.Keys.Length == 0)
                    {
                        continue;
                    }
                    var keyText = string.Join(" ", binding.Keys.Select(key => key.ToString()));
                    setData.Bindings.Add(new BindingData
                    {
                        Intent = binding.Intention.ToString(),
                        Char = binding.RequiredChar?.ToString(),
                        Key = binding.Keys.Length <= 1 ? keyText : null,
                        Keys = binding.Keys.Length > 1 ? keyText : null,
                    });
                }
                data.Sets.Add(setData);
            }

            XmlSerializer serializer = new XmlSerializer(typeof(InputMappingsData));
            using XmlWriter writer = XmlWriter.Create(path, new XmlWriterSettings { Indent = true });
            serializer.Serialize(writer, data);
        }

        static IntentBinding Clone(IntentBinding binding) =>
            new IntentBinding { Keys = (Keys[])binding.Keys.Clone(), Intention = binding.Intention, RequiredChar = binding.RequiredChar };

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
        /// Finds the combination binding whose key set exactly equals the pressed keys. Any
        /// extra held keys mean the combination does not match, so the caller ignores the
        /// whole input batch. The first matching binding in config order wins. Returns null
        /// when no combination matches exactly.
        /// </summary>
        public static IntentBinding ResolveCombo(List<IntentBinding> bindings, Keys[] pressedKeys, char lastCommand)
        {
            foreach (var binding in bindings)
            {
                if (binding.Keys.Length < 2 || binding.Keys.Length != pressedKeys.Length)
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
                if (matches)
                {
                    return binding;
                }
            }
            return null;
        }
    }
}