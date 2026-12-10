using System.Globalization;
using ThunderRoad;
using UnityEngine;

namespace ImmersiveGestures
{
    public sealed partial class GestureRuntime
    {
        private float nextTrace;

        // One sample per second, including global gates: a missing presence or
        // player reference must not silently make every pose look incorrect.
        private void TraceStatus(HandSample left, HandSample right, bool runnable)
        {
            if (!GestureScript.DebugLog) { nextTrace = 0; return; }
            if (Time.unscaledTime < nextTrace) return;
            nextTrace = Time.unscaledTime + 1f;
            Debug.Log("[ImmersiveGestures] run=" + runnable
                + "; version=" + typeof(GestureScript).Assembly.GetName().Version
                + "; player=" + (bool)Player.local + "; control=" + (bool)PlayerControl.local
                + "; creature=" + (bool)(Player.local ? Player.local.creature : null)
                + "; head=" + (bool)(Player.local ? Player.local.head : null)
                + "; killed=" + (Player.local && Player.local.creature && Player.local.creature.isKilled)
                + "; presence=" + PlayerControl.userPresence + "; systemMenu=" + PlayerControl.systemMenuActive
                + "; fingerTracking=" + PlayerControl.SupportsFingerTracking()
                + "; trackingDisabled=" + PlayerControl.DisableFingerTracking
                + "; usePatterns=" + GestureScript.UsePatterns + "; useSigns=" + GestureScript.UseSigns
                + "; bookMode=" + ((GestureScript.BookOpen ? 1 : 0) + (GestureScript.BookSwipe ? 2 : 0)) + "; preview=" + book.Preview
                + "; menuHand=" + (UIPlayerMenu.instance ? UIPlayerMenu.instance.handSide.ToString() : "none")
                + "; menu=" + (UIPlayerMenu.instance && UIPlayerMenu.instance.IsShownToPlayer)
                + "; pinned=" + (UIPlayerMenu.instance && UIPlayerMenu.instance.IsPinned)
                + "; openingBlocked=" + (UIPlayerMenu.instance && UIPlayerMenu.instance.IsOpeningBlocked)
                + "; joinDistance=" + F((left.Position - right.Position).Length)
                + "; palmDot=" + F(V3.Dot(left.Palm, right.Palm))
                + "; " + HandStatus(Side.Left, left, GestureScript.LeftWheel, 0)
                + "; " + HandStatus(Side.Right, right, GestureScript.RightWheel, 1));
        }

        private string HandStatus(Side side, HandSample hand, int mode, int index)
        {
            Pointer pointer = Pointer.GetPointer(side);
            PlayerHand playerHand = Player.local ? Player.local.GetHand(side) : null;
            RagdollHand ragdoll = playerHand ? playerHand.ragdollHand : null;
            WheelMenuSpell wheel = WheelMenuSpell.GetSide(side);
            return side + " available=" + hand.Available + " open=" + hand.Open + " point=" + hand.Point
                + " pos=" + F(hand.Position.X) + "," + F(hand.Position.Y) + "," + F(hand.Position.Z)
                + " palm=" + F(hand.Palm.X) + "," + F(hand.Palm.Y) + "," + F(hand.Palm.Z)
                + " indexUp=" + F(hand.IndexDirection.Y)
                + " armDirection=" + F(hand.ArmDirection.X) + "," + F(hand.ArmDirection.Y) + "," + F(hand.ArmDirection.Z)
                + " curls=" + F(hand.Thumb) + "," + F(hand.Index) + "," + F(hand.Middle) + "," + F(hand.Ring) + "," + F(hand.Little)
                + " wheelMode=" + mode + " pose=" + Poses.Wheel(hand, mode, wheels[index].Progress > 0)
                + " wheelProgress=" + F(wheels[index].Progress)
                + " hold=" + wheels[index].Active + " owned=" + ownedWheel[index]
                + " selector=" + (wheel && wheel.selectorActive)
                + " grabbed=" + (ragdoll && ragdoll.grabbedHandle)
                + " climbing=" + (ragdoll && ragdoll.climb.isGripping)
                + " telekinesis=" + (bool)(ragdoll ? ragdoll.caster?.telekinesis?.catchedHandle : null)
                + " tkSign=" + HandSignGesture.Read(hand) + " tkOwned=" + OwnsTelekinesis(side) + " tkDriven=" + DrivesTelekinesis(side)
                + " directEnabled=" + GestureScript.DirectEnabled(mode) + " directSignPose=" + (hand.ArmDirection.Z > .35f && hand.Palm.Z > .65f)
                + " tkClaims=" + TelekinesisClaims(side) + " spellPanel=" + SpellPanelOpen
                + " firing=" + (ragdoll && ragdoll.caster && ragdoll.caster.isFiring)
                + " signCharging=" + OwnsSpellCharge(side) + " heldSign=" + spellSigns[index].HeldSign
                + " signTriggerReserved=" + InputHooks.ReservesSpellTrigger(side)
                + " nativeCastHeld=" + InputHooks.NativeCastHeld(side)
                + " castPressed=" + (PlayerControl.GetHand(side)?.castPressed ?? false)
                + " gripPressed=" + (PlayerControl.GetHand(side)?.gripPressed ?? false)
                + " allowCast=" + (ragdoll && ragdoll.caster && ragdoll.caster.allowCasting)
                + " castAxis=" + F(ragdoll && ragdoll.caster ? ragdoll.caster.fireAxis : 0)
                + " intensity=" + F(ragdoll && ragdoll.caster ? ragdoll.caster.intensity : 0)
                + " patternActive=" + spellTraces[index].Active + " patternAccepting=" + spellTraces[index].Accepting
                + " patternPointing=" + PatternPointing(hand, side)
                + " usePressed=" + (PlayerControl.GetHand(side)?.usePressed ?? false)
                + " patternSamples=" + spellTraces[index].PointCount
                + " allowWheel=" + (ragdoll && ragdoll.caster && ragdoll.caster.allowSpellWheel)
                + " touched=" + (ragdoll ? ragdoll.touchedInteractables.Count : 0)
                + " ui=" + (pointer && pointer.isPointingUI);
        }

        private static string F(float value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
