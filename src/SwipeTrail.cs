using UnityEngine;
using UnityEngine.Rendering;

namespace ImmersiveGestures
{
    // Follow the selected menu hand's index fingertip, matching recognition.
    internal sealed class SwipeTrail
    {
        private readonly GameObject root;
        private readonly TrailRenderer renderer;
        private readonly Material material;
        private bool visible;

        internal SwipeTrail(Transform parent, string name = "Menu swipe fingertip trail", float lifetime = .35f)
        {
            root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.SetActive(false);
            renderer = root.AddComponent<TrailRenderer>();
            renderer.emitting = false;
            renderer.time = lifetime;
            renderer.minVertexDistance = .003f;
            renderer.numCapVertices = 3;
            renderer.numCornerVertices = 3;
            renderer.autodestruct = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.startColor = new Color(.2f, .8f, 1f, .9f);
            renderer.endColor = new Color(.2f, .8f, 1f, 0f);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color");
            if (!shader) throw new System.NotSupportedException("No shader available for swipe feedback.");
            material = new Material(shader);
            // Some URP shaders use a base-color property instead of vertex colors.
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(.2f, .8f, 1f, .9f));
            else material.color = new Color(.2f, .8f, 1f, .9f);
            renderer.sharedMaterial = material;
        }

        internal void Show(Vector3 fingertip, float scale)
        {
            root.transform.position = fingertip;
            renderer.startWidth = Mathf.Clamp(.008f * scale, .004f, .016f);
            renderer.endWidth = 0f;
            if (visible) return;
            root.SetActive(true);
            renderer.Clear();
            renderer.emitting = true;
            visible = true;
        }

        internal void Hide()
        {
            renderer.emitting = false;
            renderer.Clear();
            root.SetActive(false);
            visible = false;
        }

        internal void Dispose()
        {
            Object.Destroy(root);
            Object.Destroy(material);
        }
    }
}
