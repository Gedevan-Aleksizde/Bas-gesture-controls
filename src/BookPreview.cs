using UnityEngine;

namespace ImmersiveGestures
{
    // A lightweight book prop with no collider, catalog entry or asset-bundle dependency.
    internal sealed class BookPreview
    {
        private readonly GameObject root;
        private readonly PreviewMaterials materials;
        private readonly Texture2D cover, pages;
        internal BookPreview(Transform parent)
        {
            root = new GameObject("Gesture book preview");
            root.transform.SetParent(parent, false);
            root.SetActive(false);
            materials = new PreviewMaterials();
            cover = MakeTexture(false);
            pages = MakeTexture(true);
            AddPart("Pages", Vector3.zero, new Vector3(.15f, .023f, .21f), pages);
            AddPart("Front cover", new Vector3(0, .016f, 0), new Vector3(.17f, .008f, .23f), cover);
            AddPart("Back cover", new Vector3(0, -.016f, 0), new Vector3(.17f, .008f, .23f), cover);
            AddPart("Spine", new Vector3(-.082f, 0, 0), new Vector3(.012f, .04f, .23f), cover);
        }
        private static Texture2D MakeTexture(bool paper)
        {
            var texture = new Texture2D(BookTexture.Size, BookTexture.Size, TextureFormat.RGBA32, true)
            {
                name = paper ? "Gesture paper edges" : "Gesture leather cover",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[BookTexture.Size * BookTexture.Size];
            for (int y = 0; y < BookTexture.Size; y++)
                for (int x = 0; x < BookTexture.Size; x++)
                {
                    V3 p = BookTexture.Pixel(paper, x, y);
                    pixels[y * BookTexture.Size + x] = new Color(p.X, p.Y, p.Z, 1);
                }
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }
        private void AddPart(string name, Vector3 position, Vector3 scale, Texture2D texture)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            Collider collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            materials.Bind(part.GetComponent<Renderer>(), texture, Color.white);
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
            materials.Dispose();
        }
    }
}
