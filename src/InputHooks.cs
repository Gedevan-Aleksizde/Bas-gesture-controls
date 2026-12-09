using System;
using System.Reflection;
using HarmonyLib;
using ThunderRoad;
using UnityEngine;

namespace ImmersiveGestures
{
    // Harmony is confined to distinguishing hardware input and intercepting the UI click edges.
    // Gestures invoke existing game APIs; physical grip and locomotion are unchanged.
    internal static class InputHooks
    {
        private const string Id = "S-Katagiri.ImmersiveGestures";
        private static Harmony harmony;
        private static int inputDepth;
        private static int castDepth;
        private static readonly SpellCastInput[] castInputs = { new SpellCastInput(), new SpellCastInput() };
        private static readonly PlayerControl.Hand[] castHands = new PlayerControl.Hand[2];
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
                harmony.Patch(AccessTools.Method(typeof(PlayerControl), nameof(PlayerControl.Cast)), prefix: Hook(nameof(CastPrefix)));
                harmony.Patch(AccessTools.Method(typeof(SpellCaster), "OnControllerButtonPress"), prefix: Hook(nameof(CastingGripPrefix)));
                harmony.Patch(AccessTools.Method(typeof(PlayerControl), nameof(PlayerControl.ToggleMenu)), prefix: Hook(nameof(MenuPrefix)));
                harmony.Patch(AccessTools.Method(typeof(PlayerControl), nameof(PlayerControl.ScrollUI)), prefix: Hook(nameof(ScrollPrefix)));
                foreach (string name in new[] { "TelekinesisGrab", "TelekinesisRelease", "TelekinesisToogleSpin", "TelekinesisPull", "TelekinesisRepel", "TelekinesisAxis" })
                    harmony.Patch(AccessTools.Method(typeof(PlayerControl), name), prefix: Hook(nameof(TelekinesisPrefix)));
                harmony.Patch(AccessTools.Method(typeof(PointerInputModule), nameof(PointerInputModule.Process)),
                    prefix: Hook(nameof(UIPrefix)), finalizer: Hook(nameof(UIFinally)));
                foreach (Type patch in new[] { typeof(ModifyMenubook), typeof(MenubookAnchorOffset), typeof(TrackedHandPanelConstraint),
                    typeof(TouchCanvasRegistration), typeof(MenubookTouchInput), typeof(MenubookTouchPointer) })
                    harmony.CreateClassProcessor(patch).Patch();
            }
            catch { Uninstall(); throw; }
        }
        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(InputHooks), name);
        internal static void Uninstall()
        {
            harmony?.UnpatchAll(Id); harmony = null; inputDepth = castDepth = 0;
            for (int i = 0; i < 2; i++) { castHands[i] = null; castInputs[i].Observe(0); }
        }
        private static SpellCastInput CastInput(Side side)
        {
            int index = side == Side.Left ? 0 : 1;
            var hand = PlayerControl.GetHand(side);
            if (!ReferenceEquals(castHands[index], hand))
            {
                castHands[index] = hand;
                castInputs[index].Observe(hand != null && hand.castPressed ? 1f : 0f);
            }
            return castInputs[index];
        }
        private static void CastPrefix(Side side, ref float axis)
        {
            if (castDepth != 0) return;
            var input = CastInput(side);
            bool running = GestureRuntime.CanRun;
            bool context = running && GestureScript.Runtime.SpellSignContext(side);
            bool held = running && GestureScript.Runtime.OwnsSpellCharge(side);
            axis = input.RouteNative(axis, context, held, running && GestureScript.Runtime.SpellSelectionBlocked(side));
            PrepareSpellSignTrigger(side, context);
        }
        internal static float NativeCastAxis(Side side) => CastInput(side).Axis(false);
        internal static bool NativeCastHeld(Side side) => CastInput(side).NativePressActive;
        private static bool CastingGripPrefix(SpellCaster __instance, PlayerControl.Hand.Button button, bool pressed)
        {
            // Tracked finger changes can also press grip. Do not run the native
            // empty-grip cancellation for a charge explicitly owned by a sign.
            return !pressed || button != PlayerControl.Hand.Button.Grip || !GestureRuntime.CanRun
                || !(__instance.spellInstance is SpellCastCharge charge) || !charge.endOnGrip
                || !GestureScript.Runtime.ProtectSignChargeFromGrip(__instance);
        }
        internal static bool ReservesSpellTrigger(Side side) => CastInput(side).Reserved;
        internal static void PrepareSpellSignTrigger(Side side, bool context)
        {
            if (!context || GestureScript.Runtime.SpellSelectionBlocked(side)) return;
            CastInput(side).Reserve();
        }
        internal static void CastGesture(Side side, bool held, bool starting = false)
        {
            float axis = CastInput(side).Axis(held);
            castDepth++;
            try
            {
                var hand = Player.local ? Player.local.GetHand(side)?.ragdollHand : null;
                var control = PlayerControl.GetHand(side);
                bool emptyHand = held && hand && !hand.grabbedHandle && !hand.climb.isGripping
                    && !(hand.caster?.telekinesis?.catchedHandle);
                if (held && control != null)
                {
                    bool rearm = hand && hand.caster && !hand.caster.isFiring && (starting || hand.caster.allowCasting);
                    using (var scope = new GestureCastScope(control, emptyHand, rearm))
                    {
                        PlayerControl.local.Cast(side, axis);
                        scope.Complete();
                    }
                }
                else PlayerControl.local.Cast(side, axis);
            }
            finally { castDepth--; }
        }
        private static void InputEnter() { inputDepth++; }
        private static void InputExit() { inputDepth = Math.Max(0, inputDepth - 1); }
        private static bool SpellPrefix(Side side, bool active, ref bool __result)
        {
            if (inputDepth == 0 || !GestureRuntime.CanRun) return true;
            int mode = side == Side.Left ? GestureScript.LeftWheel : GestureScript.RightWheel;
            bool block = side == Side.Left ? GestureScript.BlockLeftWheel : GestureScript.BlockRightWheel;
            bool owns = GestureScript.Runtime && GestureScript.Runtime.OwnsWheel(side);
            if (GestureScript.WheelInputBlocked(mode, block) || (!active && owns)) { __result = false; return false; }
            return true;
        }
        private static bool MenuPrefix(Transform parentObject)
            => inputDepth == 0 || !GestureRuntime.CanRun || GestureScript.Book == 0 || !GestureScript.BlockBook || parentObject;
        private static bool TelekinesisPrefix(Side side, MethodBase __originalMethod, object[] __args, ref bool __result)
        {
            if (inputDepth == 0 || !GestureRuntime.CanRun) return true;
            bool block = false;
            bool driven = GestureScript.Runtime.DrivesTelekinesis(side);
            switch (__originalMethod.Name)
            {
                case "TelekinesisGrab": block = GestureScript.TKGrab >= 0 && GestureScript.BlockTKGrab; break;
                case "TelekinesisRelease": block = GestureScript.Runtime.OwnsTelekinesis(side); break;
                case "TelekinesisToogleSpin": block = GestureScript.Runtime.DrivesTelekinesis(side, true) || (GestureScript.TKSpin >= 0 && GestureScript.BlockTKSpin); break;
                case "TelekinesisPull": block = driven || (GestureScript.TKPull >= 0 && GestureScript.BlockTKPull); break;
                case "TelekinesisRepel": block = driven || (GestureScript.TKRepel >= 0 && GestureScript.BlockTKRepel); break;
                // Axis input can drive both directions, so do not suppress the
                // permitted direction when only the other operation is blocked.
                case "TelekinesisAxis":
                    if (driven) { __result = false; return false; }
                    Vector2 axis = (Vector2)__args[1];
                    block = axis.y < 0 ? GestureScript.TKPull >= 0 && GestureScript.BlockTKPull
                        : axis.y > 0 && GestureScript.TKRepel >= 0 && GestureScript.BlockTKRepel;
                    if (block) { axis.y = 0; __args[1] = axis; }
                    return true;
            }
            if (!block) return true;
            __result = false; return false;
        }
        private static bool ScrollPrefix(ref bool __result)
        {
            if (inputDepth > 0 && GestureRuntime.CanUseUI && GestureScript.Scroll == 1 && GestureScript.BlockScroll)
            {
                __result = false; return false;
            }
            return true;
        }
        private static void UIPrefix(out bool[] __state)
        {
            __state = null;
            if (MenubookTouch.Active) return;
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
