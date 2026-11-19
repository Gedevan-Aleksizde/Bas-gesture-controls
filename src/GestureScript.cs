using System;
using ThunderRoad;
using UnityEngine;

namespace ImmersiveGestures
{
    public partial class GestureScript : ThunderScript
    {
        private GameObject driver;
        internal static GestureRuntime Runtime;
        internal static bool Running;

        public override void ScriptEnable()
        {
            if (Running) return;
            try
            {
                InputHooks.Install();
                driver = new GameObject("Immersive Gestures");
                UnityEngine.Object.DontDestroyOnLoad(driver);
                Runtime = driver.AddComponent<GestureRuntime>();
                Running = true;
            }
            catch (Exception exception)
            {
                ScriptDisable();
                Debug.LogError("[ImmersiveGestures] Could not enable: " + exception);
            }
        }

        public override void ScriptDisable()
        {
            Running = false;
            try
            {
                if (Runtime)
                {
                    Runtime.ReleaseUI();
                    Runtime.ResetState();
                }
            }
            finally
            {
                if (driver)
                {
                    driver.SetActive(false);
                    UnityEngine.Object.Destroy(driver);
                }
                driver = null;
                Runtime = null;
                InputHooks.Uninstall();
            }
        }

        public override void ScriptUnload() => ScriptDisable();
    }

    public sealed class GestureRuntime : MonoBehaviour
    {
        private readonly HoldGesture[] wheels = { new HoldGesture(), new HoldGesture() };
        private readonly bool[] ownedWheel = new bool[2];
        private readonly int[] previousMode = { -1, -1 };
        private readonly BookGesture book = new BookGesture();
        private readonly SwipeGesture swipe = new SwipeGesture();
        private readonly ThumbClick thumb = new ThumbClick();
        private readonly ThumbScroll scroll = new ThumbScroll();
        private readonly CombinedClick combined = new CombinedClick();
        private Player previousPlayer;
        private int bookMode = -1;
        private BookPreview preview;
        private SwipeTrail swipeTrail;
        private bool failed;
        private int uiFrame = -1;
        private bool uiDown, uiUp;
        private bool pendingRelease;

        internal static bool CanRun => GestureScript.Running && GestureScript.Runtime && !GestureScript.Runtime.failed
            && Player.local && Player.local.creature
            && Player.local.head && PlayerControl.local && !PlayerControl.systemMenuActive && PlayerControl.userPresence
            && !Player.local.creature.isKilled;

        private void LateUpdate()
        {
            if (failed) return;
            try { Tick(); }
            catch (Exception exception)
            {
                failed = true;
                ResetState();
                Debug.LogError("[ImmersiveGestures] Gestures disabled after runtime error: " + exception);
            }
        }

        private void Tick()
        {
            if (previousPlayer != Player.local)
            {
                ResetState();
                previousPlayer = Player.local;
            }
            if (!CanRun) { ResetState(); return; }
            // Never count a long stall or a loading frame as a held gesture.
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0 || dt > .20f) { ResetState(); return; }
            HandSample left = Sample(Side.Left), right = Sample(Side.Right);
            bool menuShown = UIPlayerMenu.instance && UIPlayerMenu.instance.IsShownToPlayer;
            if (bookMode != GestureScript.Book)
            {
                book.Reset(); swipe.Reset(); SetPreview(false); SetSwipeTrail(false);
                bookMode = GestureScript.Book;
            }
            BookAction action = BookAction.None;
            if (UIPlayerMenu.instance && !UIPlayerMenu.instance.IsPinned)
            {
                if (bookMode == 1) action = book.Step(left, right, menuShown, dt);
                if (bookMode == 2) action = swipe.Step(left, menuShown, dt);
            }
            else { book.Reset(); swipe.Reset(); }
            SetSwipeTrail(bookMode == 2 && swipe.PoseActive);
            SetPreview(bookMode == 1 && book.Preview && !menuShown);
            if (action != BookAction.None)
            {
                PlayerControl.local.ToggleMenu(action == BookAction.Open, false);
                SetPreview(false);
                menuShown = UIPlayerMenu.instance.IsShownToPlayer;
            }
            UpdateWheel(Side.Left, left, GestureScript.LeftWheel, menuShown || book.Preview, dt);
            UpdateWheel(Side.Right, right, GestureScript.RightWheel, menuShown || book.Preview, dt);
        }

        private void UpdateWheel(Side side, HandSample sample, int mode, bool blocked, float dt)
        {
            int index = side == Side.Left ? 0 : 1;
            if (mode != previousMode[index])
            {
                ReleaseWheel(side, index);
                wheels[index].Reset();
                previousMode[index] = mode;
            }
            Pointer pointer = Pointer.GetPointer(side);
            bool valid = mode > 0 && sample.Available && !blocked && !(pointer && pointer.isPointingUI);
            if (!valid)
            {
                wheels[index].Reset(); ReleaseWheel(side, index); return;
            }
            bool active = wheels[index].Step(Poses.Wheel(sample, mode, wheels[index].Active), dt);
            if (active)
            {
                WheelMenuSpell wheel = WheelMenuSpell.GetSide(side);
                if (wheel && !wheel.selectorActive)
                    ownedWheel[index] = PlayerControl.local.SpellSelection(side, true);
            }
            else ReleaseWheel(side, index);
        }

        private void ReleaseWheel(Side side, int index)
        {
            if (!ownedWheel[index]) return;
            // Only close the exact feature this mod opened. Hide bypasses input suppression.
            WheelMenuSpell wheel = WheelMenuSpell.GetSide(side);
            if (wheel && wheel.selectorActive) wheel.Hide();
            ownedWheel[index] = false;
        }

