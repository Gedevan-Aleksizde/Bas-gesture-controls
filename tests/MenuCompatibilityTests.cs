using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using ImmersiveGestures;

internal static class MenuCompatibilityTests
{
    private static int checks;
    private static void Check(bool value, string message) { checks++; if (!value) throw new Exception(message); }
    private static void Frame(int menu, int widget)
    {
        int beforeMenu = FakeGame.MenuCalls, beforeWidget = FakeGame.WidgetCalls;
        FakeGame.Frame();
        Check(FakeGame.MenuCalls - beforeMenu == menu, "Duplicate or missing HUD menu patch");
        Check(FakeGame.WidgetCalls - beforeWidget == widget, "HUD widget patch was changed");
    }
    private static int Main()
    {
        var hud = new CustomizableHUD.HUD();
        try
        {
            // HUD already active, followed by Gesture enabling and disabling.
            hud.ScriptEnable(); Frame(1, 1);
            MenuPortCompatibility.Enable(); Frame(0, 1);
            Check(CustomizableHUD.DirectTouchSurfaces.Stops == 1 && CustomizableHUD.MenubookTouch.Shutdowns == 1, "Existing HUD contact driver was not released");
            MenuPortCompatibility.Disable(); Frame(1, 1);
            Check(CustomizableHUD.DirectTouchSurfaces.Starts == 2, "HUD contact driver was not restored");
            hud.ScriptDisable(); Frame(0, 0);

            // HUD enables after Gesture and is then disabled first.
            MenuPortCompatibility.Enable(); hud.ScriptEnable(); Frame(0, 1);
            hud.ScriptDisable(); MenuPortCompatibility.Disable(); Frame(0, 0);

            // Reloading HUD while Gesture is active must not duplicate saved patches.
            MenuPortCompatibility.Enable(); hud.ScriptEnable(); Frame(0, 1);
            hud.ScriptDisable(); hud.ScriptEnable(); Frame(0, 1);
            MenuPortCompatibility.Disable(); Frame(1, 1);
            var info = Harmony.GetPatchInfo(AccessTools.Method(typeof(FakeGame), nameof(FakeGame.Frame)));
            Check(info.Postfixes.Count(p => p.PatchMethod.DeclaringType == typeof(CustomizableHUD.ModifyMenubook)) == 1, "Restore duplicated a menu patch");
            Check(info.Postfixes.Single(p => p.PatchMethod.DeclaringType == typeof(CustomizableHUD.ModifyMenubook)).priority == Priority.High, "Restore lost patch priority");
            hud.ScriptDisable(); Frame(0, 0);
            Check(!Harmony.HasAnyPatches("S-Katagiri.GestureControllers.MenuTransfer"), "Transfer lifecycle patches leaked after shutdown");
            Console.WriteLine($"PASS {checks} HUD coexistence assertions with real Harmony patches."); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { MenuPortCompatibility.Disable(); hud.ScriptDisable(); }
    }
}
internal static class FakeGame
{
    internal static int MenuCalls, WidgetCalls;
    [MethodImpl(MethodImplOptions.NoInlining)] internal static void Frame() { }
}
namespace CustomizableHUD
{
    internal sealed class HUD
    {
        private const string Owner = "Gedevan-Aleksizde.mods.BaS.HUD";
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void ScriptEnable()
        {
            DirectTouchSurfaces.StartTracking();
            var harmony = new Harmony(Owner);
            var target = AccessTools.Method(typeof(FakeGame), nameof(FakeGame.Frame));
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(ModifyMenubook), nameof(ModifyMenubook.Update)) { priority = Priority.High });
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(WidgetOverlay), nameof(WidgetOverlay.Update)));
        }
        [MethodImpl(MethodImplOptions.NoInlining)] public void ScriptDisable() { new Harmony(Owner).UnpatchAll(Owner); }
    }
    internal static class ModifyMenubook { internal static void Update() { FakeGame.MenuCalls++; } }
    internal static class WidgetOverlay { internal static void Update() { FakeGame.WidgetCalls++; } }
    internal static class DirectTouchSurfaces
    {
        internal static int Stops, Starts;
        internal static void StopTracking() { Stops++; }
        internal static void StartTracking() { Starts++; }
    }
    internal static class MenubookTouch { internal static int Shutdowns; internal static void Shutdown() { Shutdowns++; } }
    internal static class TouchRipple { internal static void Clear() { } }
    internal static class TouchContactPoint { internal static void Clear() { } }
}
