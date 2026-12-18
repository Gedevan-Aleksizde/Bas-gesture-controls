using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ThunderRoad;
using ThunderRoad.Skill.SpellPower;
using UnityEngine;

namespace ImmersiveGestures
{
    internal sealed class AvailableSpell
    {
        internal string Id;
        private string displayName;
        internal string Name
        {
            get
            {
                string value = string.IsNullOrEmpty(displayName) ? Id : displayName;
                return LocalizationManager.Instance && !string.IsNullOrEmpty(value)
                    ? LocalizationManager.Instance.TryGetLocalization("Default", value) ?? value : value;
            }
            set { displayName = value; }
        }
        internal SpellCastData Data;
    }

    public sealed partial class GestureRuntime
    {
        private readonly FixedGridTrace[] spellTraces = { new FixedGridTrace(true), new FixedGridTrace(true) };
        private readonly HandSignGesture[] spellSigns = { new HandSignGesture(), new HandSignGesture() };
        private readonly Transform[] spellPlanes = new Transform[2];
        private readonly SwipeTrail[] spellTrails = new SwipeTrail[2];
        private readonly SpellSelectionFeedback[] spellFeedback = new SpellSelectionFeedback[2];
        private SpellBindings spellBindings;
        private SpellGesturePanel spellPanel;
        private readonly int[] directMode = { -1, -1 };
        private readonly GestureRearmGate[] spellRearm = { new GestureRearmGate(), new GestureRearmGate() };
        private int lastPowerFrame = -1;
        internal static bool CanUseUI => GestureScript.Running && GestureScript.Runtime && !GestureScript.Runtime.failed
            && PlayerControl.local && PlayerControl.userPresence && !PlayerControl.systemMenuActive;
        internal bool SpellPanelOpen => spellPanel != null && spellPanel.IsOpen;
        internal Transform SpellTouchRoot => SpellPanelOpen ? spellPanel.TouchRoot : null;
        internal SpellBindings Bindings
        {
            get
            {
                if (spellBindings != null) return spellBindings;
                try { spellBindings = File.Exists(BindingsPath) ? SpellBindings.Load(BindingsPath) : new SpellBindings(); }
                catch (Exception error)
                {
                    spellBindings = new SpellBindings();
                    Debug.LogError("[ImmersiveGestures] Could not read spell bindings; original file retained: " + error);
                }
                return spellBindings;
            }
        }
        internal string BindingsPath => Path.Combine(Application.persistentDataPath, "Mods", "ImmersiveGestures", "SpellBindings.xml");

        internal List<AvailableSpell> AvailableSpells()
        {
            var result = new List<AvailableSpell>();
            if (!Player.local || !Player.local.creature || !Player.local.creature.mana) return result;
            foreach (ContainerContent content in Player.local.creature.container.contents)
                if (content is SpellContent spell && spell.data is SpellCastData data && !result.Any(s => s.Id == data.id))
                    result.Add(new AvailableSpell { Id = data.id, Name = data.wheelDisplayName, Data = data });
            if (Player.local.creature.mana && Player.local.creature.mana.spellPowerInstances.Any(p => p is SpellPowerSlowTime))
                result.Add(new AvailableSpell { Id = SpellBindings.SlowTime, Name = SpellText.Get("SlowTime") });
            return result;
        }

        internal void OpenSpellPanel(bool telekinesis)
        {
            if (!CanUseUI) return;
            if (spellPanel == null) spellPanel = new SpellGesturePanel(this);
            ResetDirectSpells();
            if (UIPlayerMenu.instance && UIPlayerMenu.instance.IsShownToPlayer && !UIPlayerMenu.instance.IsPinned)
                PlayerControl.local.ToggleMenu(false, false);
            ResetTelekinesis();
            spellPanel.Open(telekinesis);
        }

