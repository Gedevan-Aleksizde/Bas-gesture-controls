using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace ImmersiveGestures
{
    [DataContract]
    internal sealed class GestureDefaultsDocument
    {
        [DataMember(Name = "version", IsRequired = true)] public int Version;
        [DataMember(Name = "exampleSpell", IsRequired = true)] public string ExampleSpell;
        [DataMember(Name = "bindings", IsRequired = true)] public GestureDefaultEntry[] Bindings;
    }
    [DataContract]
    internal sealed class GestureDefaultEntry
    {
        [DataMember(Name = "id", IsRequired = true)] public string Id;
        [DataMember(Name = "aliases")] public string[] Aliases;
        [DataMember(Name = "pattern", IsRequired = true)] public string Pattern;
        // null disables the sign; [] means no bent fingers.
        [DataMember(Name = "bentFingers", IsRequired = true)] public int[] BentFingers;
        [DataMember(Name = "extendedFingers", IsRequired = true)] public int[] ExtendedFingers;
    }
    internal static class GestureDefaults
    {
        internal const string RelativePath = "Config/GestureDefaults.json";
        private sealed class Snapshot
        {
            internal readonly Dictionary<string, SpellBinding> Bindings;
            internal readonly string ExamplePattern;
            internal readonly int ExampleSign;
            internal Snapshot(Dictionary<string, SpellBinding> bindings, string pattern, int sign)
            { Bindings = bindings; ExamplePattern = pattern; ExampleSign = sign; }
        }
        private static Snapshot current = new Snapshot(new Dictionary<string, SpellBinding>(StringComparer.Ordinal), "", -1);
        internal static string ExamplePattern => current.ExamplePattern;
        internal static int ExampleSign => current.ExampleSign;
        internal static SpellBinding Create(string id)
        {
            if (!current.Bindings.TryGetValue(id, out var preset)) return new SpellBinding { SpellId = id };
            var result = preset.Copy(); result.SpellId = id; return result;
        }
        private static int FingerMask(int[] fingers)
        {
            int mask = 0;
            foreach (int finger in fingers)
            {
                if (finger < 1 || finger > 5 || (mask & (1 << (finger - 1))) != 0)
                    throw new InvalidDataException("Finger numbers must be unique values from 1 to 5.");
                mask |= 1 << (finger - 1);
            }
            return mask;
        }
        internal static void Load(string path)
        {
            GestureDefaultsDocument document;
            using (var stream = File.OpenRead(path))
                document = (GestureDefaultsDocument)new DataContractJsonSerializer(typeof(GestureDefaultsDocument)).ReadObject(stream);
            if (document == null || document.Version != 1 || document.Bindings == null || document.Bindings.Length == 0)
                throw new InvalidDataException("Invalid gesture defaults version or bindings.");
            var bindings = new Dictionary<string, SpellBinding>(StringComparer.Ordinal);
            var canonical = new List<SpellBinding>();
            foreach (var entry in document.Bindings)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id) || !SpellBindings.ValidPattern(entry.Pattern) || entry.ExtendedFingers == null)
                    throw new InvalidDataException("Invalid gesture defaults entry.");
                bool telekinesis = entry.Id.StartsWith("$TK", StringComparison.Ordinal);
                int bent = entry.BentFingers == null ? -1 : FingerMask(entry.BentFingers);
                int extended = FingerMask(entry.ExtendedFingers);
                if ((Math.Max(0, bent) & extended) != 0 || (bent < 0 && extended != 0)
                    || (!telekinesis && extended != 0) || (telekinesis && entry.Pattern.Length != 0))
                    throw new InvalidDataException("Conflicting or unsupported finger conditions: " + entry.Id);
                if (entry.Pattern.Length > 0)
                {
                    string expanded = SpellBindings.StraightStroke(entry.Pattern);
                    if (GestureShape.Template(entry.Pattern).Length < 2 || expanded.Length < 2 || expanded.Length > 9)
                        throw new InvalidDataException("Gesture cannot be drawn within nine nodes: " + entry.Id);
                }
                var preset = new SpellBinding { SpellId = entry.Id, Pattern = entry.Pattern, Sign = bent, ExtendedSign = extended, FingerRulesConfigured = telekinesis };
                canonical.Add(preset);
                foreach (string id in new[] { entry.Id }.Concat(entry.Aliases ?? Array.Empty<string>()))
                {
                    if (string.IsNullOrWhiteSpace(id) || bindings.ContainsKey(id) || id.StartsWith("$TK", StringComparison.Ordinal) != telekinesis)
                        throw new InvalidDataException("Duplicate or invalid gesture ID/alias: " + id);
                    bindings.Add(id, preset);
                }
            }
            // Populate every candidate first so validation never reads old defaults.
            var validation = new SpellBindings { Items = canonical.Select(b => b.Copy()).ToList() };
            string[] ids = canonical.Select(b => b.SpellId).ToArray();
            string[] magicIds = ids.Where(id => !id.StartsWith("$TK", StringComparison.Ordinal)).ToArray();
            foreach (var preset in canonical)
                if (!validation.Assign(preset, preset.FingerRulesConfigured ? ids : magicIds)) throw new InvalidDataException("Conflicting gesture defaults: " + preset.SpellId);
            if (document.ExampleSpell == null || !bindings.TryGetValue(document.ExampleSpell, out var example) || example.FingerRulesConfigured)
                throw new InvalidDataException("exampleSpell must refer to a configured magic spell.");
            // Failed reloads retain the last good snapshot.
            current = new Snapshot(bindings, example.Pattern, example.Sign);
        }
    }
}
