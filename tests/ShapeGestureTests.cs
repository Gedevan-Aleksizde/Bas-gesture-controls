using System;
using System.Collections.Generic;
using System.Linq;
using ImmersiveGestures;

internal static partial class GestureTests
{
    private static V3[] DrawShape(string pattern, float scale, V3 offset, bool uneven = false, bool noise = false)
    {
        var trace = new FreeformTrace(); V3 previous = default; bool first = true;
        foreach (char node in pattern)
        {
            V3 target = PatternTrace.Node(node - '0') * scale + offset;
            int segments = first ? 1 : uneven ? (node % 7 + 2) * 2 : 8;
            V3 start = first ? target : previous;
            for (int i = 1; i <= segments; i++)
            {
                V3 p = start + (target - start) * (i / (float)segments);
                if (noise && i < segments) p += new V3((float)Math.Sin(i * 1.7) * .001f * scale, (float)Math.Cos(i) * .001f * scale, .002f * scale);
                trace.Step(p, true, .005f);
            }
            previous = target; first = false;
        }
        Check(trace.Accepting, "Freeform trail must remain visible at any drawing position and size");
        V3[] result = trace.Step(default, false, .13f);
        Check(!trace.Active && !trace.Accepting, "Commit must clear active tracing and trail");
        return result;
    }

