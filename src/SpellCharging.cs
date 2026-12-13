using System;
using ThunderRoad;

namespace ImmersiveGestures
{
    public sealed partial class GestureRuntime
    {
        private readonly SpellCaster[] chargingCasters = new SpellCaster[2];
        private readonly SpellCastData[] chargingSpells = new SpellCastData[2];
        private readonly PlayerControl.Hand[] chargingControls = new PlayerControl.Hand[2];
        private readonly int[] chargingSigns = { -1, -1 };
        private readonly bool[] chargingStarted = new bool[2];

        internal bool SpellSelectionBlocked(Side side)
        {
            var caster = Player.local ? Player.local.GetHand(side)?.ragdollHand?.caster : null;
            return (caster && (caster.isFiring || caster.isMerging)) || InputHooks.NativeCastHeld(side) || OwnsSpellCharge(side);
        }

        private void ContinueSpellSignCharge(Side side, HandSample hand, float dt)
        {
            int i = side == Side.Left ? 0 : 1;
            spellTraces[i].Reset(); spellTrails[i]?.Hide();
            if (!spellSigns[i].ContinueCharge(hand, PlayerControl.SupportsFingerTracking() && !PlayerControl.DisableFingerTracking, dt))
            {
                ReleaseSpellCharge(i);
                // Recognition starts fresh after the old charge has been released.
                spellSigns[i].Reset();
                return;
            }
            UpdateSpellCharge(side);
        }

        internal bool OwnsSpellCharge(Side side)
        {
            int i = side == Side.Left ? 0 : 1;
            return chargingCasters[i] && ReferenceEquals(chargingCasters[i].spellInstance, chargingSpells[i])
                && Player.local && Player.local.GetHand(side)?.ragdollHand?.caster == chargingCasters[i]
                && ReferenceEquals(PlayerControl.GetHand(side), chargingControls[i]);
        }

        internal bool ProtectSignChargeFromGrip(SpellCaster caster)
        {
            if (!caster || !OwnsSpellCharge(caster.side) || !ReferenceEquals(chargingCasters[caster.side == Side.Left ? 0 : 1], caster)
                || SpellPanelOpen || book.Preview) return false;
            var hand = caster.ragdollHand;
            Pointer pointer = Pointer.GetPointer(caster.side);
            return hand && !hand.grabbedHandle && hand.nearestInteractable == null && !hand.climb.isGripping
                && !(caster.telekinesis?.catchedHandle) && !(pointer && pointer.isPointingUI)
                && !(UIPlayerMenu.instance && UIPlayerMenu.instance.IsShownToPlayer)
                && HandSignGesture.CanMaintainCharge(Sample(caster.side), PlayerControl.SupportsFingerTracking() && !PlayerControl.DisableFingerTracking);
        }

        private void BeginSpellCharge(Side side, int sign)
        {
            int i = side == Side.Left ? 0 : 1;
            var caster = Player.local.GetHand(side)?.ragdollHand?.caster;
            if (!caster || caster.spellInstance == null) return;
            // Capture physical input before a synthetic press changes castPressed.
            InputHooks.NativeCastAxis(side);
            chargingCasters[i] = caster; chargingSpells[i] = caster.spellInstance;
            chargingControls[i] = PlayerControl.GetHand(side); chargingSigns[i] = sign;
            chargingStarted[i] = false;
        }

        private void UpdateSpellCharge(Side side)
        {
            int i = side == Side.Left ? 0 : 1;
            if (chargingControls[i] == null) return;
            if (!OwnsSpellCharge(side) || spellSigns[i].HeldSign != chargingSigns[i])
            { ReleaseSpellCharge(i); return; }
            // No mana pre-check: native Cast -> Fire -> ManaUpdate handles
            // insufficient mana, haptics, charge effects and spell-specific rules.
            InputHooks.CastGesture(side, true, !chargingStarted[i]);
            chargingStarted[i] = true;
        }

        private void ReleaseSpellCharge(int i)
        {
            var caster = chargingCasters[i]; var spell = chargingSpells[i]; var control = chargingControls[i];
            Side side = i == 0 ? Side.Left : Side.Right;
            bool current = OwnsSpellCharge(side);
            chargingCasters[i] = null; chargingSpells[i] = null; chargingControls[i] = null; chargingSigns[i] = -1; chargingStarted[i] = false;
            if (control == null) return;
            bool triggerGrab = caster && caster.ragdollHand && caster.ragdollHand.grabbedHandle && caster.ragdollHand.grabbedWithTrigger;
            if (current && PlayerControl.local && !(triggerGrab && InputHooks.NativeCastAxis(side) <= 0))
                InputHooks.CastGesture(side, false);
            else
            {
                // A scene/player/spell replacement must not receive an old
                // release. Stop only the exact caster/spell we started.
                if (caster && ReferenceEquals(caster.spellInstance, spell)) { caster.FireAxis(0); caster.Fire(false); }
                if (ReferenceEquals(PlayerControl.GetHand(side), control)) control.castPressed = InputHooks.NativeCastAxis(side) > 0;
            }
        }
    }

    // Native Fire rejects even an empty grip, and native Cast needs a new
    // castPressed edge. Adapt only the owned sign's call, then restore grip.
    // Actual handles, climbing and TK never enter the empty-hand scope.
    internal sealed class GestureCastScope : IDisposable
    {
        private readonly PlayerControl.Hand control;
        private readonly bool grip, pressed;
        private bool completed;
        internal GestureCastScope(PlayerControl.Hand control, bool emptyHand, bool starting)
        {
            this.control = control; grip = control.gripPressed; pressed = control.castPressed;
            if (emptyHand) control.gripPressed = false;
            if (starting) control.castPressed = false;
        }
        internal void Complete() { completed = true; }
        public void Dispose()
        {
            control.gripPressed = grip;
            if (!completed) control.castPressed = pressed;
        }
    }
}
