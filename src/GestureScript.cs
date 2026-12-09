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
                MigrateLegacyOptions();
                InputHooks.Install();
                driver = new GameObject("Immersive Gestures");
                UnityEngine.Object.DontDestroyOnLoad(driver);
                Runtime = driver.AddComponent<GestureRuntime>();
                Runtime.InitializeTelekinesisBindings();
                Running = true;
                MenuTouchContext.Enable();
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
                MenuTouchContext.Disable();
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

    public sealed partial class GestureRuntime : MonoBehaviour
    {
        private readonly WheelGesture[] wheels = { new WheelGesture(), new WheelGesture() };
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
        private BookGuide bookGuide;
        private SwipeTrail swipeTrail;
        private Side swipeSide = Side.Left;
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
            MenuPortCompatibility.Sync();
            spellPanel?.Tick();
            if (previousPlayer != Player.local)
            {
                ResetState();
                previousPlayer = Player.local;
            }
            if (!CanRun) { TraceStatus(default, default, false); ResetState(!CanUseUI); return; }
            // Never count a long stall or a loading frame as a held gesture.
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0 || dt > .20f) { ResetState(); return; }
            HandSample left = Sample(Side.Left), right = Sample(Side.Right);
            TraceStatus(left, right, true);
            bool menuShown = UIPlayerMenu.instance && UIPlayerMenu.instance.IsShownToPlayer;
            if (bookMode != GestureScript.Book)
            {
                book.Reset(); swipe.Reset(); spellBookArbitration.Reset(); SetPreview(false); SetSwipeTrail(false);
                bookMode = GestureScript.Book;
            }
            BookAction action = BookAction.None;
            if (UIPlayerMenu.instance && !UIPlayerMenu.instance.IsPinned && !SpellPanelOpen)
            {
                if (bookMode == 1) action = book.Step(left, right, menuShown, dt);
                if (bookMode == 2)
                {
                    Side side = UIPlayerMenu.instance.handSide;
                    if (swipeSide != side)
                    {
                        swipe.Reset(); spellBookArbitration.Reset(); SetSwipeTrail(false); swipeSide = side;
                    }
                    action = swipe.Step(Sample(side, true), menuShown, dt, side == Side.Right);
                    action = spellBookArbitration.Filter(action, SpellPatternContext(side), side == Side.Right);
                }
            }
            else { book.Reset(); swipe.Reset(); }
            SetSwipeTrail(bookMode == 2 && swipe.TrailReady && !SpellPatternContext(swipeSide)
                && !spellTraces[swipeSide == Side.Left ? 0 : 1].Active);
            SetPreview(bookMode == 1 && book.Preview && !menuShown);
            SetBookGuide(bookMode == 1 && !SpellPanelOpen, left, right);
            if (action != BookAction.None)
            {
                PlayerControl.local.ToggleMenu(action == BookAction.Open, false);
                SetPreview(false);
                menuShown = UIPlayerMenu.instance.IsShownToPlayer;
            }
            bool blocked = menuShown || book.Preview || SpellPanelOpen || MenubookTouch.Active;
            UpdateTelekinesis(Side.Left, blocked, dt);
            UpdateTelekinesis(Side.Right, blocked, dt);
            // TK acquisition takes priority over an identical spell sign.
            left = Sample(Side.Left); right = Sample(Side.Right);
            UpdateWheel(Side.Left, left, GestureScript.LeftWheel, blocked || TelekinesisClaims(Side.Left), dt);
            UpdateWheel(Side.Right, right, GestureScript.RightWheel, blocked || TelekinesisClaims(Side.Right), dt);
            UpdateDirectSpells(Side.Left, left, GestureScript.LeftWheel, blocked || TelekinesisClaims(Side.Left), dt);
            blocked |= UIPlayerMenu.instance && UIPlayerMenu.instance.IsShownToPlayer;
            UpdateDirectSpells(Side.Right, right, GestureScript.RightWheel, blocked || TelekinesisClaims(Side.Right), dt);
            UpdateTelekinesisFingers(Side.Left, blocked);
            UpdateTelekinesisFingers(Side.Right, blocked);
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
            bool valid = (mode == 1 || mode == 2) && sample.Available && !blocked && !SpellSelectionBlocked(side) && !(pointer && pointer.isPointingUI);
            if (!valid)
            {
                wheels[index].Reset(); ReleaseWheel(side, index); return;
            }
            bool active = wheels[index].Step(sample, mode, dt);
            if (active)
            {
                WheelMenuSpell wheel = WheelMenuSpell.GetSide(side);
                if (wheel && !wheel.selectorActive)
                    ownedWheel[index] = PlayerControl.local.SpellSelection(side, true) && wheel.selectorActive;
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

        internal static HandSample Sample(Side side, bool fingertip = false)
        {
            PlayerHand hand = Player.local.GetHand(side);
            PlayerControl.Hand control = PlayerControl.GetHand(side);
            if (!hand || !hand.ragdollHand || control == null) return default;
            RagdollHand ragdoll = hand.ragdollHand;
            if (fingertip && !ragdoll.fingerIndex.tip) return default;
            Transform head = Player.local.head.transform;
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(Player.local.transform.forward, Vector3.up);
            Quaternion inverse = Quaternion.Inverse(Quaternion.LookRotation(forward.normalized, Vector3.up));
            float scale = Mathf.Max(.1f, Player.local.transform.lossyScale.x);
            Transform shoulder = ragdoll.upperArmPart?.bone?.animation;
            Vector3 shoulderPosition = shoulder ? shoulder.position : Player.local.GetShoulderCenter();
            return new HandSample
            {
                Position = Convert(inverse * ((fingertip ? ragdoll.fingerIndex.tip.position : ragdoll.transform.position) - head.position) / scale),
                // Direction alone avoids requiring a fixed reach or assuming
                // that avatar arm lengths measure the user's physical reach.
                ArmDirection = Convert(inverse * (ragdoll.transform.position - shoulderPosition).normalized),
                // axisPalm is a legacy local axis (default -X). The live hand's
                // palm normal is -Z, exposed by ThunderRoad as PalmDir.
                Palm = Convert(inverse * ragdoll.PalmDir.normalized),
                // The wheel overrides animated finger poses. Its own pose must
                // not feed back into the gesture that keeps the wheel open.
                IndexDirection = Convert(inverse * ragdoll.PointDir.normalized),
                Thumb = control.thumbCurl,
                Index = control.indexCurl,
                Middle = control.middleCurl,
                Ring = control.ringCurl,
                Little = control.littleCurl,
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
                bool pointing = CanUseUI && pointer && pointer.isPointingUI;
                bool enabled = GestureScript.Confirm == 1 && pointing;
                thumb.Step(PlayerControl.handRight?.thumbCurl ?? float.NaN, enabled, out _, out _);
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
                float amount = scroll.Step(PlayerControl.handLeft?.thumbCurl ?? float.NaN,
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

        private void SetBookGuide(bool show, HandSample left, HandSample right)
        {
            if (show && book.Guidance.Cue != BookCue.None)
            {
                if (bookGuide == null) bookGuide = new BookGuide(transform);
                bookGuide.Show(left, right, book.Guidance, Player.local.head.transform,
                    Player.local.transform.forward, Mathf.Max(.1f, Player.local.transform.lossyScale.x));
            }
            else bookGuide?.Hide();
        }

        private readonly GestureLinePath menuLine = new GestureLinePath();
        private int menuLineStroke = -1;
        private void SetSwipeTrail(bool show)
        {
            PlayerHand hand = bookMode == 2 && swipe.PoseActive && Player.local ? Player.local.GetHand(swipeSide) : null;
            Transform tip = hand && hand.ragdollHand ? hand.ragdollHand.fingerIndex.tip : null;
            if (tip)
            {
                if (menuLineStroke != swipe.StrokeVersion) { menuLine.Reset(); menuLineStroke = swipe.StrokeVersion; }
                menuLine.Step(Convert(tip.position), false);
            }
            else { menuLine.Reset(); menuLineStroke = -1; }
            if (show && tip)
            {
                if (swipeTrail == null) swipeTrail = new SwipeTrail(transform);
                swipeTrail.Show(menuLine.Points, null, Player.local.transform.lossyScale.x);
            }
            else swipeTrail?.Hide();
        }

        internal void ResetState(bool resetUI = true)
        {
            MenubookTouch.Release(); TouchRipple.Clear();
            for (int i = 0; i < 2; i++)
            {
                ReleaseWheel(i == 0 ? Side.Left : Side.Right, i);
                wheels[i].Reset(); previousMode[i] = -1;
            }
            book.Reset(); swipe.Reset(); ResetDirectSpells(); ResetTelekinesis();
            spellBookArbitration.Reset();
            foreach (TrackedTelekinesisFingers fingers in tkFingerRendering) fingers.Reset();
            if (resetUI)
            {
                thumb.Reset();
                // Keep a pending up edge for the UI module if focus was lost while clicking.
                pendingRelease |= combined.Reset();
                scroll.Reset(); uiDown = false;
                uiFrame = -1;
            }
            SetPreview(false);
            bookGuide?.Hide();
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
            bookGuide?.Dispose();
            swipeTrail?.Dispose();
            DisposeSpellUI();
        }
    }
}
