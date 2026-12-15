using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ImmersiveGestures
{
    internal sealed class GestureIconGraphic : MaskableGraphic
    {
        private List<IconPrimitive> primitives = new List<IconPrimitive>();
        private bool hasContent, isHand, mirrored;
        private int sign;
        private bool ruleHand;
        private int extended;
        internal void HandRules(int bent,int extension,bool mirror=false)
        {
            if(hasContent&&isHand&&ruleHand&&sign==bent&&extended==extension&&mirrored==mirror)return;
            hasContent=isHand=ruleHand=true;sign=bent;extended=extension;mirrored=mirror;
            primitives=GestureIconGeometry.HandRules(bent,extension,mirror);SetVerticesDirty();
        }
        private string path;
        internal void StartMarker()
        {
            primitives.Clear();
            GestureIconGeometry.AddStartMarker(primitives, default, .5f);
            SetVerticesDirty();
        }
        internal void Pattern(string pattern)
        {
            if (hasContent && !isHand && path == pattern) return;
            hasContent = true; isHand = false; ruleHand=false; path = pattern;
            primitives = GestureIconGeometry.Pattern(pattern); SetVerticesDirty();
        }
        internal void Hand(int mask, bool mirror = false)
        {
            if (hasContent && isHand && !ruleHand && sign == mask && mirrored == mirror) return;
            hasContent = isHand = true; ruleHand=false; sign = mask; mirrored = mirror;
            primitives = GestureIconGeometry.Hand(mask, mirror); SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect area = rectTransform.rect;
            float size = Mathf.Min(area.width, area.height);
            foreach (IconPrimitive p in primitives)
            {
                Color tint = p.Tone == GestureIconGeometry.CrossTone ? new Color(.88f, .04f, .06f)
                    : p.Tone == 0 ? new Color(.015f, .31f, .44f) : p.Tone == 1 ? new Color(.32f, .43f, .49f)
                    : p.Tone == 2 ? new Color(.68f, .25f, .025f) : new Color(.16f, .27f, .34f);
                tint *= color;
                Vector2 a = area.center + new Vector2(p.A.X, p.A.Y) * size;
                if (p.Kind == IconPrimitiveKind.Disc)
                {
                    int first = mesh.currentVertCount; mesh.AddVert(a, tint, Vector2.zero);
                    for (int i = 0; i <= 16; i++)
                    {
                        float angle = i * Mathf.PI * 2 / 16;
                        mesh.AddVert(a + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * p.Width * size, tint, Vector2.zero);
                        if (i > 0) mesh.AddTriangle(first, first + i, first + i + 1);
                    }
                }
                else
                {
                    Vector2 b = p.Kind == IconPrimitiveKind.Box ? a : area.center + new Vector2(p.B.X, p.B.Y) * size;
                    Vector2 offset = p.Kind == IconPrimitiveKind.Box ? new Vector2(p.B.X, p.B.Y) * size * .5f
                        : new Vector2(-(b - a).y, (b - a).x).normalized * p.Width * size * .5f;
                    int first = mesh.currentVertCount;
                    if (p.Kind == IconPrimitiveKind.Box)
                    {
                        mesh.AddVert(a + new Vector2(-offset.x, -offset.y), tint, Vector2.zero);
                        mesh.AddVert(a + new Vector2(-offset.x, offset.y), tint, Vector2.zero);
                        mesh.AddVert(a + offset, tint, Vector2.zero);
                        mesh.AddVert(a + new Vector2(offset.x, -offset.y), tint, Vector2.zero);
                    }
                    else
                    {
                        mesh.AddVert(a - offset, tint, Vector2.zero); mesh.AddVert(a + offset, tint, Vector2.zero);
                        mesh.AddVert(b + offset, tint, Vector2.zero); mesh.AddVert(b - offset, tint, Vector2.zero);
                    }
                    mesh.AddTriangle(first, first + 1, first + 2); mesh.AddTriangle(first, first + 2, first + 3);
                }
            }
        }
    }
}
