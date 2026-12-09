using System;
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using UnityEngine.Rendering;

namespace ImmersiveGestures
{
    // Own every created material, and keep renderers hidden until a supported
    // textured URP shader is available. Never fall back to built-in Standard.
    internal sealed class PreviewMaterials : IDisposable
    {
        private sealed class Binding
        {
            internal Renderer Renderer;
            internal Texture Texture;
            internal Color Color;
            internal Material Material;
        }
        private readonly List<Binding> bindings = new List<Binding>();
        private Material template;
        private Shader addressable;
        private bool disposed;

        internal PreviewMaterials()
        {
            foreach (string name in new[] { "Universal Render Pipeline/Unlit", "SimpleUnLit" })
                if (SetShader(Shader.Find(name))) return;
            try { Catalog.LoadAssetAsync<Shader>("Shader.Urp.Unlit", Loaded, "ImmersiveGestures preview visuals"); }
            catch (Exception error) { Debug.LogError("[ImmersiveGestures] Could not load preview shader: " + error); }
        }

        private void Loaded(Shader shader)
        {
            if (disposed || !SetShader(shader))
            {
                if (shader) Catalog.ReleaseAsset(shader);
                if (!disposed) Debug.LogError("[ImmersiveGestures] No supported textured preview shader.");
                return;
            }
            addressable = shader;
        }

        private bool SetShader(Shader shader)
        {
            if (!shader || !shader.isSupported) return false;
            Material candidate = new Material(shader) { name = "Gesture preview opaque", renderQueue = (int)RenderQueue.Geometry };
            if (!candidate.HasProperty("_BaseMap") && !candidate.HasProperty("_MainTex"))
            {
                UnityEngine.Object.Destroy(candidate); return false;
            }
            Set(candidate, "_Surface", 0); Set(candidate, "_AlphaClip", 0);
            Set(candidate, "_ZWrite", 1); Set(candidate, "_ZTest", (int)CompareFunction.LessEqual);
            Set(candidate, "_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            Set(candidate, "_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            candidate.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            candidate.DisableKeyword("_ALPHATEST_ON");
            template = candidate;
            foreach (Binding binding in bindings) Apply(binding);
            return true;
        }

        private static void Set(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        internal void Bind(Renderer renderer, Texture texture, Color color)
        {
            renderer.enabled = false;
            var binding = new Binding { Renderer = renderer, Texture = texture, Color = color };
            bindings.Add(binding);
            if (template) Apply(binding);
        }

        private void Apply(Binding binding)
        {
            if (!binding.Renderer) return;
            binding.Material = new Material(template);
            foreach (string property in new[] { "_BaseMap", "_MainTex" })
                if (binding.Material.HasProperty(property)) binding.Material.SetTexture(property, binding.Texture);
            foreach (string property in new[] { "_BaseColor", "_Color" })
                if (binding.Material.HasProperty(property)) binding.Material.SetColor(property, binding.Color);
            binding.Renderer.sharedMaterial = binding.Material;
            binding.Renderer.enabled = true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (Binding binding in bindings)
                if (binding.Material) UnityEngine.Object.Destroy(binding.Material);
            bindings.Clear();
            if (template) UnityEngine.Object.Destroy(template);
            if (addressable) Catalog.ReleaseAsset(addressable);
        }
    }
}
