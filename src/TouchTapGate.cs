using ThunderRoad;
using UnityEngine;
namespace ImmersiveGestures
{
    internal static class TouchHandPolicy
    {
        internal static bool IsGameplayLevel(string id) => !string.IsNullOrEmpty(id) && !string.Equals(id, "MainMenu", System.StringComparison.OrdinalIgnoreCase);
        internal static float ApproachSpeed(Vector3 trackingVelocity, Transform trackingOrigin, Vector3 worldNormal)
            => Vector3.Dot(trackingOrigin == null ? trackingVelocity : trackingOrigin.TransformVector(trackingVelocity), worldNormal);
        internal static bool InGameplay => GestureRuntime.CanRun && IsGameplayLevel(Level.current?.data?.id);
        internal static bool Allows(Side side, Side configured, bool bothHands) => bothHands || side == configured;
    }
    internal sealed class TouchTapGate
    {
        internal const float MinimumApproachSpeed = .04f;
        internal const float DragThreshold = .012f;
        internal const float DecisionWindow = .35f;
        private readonly float started;
        private readonly bool scrollContext;
        private float lastTime, pressTravel;
        private bool committed, candidate;
        private bool scrolling;
        internal bool Scrolling => scrolling;
        internal TouchTapGate(float time, bool scrollContext = false) { started = lastTime = time; this.scrollContext = scrollContext; }
        internal void SuppressClick() { scrolling = true; }
        internal bool TryCommit(float time, float approachSpeed, float tangentialDistance)
        {
            if (committed) return false;
            if ((!scrollContext && !candidate && time - started > DecisionWindow) || tangentialDistance >= DragThreshold) scrolling = true;
            float dt = System.Math.Max(0, System.Math.Min(.05f, time - lastTime));
            lastTime = time;
            if (approachSpeed < -.01f) pressTravel = 0;
            else if (approachSpeed > .008f) pressTravel += approachSpeed * dt;
            if (scrolling) return false;
            if (approachSpeed >= MinimumApproachSpeed || pressTravel >= .0015f) candidate = true;
            // A firm sustained push may activate directly; ordinary taps resolve on lift.
            if (scrollContext && !(candidate && time - started >= .08f && approachSpeed >= .12f)) return false;
            // A small, steady tracked-hand push also works when the physical finger
            // is already resting against the solid panel and cannot move farther.
            if (!candidate) return false;
            committed = true;
            return true;
        }
        internal bool TryRelease(float tangentialDistance)
        {
            if (!scrollContext || committed || scrolling || (!candidate && lastTime - started > DecisionWindow) || tangentialDistance >= DragThreshold) return false;
            committed = true;
            return true;
        }
    }
}
