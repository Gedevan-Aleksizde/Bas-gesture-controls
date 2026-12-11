using System;
using System.IO;
using System.Linq;
using System.Reflection;

internal static partial class ApiContractTests
{
    private static void MenuContracts(Assembly game, Assembly plugin, string managed)
    {
        const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        const BindingFlags staticHidden = BindingFlags.NonPublic | BindingFlags.Static;
        Type script = plugin.GetType("ImmersiveGestures.GestureScript", true);
        foreach (var expected in new[] { ("MenuAnchorMode", 1), ("MenuInput", 1), ("MenuAnchorOffset", 0) })
            Check(Convert.ToInt32(script.GetField(expected.Item1).GetValue(null)) == expected.Item2, "Ported menu default " + expected.Item1);
        foreach (string field in new[] { "MenuFastOpen", "TouchBothHands" })
            Check((bool)script.GetField(field).GetValue(null), "Ported menu default " + field);
        foreach (string name in new[] { "BookNormal", "BookSwipe", "BookOpen" })
        {
            var field = script.GetField(name);
            Check(field != null && (bool)field.GetValue(null), "Independent book method defaults enabled: " + name);
            var option = field.GetCustomAttributesData().Single(a => a.AttributeType.Name == "ModOption");
            Check((int)option.NamedArguments.Single(a => a.MemberName == "defaultValueIndex").TypedValue.Value == 1, "Book method enabled default index");
        }
        Check(script.GetField("Book") == null && script.GetField("BlockBook") == null, "No mutually exclusive menu method remains");
        var categories = new[] { "UsePatterns", "UseSigns", "ConfigureSpells", "PracticeSpells", "ConfigureTelekinesis", "PracticeTelekinesis" }
            .Select(n => script.GetMember(n).Single().GetCustomAttributesData().Single(a => a.AttributeType.Name == "ModOptionCategory").ConstructorArguments.Last().Value).ToArray();
        Check(categories.Distinct().Count() == 1, "Spell and telekinesis settings share one category");
        Array offsets = (Array)script.GetMethod("MenuAnchorOffsets").Invoke(null, null);
        Check(offsets.Length == 41, "Height slider has 41 centimetre steps");
        for (int i = 0; i < offsets.Length; i++)
            Check((int)offsets.GetValue(i).GetType().GetField("intValue").GetValue(offsets.GetValue(i)) == i - 20, "Height offset step " + i);

        Type menu = game.GetType("ThunderRoad.UIPlayerMenu", true);
        Check(menu.GetField("openCloseElapsedTime", hidden)?.FieldType == typeof(float), "Fast opening matches the native timer field");
        Check(menu.GetField("currentState", hidden)?.FieldType.IsEnum == true, "Menu pose patch matches native open/close state");
        Check(menu.GetMethod("ManagedUpdate", hidden) != null && menu.GetMethod("GetPlayerHandPoint") != null, "Native menu patch targets exist");
        var tracking = Assembly.LoadFrom(Path.Combine(managed, "UnityEngine.SpatialTracking.dll"));
        var tracked = tracking.GetType("UnityEngine.SpatialTracking.TrackedPoseDriver", true);
        Check(tracked.GetMethod("SetLocalTransform", hidden) != null, "Hand constraint runs after the native tracking target");
        Type pose = plugin.GetType("ImmersiveGestures.MenubookPose", true);
        var preparation = References(pose.GetMethod("Prepare", hidden)).ToArray();
        Check(preparation.Any(m => m.Name == "EnsureMenu") && preparation.Any(m => m.Name == "MenuFastOpen"), "Opening registers touch surfaces and applies the speed setting");
        var poseUpdate = References(pose.GetMethod("UpdatePose", hidden)).ToArray();
        Check(poseUpdate.Any(m => m.Name == "MenuAnchorMode") && poseUpdate.Any(m => m.Name == "SetPositionAndRotation"), "Fixed menu captures and applies a world pose");

        Type surfaces = plugin.GetType("ImmersiveGestures.DirectTouchSurfaces", true);
        var refresh = References(surfaces.GetMethod("Refresh", hidden)).OfType<MethodInfo>().ToArray();
        foreach (string supported in new[] { "UIPlayerMenu", "UIWaveSpawner", "UIItemSpawner", "UIWorldMapBoard", "UIWorldMap" })
            Check(refresh.Any(m => m.IsGenericMethod && m.GetGenericArguments().Any(t => t.Name == supported)), "Direct touch supports " + supported);
        var surfaceUpdate = References(surfaces.GetMethod("ManagedUpdate", hidden)).ToArray();
        Check(surfaceUpdate.Any(m => m.Name == "RegisterPending") && surfaceUpdate.Any(m => m.Name == "get_InputRoot"), "New game canvases and the Gesture settings panel register incrementally");
        var constraint = References(plugin.GetType("ImmersiveGestures.HandPanelConstraint", true).GetMethod("Apply", staticHidden)).ToArray();
        foreach (string reference in new[] { "NearRectangle", "Teleport", "StopInwardVelocity", "RecordContact", "Allows" })
            Check(constraint.Any(m => m.Name == reference), "Native hand collision port includes " + reference);
        var touch = plugin.GetType("ImmersiveGestures.MenubookTouch", true);
        var commit = References(touch.GetMethod("CommitTap", staticHidden)).ToArray();
        Check(commit.Any(m => m.Name == "Begin") && commit.Any(m => m.Name == "get_Confirmed") && commit.Any(m => m.Name == "Play"), "Ripple feedback follows accepted control events");
        var process = References(touch.GetMethod("Process", staticHidden)).ToArray();
        Check(process.Any(m => m.Name == "get_activeSide") || process.Any(m => m.Name == "activeSide"), "Touch processing saves/restores the native pointer hand");
        var hooks = plugin.GetType("ImmersiveGestures.InputHooks", true);
        var runtime = plugin.GetType("ImmersiveGestures.GestureRuntime", true);
        Check(References(runtime.GetMethod("SpellSignContext", hidden)).Any(m => m.DeclaringType == touch && m.Name == "get_Active"), "Touch UI does not reserve the trigger for a hand sign");
        foreach (string method in new[] { "SpellSignContext", "SpellPatternContext" })
            Check(References(runtime.GetMethod(method, hidden)).Any(m => m.Name == "get_BlocksGestures"), "UI approach guards " + method);
        Check(References(runtime.GetMethod("UpdateDirectSpells", hidden)).Any(m => m.DeclaringType.Name == "GestureRearmGate" && m.Name == "Step"), "Gameplay requires pose release after UI interaction");
        var context = plugin.GetType("ImmersiveGestures.MenuTouchContext", true);
        var cleanup = References(context.GetMethod("Disable", staticHidden)).ToArray();
        foreach (string method in new[] { "Shutdown", "Clear", "StopTracking", "Reset", "Disable" })
            Check(cleanup.Any(m => m.Name == method), "Menu lifecycle cleanup includes " + method);
        Check(!plugin.GetReferencedAssemblies().Any(a => a.Name.Contains("CustomizableHUD")), "HUD is not a required assembly dependency");
    }
}
