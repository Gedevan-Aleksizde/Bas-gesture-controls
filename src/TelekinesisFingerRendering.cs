using ThunderRoad;

namespace ImmersiveGestures
{
    public sealed partial class GestureRuntime
    {
        private readonly TrackedTelekinesisFingers[] tkFingerRendering = { new TrackedTelekinesisFingers(), new TrackedTelekinesisFingers() };

        private void UpdateTelekinesisFingers(Side side, bool blocked)
        {
            RagdollHand hand = Player.local.GetHand(side)?.ragdollHand;
            var tk = hand?.caster?.telekinesis;
            Pointer pointer = Pointer.GetPointer(side);
            int mode = side == Side.Left ? GestureScript.LeftWheel : GestureScript.RightWheel;
            bool directSign = mode == 4 && GestureScript.UseSigns;
            bool holding = tk != null && tk.enabled && tk.catchedHandle;
            if (blocked || !hand || !hand.initialized || !hand.poser || (!holding && !directSign)
                || hand.grabbedHandle || hand.climb.isGripping || !PlayerControl.SupportsFingerTracking()
                || PlayerControl.DisableFingerTracking || PlayerControl.GetHand(side) == null || (pointer && pointer.isPointingUI)) return;
            tkFingerRendering[side == Side.Left ? 0 : 1].Apply(hand, Sample(side));
        }
    }

    // The game's TK update replaces the finger pose and writes a shared weight.
    // Re-pose the five collider bones (which drive the finger meshes) after that
    // update, without changing the TK pose data, tracking flags or grip transform.
    internal sealed class TrackedTelekinesisFingers
    {
        private RagdollHand cachedHand;
        private string openId, closeId;
        private HandPoseData.Pose.Fingers open, closed;

        internal void Apply(RagdollHand hand, HandSample sample)
        {
            RagdollHandPoser poser = hand.poser;
            if (cachedHand != hand || openId != poser.defaultHandPoseId || closeId != poser.targetHandPoseId || open == null || closed == null)
            {
                cachedHand = hand; openId = poser.defaultHandPoseId; closeId = poser.targetHandPoseId;
                var openPose = Catalog.GetData<HandPoseData>(openId);
                var closePose = Catalog.GetData<HandPoseData>(closeId);
                open = openPose?.GetCreaturePose(hand.creature)?.GetFingers(hand.side);
                closed = closePose?.GetCreaturePose(hand.creature)?.GetFingers(hand.side);
            }
            if (open != null && closed != null) Render(hand, poser, open, closed, sample);
        }

        internal static void Render(RagdollHand hand, RagdollHandPoser poser,
            HandPoseData.Pose.Fingers open, HandPoseData.Pose.Fingers closed, HandSample sample)
        {
            RenderFinger(poser, hand.fingerThumb, open.thumb, closed.thumb, sample.Thumb);
            RenderFinger(poser, hand.fingerIndex, open.index, closed.index, sample.Index);
            RenderFinger(poser, hand.fingerMiddle, open.middle, closed.middle, sample.Middle);
            RenderFinger(poser, hand.fingerRing, open.ring, closed.ring, sample.Ring);
            RenderFinger(poser, hand.fingerLittle, open.little, closed.little, sample.Little);
        }

        private static void RenderFinger(RagdollHandPoser poser, RagdollHand.Finger finger,
            HandPoseData.Pose.Finger open, HandPoseData.Pose.Finger closed, float curl)
        {
            if (finger == null || open == null || closed == null || !(curl >= 0 && curl <= 1)) return;
            poser.UpdateFinger(finger, open, closed, curl);
        }

        internal void Reset() { cachedHand = null; openId = closeId = null; open = closed = null; }
    }
}
