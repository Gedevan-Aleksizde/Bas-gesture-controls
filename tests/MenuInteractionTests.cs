using System;
using ImmersiveGestures;
using ThunderRoad;
using UnityEngine;
internal static class MenuInteractionTests
{
    private static int checks;
    private static void Check(bool ok, string text) { checks++; if (!ok) throw new Exception(text); }
    private static void Near(float actual, float expected, string text) => Check(Math.Abs(actual - expected) < .002f, text);
    private static int Main() { try { MenuRegression.Run(Check); TestExceptionalRelease(); TestHandPanelConstraint(); TestTouchFeedback(); TestRippleTiming(); TestRuntimeAvailability(); Console.WriteLine($"PASS {checks} menu interaction runtime assertions."); return 0; } catch (Exception error) { Console.Error.WriteLine(error); return 1; } }
    private static void TestExceptionalRelease()
    {
        var type = typeof(MenubookTouch);
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        var target = new GameObject();
        foreach (string field in new[] { "pressed", "dragging", "hovered" }) type.GetField(field, flags).SetValue(null, target);
        type.GetField("data", flags).SetValue(null, new ThunderRoad.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
        UnityEngine.EventSystems.ExecuteEvents.observe = (go, handler) => { if (handler == "end") throw new Exception("handler failure"); };
        try { MenubookTouch.Release(); }
        catch (Exception) { }
        finally { UnityEngine.EventSystems.ExecuteEvents.observe = null; }
        Check(target.events.Contains("up") && target.events.Contains("exit"), "Release completes remaining events after a drag handler throws");
        foreach (string field in new[] { "pressed", "dragging", "hovered", "data" })
            Check(type.GetField(field, flags).GetValue(null) == null, "Exceptional release clears " + field);
    }
    private static void TestRuntimeAvailability()
    {
        Level.current = new Level(); Level.current.data.id = "Home";
        Player.local = new Player(); Player.currentCreature = new Creature(); PlayerControl.vrEnabled = true;
        UIPlayerMenu.instance = new UIPlayerMenu(); GestureScript.MenuInput = MenuInteraction.Touch;
        GestureRuntime.CanRun = false; Check(!MenubookTouch.Active, "Touch stops when the runtime loses player availability");
        GestureRuntime.CanRun = true; Check(MenubookTouch.Active, "Touch resumes in an available gameplay menu");
        GestureScript.MenuInput = MenuInteraction.Ray;
    }
    private static void TestHandPanelConstraint()
    {
        Check(HandPanelConstraintMath.NearRectangle(new Vector3 { x = .29f }, -.1f, .1f, -.2f, .2f, .2f, .2f), "nearby palm is retained by broad phase");
        Check(!HandPanelConstraintMath.NearRectangle(new Vector3 { x = .31f }, -.1f, .1f, -.2f, .2f, .2f, .2f), "distant hand skips graphic and collider queries");
        Check(HandPanelConstraintMath.NearRectangle(new Vector3 { x = 290 }, -100, 100, -200, 200, 200, 200), "scaled UI preserves world-space proximity margin");
        Check(!HandPanelConstraintMath.NearRectangle(new Vector3 { y = -.41f }, -.1f, .1f, -.2f, .2f, .2f, .2f), "hand below UI skips expensive work");
        var stoppedVelocity = HandPanelConstraintMath.StopInwardVelocity(new Vector3 { x = .1f, y = .2f, z = -2 }, Vector3.forward);
        Near(stoppedVelocity.z, 0, "physical hand cannot retain velocity through panel");
        Near(stoppedVelocity.x, .1f, "hand can slide horizontally along panel");
        Near(stoppedVelocity.y, .2f, "hand can slide vertically along panel");
        Near(HandPanelConstraintMath.StopInwardVelocity(new Vector3 { z = .4f }, Vector3.forward).z, .4f, "hand can retract freely");
        var plane = new Vector3 { z = .4f };
        var normal = Vector3.forward;
        Near(HandPanelConstraintMath.Correction(new Vector3 { z = .5f }, plane, normal, .006f).magnitude, 0, "hand in front is not shifted");
        foreach (float depth in new[] { .001f, .02f, .2f, .8f })
        {
            var tip = new Vector3 { x = .03f, y = .02f, z = .4f - depth };
            var stopped = tip + HandPanelConstraintMath.Correction(tip, plane, normal, .006f);
            Near(stopped.z, .408f, "one-frame crossing stops before the face");
            Near(stopped.x, tip.x, "constraint preserves horizontal position");
            Near(stopped.y, tip.y, "constraint preserves vertical position");
            for (int pass = 0; pass < 10; pass++)
                stopped += HandPanelConstraintMath.Correction(stopped, plane, normal, .006f);
            Near(stopped.z, .408f, "repeated late and before-render updates do not drift");
        }
        var sideways = new Vector3 { x = -1 };
        var behind = new Vector3 { x = .5f, y = .1f, z = -.2f };
        var corrected = behind + HandPanelConstraintMath.Correction(behind, new Vector3 { x = .3f }, sideways, .025f);
        Near(corrected.x, .273f, "rotated panel stops the wrist radius before the face");
        Near(corrected.y, behind.y, "rotated panel preserves tangent position");
        var visualStop = plane + HandPanelConstraintMath.Correction(plane, new Vector3 { z = .45f }, normal, .006f);
        Near(visualStop.z, .458f, "visible graphics plane differs from canvas origin");
        Check(HandPanelConstraintMath.Inside(Vector3.zero, -.1f, .1f, -.2f, .2f), "inside panel is constrained");
        Check(!HandPanelConstraintMath.Inside(new Vector3 { x = .11f }, -.1f, .1f, -.2f, .2f), "hand beside panel moves freely");
        Check(!HandPanelConstraintMath.Inside(new Vector3 { y = -.21f }, -.1f, .1f, -.2f, .2f), "hand below panel moves freely");
    }
    private static void TestTouchFeedback()
    {
        var target = new GameObject();
        var native = new UICustomisableButton { AcceptClicks = false }; target.parentComponent = native;
        using (var feedback = TouchActivationFeedback.Begin(target))
        {
            native.Click(); Check(!feedback.Confirmed, "native rejected click does not confirm ripple feedback");
            native.AcceptClicks = true; native.Click(); Check(feedback.Confirmed, "native accepted click confirms ripple feedback");
            Check(native.onPointerClick.ListenerCount == 1, "feedback listens only during dispatch");
        }
        Check(native.onPointerClick.ListenerCount == 0, "native feedback listener is removed after dispatch");
        var button = new UnityEngine.UI.Button(); target.parentComponent = button;
        using (var feedback = TouchActivationFeedback.Begin(target)) { Check(!feedback.Confirmed, "handler presence alone never confirms feedback"); button.onClick.Invoke(); Check(feedback.Confirmed, "standard accepted button event confirms feedback"); }
        Check(button.onClick.ListenerCount == 0, "button listener is removed");
        var toggle = new UnityEngine.UI.Toggle(); target.parentComponent = toggle;
        using (var feedback = TouchActivationFeedback.Begin(target)) { toggle.onValueChanged.Invoke(true); Check(feedback.Confirmed, "toggle value change confirms feedback"); }
        Check(toggle.onValueChanged.ListenerCount == 0, "toggle listener is removed");
        var slider = new UnityEngine.UI.Slider(); target.parentComponent = slider;
        using (var feedback = TouchActivationFeedback.Begin(target)) { slider.onValueChanged.Invoke(.5f); Check(feedback.Confirmed, "slider value change confirms feedback"); }
        Check(slider.onValueChanged.ListenerCount == 0, "slider listener is removed");
        target.parentComponent = new UnityEngine.UI.ScrollRect();
        using (var feedback = TouchActivationFeedback.Begin(target)) Check(!feedback.Confirmed, "scroll-only contact does not report a decision ripple");
    }
    private static void TestRippleTiming()
    {
        for (int ring = 0; ring < 2; ring++)
        {
            float lastRadius = 0, lastOpacity = 1;
            for (int step = 0; step <= 10; step++)
            {
                float t = ring * .08f + step * (TouchRippleTiming.Duration - ring * .08f) / 10;
                TouchRippleTiming.Sample(t, ring, out float radius, out float opacity);
                Check(radius >= lastRadius && radius <= .501f, "ripple expands within its bounds");
                Check(opacity <= lastOpacity + .0001f && opacity >= 0, "ripple fades without opacity spikes");
                lastRadius = radius; lastOpacity = opacity;
            }
            TouchRippleTiming.Sample(TouchRippleTiming.Duration + 1, ring, out _, out float faded);
            Near(faded, 0, "ripple is invisible after its lifetime");
        }
        TouchRippleTiming.Sample(0, 1, out _, out float delayed);
        Near(delayed, 0, "second ripple starts after a delay");
    }
}
namespace ImmersiveGestures { internal static class GestureRuntime { internal static bool CanRun = true; } }
