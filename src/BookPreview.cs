using System;
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace ImmersiveGestures
{
    // Native geometry and materials only: no item behaviours or colliders.
    internal sealed class BookPreview
    {
        internal const string Address = "Bas.Item.Prop.Book_01";
        private readonly GameObject root;
        private GameObject asset;
        private bool disposed;
        private static bool ShouldCopyVisual(bool enabled, UnityEngine.Rendering.ShadowCastingMode shadows, bool excludedLod)
            => enabled && shadows != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly && !excludedLod;
        internal BookPreview(Transform parent)
        {
            root = new GameObject("Gesture native book preview");
            root.transform.SetParent(parent, false); root.SetActive(false);
            try { Catalog.LoadAssetAsync<GameObject>(Address, Loaded, "GestureControllers book preview"); }
            catch (Exception error) { Debug.LogError("[ImmersiveGestures] Could not load native book: " + error); }
        }
        private void Loaded(GameObject prefab)
        {
            if (disposed || !root) { if (prefab) Catalog.ReleaseAsset(prefab); return; }
            if (!prefab) { Debug.LogError("[ImmersiveGestures] Native book asset is unavailable: " + Address); return; }
            asset = prefab;
            var copies = new Dictionary<Transform, Transform>();
            var model = new GameObject("Native book visuals").transform;
            model.SetParent(root.transform, false);
            model.gameObject.layer = prefab.layer;
            model.localScale = prefab.transform.localScale;
            copies[prefab.transform] = model;
            var excluded = new HashSet<Renderer>();
            foreach (var group in prefab.GetComponentsInChildren<LODGroup>(true))
            {
                var levels = group.GetLODs();
                for (int level = 1; level < levels.Length; level++)
                    foreach (var renderer in levels[level].renderers) if (renderer) excluded.Add(renderer);
                if (levels.Length > 0) foreach (var renderer in levels[0].renderers) excluded.Remove(renderer);
            }
            int count = 0;
            Bounds bounds = default;
            var properties = new MaterialPropertyBlock();
            foreach (var source in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = source.GetComponent<MeshRenderer>();
                if (!source.sharedMesh || !renderer || !ShouldCopyVisual(renderer.enabled, renderer.shadowCastingMode, excluded.Contains(renderer))) continue;
                var target = CopyTransform(source.transform, prefab.transform, copies);
                target.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                var visual = target.gameObject.AddComponent<MeshRenderer>();
                var nativeMaterials = renderer.sharedMaterials;
                visual.sharedMaterials = nativeMaterials;
                visual.additionalVertexStreams = renderer.additionalVertexStreams;
                visual.shadowCastingMode = renderer.shadowCastingMode;
                visual.receiveShadows = renderer.receiveShadows;
                visual.renderingLayerMask = renderer.renderingLayerMask;
                visual.lightProbeUsage = renderer.lightProbeUsage;
                visual.reflectionProbeUsage = renderer.reflectionProbeUsage;
                properties.Clear(); renderer.GetPropertyBlock(properties);
                if (!properties.isEmpty) visual.SetPropertyBlock(properties);
                for (int material = 0; material < nativeMaterials.Length; material++)
                {
                    properties.Clear(); renderer.GetPropertyBlock(properties, material);
                    if (!properties.isEmpty) visual.SetPropertyBlock(properties, material);
                }
                count++;
                Bounds meshBounds = source.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = meshBounds.center + Vector3.Scale(meshBounds.extents,
                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    point = root.transform.InverseTransformPoint(target.TransformPoint(point));
                    if (count == 1 && corner == 0) bounds = new Bounds(point, Vector3.zero);
                    else bounds.Encapsulate(point);
                }
            }
            if (count > 0)
            {
                // Native item axes need not match the horizontal gesture plane.
                Vector3 size = bounds.size;
                int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
                int length = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
                if (length != thin)
                {
                    Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
                    Quaternion alignment = Quaternion.Inverse(Quaternion.LookRotation(axes[length], axes[thin]));
                    model.localRotation = alignment;
                    model.localPosition = -(alignment * bounds.center);
                }
            }
            if (count == 0) { root.SetActive(false); Debug.LogError("[ImmersiveGestures] Native book has no usable static mesh: " + Address); }
        }
        private Transform CopyTransform(Transform source, Transform sourceRoot, Dictionary<Transform, Transform> copies)
        {
            if (copies.TryGetValue(source, out var existing)) return existing;
            var parent = CopyTransform(source.parent, sourceRoot, copies);
            var target = new GameObject(source.name).transform;
            target.SetParent(parent, false);
            target.gameObject.layer = source.gameObject.layer;
            target.localPosition = source.localPosition; target.localRotation = source.localRotation; target.localScale = source.localScale;
            target.gameObject.SetActive(source.gameObject.activeSelf);
            copies.Add(source, target); return target;
        }
        internal void Show(Vector3 position, Vector3 forward, float scale)
        {
            if (disposed) return;
            forward = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            root.transform.localScale = Vector3.one * scale;
            root.SetActive(true);
        }
        internal void Hide() { if (!disposed) root.SetActive(false); }
        internal void Dispose()
        {
            if (disposed) return;
            disposed = true; root.SetActive(false); UnityEngine.Object.Destroy(root);
            if (asset) Catalog.ReleaseAsset(asset);
            asset = null;
        }
    }
}