        internal bool OwnsWheel(Side side) => ownedWheel[side == Side.Left ? 0 : 1];

        private static HandSample Sample(Side side)
        {
            PlayerHand hand = Player.local.GetHand(side);
            PlayerControl.Hand control = PlayerControl.GetHand(side);
            if (!hand || !hand.ragdollHand || control == null) return default;
            RagdollHand ragdoll = hand.ragdollHand;
            Transform head = Player.local.head.transform;
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(Player.local.transform.forward, Vector3.up);
            Quaternion inverse = Quaternion.Inverse(Quaternion.LookRotation(forward.normalized, Vector3.up));
            float scale = Mathf.Max(.1f, Player.local.transform.lossyScale.x);
            Vector3 indexDirection = ragdoll.fingerIndex.tip && ragdoll.fingerIndex.proximal.mesh
                ? (ragdoll.fingerIndex.tip.position - ragdoll.fingerIndex.proximal.mesh.position).normalized
                : ragdoll.transform.forward;
            return new HandSample
            {
                Position = Convert(inverse * (ragdoll.transform.position - head.position) / scale),
                Palm = Convert(inverse * ragdoll.transform.TransformDirection(ragdoll.axisPalm).normalized),
                IndexDirection = Convert(inverse * indexDirection),
                Thumb = control.thumbCurl, Index = control.indexCurl,
                Middle = control.middleCurl, Ring = control.ringCurl, Little = control.littleCurl,
                Available = !ragdoll.grabbedHandle && !(ragdoll.caster?.telekinesis?.catchedHandle)
                    && !ragdoll.climb.isGripping
            };
        }

        private static V3 Convert(Vector3 v) => new V3(v.x, v.y, v.z);

        // Called immediately before the game's UI module consumes click edges, after input polling.
        internal void PrepareUI(out bool down, out bool up)
        {
            if (uiFrame != Time.frameCount)
            {
                uiFrame = Time.frameCount;
                Pointer pointer = Pointer.GetActive();
                bool pointing = CanRun && !failed && pointer && pointer.isPointingUI;
                bool enabled = GestureScript.Confirm == 1 && pointing;
                thumb.Step(PlayerControl.handRight.thumbCurl, enabled, out _, out _);
                if (pointing && GestureScript.Confirm == 1)
                {
                    bool nativeAllowed = !(GestureScript.Confirm == 1 && GestureScript.BlockConfirm);
                    combined.Step(PlayerControl.uiClickDown, PlayerControl.uiClickUp, nativeAllowed,
                        thumb.Pressed, out uiDown, out uiUp);
                }
                else
                {
                    bool released = combined.Reset();
                    uiDown = PlayerControl.uiClickDown;
                    uiUp = PlayerControl.uiClickUp || released;
                }
                uiUp |= pendingRelease;
                pendingRelease = false;
                float amount = scroll.Step(PlayerControl.handLeft.thumbCurl,
                    pointing && GestureScript.Scroll == 1, Time.unscaledDeltaTime);
                // Scroll the hovered control regardless of which hand owns the pointer.
                if (Math.Abs(amount) > 0)
                    PlayerControl.local.ScrollUI(Pointer.activeSide, new Vector2(0, amount));
            }
            down = uiDown; up = uiUp;
        }

        private void SetPreview(bool show)
        {
            if (show)
            {
                if (preview == null) preview = new BookPreview(transform);
                Player player = Player.local;
                Vector3 center = (player.handLeft.ragdollHand.transform.position + player.handRight.ragdollHand.transform.position) * .5f;
                preview.Show(center, player.head.transform.forward, player.transform.lossyScale.x);
            }
            else if (preview != null) preview.Hide();
        }

        private void SetSwipeTrail(bool show)
        {
            Transform tip = show && Player.local && Player.local.handLeft && Player.local.handLeft.ragdollHand
                ? Player.local.handLeft.ragdollHand.fingerIndex.tip : null;
            if (show && tip)
            {
                if (swipeTrail == null) swipeTrail = new SwipeTrail(transform);
                swipeTrail.Show(tip.position, Player.local.transform.lossyScale.x);
            }
            else swipeTrail?.Hide();
        }

        internal void ResetState()
        {
            for (int i = 0; i < 2; i++)
            {
                ReleaseWheel(i == 0 ? Side.Left : Side.Right, i);
                wheels[i].Reset(); previousMode[i] = -1;
            }
            book.Reset(); swipe.Reset(); thumb.Reset();
            // Keep a pending up edge for the UI module if focus was lost while clicking.
            pendingRelease |= combined.Reset();
            scroll.Reset(); uiDown = false;
            uiFrame = -1;
            SetPreview(false);
            SetSwipeTrail(false);
        }

        internal void ReleaseUI()
        {
            if (!thumb.Pressed) return;
            PointerInputModule module = PointerInputModule.local;
            if (!module) return;
            bool savedDown = PlayerControl.uiClickDown, savedUp = PlayerControl.uiClickUp;
            try
            {
                // ScriptDisable has stopped interception, so the game receives the final up edge.
                PlayerControl.uiClickDown = false;
                PlayerControl.uiClickUp = true;
                if (module.Active && module.Pointer) module.Process();
                else module.ClearSelection();
            }
            finally
            {
                PlayerControl.uiClickDown = savedDown;
                PlayerControl.uiClickUp = savedUp;
            }
        }

        private void OnDestroy()
        {
            ResetState();
            preview?.Dispose();
            swipeTrail?.Dispose();
        }
    }
}
