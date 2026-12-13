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
                try
                {
                    if (!ModManager.TryGetModData(typeof(GestureScript).Assembly, out ModManager.ModData mod) || string.IsNullOrEmpty(mod.fullPath))
                        throw new InvalidOperationException("Cannot locate the owning mod folder.");
                    GestureDefaults.Load(System.IO.Path.Combine(mod.fullPath, GestureDefaults.RelativePath));
                }
                catch (Exception error)
                {
                    Debug.LogError("[GestureControllers] Could not read gesture defaults; last valid defaults and saved bindings retained: " + error);
                }
                MigrateLegacyOptions();
                TouchDiagnostics.Reset();
                if (TouchDiagnostics.Enabled)
                    TouchDiagnostics.Write($"[GestureControllers.Touch] diagnostics ready build={typeof(GestureScript).Assembly.ManifestModule.ModuleVersionId} automatic={TouchDiagnostics.Automatic} limit=160");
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

    public sealed partial class GestureRuntime : ThunderBehaviour
    {
        private readonly BookGesture book = new BookGesture();
        private readonly SwipeGesture swipe = new SwipeGesture();
        private Player previousPlayer;
        private int bookMode = -1;
        private BookPreview preview;
        private BookGuide bookGuide;
        private SwipeTrail swipeTrail;
        private Side swipeSide = Side.Left;
        private bool failed;

        internal static bool CanRun => GestureScript.Running && GestureScript.Runtime && !GestureScript.Runtime.failed
            && Player.local && Player.local.creature
            && Player.local.head && PlayerControl.local && !PlayerControl.systemMenuActive && PlayerControl.userPresence
            && !Player.local.creature.isKilled;

        public override ManagedLoops EnabledManagedLoops => ManagedLoops.LateUpdate;
        protected override void ManagedLateUpdate()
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
            if (bookMode != (GestureScript.BookOpen ? 1 : 0) + (GestureScript.BookSwipe ? 2 : 0))
            {
                book.Reset(); swipe.Reset(); spellBookArbitration.Reset(); SetPreview(false); SetSwipeTrail(false);
                bookMode = (GestureScript.BookOpen ? 1 : 0) + (GestureScript.BookSwipe ? 2 : 0);
            }
            BookAction action = BookAction.None;
            BookAction recognizedSwipe = BookAction.None, allowedSwipe = BookAction.None;
            bool competingSpell = false;
            if (UIPlayerMenu.instance && !UIPlayerMenu.instance.IsPinned && !SpellPanelOpen)
            {
                if ((bookMode & 1) != 0) action = book.Step(left, right, menuShown, dt);
                if ((bookMode & 2) != 0)
                {
                    Side side = UIPlayerMenu.instance.handSide;
                    if (swipeSide != side)
                    {
                        swipe.Reset(); spellBookArbitration.Reset(); SetSwipeTrail(false); swipeSide = side;
                    }
                    recognizedSwipe = StepSwipe(side, menuShown, dt);
                    competingSpell = SpellPatternContext(side);
                    var swipeAction = spellBookArbitration.Filter(recognizedSwipe, competingSpell, side == Side.Right);
                    allowedSwipe = swipeAction;
                    if (action == BookAction.None) action = swipeAction;
                }
            }
            else { book.Reset(); swipe.Reset(); }
            bool showSwipeTrail = (bookMode & 2) != 0 && swipe.TrailReady && swipe.HasHorizontalMotion && !SpellPatternContext(swipeSide)
                && !spellTraces[swipeSide == Side.Left ? 0 : 1].Active;
            SetSwipeTrail(showSwipeTrail);
            TraceSwipe(recognizedSwipe, allowedSwipe, showSwipeTrail, menuShown, competingSpell, dt);
            SetPreview((bookMode & 1) != 0 && book.Preview && !menuShown);
            SetBookGuide((bookMode & 1) != 0 && !SpellPanelOpen, left, right);
            if (action != BookAction.None)
            {
                spellBookArbitration.Reset();
                if (TouchDiagnostics.SwipeEnabled)
                    TouchDiagnostics.WriteSwipe($"[GestureControllers.Swipe] toggle action={action} swipe={allowedSwipe} shownBefore={menuShown} blocked={UIPlayerMenu.instance.IsOpeningBlocked}");
                PlayerControl.local.ToggleMenu(action == BookAction.Open, false);
                SetPreview(false);
                menuShown = UIPlayerMenu.instance.IsShownToPlayer;
            }
            bool blocked = menuShown || book.Preview || SpellPanelOpen || DirectTouchSurfaces.BlocksGestures;
            UpdateTelekinesis(Side.Left, blocked, dt);
            UpdateTelekinesis(Side.Right, blocked, dt);
            // TK acquisition takes priority over an identical spell sign.
            left = Sample(Side.Left); right = Sample(Side.Right);
            UpdateDirectSpells(Side.Left, left, GestureScript.LeftWheel, blocked || TelekinesisClaims(Side.Left), dt);
            blocked |= UIPlayerMenu.instance && UIPlayerMenu.instance.IsShownToPlayer;
            UpdateDirectSpells(Side.Right, right, GestureScript.RightWheel, blocked || TelekinesisClaims(Side.Right), dt);
            UpdateTelekinesisFingers(Side.Left, blocked);
            UpdateTelekinesisFingers(Side.Right, blocked);
        }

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
        private Vector3 swipeOrigin;
        private Quaternion swipeRotation;
        private HandSample swipeSample;
        private BookAction StepSwipe(Side side, bool shown, float dt)
        {
            if (MenubookTouch.HasContact) { swipeSample = default; swipe.Reset(); return BookAction.None; }
            var sample = Sample(side, true);
            swipeSample = sample;
            var tip = Player.local.GetHand(side)?.ragdollHand?.fingerIndex?.tip;
            if (!tip) return swipe.Step(default, shown, dt, side == Side.Right);
            if (!swipe.PoseActive)
            {
                var head = Player.local.head.transform;
                Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(Player.local.transform.forward, Vector3.up);
                swipeOrigin = head.position;
                swipeRotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            }
            // Motion is measured in world metres in a fixed frame, independently of avatar scale or later head movement.
            V3 position = Convert(Quaternion.Inverse(swipeRotation) * (tip.position - swipeOrigin));
            return swipe.Step(sample, shown, dt, side == Side.Right, position);
        }
        private Vector3 SwipeWorldPoint(V3 point) => swipeOrigin + swipeRotation * new Vector3(point.X, point.Y, point.Z);
        private void SetSwipeTrail(bool show)
        {
            PlayerHand hand = (bookMode & 2) != 0 && swipe.PoseActive && Player.local ? Player.local.GetHand(swipeSide) : null;
            Transform tip = hand && hand.ragdollHand ? hand.ragdollHand.fingerIndex.tip : null;
            if (tip)
            {
                menuLine.Reset();
                menuLine.Step(Convert(SwipeWorldPoint(swipe.LineStart)), false);
                menuLine.Step(Convert(SwipeWorldPoint(swipe.LineEnd)), false);
            }
            else menuLine.Reset();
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
            book.Reset(); swipe.Reset(); ResetDirectSpells(); ResetTelekinesis();
            spellBookArbitration.Reset();
            foreach (TrackedTelekinesisFingers fingers in tkFingerRendering) fingers.Reset();

            SetPreview(false);
            bookGuide?.Hide();
            SetSwipeTrail(false);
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

