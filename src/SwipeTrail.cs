using UnityEngine;
using UnityEngine.Rendering;

namespace ImmersiveGestures
{
    // Explicit straight segments, independent of finger-sample history and time.
    internal sealed class SwipeTrail
    {
        private readonly GameObject root;
        private readonly LineRenderer renderer;
        private readonly Material material;
        private readonly bool tapered;

        internal SwipeTrail(Transform parent, string name = "Menu gesture line", bool spell = false)
        {
            tapered = spell;
            root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.SetActive(false);
            renderer = root.AddComponent<LineRenderer>();
            renderer.useWorldSpace = true;
            renderer.positionCount = 0;
            renderer.numCapVertices = 3;
            renderer.numCornerVertices = 3;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Color tint = spell ? new Color(.35f, 1f, .45f, .9f) : new Color(.2f, .8f, 1f, .9f);
            renderer.startColor = tint;
            renderer.endColor = spell ? new Color(tint.r, tint.g, tint.b, 0) : tint;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color");
            if (!shader) throw new System.NotSupportedException("No shader available for swipe feedback.");
            material = new Material(shader);
            // Some URP shaders use a base-color property instead of vertex colors.
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            else material.color = tint;
            renderer.sharedMaterial = material;
        }

        internal void Show(System.Collections.Generic.IReadOnlyList<V3> points, Transform frame, float scale, float coordinateScale = 1)
        {
            if (points == null || points.Count < 2) { Hide(); return; }
            renderer.startWidth = Mathf.Clamp(.008f * scale, .004f, .016f);
            renderer.endWidth = tapered ? 0f : renderer.startWidth * .5f;
            renderer.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++)
            {
                var point = new Vector3(points[i].X, points[i].Y, points[i].Z) * coordinateScale;
                renderer.SetPosition(i, frame ? frame.TransformPoint(point) : point);
            }
            if (!tapered && !root.activeSelf && TouchDiagnostics.SwipeEnabled)
                TouchDiagnostics.WriteSwipe($"[GestureControllers.Swipe] render name={root.name} enabled={renderer.enabled} points={points.Count} shader={material.shader.name} width={renderer.startWidth:F4} tipWidth={renderer.endWidth:F4}");
            root.SetActive(true);
        }

        internal void Hide()
        {
            renderer.positionCount = 0;
            root.SetActive(false);
        }

        internal void Dispose()
        {
            Object.Destroy(root);
            Object.Destroy(material);
        }
    }
}
