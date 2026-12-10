using ThunderRoad;
using UnityEngine;
namespace ImmersiveGestures
{
    public partial class GestureScript
    {
        [ModOptionCategory("Spell gestures", 5, "ImmersiveGesturesOptCat.SpellGestures")]
        [ModOption(name = "Pattern guide", nameLocalizationId = "ImmersiveGesturesOpt.PatternGuide", valueSourceName = nameof(EnabledValues), defaultValueIndex = 1, order = 6)]
        [ModOptionTooltip("A", "ImmersiveGesturesOpt.PatternGuide_desc")]
        public static bool PatternGuide = true;
    }
    public sealed partial class GestureRuntime
    {
        private readonly PatternGridGuide[] patternGuides = new PatternGridGuide[2];
        private void ShowPatternGuide(int index, bool show)
        {
            show &= GestureScript.PatternGuide;
            if (show && patternGuides[index] == null) patternGuides[index] = new PatternGridGuide(spellPlanes[index]);
            patternGuides[index]?.Show(show);
        }
    }
    internal sealed class PatternGridGuide
    {
        private readonly GameObject root;
        private readonly Material material;
        internal PatternGridGuide(Transform plane)
        {
            root = new GameObject("Spell nine-point guide"); root.transform.SetParent(plane, false);
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default"));
            material.color = new Color(.5f, 1f, .7f, 1);
            for (int n = 1; n <= 9; n++)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere); dot.transform.SetParent(root.transform, false);
                var p = FixedGridTrace.Node(n); dot.transform.localPosition = new Vector3(p.X, p.Y, p.Z);
                dot.transform.localScale = Vector3.one * .007f;
                var collider = dot.GetComponent<Collider>(); collider.enabled = false; Object.Destroy(collider);
                var renderer = dot.GetComponent<Renderer>(); renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
            }
        }
        internal void Show(bool show) { if (root.activeSelf != show) root.SetActive(show); }
        internal void Dispose() { Object.Destroy(root); Object.Destroy(material); }
    }
}
