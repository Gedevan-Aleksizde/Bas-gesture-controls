using System;
using System.IO;
using System.Linq;
using System.Reflection;

internal static class ApiContractTests
{
    private static int passed;
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new Exception(message);
        passed++;
    }
    public static int Main(string[] args)
    {
        try { Run(args); return 0; }
        catch (Exception error)
        {
            for (Exception current = error; current != null; current = current.InnerException)
                Console.Error.WriteLine(current.GetType().FullName + ": " + current.Message);
            return 1;
        }
    }
    private static void Run(string[] args)
    {
        string managed = Path.GetFullPath(args[0]);
        string pluginPath = Path.GetFullPath(args[1]);
        AppDomain.CurrentDomain.AssemblyResolve += (sender, eventArgs) =>
        {
            string name = new AssemblyName(eventArgs.Name).Name + ".dll";
            foreach (string directory in new[] { Path.GetDirectoryName(pluginPath), managed })
            {
                string file = Path.Combine(directory, name);
                if (File.Exists(file)) return Assembly.LoadFrom(file);
            }
            return null;
        };
        Assembly game = Assembly.LoadFrom(Path.Combine(managed, "ThunderRoad.dll"));
        Assembly plugin = Assembly.LoadFrom(pluginPath);
        Type control = game.GetType("ThunderRoad.PlayerControl", true);
        foreach (var contract in new[] {
            new { Name = "SpellSelection", Return = typeof(bool), Parameters = new[] { "side", "active" } },
            new { Name = "ToggleMenu", Return = typeof(void), Parameters = new[] { "show", "isChainAction", "parentObject" } },
            new { Name = "ScrollUI", Return = typeof(bool), Parameters = new[] { "side", "axis" } }
        })
        {
            MethodInfo method = control.GetMethod(contract.Name);
            Check(method != null && method.ReturnType == contract.Return, contract.Name + " return signature");
            foreach (string name in contract.Parameters)
                Check(method.GetParameters().Any(p => p.Name == name), contract.Name + " missing " + name);
        }
        foreach (string typeName in new[] { "InputSteamVR", "InputXR" })
        {
            Type type = game.GetType("ThunderRoad." + typeName, true);
            MethodInfo method = type.GetMethod("Update", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            Check(method != null && method.GetParameters().Length == 0, typeName + " input hook");
        }
        Type pointer = game.GetType("ThunderRoad.Pointer", true);
        Check(pointer.GetField("isPointingUI")?.FieldType == typeof(bool), "UI pointer state");
        foreach (string name in new[] { "uiClickDown", "uiClickUp" })
            Check(control.GetField(name)?.FieldType == typeof(bool), name);
        Type module = game.GetType("ThunderRoad.PointerInputModule", true);
        Check(module.GetMethod("Process")?.ReturnType == typeof(void), "UI process hook");
        Check(module.GetMethod("ClearSelection") != null, "UI cleanup");
        Type hand = game.GetType("ThunderRoad.PlayerControl+Hand", true);
        foreach (string name in new[] { "thumbCurl", "indexCurl", "middleCurl", "ringCurl", "littleCurl" })
            Check(hand.GetField(name)?.FieldType == typeof(float), "Finger input " + name);
        Type ragdollHand = game.GetType("ThunderRoad.RagdollHand", true);
        Type finger = ragdollHand.GetField("fingerIndex")?.FieldType;
        Check(finger?.GetField("tip")?.FieldType.FullName == "UnityEngine.Transform", "Index fingertip for swipe feedback");
        Type trail = plugin.GetType("ImmersiveGestures.SwipeTrail", true);
        Type renderer = trail.GetField("renderer", BindingFlags.NonPublic | BindingFlags.Instance)?.FieldType;
        Check(renderer?.FullName == "UnityEngine.TrailRenderer", "Swipe trail renderer");
        foreach (string property in new[] { "emitting", "time", "minVertexDistance" })
            Check(renderer?.GetProperty(property)?.CanWrite == true, "Trail feedback " + property);
        Check(renderer?.GetMethod("Clear", Type.EmptyTypes) != null, "Trail cleanup");
        Type script = plugin.GetType("ImmersiveGestures.GestureScript", true);
        Check(script.BaseType.FullName == "ThunderRoad.ThunderScript", "Mod entry point");
        var fields = script.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.GetCustomAttributesData().Any(a => a.AttributeType.Name == "ModOption")).ToArray();
        Check(fields.Length == 10, "Expected 10 ModOptions");
        foreach (FieldInfo field in fields)
        {
            var attributes = field.GetCustomAttributesData();
            Check(attributes.Any(a => a.AttributeType.Name == "ModOptionCategory"), field.Name + " category");
            Check(attributes.Any(a => a.AttributeType.Name == "ModOptionTooltip" && a.ConstructorArguments.Count == 2), field.Name + " localized tooltip");
            var option = attributes.Single(a => a.AttributeType.Name == "ModOption");
            Check(option.NamedArguments.Any(a => a.MemberName == "nameLocalizationId"), field.Name + " localized name");
            var sources = option.NamedArguments.Where(a => a.MemberName == "valueSourceName").ToArray();
            if (sources.Length > 0)
            {
                Array values = (Array)script.GetMethod((string)sources[0].TypedValue.Value).Invoke(null, null);
                int index = (int)option.NamedArguments.Single(a => a.MemberName == "defaultValueIndex").TypedValue.Value;
                Check(index >= 0 && index < values.Length, field.Name + " default index");
                foreach (object value in values)
                    Check(value.GetType().BaseType.GetField("titleLocalizationId")?.GetValue(value) is string,
                        field.Name + " localized choice");
            }
        }
        Console.WriteLine("PASS " + passed + " game API and ModOption contract checks.");
    }
}
