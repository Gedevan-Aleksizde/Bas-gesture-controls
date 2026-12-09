using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ThunderRoad;
using UnityEngine;

namespace ImmersiveGestures
{
    internal static class HandPanelConstraint
    {
        private sealed class HandState
        {
            internal RagdollHand model;
            internal readonly List<Collider> colliders = new List<Collider>();
            internal float lastPulse = -1, lastDiagnostic = -10;
        }
        private static readonly HandState[] hands = { new HandState(), new HandState() };
        internal static void Reset()
        {
            foreach (var hand in hands) { hand.model = null; hand.colliders.Clear(); hand.lastPulse = -1; hand.lastDiagnostic = -10; }
        }

        internal static void Apply(PlayerHand tracked)
        {
            if (DirectTouchSurfaces.Roots.Count == 0 || tracked == null || Player.local == null || !PlayerControl.vrEnabled || !TouchHandPolicy.InGameplay ||
                GestureScript.MenuInput != MenuInteraction.Touch || !DirectTouchSurfaces.Allows(tracked.side)) return;
            var model = tracked.ragdollHand;
            if (model == null || model.creature != Player.currentCreature || model.grabbedHandle != null ||
                tracked.grip == null || model.grip == null) return;
            var state = hands[(int)tracked.side];
            if (state.model != model)
            {
                state.model = model;
                model.GetComponentsInChildren<Collider>(true, state.colliders);
                for (int i = state.colliders.Count - 1; i >= 0; i--)
                    if (state.colliders[i].GetComponentInParent<RagdollHand>() != model) state.colliders.RemoveAt(i);
            }
            Vector3 total = Vector3.zero;
            // A pose target must remain outside the panel even when the avatar hand
            // is kinematic, an IK/mover overwrites its pose, or physics is paused.
            var roots = DirectTouchSurfaces.Roots;
            for (int r = 0; r < roots.Count; r++)
            {
                var root = roots[r];
                var rect = root as RectTransform;
                if (rect == null || !root.gameObject.activeInHierarchy) continue;
                Vector3 planePoint = rect.TransformPoint(rect.rect.center);
                Vector3 normal = root.forward;
                if (Vector3.Dot(Player.local.head.transform.position - planePoint, normal) < 0) normal = -normal;
                if (Vector3.Dot(tracked.grip.transform.position - planePoint, normal) > .35f) continue;
                // Reject hands beside the panel before graphic scans or ClosestPoint queries.
                Vector3 localGrip = rect.InverseTransformPoint(tracked.grip.transform.position);
                Vector3 scale = rect.lossyScale;
                if (!HandPanelConstraintMath.NearRectangle(localGrip, rect.rect.xMin, rect.rect.xMax,
                    rect.rect.yMin, rect.rect.yMax, .2f / Mathf.Abs(scale.x), .2f / Mathf.Abs(scale.y))) continue;
                Vector3 correction = Vector3.zero;
                Vector3 actualCorrection = Vector3.zero;
                var targetGrip = tracked.grip.transform;
                var modelGrip = model.grip;
                Vector3 index = model.fingerIndex?.tip != null
                    ? targetGrip.TransformPoint(modelGrip.InverseTransformPoint(model.fingerIndex.tip.position))
                    : targetGrip.position;
                if (DirectTouchSurfaces.VisualPlane(root, index, out Vector3 visualPoint, out Vector3 visualNormal))
                { planePoint = visualPoint; normal = visualNormal; }
                Consider(index, .009f, rect, planePoint, normal, ref correction);
                if (model.fingerIndex?.tip != null)
                    Consider(model.fingerIndex.tip.position, .009f, rect, planePoint, normal, ref actualCorrection);
                Consider(targetGrip.position, .025f, rect, planePoint, normal, ref correction);
                Quaternion targetToModel = modelGrip.rotation * Quaternion.Inverse(targetGrip.rotation);
                Vector3 supportDirection = targetToModel * -normal;
                foreach (var collider in state.colliders)
                {
                    if (collider == null || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy) continue;
                    Vector3 support = collider.ClosestPoint(collider.bounds.center + supportDirection * 10f);
                    Vector3 actualSupport = collider.ClosestPoint(collider.bounds.center - normal * 10f);
                    Consider(actualSupport, 0, rect, planePoint, normal, ref actualCorrection);
                    Vector3 predicted = targetGrip.TransformPoint(modelGrip.InverseTransformPoint(support));
                    Consider(predicted, 0, rect, planePoint, normal, ref correction);
                }
                // The joint-driven avatar body can penetrate even with a constrained XR target.
                // Correct that body too, without changing its kinematic or collision-layer state.
                if (actualCorrection.sqrMagnitude >= .00000001f && model.physicBody != null)
                {
                    var body = model.physicBody;
                    body.Teleport(body.transform.position + actualCorrection, body.transform.rotation);
                    if (!body.isKinematic)
                        body.velocity = HandPanelConstraintMath.StopInwardVelocity(body.velocity, normal);
                }
                if (correction.sqrMagnitude < .00000001f) continue;
                tracked.transform.position += correction;
                total += correction;
                Vector3 stoppedIndex = index + correction;
                Vector3 local = rect.InverseTransformPoint(stoppedIndex);
                if (Inside(rect, local) && Vector3.Dot(stoppedIndex - planePoint, normal) <= .03f)
                {
                    Vector3 contact = stoppedIndex - normal * Vector3.Dot(stoppedIndex - planePoint, normal);
                    var canvas = root.GetComponent<Canvas>();
                    if (canvas != null) DirectTouchSurfaces.RecordContact(tracked.side, canvas, contact);
                }
                if (Time.unscaledTime - state.lastPulse >= .1f)
                {
                    state.lastPulse = Time.unscaledTime;
                    DirectTouchSurfaces.Pulse(tracked.side);
                }
            }
            if (total.sqrMagnitude > .00000001f && GestureScript.DebugLog && Time.unscaledTime - state.lastDiagnostic >= 2)
            {
                state.lastDiagnostic = Time.unscaledTime;
                Debug.Log($"[GestureControllers] Constrained {tracked.side} hand by {total.magnitude:F3} m; avatar state={model.ragdoll.state}; surfaces={DirectTouchSurfaces.Roots.Count}.");
            }
        }
        private static bool Inside(RectTransform rect, Vector3 local)
            => HandPanelConstraintMath.Inside(local, rect.rect.xMin, rect.rect.xMax, rect.rect.yMin, rect.rect.yMax);
        private static void Consider(Vector3 point, float radius, RectTransform rect, Vector3 planePoint, Vector3 normal, ref Vector3 best)
        {
            if (float.IsNaN(point.x) || float.IsNaN(point.y) || float.IsNaN(point.z) ||
                float.IsInfinity(point.x) || float.IsInfinity(point.y) || float.IsInfinity(point.z)) return;
            if (!Inside(rect, rect.InverseTransformPoint(point))) return;
            Vector3 correction = HandPanelConstraintMath.Correction(point, planePoint, normal, radius);
            if (correction.sqrMagnitude > best.sqrMagnitude) best = correction;
        }
    }

    [HarmonyPatch]
    internal static class TrackedHandPanelConstraint
    {
        [HarmonyTargetMethod]
        private static MethodBase TargetMethod()
            => AccessTools.Method(AccessTools.TypeByName("UnityEngine.SpatialTracking.TrackedPoseDriver"), "SetLocalTransform");
        [HarmonyPostfix]
        private static void Postfix(Component __instance)
        {
            if (DirectTouchSurfaces.Roots.Count != 0 && __instance is Behaviour tracker && tracker.isActiveAndEnabled)
                HandPanelConstraint.Apply(__instance.GetComponent<PlayerHand>());
        }
    }
}
