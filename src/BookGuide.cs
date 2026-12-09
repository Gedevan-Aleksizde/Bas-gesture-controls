using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImmersiveGestures
{
    // All points share the recognizer's horizontal head frame and scale.
    internal sealed class BookGuide : IDisposable
    {
        private readonly GameObject root;
        private readonly PreviewMaterials materials = new PreviewMaterials();
        private readonly LineRenderer[] closing = new LineRenderer[2];
        private readonly LineRenderer ready;
        private static readonly Color Amber = new Color(1f, .60f, .12f, 1);

        internal BookGuide(Transform parent)
        {
            root = new GameObject("Book gesture guidance");
            root.transform.SetParent(parent, false);
            root.SetActive(false);
            for (int i = 0; i < 2; i++)
            {
                closing[i] = MakeLine("Close book inward", Amber, .004f);
            }
            ready = MakeLine("Book preparation complete", Amber, .006f);
        }

        private LineRenderer MakeLine(string name, Color color, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.startWidth = line.endWidth = width;
            line.startColor = line.endColor = Color.white;
            line.numCapVertices = line.numCornerVertices = 3;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            materials.Bind(line, Texture2D.whiteTexture, color);
            return line;
        }

        internal void Show(HandSample left, HandSample right, BookGuidance guide, Transform head, Vector3 fallbackForward, float scale)
        {
            if (guide.Cue == BookCue.None) { Hide(); return; }
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = Vector3.ProjectOnPlane(fallbackForward, Vector3.up);
            root.transform.SetPositionAndRotation(head.position, Quaternion.LookRotation(forward, Vector3.up));
            root.transform.localScale = Vector3.one * scale;
            root.SetActive(true);
            if (guide.Cue == BookCue.Ready)
            {
                foreach (LineRenderer line in closing) line.positionCount = 0;
                Vector3 center = (Convert(left.Position) + Convert(right.Position)) * .5f + Vector3.up * .11f;
                Ring(ready, center, .035f);
            }
            else
            {
                ready.positionCount = 0;
                Arrow(closing[0], Convert(left.Position), Convert(guide.LeftTarget));
                Arrow(closing[1], Convert(right.Position), Convert(guide.RightTarget));
            }
        }

        private static Vector3 Convert(V3 v) => new Vector3(v.X, v.Y, v.Z);
        private static void Arrow(LineRenderer line, Vector3 from, Vector3 to)
        {
            Vector3 direction = (to - from).normalized;
            Vector3 side = Vector3.Cross(direction, Vector3.forward).normalized;
            if (side.sqrMagnitude < .1f) side = Vector3.right;
            float tip = Mathf.Min(.025f, (to - from).magnitude * .4f);
            line.positionCount = 5;
            line.SetPositions(new[] { from, to, to - direction * tip + side * tip * .5f, to, to - direction * tip - side * tip * .5f });
        }

        private static void Ring(LineRenderer line, Vector3 center, float radius)
        {
            line.positionCount = 33;
            for (int i = 0; i <= 32; i++)
            {
                float angle = i / 32f * Mathf.PI * 2;
                line.SetPosition(i, center + radius * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0));
            }
        }

        internal void Hide() => root.SetActive(false);
        public void Dispose() { materials.Dispose(); UnityEngine.Object.Destroy(root); }
    }
}
