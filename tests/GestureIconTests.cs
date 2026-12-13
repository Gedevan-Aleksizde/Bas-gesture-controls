using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ImmersiveGestures;

internal static partial class GestureTests
{
    private static void IconTests()
    {
        Test("All 32 hand icons identify the five bent fingers with color and distinct geometry", () =>
        {
            for (int mask = 0; mask < 32; mask++)
            {
                var icon = GestureIconGeometry.Hand(mask);
                for (int finger = 1; finger <= 5; finger++)
                {
                    bool bent = (mask & (1 << (finger - 1))) != 0;
                    var strokes = icon.Where(p => p.Finger == finger).ToArray();
                    Check(strokes.Count(p => p.Kind == IconPrimitiveKind.Line && p.Tone == 3) == (bent ? 1 : 0), "Folded crease missing for finger " + finger);
                    Check(strokes.Any(p => p.Tone == (bent ? 2 : 0)), "Wrong finger state color");
                    IconPrimitive tip = strokes.Last(p => p.Kind == IconPrimitiveKind.Disc);
                    Check(bent ? tip.A.Y < 0 : tip.A.Y > 0, "Folded/extended fingertip position is wrong");
                }
            }
        });
        Test("Hand and gesture icon geometry stays within fixed language-independent bounds", () =>
        {
            var icons = Enumerable.Range(-1, 33).Select(mask => GestureIconGeometry.Hand(mask)).ToList();
            foreach (string pattern in new[] { "", "81238", "65138", "9875315", "98729", "7895153", "1475369", "75952", "123456789" }) icons.Add(GestureIconGeometry.Pattern(pattern));
            foreach (var icon in icons) foreach (var p in icon)
                {
                    Check(GestureShape.Finite(p.A.X) && GestureShape.Finite(p.A.Y), "Invalid icon vertex");
                    float radius = p.Kind == IconPrimitiveKind.Disc ? p.Width : p.Kind == IconPrimitiveKind.Line ? p.Width / 2 : 0;
                    Check(Math.Abs(p.A.X) + radius <= .5f && Math.Abs(p.A.Y) + radius <= .5f, "Icon exceeds its frame");
                    if (p.Kind == IconPrimitiveKind.Line) Check(Math.Abs(p.B.X) + radius <= .5f && Math.Abs(p.B.Y) + radius <= .5f, "Icon line exceeds its frame");
                }
        });
        Test("Finger hit regions match physical finger positions and unassigned differs from all-open", () =>
        {
            for (int finger = 1; finger <= 5; finger++)
            {
                V3 center = GestureIconGeometry.FingerCenter(finger), size = GestureIconGeometry.FingerSize(finger);
                Check(Math.Abs(center.X) + size.X / 2 <= .5f && Math.Abs(center.Y) + size.Y / 2 <= .5f, "Finger control exceeds editor");
                if (finger < 4) Check(center.X > GestureIconGeometry.FingerCenter(finger + 1).X, "Little-to-index numbering reversed");
            }
            Check(GestureIconGeometry.Hand(-1).Any(p => p.Kind == IconPrimitiveKind.Line && p.Finger < 0), "Unassigned hand lacks slash");
            Check(!GestureIconGeometry.Hand(0).Any(p => p.Kind == IconPrimitiveKind.Line && p.Finger < 0), "All-open looks unassigned");
        });
        Test("Gesture icons show path direction and a distinct starting node", () =>
        {
            var icon = GestureIconGeometry.Pattern("81238");
            Check(icon.Count(p => p.Kind == IconPrimitiveKind.Line) == 12, "Each transition needs a shaft and two arrow wings");
            var start = icon.Last(p => p.Kind == IconPrimitiveKind.Disc);
            Check(start.A.X == 0 && start.A.Y > 0 && start.Width > .027f, "Start marker is not node 8");
        });
        // Render this exact production geometry for visual inspection outside VR.
        var preview = new List<object>();
        object[] Export(List<IconPrimitive> geometry) => geometry.Select(p => (object)new
        { kind = (int)p.Kind, ax = p.A.X, ay = p.A.Y, bx = p.B.X, by = p.B.Y, width = p.Width, tone = p.Tone }).ToArray();
        foreach (string id in new[] { "Fire", "Lightning", "Gravity", SpellBindings.SlowTime })
        {
            var binding = SpellBindings.Default(id);
            preview.Add(new { name = id, pattern = Export(GestureIconGeometry.Pattern(binding.Pattern)), hand = Export(GestureIconGeometry.Hand(binding.Sign)) });
        }
        foreach (int mask in new[] { -1, 0, 22, 15, 23, 31 })
            preview.Add(new { name = "Sign " + SpellBindings.SignText(mask), pattern = Export(GestureIconGeometry.Pattern("")), hand = Export(GestureIconGeometry.Hand(mask)) });
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "gesture-icon-preview.json"), JsonSerializer.Serialize(preview, new JsonSerializerOptions { IncludeFields = true }));
    }
}
