using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using UnityEngine.UI;

namespace ImmersiveGestures
{
    // A procedural UGUI graphic has no collider and never participates in UI picking.
    internal sealed class TouchRipple : MaskableGraphic
    {
        private static readonly List<TouchRipple> live = new List<TouchRipple>();
        private Transform surface;
        private Vector3 localPoint;
        private Quaternion relativeRotation;
        private float started;

        internal static void Play(Transform target, Vector3 point, Camera camera)
        {
            if (camera == null) return;
            var selectable = target == null ? null : target.GetComponentInParent<Selectable>();
            if (selectable != null && !selectable.IsInteractable()) return;
            var button = target == null ? null : target.GetComponentInParent<UICustomisableButton>();
            if (button != null && !button.IsInteractable) return;
            if (live.Count >= 12)
            {
                var oldest = live[0];
                live.RemoveAt(0);
                if (oldest != null) { oldest.gameObject.SetActive(false); Destroy(oldest.gameObject); }
            }
            var root = new GameObject("GestureControllers Touch Ripple", typeof(RectTransform), typeof(Canvas));
            root.layer = target == null ? LayerMask.NameToLayer("UI") : target.gameObject.layer;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32760;
            canvas.worldCamera = camera;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(.08f, .08f);
            root.transform.SetPositionAndRotation(point - camera.transform.forward * .002f, camera.transform.rotation);
            var ripple = root.AddComponent<TouchRipple>();
            ripple.raycastTarget = false;
            ripple.color = new Color(.65f, .9f, 1f, 1f);
            ripple.surface = target;
            ripple.localPoint = target == null ? Vector3.zero : target.InverseTransformPoint(root.transform.position);
            ripple.relativeRotation = target == null ? Quaternion.identity : Quaternion.Inverse(target.rotation) * root.transform.rotation;
            ripple.started = Time.unscaledTime;
            live.Add(ripple);
            ripple.SetVerticesDirty();
        }
        internal static void Clear()
        {
            if (live.Count == 0) return;
            foreach (var ripple in live.ToArray())
                if (ripple != null) { ripple.gameObject.SetActive(false); Destroy(ripple.gameObject); }
            live.Clear();
        }
        private void Update()
        {
            if (Time.unscaledTime - started >= TouchRippleTiming.Duration)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            if (surface != null)
                transform.SetPositionAndRotation(surface.TransformPoint(localPoint), surface.rotation * relativeRotation);
            SetVerticesDirty();
        }
        protected override void OnDestroy()
        {
            live.Remove(this);
            base.OnDestroy();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            const int segments = 64;
            float age = Time.unscaledTime - started;
            float diameter = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height);
            for (int ring = 0; ring < 2; ring++)
            {
                TouchRippleTiming.Sample(age, ring, out float fraction, out float opacity);
                if (opacity <= 0) continue;
                float outer = diameter * fraction;
                float inner = Mathf.Max(0, outer - .0012f);
                var tint = color; tint.a *= opacity;
                int first = mesh.currentVertCount;
                for (int segment = 0; segment <= segments; segment++)
                {
                    float angle = segment * 2 * Mathf.PI / segments;
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    mesh.AddVert(direction * outer, tint, Vector2.zero);
                    mesh.AddVert(direction * inner, tint, Vector2.zero);
                    if (segment == segments) continue;
                    int v = first + segment * 2;
                    mesh.AddTriangle(v, v + 2, v + 1);
                    mesh.AddTriangle(v + 1, v + 2, v + 3);
                }
            }
        }
    }
}
