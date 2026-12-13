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
            => Vector3.Dot(trackingOrigin == null ? trackingVelocity : trackingOrigin.TransformVector(trackingVelocity), worldNormal);
        internal static bool InGameplay => GestureRuntime.CanRun && IsGameplayLevel(Level.current?.data?.id);
        internal static bool Allows(Side side, Side configured, bool bothHands) => bothHands || side == configured;
    }
    internal sealed class TouchTapGate
    {
        internal const float DragThreshold = .02f;
        internal const float ScrollDecisionDelay = .08f;
        private readonly bool scrollContext;
        private readonly float started;
        private bool committed, clickSuppressed;
        private bool scrolling;
        internal bool Scrolling => scrolling;
        internal bool ClickSuppressed => clickSuppressed;
        internal TouchTapGate(float time, bool scrollContext = false) { started = time; this.scrollContext = scrollContext; }
        internal void SuppressClick() { clickSuppressed = true; }
        internal bool TryCommit(float time, float tangentialDistance)
        {
            if (tangentialDistance >= DragThreshold) scrolling = true;
            if (committed) return false;
            if (scrolling || clickSuppressed) return false;
            // Give scrolling a brief chance to claim the contact, then select
            // while the finger is still touching. No velocity or lift is required.
            if (scrollContext && time - started < ScrollDecisionDelay) return false;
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
