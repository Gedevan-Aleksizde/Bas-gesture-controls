using System;
using System.Collections.Generic;

namespace ImmersiveGestures
{
    public enum IconPrimitiveKind { Line, Disc, Box }
    public struct IconPrimitive
    {
        public IconPrimitiveKind Kind;
        public V3 A, B;
        public float Width;
        public int Tone, Finger;
    }

    // Unit-square geometry shared by list thumbnails and the editable hand.
    public static class GestureIconGeometry
    {
        public static List<IconPrimitive> HandRules(int bent,int extended,bool mirror=false)
        {
            if(bent==0&&extended==0)return Hand(-1,mirror);
            var result=Hand(bent,mirror);
            if(bent<0)return result;
            for(int i=0;i<result.Count;i++) {
                var p=result[i];
                if(p.Finger>0 && ((bent|extended)&(1<<(p.Finger-1)))==0){p.Tone=1;result[i]=p;}
            }
            return result;
        }
        private static void Line(List<IconPrimitive> result, V3 a, V3 b, float width, int tone, int finger = -1)
        { result.Add(new IconPrimitive { Kind = IconPrimitiveKind.Line, A = a, B = b, Width = width, Tone = tone, Finger = finger }); }
        private static void Disc(List<IconPrimitive> result, V3 center, float radius, int tone, int finger = -1)
        { result.Add(new IconPrimitive { Kind = IconPrimitiveKind.Disc, A = center, Width = radius, Tone = tone, Finger = finger }); }

        public static List<IconPrimitive> Pattern(string pattern)
        {
            var result = new List<IconPrimitive>();
            if (string.IsNullOrEmpty(pattern)) { Cross(result); return result; }
            for (int i = 1; i <= 9; i++)
                Disc(result, PatternTrace.Node(i) * 3.1f, .027f, 1);
            V3? start = null;
            for (int i = 0; i + 1 < pattern.Length; i++)
            {
                int from = pattern[i] - '0', to = pattern[i + 1] - '0';
                if (from < 1 || from > 9 || to < 1 || to > 9 || from == to) continue;
                V3 a = PatternTrace.Node(from) * 3.1f, b = PatternTrace.Node(to) * 3.1f;
                V3 direction = (b - a).Normalized, normal = new V3(-direction.Y, direction.X, 0);
                if (pattern.IndexOf(new string(new[] { pattern[i + 1], pattern[i] }), StringComparison.Ordinal) >= 0)
                { a += normal * .015f; b += normal * .015f; }
                V3 tip = b - direction * .06f;
                V3 tail = a + direction * (start.HasValue ? .045f : .105f);
                if (!start.HasValue) start = tail;
                Line(result, tail, tip, .025f, 0);
                Line(result, tip, tip - direction * .09f + normal * .045f, .025f, 0);
                Line(result, tip, tip - direction * .09f - normal * .045f, .025f, 0);
            }
            if (start.HasValue) AddStartMarker(result, start.Value, .055f);
            return result;
        }

        internal static void AddStartMarker(List<IconPrimitive> result, V3 center, float radius)
        {
            Disc(result, center, radius, 0);
        }

        public static List<IconPrimitive> Hand(int mask, bool mirror = false)
        {
            var result = new List<IconPrimitive>();
            result.Add(new IconPrimitive { Kind = IconPrimitiveKind.Box, A = new V3(0, -.16f, 0), B = new V3(.43f, .34f, 0), Tone = 3, Finger = -1 });
            result.Add(new IconPrimitive { Kind = IconPrimitiveKind.Box, A = new V3(.015f, -.36f, 0), B = new V3(.27f, .12f, 0), Tone = 3, Finger = -1 });
            for (int finger = 1; finger <= 5; finger++)
            {
                bool bent = mask >= 0 && (mask & (1 << (finger - 1))) != 0;
                int tone = mask < 0 ? 1 : bent ? 2 : 0;
                V3 a, joint, tip;
                if (finger == 5)
                {
                    a = new V3(-.19f, -.21f, 0);
                    joint = bent ? new V3(-.20f, -.09f, 0) : new V3(-.33f, -.05f, 0);
                    tip = bent ? new V3(-.06f, -.16f, 0) : new V3(-.42f, .035f, 0);
                }
                else
                {
                    float x = finger == 1 ? .18f : finger == 2 ? .06f : finger == 3 ? -.06f : -.18f;
                    float length = finger == 1 ? .25f : finger == 2 ? .37f : finger == 3 ? .43f : .34f;
                    a = new V3(x, -.025f, 0);
                    joint = new V3(x, bent ? .075f : length * .53f, 0);
                    tip = bent ? new V3(x + .025f, -.11f, 0) : new V3(x, length, 0);
                }
                Line(result, a, joint, .075f, tone, finger); Line(result, joint, tip, .065f, tone, finger);
                Disc(result, joint, .0375f, tone, finger); Disc(result, tip, .0325f, tone, finger);
                // A dark crease marks folded fingers independently of color.
                if (bent) Line(result, joint + new V3(-.026f, -.02f, 0), joint + new V3(.026f, -.02f, 0), .012f, 3, finger);
            }
            if (mask < 0) Cross(result);
            if (mirror)
                for (int i = 0; i < result.Count; i++)
                {
                    var p = result[i]; p.A.X = -p.A.X;
                    if (p.Kind == IconPrimitiveKind.Line) p.B.X = -p.B.X;
                    result[i] = p;
                }
            return result;
        }

        public static V3 FingerCenter(int finger) => finger == 5 ? new V3(-.35f, -.10f, 0)
            : new V3(finger == 1 ? .18f : finger == 2 ? .06f : finger == 3 ? -.06f : -.18f, .16f, 0);
        public static V3 FingerSize(int finger) => finger == 5 ? new V3(.23f, .30f, 0) : new V3(.115f, .62f, 0);
        public const int CrossTone = 4;
        private static void Cross(List<IconPrimitive> result)
        {
            Line(result, new V3(-.22f, -.30f, 0), new V3(.22f, .30f, 0), .12f, CrossTone);
            Line(result, new V3(-.22f, .30f, 0), new V3(.22f, -.30f, 0), .12f, CrossTone);
        }
    }
}
