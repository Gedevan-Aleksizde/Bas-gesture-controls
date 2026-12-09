using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ImmersiveGestures
{
    // Transfer only the ported subsystem when the original HUD is also loaded.
    // HUD widgets and layout editing keep their original patches and files.
    internal static class MenuPortCompatibility
    {
        private const string Owner = "S-Katagiri.GestureControllers.MenuTransfer";
        private const string HUDOwner = "Gedevan-Aleksizde.mods.BaS.HUD";
        private static readonly HashSet<string> classes = new HashSet<string> {
            "ModifyMenubook", "MenubookAnchorOffset", "TrackedHandPanelConstraint", "TouchCanvasRegistration",
            "MenubookTouchInput", "MenubookTouchPointer" };
        private sealed class SavedPatch { internal MethodBase Target; internal Patch Patch; internal bool Prefix; }
        private static readonly List<SavedPatch> saved = new List<SavedPatch>();
        private static Harmony harmony;
        private static Type hud;
        private static bool hudEnabled;
        private static volatile Type pendingHUD;

        internal static void Enable()
        {
            harmony = new Harmony(Owner);
            AppDomain.CurrentDomain.AssemblyLoad += AssemblyLoaded;
            pendingHUD = AccessTools.TypeByName("CustomizableHUD.HUD");
            Sync();
        }
        private static void AssemblyLoaded(object sender, AssemblyLoadEventArgs args)
        {
            if (hud == null)
            {
                var candidate = args.LoadedAssembly.GetType("CustomizableHUD.HUD");
                if (candidate != null) pendingHUD = candidate;
            }
        }
        internal static void Sync()
        {
            if (harmony == null || hud != null || pendingHUD == null) return;
            hud = pendingHUD; pendingHUD = null;
            harmony.Patch(AccessTools.DeclaredMethod(hud, "ScriptEnable"), postfix: new HarmonyMethod(typeof(MenuPortCompatibility), nameof(TakeOver)));
            harmony.Patch(AccessTools.DeclaredMethod(hud, "ScriptDisable"), prefix: new HarmonyMethod(typeof(MenuPortCompatibility), nameof(HUDDisabled)));
            TakeOver();
        }
        private static void HUDDisabled() { saved.Clear(); hudEnabled = false; }
        private static void TakeOver()
        {
            if (harmony == null || hud == null) return;
            bool found = false;
            foreach (var method in Harmony.GetAllPatchedMethods().ToArray())
            {
                var info = Harmony.GetPatchInfo(method);
                if (info == null) continue;
                foreach (bool prefix in new[] { true, false })
                    foreach (var patch in (prefix ? info.Prefixes : info.Postfixes).ToArray())
                    {
                        var type = patch.PatchMethod.DeclaringType;
                        if (patch.owner != HUDOwner || type == null || type.Namespace != "CustomizableHUD" || !classes.Contains(type.Name)) continue;
                        found = true;
                        if (!saved.Any(p => p.Target == method && p.Patch.PatchMethod == patch.PatchMethod))
                            saved.Add(new SavedPatch { Target = method, Patch = patch, Prefix = prefix });
                        harmony.Unpatch(method, patch.PatchMethod);
                    }
            }
            if (!found) return;
            hudEnabled = true;
            Invoke("MenubookTouch", "Shutdown"); Invoke("TouchRipple", "Clear"); Invoke("TouchContactPoint", "Clear");
            Invoke("DirectTouchSurfaces", "StopTracking");
        }
        private static void Invoke(string type, string method)
        {
            AccessTools.Method(hud.Assembly.GetType("CustomizableHUD." + type), method)?.Invoke(null, null);
        }
        internal static void Disable()
        {
            AppDomain.CurrentDomain.AssemblyLoad -= AssemblyLoaded;
            harmony?.UnpatchAll(Owner);
            if (hudEnabled)
            {
                var original = new Harmony(HUDOwner);
                foreach (var entry in saved)
                {
                    var patch = new HarmonyMethod(entry.Patch.PatchMethod)
                    {
                        priority = entry.Patch.priority,
                        before = entry.Patch.before,
                        after = entry.Patch.after
                    };
                    original.Patch(entry.Target, prefix: entry.Prefix ? patch : null, postfix: entry.Prefix ? null : patch);
                }
                Invoke("DirectTouchSurfaces", "StartTracking");
            }
            saved.Clear(); hudEnabled = false; harmony = null; hud = pendingHUD = null;
        }
    }
}