    private static void ShapeTests()
    {
        Test("Practice previews unsaved patterns and signs without editing live bindings", () =>
        {
            var live = new SpellBindings();
            var original = live.Get("Fire");
            original.Sign = 1; original.Pattern = "123";
            var edit = original.Copy();
            edit.Sign = 7; edit.Pattern = "789";
            var ids = new[] { "Fire" };
            var preview = live.Preview(edit);
            Check(preview.Match(null, 7, ids) == "Fire" && preview.Match("789", -1, ids) == "Fire", "Draft not recognized");
            preview.Get("Fire").Sign = 3;
            Check(edit.Sign == 7 && original.Sign == 1 && original.Pattern == "123", "Practice modified the draft or live spell");
            var grab = live.Get("$TKGrab");
            var rule = grab.Copy();
            rule.Sign = 12; rule.ExtendedSign = 1; rule.FingerRulesConfigured = true;
            var tk = live.Preview(rule);
            Check(tk.Get("$TKGrab").Sign == 12 && tk.Get("$TKGrab").ExtendedSign == 1, "Missing draft finger rules");
            tk.Get("Fire").Pattern = "";
            Check(original.Pattern == "123" && !ReferenceEquals(grab, tk.Get("$TKGrab")), "Practice shared live objects");
        });
        Test("Untracked controller buttons work even when estimated curls do not form a point", () =>
        {
            var hand = Hand(); hand.Index = hand.Middle = hand.Ring = hand.Little = .3f;
            Check(!hand.Point && PatternTrace.ControllerPointing(hand.Available, true, false), "A logical grip still depends on animated/estimated finger curls");
            Check(!PatternTrace.ControllerPointing(true, false, false) && !PatternTrace.ControllerPointing(true, true, true)
                && !PatternTrace.ControllerPointing(false, true, false), "Released grip, pressed trigger or occupied hand can draw");
        });
        Test("A custom wide Gravity gesture near eye height cannot be interrupted by book opening", () =>
        {
            var swipe = new SwipeGesture(); var trace = new FreeformTrace(); var arbitration = new SpellBookArbitration();
            var bindings = new SpellBindings(); bindings.Get("Gravity").Pattern = "9875315";
            bool nativeBookConflict = false;
            foreach (char node in bindings.Get("Gravity").Pattern)
            {
                V3 p = PatternTrace.Node(node - '0') * 2 + new V3(0, -.1f, .35f);
                var hand = Hand(p.X, p.Y, p.Z); hand.Middle = hand.Ring = hand.Little = .8f;
                BookAction bookAction = swipe.Step(hand, false, .1f, motionPosition: new V3(p.X * 2, p.Y, p.Z));
                nativeBookConflict |= bookAction == BookAction.Open;
                Check(arbitration.Filter(bookAction, true, false) == BookAction.None, "Book opens in the middle of the spell stroke");
                trace.Step(p, true, .1f);
            }
            Check(nativeBookConflict, "Test must reproduce the actual overlap with the book gesture");
            string selected = bindings.MatchShape(trace.Step(default, false, .13f), new[] { "Gravity" });
            Check(selected == "Gravity" && arbitration.Complete(false, selected != null) == BookAction.None, "Spell completion opens a book instead");
        });
        Test("Unmatched book strokes still open on release and cancelled strokes never open later", () =>
        {
            var arbitration = new SpellBookArbitration();
            Check(arbitration.Filter(BookAction.Open, true, false) == BookAction.None, "Competing book swipe opened early");
            Check(arbitration.Complete(true, false) == BookAction.None, "Other hand completed a pending book swipe");
            Check(arbitration.Complete(false, false) == BookAction.Open, "Unmatched horizontal book swipe stopped working");
            Check(arbitration.Complete(false, false) == BookAction.None, "Book opening repeated");
            arbitration.Filter(BookAction.Open, true, false); arbitration.Cancel(false);
            Check(arbitration.Complete(false, false) == BookAction.None, "Cancelled stroke opened later");
            Check(arbitration.Filter(BookAction.Close, true, false) == BookAction.Close, "Book closing was delayed");
            Check(arbitration.Filter(BookAction.Open, false, false) == BookAction.Open, "Ordinary book-only opening was delayed");
        });
        Test("Freeform defaults match at multiple positions, sizes and drawing speeds", () =>
        {
            string[] ids = { "Fire", "Lightning", "Gravity", SpellBindings.SlowTime };
            var bindings = new SpellBindings();
            foreach (string id in ids) foreach (float size in new[] { .15f, .4f, 1f, 2.5f, 5f })
                {
                    V3[] shape = DrawShape(SpellBindings.Default(id).Pattern, size, new V3(.8f, -.9f, .45f), true);
                    Check(bindings.MatchShape(shape, ids) == id, "Wrong scaled/translated shape: " + id + " at " + size);
                }
        });
        Test("Freeform matching tolerates small hand tremor and preserves direction", () =>
        {
            var bindings = new SpellBindings(); string[] ids = { "Fire", "Lightning", "Gravity", SpellBindings.SlowTime };
            foreach (string id in ids)
                Check(bindings.MatchShape(DrawShape(SpellBindings.Default(id).Pattern, 1, default, true, true), ids) == id, "Tremor rejected " + id);
            string reverse = new string(SpellBindings.Default("Fire").Pattern.Reverse().ToArray());
            Check(bindings.MatchShape(DrawShape(reverse, 1, default), new[] { "Fire" }) == null, "Reversed shape selected Fire");
            var mirror = GestureShape.Template(SpellBindings.Default("Fire").Pattern).Select(p => new V3(-p.X, p.Y, 0)).ToArray();
            Check(bindings.MatchShape(mirror, new[] { "Fire" }) == null, "Mirrored shape selected Fire");
        });
        Test("Uniform normalization preserves aspect ratio rather than stretching shapes", () =>
        {
            var square = GestureShape.Template("71397");
            var wide = GestureShape.Normalize(new[] { new V3(-2, 1, 0), new V3(-2, -1, 0), new V3(2, -1, 0), new V3(2, 1, 0), new V3(-2, 1, 0) });
            Check(GestureShape.Error(square, wide) > GestureShape.MaximumError, "Nonuniform stretching made different shapes identical");
        });
        Test("Shape aliases and unavailable spells never select an arbitrary result", () =>
        {
            var bindings = new SpellBindings(); bindings.Get("A").Pattern = "12"; bindings.Get("B").Pattern = "23";
            var line = GestureShape.Template("13");
            Check(bindings.MatchShape(line, new[] { "A", "B" }) == null, "Indistinguishable lines chose an arbitrary spell");
            Check(bindings.MatchShape(line, new[] { "A" }) == "A", "Single available line did not match");
            Check(bindings.Assign(new SpellBinding { SpellId = "B", Pattern = "46" }, new[] { "A", "B" }), "Translated/scaled shape aliases could be assigned");
            Check(bindings.MatchShape(GestureShape.Template(SpellBindings.DefaultExamplePattern), new[] { "Gravity" }) == null, "Unavailable Fire selected");
        });
        Test("Freeform input ignores tiny motion, invalid coordinates and depth-only strokes", () =>
        {
            foreach (var points in new[] {
                new[] { new V3(0, 0, 0), new V3(.005f, .003f, 0) },
                new[] { new V3(0, 0, 0), new V3(0, 0, .3f) },
                new[] { new V3(0, 0, 0), new V3(.2f, .2f, 1) },
                new[] { new V3(0, 0, 0), new V3(float.NaN, .1f, 0) } })
            {
                var trace = new FreeformTrace(); foreach (V3 p in points) trace.Step(p, true, .1f);
                Check(trace.Step(default, false, .13f).Length == 0, "Invalid/tiny/depth stroke accepted");
            }
        });
        Test("Freeform release grace, timeout and reset control trail acceptance", () =>
        {
            var trace = new FreeformTrace(); trace.Step(new V3(0, 0, 0), true, .1f);
            trace.Step(new V3(.1f, .1f, 0), true, .1f); Check(trace.Accepting, "Missing live trail");
            Check(trace.Step(default, false, .1f) == null && trace.Active && !trace.Accepting, "Short gap committed or kept emitting");
            trace.Step(new V3(.2f, .1f, 0), true, .1f); Check(trace.Accepting, "Resume lost live trail");
            Check(trace.Step(default, false, .13f).Length == GestureShape.Samples, "Release did not normalize");
            for (int i = 0; i < 62; i++) trace.Step(new V3(i * .01f, 0, 0), true, .1f);
            Check(!trace.Accepting && trace.Step(default, false, .13f).Length == 0, "Expired stroke remained usable");
            trace.Step(default, true, .1f); trace.Reset(); Check(!trace.Active && !trace.Accepting, "Reset left trail active");
            trace.Step(default, true, .1f); trace.Step(default, true, .3f); Check(!trace.Active, "Stall preserved stroke");
            for (int i = 0; i < 32; i++)
            {
                trace.Step(new V3(i * .01f, 0, 0), true, .1f);
                trace.Step(default, false, .1f);
            }
            Check(trace.Step(default, false, .03f).Length == 0, "Brief gaps extended a stroke beyond its time limit");
        });
        Test("Freeform recordings can be saved as normalized nine-point templates", () =>
        {
            foreach (string id in new[] { "Fire", "Lightning", "Gravity", SpellBindings.SlowTime })
            {
                var shape = DrawShape(SpellBindings.Default(id).Pattern, .4f, new V3(-.4f, .3f, 0));
                string pattern = GestureShape.ToPattern(shape);
                Check(SpellBindings.ValidPattern(pattern) && pattern.Length >= 2, "Recording produced invalid nodes: " + id);
                Check(GestureShape.Error(shape, GestureShape.Template(pattern)) < GestureShape.MaximumError, "Saved nodes changed the recorded shape: " + id);
            }
        });
        Test("Legacy single points and sample overflow cannot select a normalized shape", () =>
        {
            var bindings = new SpellBindings(); bindings.Get("Legacy").Pattern = "1";
            Check(bindings.MatchShape(GestureShape.Template("12"), new[] { "Legacy" }) == null, "Single location became a usable line");
            var trace = new FreeformTrace();
            for (int i = 0; i < 2050; i++) trace.Step(new V3(i * .002f, 0, 0), true, .001f);
            Check(!trace.Accepting && trace.Step(default, false, .13f).Length == 0, "Oversized sample buffer retained usable stroke");
        });
        Test("Freeform matching remains stable at common VR frame rates", () =>
        {
            foreach (int rate in new[] { 72, 90, 120, 144 })
            {
                var trace = new FreeformTrace(); var template = GestureShape.Template(SpellBindings.DefaultExamplePattern);
                for (int i = 0; i < rate; i++)
                {
                    float at = i * (template.Length - 1f) / (rate - 1);
                    int left = (int)at, right = Math.Min(left + 1, template.Length - 1);
                    trace.Step((template[left] + (template[right] - template[left]) * (at - left)) * .2f, true, 1f / rate);
                }
                V3[] shape = null;
                while (shape == null) shape = trace.Step(default, false, 1f / rate);
                Check(new SpellBindings().MatchShape(shape, new[] { "Fire" }) == "Fire", "Recognition differs at " + rate);
            }
        });
    }
}
