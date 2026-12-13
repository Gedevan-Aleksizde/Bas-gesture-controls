using System;
using System.IO;
using ImmersiveGestures;

internal static partial class GestureTests
{
    private static void GestureDefaultsTests()
    {
        string original = Path.Combine(AppContext.BaseDirectory, "GestureDefaults.json");
        string json = File.ReadAllText(original);
        Test("Editing the defaults JSON updates factories, aliases and example icons without rebuilding", () =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "GestureDefaultsTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var saved = new SpellBindings(); saved.Get("Fire").Pattern = "81238"; saved.Get("Fire").Sign = -1;
                string userPath = Path.Combine(directory, "user.xml"); saved.Save(userPath);
                string editedPath = Path.Combine(directory, "defaults.json");
                File.WriteAllText(editedPath, json.Replace("7895153", "71397"));
                GestureDefaults.Load(editedPath);
                Check(SpellBindings.Default("Fire").Pattern == "71397" && SpellBindings.DefaultExamplePattern == "71397", "Example and factory do not use the edited file");
                Check(SpellBindings.DefaultExampleSign == 8, "Example sign differs from configured sign");
                var copy = SpellBindings.Default("Fire"); copy.Pattern = "12";
                Check(SpellBindings.Default("Fire").Pattern == "71397", "Editing a draft changed the shared preset");
                Check(SpellBindings.Default("Thunderbolt").Pattern == SpellBindings.Default("Lightning").Pattern, "Alias did not load");
                var loaded = SpellBindings.Load(userPath);
                Check(loaded.Get("Fire").Pattern == "81238" && loaded.Get("Fire").Sign == -1, "Defaults overwrote saved custom data or an unassigned sign");
            }
            finally { GestureDefaults.Load(original); Directory.Delete(directory, true); }
        });
        Test("Invalid defaults are rejected atomically and never rewritten", () =>
        {
            string path = Path.Combine(Path.GetTempPath(), "GestureDefaultsInvalid-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                foreach (string invalid in new[] {
                    json.Replace("7895153", "7995153"),
                    json.Replace("\"id\": \"Gravity\"", "\"id\": \"Fire\""),
                    json.Replace("\"version\": 1", "\"version\": 2"),
                    System.Text.RegularExpressions.Regex.Replace(json, "(\"bentFingers\"\\s*:\\s*\\[\\s*)4", "${1}6")
                })
                {
                    File.WriteAllText(path, invalid); bool failed = false;
                    try { GestureDefaults.Load(path); } catch (Exception) { failed = true; }
                    Check(failed, "Malformed defaults were accepted");
                    Check(SpellBindings.Default("Fire").Pattern == "7895153", "Failed load replaced the last valid snapshot");
                    Check(File.ReadAllText(path) == invalid, "Invalid configuration was overwritten");
                }
            }
            finally { File.Delete(path); GestureDefaults.Load(original); }
        });
    }
}