        private void UpdateDirectSpells(Side side, HandSample hand, int mode, bool blocked, float dt)
        {
            int index = side == Side.Left ? 0 : 1;
            bool inputPose = mode == 3 ? PatternPointing(Sample(side, true), side)
                : mode == 4 && HandSignGesture.CanRecognize(hand, PlayerControl.SupportsFingerTracking() && !PlayerControl.DisableFingerTracking);
            blocked |= !spellRearm[index].Step(DirectTouchSurfaces.BlocksGestures || SpellPanelOpen, inputPose);
            spellFeedback[index]?.Tick();
            if (directMode[index] != mode) { ResetDirectSpell(index); directMode[index] = mode; }
            if (chargingControls[index] != null && !OwnsSpellCharge(side)) ReleaseSpellCharge(index);
            bool chargeOwned = OwnsSpellCharge(side);
            bool selectionBlocked = SpellSelectionBlocked(side);
            InputHooks.PrepareSpellSignTrigger(side, !blocked && (!selectionBlocked || chargeOwned) && SpellSignContext(side));
            Pointer pointer = Pointer.GetPointer(side);
            WheelMenuSpell wheel = WheelMenuSpell.GetSide(side);
            PlayerHand playerHand = Player.local.GetHand(side);
            bool busy = (selectionBlocked && !chargeOwned) || (playerHand && playerHand.ragdollHand
                && playerHand.ragdollHand.caster && playerHand.ragdollHand.caster.isMerging);
            if (!GestureScript.DirectEnabled(mode) || !GestureScript.DirectInputAllowed(mode, PlayerControl.SupportsFingerTracking(), PlayerControl.DisableFingerTracking)
                || blocked || SpellPanelOpen || !hand.Available || busy
                || (pointer && pointer.isPointingUI) || (wheel && wheel.selectorActive))
            { ResetDirectSpell(index); spellFeedback[index]?.Hide(); return; }
            if (chargeOwned) { ContinueSpellSignCharge(side, hand, dt); return; }
            List<AvailableSpell> available = null;
            string selected = null;
            if (mode == 3)
            {
                HandSample finger = Sample(side, true);
                bool pointing = PatternPointing(finger, side);
                if (spellTraces[index].AwaitingRelease)
                {
                    if (!pointing) spellTraces[index].Reset();
                    return;
                }
                if (!spellTraces[index].Active && pointing)
                {
                    Transform head = Player.local.head.transform;
                    Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                    if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(Player.local.transform.forward, Vector3.up);
                    if (!spellPlanes[index])
                    {
                        var plane = new GameObject("Spell pattern frame"); plane.transform.SetParent(transform, false);
                        spellPlanes[index] = plane.transform;
                    }
                    Quaternion rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);

                    spellPlanes[index].SetPositionAndRotation(playerHand.ragdollHand.fingerIndex.tip.position, rotation);
                    spellPlanes[index].localScale = Vector3.one;
                }
                if (spellPlanes[index])
                {
                    Vector3 point = playerHand && playerHand.ragdollHand && playerHand.ragdollHand.fingerIndex.tip
                        ? spellPlanes[index].InverseTransformPoint(playerHand.ragdollHand.fingerIndex.tip.position) : Vector3.one * 10;
                    string stroke = spellTraces[index].Step(Convert(point), pointing, dt);
                    if (spellTraces[index].AwaitingRelease)
                    {
                        // A fast swipe may cross the grid and reach the book threshold in one frame.
                        ResolveDeferredBook(side, false);
                    }
                    else if (stroke != null)
                    {
                        available = AvailableSpells();
                        selected = Bindings.Match(stroke, -1, available.Select(s => s.Id));
                        ResolveDeferredBook(side, selected != null);
                        if (GestureScript.DebugLog) Debug.Log("[ImmersiveGestures] Spell shape " + side + " samples=" + stroke.Length + " match=" + (selected ?? "none"));
                    }
                    ShowPatternGuide(index, spellTraces[index].GuideReady && pointing);
                    if (spellTraces[index].Accepting)
                    {
                        if (spellTrails[index] == null) spellTrails[index] = new SwipeTrail(transform, "Spell gesture line", true);
                        spellTrails[index].Show(spellTraces[index].Points, spellPlanes[index], Mathf.Max(.1f, Player.local.transform.lossyScale.x));
                    }
                    else spellTrails[index]?.Hide();
                }
            }
            else if (mode == 4)
            {
                int sign = spellSigns[index].Step(hand, PlayerControl.SupportsFingerTracking() && !PlayerControl.DisableFingerTracking, dt);
                if (chargingControls[index] != null && spellSigns[index].HeldSign != chargingSigns[index]) ReleaseSpellCharge(index);
                if (sign >= 0) { available = AvailableSpells(); selected = Bindings.Match(null, sign, available.Select(s => s.Id)); }
            }
            // A temporary native restriction must not consume the held sign
            // forever. Retry only after a new full recognition hold.
            if (selected != null)
            {
                bool succeeded = SelectDirectSpell(side, available.Find(s => s.Id == selected));
                spellSigns[index].ConfirmSelection(succeeded);
                if (succeeded && mode == 4 && selected != SpellBindings.SlowTime) BeginSpellCharge(side, spellSigns[index].HeldSign);
            }
            UpdateSpellCharge(side);
        }

