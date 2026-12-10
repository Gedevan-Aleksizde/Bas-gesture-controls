using ImmersiveGestures;
internal static partial class GestureTests
{
    private static void FixedGridTests()
    {
        Test("Guide remains available before the finger reaches the fixed plane",()=>{
            var trace=new FixedGridTrace();trace.Step(new V3(.3f,0,0),true,.01f);
            Check(trace.GuideReady&&!trace.Accepting,"Guide is hidden until the first node is reached");
            trace.Reset();Check(!trace.GuideReady,"Reset retained the guide");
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
