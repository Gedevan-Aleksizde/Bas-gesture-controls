using ThunderRoad;
using UnityEngine;
namespace ImmersiveGestures
{
    internal static class TouchHandPolicy
    {
        internal static bool IsGameplayLevel(string id) => !string.IsNullOrEmpty(id) && !string.Equals(id, "MainMenu", System.StringComparison.OrdinalIgnoreCase);
        internal static bool WithinContactDepth(Vector3 tip, Vector3 point, Vector3 outward)
            => Vector3.Dot(tip - point, outward) <= .02f;
        internal static float ApproachSpeed(Vector3 trackingVelocity, Transform trackingOrigin, Vector3 worldNormal)
            => Vector3.Dot(trackingOrigin == null ? trackingVelocity : trackingOrigin.rotation * trackingVelocity, worldNormal);
        internal static bool InGameplay => GestureRuntime.CanRun && IsGameplayLevel(Level.current?.data?.id);
        internal static bool Allows(Side side, Side configured, bool bothHands) => bothHands || side == configured;
    }
    internal sealed class TouchTapGate
    {
        internal const float DragThreshold = .02f;
        internal const float FirmPressDepth = .008f;
        private bool scrollContext;
        private float initialPressDepth;
        private bool hasPressBaseline;
        private float baselineSince;
        private bool committed, clickSuppressed;
        private bool scrolling;
        internal bool Scrolling => scrolling;
        internal bool ClickSuppressed => clickSuppressed;
        internal TouchTapGate(float time, bool scrollContext = false, float initialPressDepth = 0)
        { this.scrollContext = scrollContext; this.initialPressDepth = initialPressDepth; baselineSince = time; }
        internal void SetScrollContext(bool value) { scrollContext = value; }
        internal void ObservePress(float time, float depth)
        {
            if (hasPressBaseline) return;
            // Follow the initial approach until contact settles; the first
            // sampled penetration is not an additional deliberate push.
            if (depth <= 0 || Mathf.Abs(depth - initialPressDepth) > .002f)
            { initialPressDepth = depth; baselineSince = time; return; }
            if (time - baselineSince >= .08f)
            { initialPressDepth = depth; hasPressBaseline = true; }
        }
        internal bool IsFirmPress(float depth) => hasPressBaseline && !scrolling && !clickSuppressed && depth - initialPressDepth >= FirmPressDepth;
        internal void SuppressClick() { clickSuppressed = true; }
        internal bool TryCommit(float time, float tangentialDistance, Vector3? surfaceMovement = null, float pressDepth = 0)
        {
            if (committed) return false;
            ObservePress(time, pressDepth);
            // Use the pre-collision target, so visual hand correction cannot
            // turn a firm inward press into a scroll in this same frame.
            if (IsFirmPress(pressDepth))
            { committed = true; return true; }
            if (tangentialDistance >= DragThreshold) scrolling = true;
            if (scrolling || clickSuppressed) return false;
            // Initial contact depth and waiting do not express selection intent.
            // Lists require an additional push; sliding remains available indefinitely.
            if (scrollContext) return false;
            committed = true;
            return true;
        }
        internal bool TryRelease(float tangentialDistance)
        {
            if (committed || scrolling || clickSuppressed || tangentialDistance >= DragThreshold) return false;
            committed = true;
            return true;
        }
    }
}