        internal bool SpellSignContext(Side side)
        {
            int mode = side == Side.Left ? GestureScript.LeftWheel : GestureScript.RightWheel;
            if (!CanRun || mode != 4 || !GestureScript.UseSigns || SpellPanelOpen || book.Preview || MenubookTouch.Active
                || DirectTouchSurfaces.BlocksGestures || spellRearm[side == Side.Left ? 0 : 1].NeedsRelease || TelekinesisClaims(side)
                || (UIPlayerMenu.instance && UIPlayerMenu.instance.IsShownToPlayer)) return false;
            if (SpellSelectionBlocked(side) && !OwnsSpellCharge(side)) return false;
            bool tracking = PlayerControl.SupportsFingerTracking() && !PlayerControl.DisableFingerTracking;
            if (!(OwnsSpellCharge(side) ? HandSignGesture.CanMaintainCharge(Sample(side), tracking)
                : HandSignGesture.CanRecognize(Sample(side), tracking))) return false;
            Pointer pointer = Pointer.GetPointer(side);
            WheelMenuSpell wheel = WheelMenuSpell.GetSide(side);
            if ((pointer && pointer.isPointingUI) || (wheel && wheel.selectorActive)) return false;
            foreach (ContainerContent content in Player.local.creature.container.contents)
                if (content is SpellContent spell && spell.data is SpellCastData data && Bindings.Get(data.id).Sign >= 0) return true;
            return Bindings.Get(SpellBindings.SlowTime).Sign >= 0
                && Player.local.creature.mana.spellPowerInstances.Any(p => p is SpellPowerSlowTime);
        }

        internal static bool PatternPointing(HandSample hand, Side side)
        {
            if (PlayerControl.SupportsFingerTracking() && !PlayerControl.DisableFingerTracking) return PatternTrace.IsPointing(hand, true, 0);
            var control = PlayerControl.GetHand(side);
            return control != null && PatternTrace.ControllerPointing(hand.Available, control.gripPressed, control.usePressed);
        }

        private bool SelectDirectSpell(Side side, AvailableSpell spell)
        {
            if (spell == null || !CanRun || !Player.local.creature.mana || SpellSelectionBlocked(side)) return false;
            if (spell.Id == SpellBindings.SlowTime)
            {
                if (lastPowerFrame == Time.frameCount) return true;
                lastPowerFrame = Time.frameCount;
                // A complete power-button click uses the game's own skill/focus checks.
                PlayerControl.local.UsePower(true);
                PlayerControl.local.UsePower(false);
                return true;
            }
            var hand = Player.local.GetHand(side)?.ragdollHand;
            if (hand && hand.caster && !hand.caster.isFiring && hand.caster.allowSpellWheel)
            {
                hand.caster.LoadSpell(spell.Data);
                if (GestureScript.DebugLog) Debug.Log("[ImmersiveGestures] Direct spell " + side + " requested=" + spell.Id
                    + " loaded=" + hand.caster.spellInstance?.id);
                bool succeeded = hand.caster.spellInstance != null && hand.caster.spellInstance.id == spell.Id;
                if (succeeded) ShowSpellFeedback(side, hand, spell.Data);
                return succeeded;
            }
            else if (GestureScript.DebugLog) Debug.Log("[ImmersiveGestures] Direct spell rejected " + side + " spell=" + spell.Id);
            return false;
        }

        private void ResetDirectSpell(int index)
        {
            ShowPatternGuide(index, false);
            spellBookArbitration.Cancel(index == 1);
            ReleaseSpellCharge(index);
            spellTraces[index].Reset(); spellSigns[index].Reset(); spellTrails[index]?.Hide();
        }
        private void ResetDirectSpells()
        {
            ResetDirectSpell(0); ResetDirectSpell(1);
            foreach (SpellSelectionFeedback feedback in spellFeedback) feedback?.Hide();
        }
        private void ShowSpellFeedback(Side side, RagdollHand hand, SpellCastData spell)
        {
            // Feedback failures must not disable successful gameplay input.
            try
            {
                int index = side == Side.Left ? 0 : 1;
                if (spellFeedback[index] == null) spellFeedback[index] = new SpellSelectionFeedback(transform);
                spellFeedback[index].Show(spell.iconEffectData, hand, Player.local.head.transform,
                    Mathf.Max(.1f, Player.local.transform.lossyScale.x));
            }
            catch (Exception error) { Debug.LogError("[ImmersiveGestures] Spell selection feedback failed: " + error); }
        }
        private void DisposeSpellUI()
        {
            spellPanel?.Dispose();
            foreach (var guide in patternGuides) guide?.Dispose();
            foreach (SwipeTrail trail in spellTrails) trail?.Dispose();
            foreach (SpellSelectionFeedback feedback in spellFeedback) feedback?.Dispose();
        }
    }
}
