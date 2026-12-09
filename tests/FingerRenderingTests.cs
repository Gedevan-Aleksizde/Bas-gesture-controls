using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

internal static partial class ApiContractTests
{
    private static void FingerRenderingTests(Assembly game, Assembly plugin)
    {
        Type poserType = game.GetType("ThunderRoad.RagdollHandPoser", true);
        Type handType = game.GetType("ThunderRoad.RagdollHand", true);
        Type fingersType = game.GetType("ThunderRoad.HandPoseData+Pose+Fingers", true);
        Type renderer = plugin.GetType("ImmersiveGestures.TrackedTelekinesisFingers", true);
        MethodInfo nativeRender = poserType.GetMethods().Single(m => m.Name == "UpdateFinger" && m.GetParameters().Length == 4);
        Check(nativeRender.IsVirtual && nativeRender.GetParameters()[3].ParameterType == typeof(float), "Native per-finger pose blend API");

        // Run the production renderer against the actual game's class layout.
        // Only the final Unity transform write is replaced with a recording
        // override, so the test needs neither a scene nor native Unity calls.
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("TrackedFingerPoseSpy"), AssemblyBuilderAccess.Run);
        TypeBuilder builder = assembly.DefineDynamicModule("Spy").DefineType("RecordingHandPoser", TypeAttributes.Public, poserType);
        FieldBuilder callsField = builder.DefineField("Calls", typeof(List<object[]>), FieldAttributes.Public);
        MethodBuilder method = builder.DefineMethod(nativeRender.Name, MethodAttributes.Public | MethodAttributes.Virtual,
            typeof(void), nativeRender.GetParameters().Select(p => p.ParameterType).ToArray());
        ILGenerator il = method.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, callsField);
        il.Emit(OpCodes.Ldc_I4_4); il.Emit(OpCodes.Newarr, typeof(object));
        for (int i = 0; i < 4; i++)
        {
            il.Emit(OpCodes.Dup); il.Emit(OpCodes.Ldc_I4, i); il.Emit(OpCodes.Ldarg, i + 1);
            if (i == 3) il.Emit(OpCodes.Box, typeof(float));
            il.Emit(OpCodes.Stelem_Ref);
        }
        il.Emit(OpCodes.Callvirt, typeof(List<object[]>).GetMethod("Add")); il.Emit(OpCodes.Ret);
        builder.DefineMethodOverride(method, nativeRender);
        Type spyType = builder.CreateType();
        object poser = RuntimeHelpers.GetUninitializedObject(spyType);
        var calls = new List<object[]>(); spyType.GetField("Calls").SetValue(poser, calls);
        object hand = RuntimeHelpers.GetUninitializedObject(handType);
        object open = RuntimeHelpers.GetUninitializedObject(fingersType);
        object closed = RuntimeHelpers.GetUninitializedObject(fingersType);
        string[] fingers = { "thumb", "index", "middle", "ring", "little" };
        object[] liveFingers = new object[5], openFingers = new object[5], closedFingers = new object[5];
        for (int i = 0; i < 5; i++)
        {
            FieldInfo live = handType.GetField("finger" + char.ToUpperInvariant(fingers[i][0]) + fingers[i].Substring(1));
            liveFingers[i] = RuntimeHelpers.GetUninitializedObject(live.FieldType); live.SetValue(hand, liveFingers[i]);
            FieldInfo pose = fingersType.GetField(fingers[i]);
            openFingers[i] = RuntimeHelpers.GetUninitializedObject(pose.FieldType); pose.SetValue(open, openFingers[i]);
            closedFingers[i] = RuntimeHelpers.GetUninitializedObject(pose.FieldType); pose.SetValue(closed, closedFingers[i]);
        }
        Type sampleType = plugin.GetType("ImmersiveGestures.HandSample", true);
        MethodInfo render = renderer.GetMethod("Render", BindingFlags.NonPublic | BindingFlags.Static);
        void Apply(float[] curls)
        {
            calls.Clear(); object sample = Activator.CreateInstance(sampleType);
            for (int i = 0; i < 5; i++) sampleType.GetField(char.ToUpperInvariant(fingers[i][0]) + fingers[i].Substring(1)).SetValue(sample, curls[i]);
            render.Invoke(null, new[] { hand, poser, open, closed, sample });
        }
        void Verify(float[] curls)
        {
            Apply(curls);
            Check(calls.Count == 5, "Each finger receives its own pose update, including resting fingers");
            Check(Enumerable.Range(0, 5).All(i => ReferenceEquals(calls[i][0], liveFingers[i])
                && ReferenceEquals(calls[i][1], openFingers[i]) && ReferenceEquals(calls[i][2], closedFingers[i])
                && (float)calls[i][3] == curls[i]), "Live finger, open/closed poses and input curl stay mapped correctly");
        }
        for (int mask = 0; mask < 32; mask++)
            Verify(Enumerable.Range(0, 5).Select(i => (mask & (1 << (4 - i))) != 0 ? 1f : 0f).ToArray());
        Verify(new[] { .13f, .72f, .41f, .96f, .27f });
        // Repeated stationary inputs must still redraw: the native TK update
        // overwrites them each frame even when input has not changed.
        Verify(new[] { .13f, .72f, .41f, .96f, .27f });
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, -.1f, 1.1f })
        {
            Apply(new[] { 0f, bad, .5f, 1f, .25f });
            Check(calls.Count == 4 && calls.All(c => !ReferenceEquals(c[0], liveFingers[1])), "Invalid curl never reaches a Unity transform");
        }
        foreach (string flag in new[] { "allowThumbTracking", "allowIndexTracking", "allowMiddleTracking", "allowRingTracking", "allowLittleTracking" })
            Check(!(bool)poserType.GetField(flag).GetValue(poser), "Rendering preserves native pose ownership " + flag);
        var fingerReferences = References(renderer.GetMethod("RenderFinger", BindingFlags.NonPublic | BindingFlags.Static)).ToArray();
        Check(fingerReferences.Any(m => m == nativeRender), "Rendering invokes native bone blending rather than only storing curl weights");
        Type runtime = plugin.GetType("ImmersiveGestures.GestureRuntime", true);
        var update = References(runtime.GetMethod("UpdateTelekinesisFingers", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        foreach (string gate in new[] { "catchedHandle", "grabbedHandle", "isGripping", "SupportsFingerTracking", "DisableFingerTracking" })
            Check(update.Any(m => m.Name == gate), "Finger rendering gate " + gate);
        var tick = References(runtime.GetMethod("Tick", BindingFlags.NonPublic | BindingFlags.Instance)).ToList();
        Check(tick.FindIndex(m => m.Name == "UpdateTelekinesisFingers") > tick.FindLastIndex(m => m.Name == "UpdateTelekinesis"),
            "Rendering runs after grab, release and motion updates");
        var reset = References(runtime.GetMethod("ResetState", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(reset.Any(m => m.DeclaringType == renderer && m.Name == "Reset"), "Player and scene reset discards cached avatar finger poses");
        var applyReferences = References(renderer.GetMethod("Apply", BindingFlags.NonPublic | BindingFlags.Instance)).ToArray();
        Check(applyReferences.Any(m => m.Name == "defaultHandPoseId") && applyReferences.Any(m => m.Name == "targetHandPoseId")
            && applyReferences.Any(m => m.Name == "GetCreaturePose") && applyReferences.Any(m => m.Name == "GetFingers"),
            "Finger shapes use the avatar's ordinary open/closed poses and the correct hand side");
    }
}
