using UnityEngine;

namespace ImmersiveGestures
{
    // A lightweight book prop with no collider, catalog entry or asset-bundle dependency.
    internal sealed class BookPreview
    {
        private readonly GameObject root;
        private readonly Material cover, pages;
        internal BookPreview(Transform parent)
        {
            root = new GameObject("Gesture book preview");
            root.transform.SetParent(parent, false);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            cover = new Material(shader) { color = new Color(.18f, .07f, .035f) };
            pages = new Material(shader) { color = new Color(.85f, .78f, .60f) };
            AddPart("Pages", Vector3.zero, new Vector3(.15f, .023f, .21f), pages);
            AddPart("Front cover", new Vector3(0, .016f, 0), new Vector3(.17f, .008f, .23f), cover);
            AddPart("Back cover", new Vector3(0, -.016f, 0), new Vector3(.17f, .008f, .23f), cover);
            AddPart("Spine", new Vector3(-.082f, 0, 0), new Vector3(.012f, .04f, .23f), cover);
        }
        private void AddPart(string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Collider collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }
        internal void Show(Vector3 position, Vector3 forward, float scale)
        {
            root.SetActive(true);
            forward = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            root.transform.localScale = Vector3.one * scale;
        }
        internal void Hide() => root.SetActive(false);
        internal void Dispose()
        {
            Object.Destroy(root); Object.Destroy(cover); Object.Destroy(pages);
        }
    }
}
