using ImmersiveGestures;
internal static partial class GestureTests
{
    private static void FixedGridTests()
    {
        Test("Touch approach blocks gesture input until its pose is released", () =>
        {
            var gate = new GestureRearmGate();
            Check(gate.Step(false, true), "Normal gesture was blocked");
            Check(!gate.Step(true, true) && gate.NeedsRelease, "UI approach did not block input");
            for (int i = 0; i < 120; i++) Check(!gate.Step(false, true), "Held pointing pose restarted after tapping");
            Check(!gate.Step(false, false) && !gate.NeedsRelease, "Pose release failed to rearm");
            Check(gate.Step(false, true), "New deliberate gesture did not resume");
        });
        Test("Releasing the pose while UI remains nearby does not bypass touch suppression", () =>
        {
            var gate = new GestureRearmGate();
            Check(!gate.Step(true, false) && gate.NeedsRelease, "UI overlap rearmed input");
            Check(!gate.Step(true, true), "UI overlap accepted a new point");
            Check(!gate.Step(false, false) && gate.Step(false, true), "Input failed after leaving UI and releasing pose");
        });
        Test("Finger-centred input does not prepend the centre to default spells", () =>
        {
            foreach (string id in new[] { "Fire", "Lightning", "Gravity", SpellBindings.SlowTime })
            {
                var trace = new FixedGridTrace(true); trace.Step(default, true, .01f);
                Check(trace.GuideReady && trace.PointCount == 0, "Initial centre became a node");
                foreach (char digit in SpellBindings.Default(id).Pattern) trace.Step(FixedGridTrace.Node(digit - '0'), true, .05f);
                Check(new SpellBindings().Match(trace.Step(default, false, .13f), -1, new[] { id }) == id, "Finger-centred default failed: " + id);
            }
        });
        Test("Guide remains available before the finger reaches the fixed plane", () =>
        {
            var trace = new FixedGridTrace(); trace.Step(new V3(.3f, 0, 0), true, .01f);
            Check(trace.GuideReady && !trace.Accepting, "Guide is hidden until the first node is reached");
            trace.Reset(); Check(!trace.GuideReady, "Reset retained the guide");
        });
        Test("Leaving the play grid discards even a complete Fire pattern until release", () =>
        {
            foreach (var exit in new[] { new V3(-.21f,0,0), new V3(0,.21f,0), new V3(0,0,-.11f) })
            {
                var trace = new FixedGridTrace(true);
                trace.Step(default, true, .01f);
                string pattern = SpellBindings.Default("Fire").Pattern;
                foreach (char digit in pattern)
                    trace.Step(FixedGridTrace.Node(digit - '0'), true, .05f);
                Check(trace.PointCount == pattern.Length && trace.PointCount >= 2, "Fire setup failed");
                Check(trace.Step(exit, true, .01f) == null && trace.AwaitingRelease && !trace.GuideReady
                    && !trace.Accepting && trace.PointCount == 0 && trace.Points.Count == 0, "Cancelled input retained feedback");
                trace.Step(default, true, .01f);
                Check(!trace.Active && trace.Step(default, false, .15f) == null, "Cancelled Fire was selected on release");
            }
        });
        Test("Fixed grid is 25 centimetres square", () =>
        {
            Check((FixedGridTrace.Node(3) - FixedGridTrace.Node(1)).Length == .25f, "Wrong grid width");
            Check((FixedGridTrace.Node(7) - FixedGridTrace.Node(1)).Length == .25f, "Wrong grid height");
        });
        Test("Fixed grid selects all default patterns without normalizing size", () =>
        {
            foreach (string id in new[] { "Fire", "Lightning", "Gravity", SpellBindings.SlowTime })
            {
                var trace = new FixedGridTrace(); foreach (char c in SpellBindings.Default(id).Pattern) trace.Step(FixedGridTrace.Node(c - '0'), true, .05f);
                var pattern = trace.Step(default, false, .13f);
                Check(new SpellBindings().Match(pattern, -1, new[] { id }) == id, "Fixed pattern did not select " + id);
            }
        });
        Test("A smaller gesture is not expanded to fill the fixed grid", () =>
        {
            var trace = new FixedGridTrace(); foreach (char c in SpellBindings.Default("Fire").Pattern) trace.Step(FixedGridTrace.Node(c - '0') * .4f, true, .05f);
            Check(new SpellBindings().Match(trace.Step(default, false, .13f), -1, new[] { "Fire" }) == null, "Small gesture was normalized");
        });
        Test("Fixed feedback adds a vertex at each crossed node and resets", () =>
        {
            var trace = new FixedGridTrace(); trace.Step(FixedGridTrace.Node(1), true, .05f); trace.Step(FixedGridTrace.Node(3), true, .05f);
            Check(trace.PointCount == 3 && trace.Points.Count == 4, "Fast movement missed intermediate node");
            Check(trace.Step(default, false, .13f) == "123" && trace.Points.Count == 0, "Fixed stroke did not clear after release");
        });
    }
}
