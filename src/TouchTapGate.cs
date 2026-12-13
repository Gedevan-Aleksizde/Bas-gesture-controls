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
        internal const float PressThreshold = .006f;
        internal const float LateralIntentThreshold = DragThreshold;
        private const float PressSettleTime = .06f;
        private readonly bool scrollContext;
        private float lastTime, inwardTravel, peakInwardTravel, settledSince = -1f;
        private bool committed, clickSuppressed;
        private bool scrolling;
        internal bool Scrolling => scrolling;
        internal bool ClickSuppressed => clickSuppressed;
        internal TouchTapGate(float time, bool scrollContext = false) { lastTime = time; this.scrollContext = scrollContext; }
        internal void SuppressClick() { clickSuppressed = true; }
        internal bool TryCommit(float time, float tangentialDistance, float inwardSpeed = 0, float lateralSpeed = 0)
        {
            if (committed) return false;
            float dt = Mathf.Min(Mathf.Max(time - lastTime, 0f), .05f);
            lastTime = time;
            if (!float.IsNaN(inwardSpeed) && !float.IsInfinity(inwardSpeed))
                inwardTravel = Mathf.Max(0f, inwardTravel + inwardSpeed * dt);
            peakInwardTravel = Mathf.Max(peakInwardTravel, inwardTravel);
            if (scrollContext && tangentialDistance >= LateralIntentThreshold) clickSuppressed = true;
            if (tangentialDistance >= DragThreshold) scrolling = true;
            if (scrolling || clickSuppressed) return false;
            // Initial approach is shared by taps and scrolls. Wait for the push
            // to stop so subsequent lateral intent can claim the contact first.
            if (scrollContext)
            {
                if (peakInwardTravel < PressThreshold || float.IsNaN(inwardSpeed) || float.IsInfinity(inwardSpeed) || Mathf.Abs(inwardSpeed) > .02f
                    || float.IsNaN(lateralSpeed) || float.IsInfinity(lateralSpeed) || Mathf.Abs(lateralSpeed) > .02f)
                { settledSince = -1f; return false; }
                if (settledSince < 0f) settledSince = time;
                if (time - settledSince < PressSettleTime) return false;
            }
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
