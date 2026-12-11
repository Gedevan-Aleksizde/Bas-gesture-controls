using System;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace ImmersiveGestures
{
    public partial class GestureScript
    {
        // ThunderRoad saves by ModOption.name, without the category. Earlier
        // releases used the same two names in every category, causing collisions.
        private static void MigrateLegacyOptions()
        {
            try
            {
                if (GameManager.options == null || !ModManager.TryGetModData(typeof(GestureScript).Assembly, out ModManager.ModData mod)) return;
                foreach (FieldInfo field in typeof(GestureScript).GetFields(BindingFlags.Public | BindingFlags.Static))
                {
                    var option = field.GetCustomAttribute<ModOption>();
                    if (option == null || (option.nameLocalizationId != "ImmersiveGesturesOpt.Method" && option.nameLocalizationId != "ImmersiveGesturesOpt.Block")) continue;
                    if (GameManager.options.TryGetModOptionParameter(mod.folderName, option.name, out _, true)) continue;
                    if (field.Name == "LeftWheel" || field.Name == "RightWheel")
                    {
                        string key = field.Name == "LeftWheel" ? "Left wheel gesture" : "Right wheel gesture";
                        int selected = GameManager.options.TryGetModOptionParameter(mod.folderName, key, out int oldIndex, true)
                            ? SelectionIndex(oldIndex) : 0;
                        var choices = WheelValues(); field.SetValue(null, choices[selected].value);
                        GameManager.options.SetModOption(mod.folderName, option.name, selected, true); continue;
                    }
                    string legacy = option.nameLocalizationId == "ImmersiveGesturesOpt.Method" ? "Gesture" : "Normal input";
                    if (!GameManager.options.TryGetModOptionParameter(mod.folderName, legacy, out int index, true)
                        && !(legacy == "Normal input" && GameManager.options.TryGetModOptionParameter(mod.folderName, "Disable normal input", out index, true))) continue;
                    var values = (ModOptionParameter[])typeof(GestureScript).GetMethod(option.valueSourceName).Invoke(null, null);
                    if (index < 0 || index >= values.Length) index = 0;
                    field.SetValue(null, values[index].value);
                    GameManager.options.SetModOption(mod.folderName, option.name, index, true);
                }
            }
            catch (Exception error) { Debug.LogError("[ImmersiveGestures] Could not migrate legacy options: " + error); }
        }
    }
}
