using UnityEngine;
using UnityEngine.UI;

namespace ImmersiveGestures
{
    // Persistent contact feedback, separate from the accepted-click ripple.
    // This canvas has no raycaster or collider and cannot become a touch target.
    internal sealed class TouchContactPoint : MaskableGraphic
    {
        private static TouchContactPoint instance;
        private Transform surface;
        private Vector3 localPoint;
        private Quaternion relativeRotation;

        internal static void Show(Transform target, Vector3 point, Camera camera)
        {
            if (target == null || camera == null) { Hide(); return; }
            if (instance == null)
            {
                var root = new GameObject("GestureControllers Touch Contact", typeof(RectTransform), typeof(Canvas));
                root.layer = LayerMask.NameToLayer("UI");
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 32761;
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(.006f, .006f);
                instance = root.AddComponent<TouchContactPoint>();
                instance.raycastTarget = false;
                instance.maskable = false;
                instance.color = Color.white;
            }
            instance.GetComponent<Canvas>().worldCamera = camera;
            instance.surface = target;
            // Lift the marker towards the UI ray origin to avoid z fighting.
            Vector3 visiblePoint = point - camera.transform.forward * .0015f;
            instance.localPoint = target.InverseTransformPoint(visiblePoint);
            instance.relativeRotation = Quaternion.Inverse(target.rotation) * camera.transform.rotation;
            instance.transform.SetPositionAndRotation(visiblePoint, camera.transform.rotation);
            instance.gameObject.SetActive(true);
        }

        internal static void Hide()
        {
            if (instance != null) instance.gameObject.SetActive(false);
        }

        internal static void Clear()
        {
            if (instance == null) return;
            instance.gameObject.SetActive(false);
            Destroy(instance.gameObject);
            instance = null;
        }

        private void LateUpdate()
        {
            if (surface == null || !surface.gameObject.activeInHierarchy || !MenubookTouch.Active)
            { Hide(); return; }
            transform.SetPositionAndRotation(surface.TransformPoint(localPoint), surface.rotation * relativeRotation);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            const int segments = 32;
            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * .5f;
            mesh.AddVert(Vector3.zero, color, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * 2f * Mathf.PI / segments;
                mesh.AddVert(new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0), color, Vector2.zero);
                if (i > 0) mesh.AddTriangle(0, i, i + 1);
            }
        }
    }
}