using System;
using System.Reflection;
using HarmonyLib;
using ThunderRoad;
using UnityEngine;

namespace ImmersiveGestures
{
    // Harmony is confined to distinguishing hardware input and intercepting the UI click edges.
    // Gestures invoke the existing game APIs; no telekinesis, grip or locomotion code is patched.
    internal static class InputHooks
    {
        private const string Id = "S-Katagiri.ImmersiveGestures";
        private static Harmony harmony;
        private static int inputDepth;
        internal static void Install()
        {
            if (harmony != null) return;
            harmony = new Harmony(Id);
            try
            {
                foreach (string typeName in new[] { "ThunderRoad.InputSteamVR", "ThunderRoad.InputXR" })
                {
                    Type type = AccessTools.TypeByName(typeName);
                    if (type == null) throw new NotSupportedException(typeName);
                    foreach (string name in new[] { "Update", "FixedUpdate", "LateUpdate" })
                    {
                        MethodInfo method = AccessTools.DeclaredMethod(type, name);
                        if (method != null)
                            harmony.Patch(method, prefix: Hook(nameof(InputEnter)), finalizer: Hook(nameof(InputExit)));
                    }
                }
                harmony.Patch(AccessTools.Method(typeof(PlayerControl), nameof(PlayerControl.SpellSelection)), prefix: Hook(nameof(SpellPrefix)));
                harmony.Patch(AccessTools.Method(typeof(PlayerControl), nameof(PlayerControl.ToggleMenu)), prefix: Hook(nameof(MenuPrefix)));
                harmony.Patch(AccessTools.Method(typeof(PlayerControl), nameof(PlayerControl.ScrollUI)), prefix: Hook(nameof(ScrollPrefix)));
                harmony.Patch(AccessTools.Method(typeof(PointerInputModule), nameof(PointerInputModule.Process)),
                    prefix: Hook(nameof(UIPrefix)), finalizer: Hook(nameof(UIFinally)));
            }
            catch { Uninstall(); throw; }
        }
        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(InputHooks), name);
        internal static void Uninstall()
        {
            harmony?.UnpatchAll(Id); harmony = null; inputDepth = 0;
        }
        private static void InputEnter() { inputDepth++; }
        private static void InputExit() { inputDepth = Math.Max(0, inputDepth - 1); }
        private static bool SpellPrefix(Side side, bool active, ref bool __result)
        {
            if (inputDepth == 0 || !GestureRuntime.CanRun) return true;
            bool enabled = (side == Side.Left ? GestureScript.LeftWheel : GestureScript.RightWheel) > 0;
            bool block = side == Side.Left ? GestureScript.BlockLeftWheel : GestureScript.BlockRightWheel;
            bool owns = GestureScript.Runtime && GestureScript.Runtime.OwnsWheel(side);
            if ((enabled && block) || (!active && owns)) { __result = false; return false; }
            return true;
        }
        private static bool MenuPrefix(Transform parentObject)
            => inputDepth == 0 || !GestureRuntime.CanRun || GestureScript.Book == 0 || !GestureScript.BlockBook || parentObject;
        private static bool ScrollPrefix(ref bool __result)
        {
            if (inputDepth > 0 && GestureRuntime.CanRun && GestureScript.Scroll == 1 && GestureScript.BlockScroll)
            {
                __result = false; return false;
            }
            return true;
        }
        private static void UIPrefix(out bool[] __state)
        {
            __state = null;
            if (!GestureScript.Running || !GestureScript.Runtime) return;
            __state = new[] { PlayerControl.uiClickDown, PlayerControl.uiClickUp };
            bool down, up;
            try { GestureScript.Runtime.PrepareUI(out down, out up); }
            catch (Exception error)
            {
                // Leave native UI input intact if a scene transition invalidated a reference.
                Debug.LogError("[ImmersiveGestures] UI gesture failed: " + error);
                return;
            }
            PlayerControl.uiClickDown = down;
            PlayerControl.uiClickUp = up;
        }
        private static void UIFinally(bool[] __state)
        {
            if (__state == null) return;
            PlayerControl.uiClickDown = __state[0]; PlayerControl.uiClickUp = __state[1];
        }
    }
}
