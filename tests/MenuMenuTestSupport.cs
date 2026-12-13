using System;
using System.Collections.Generic;
using UnityEngine;
namespace HarmonyLib
{
    public class HarmonyPatch : Attribute { public HarmonyPatch(Type type, string method) { } }
    public class HarmonyPrefix : Attribute { }
    public class HarmonyPostfix : Attribute { }
}
namespace ThunderRoad
{
    public class PointerEventData : UnityEngine.EventSystems.PointerEventData { public GameObject current; public PointerEventData(UnityEngine.EventSystems.EventSystem e) : base(e) { } }
    public class PlayerHand { public Transform transform = new Transform(); public Transform grip = new Transform(); }
    public class UIPlayerMenu : Component { public ThunderRoad.Side handSide; public Vector3 handPoint; public Vector3 GetPlayerHandPoint() => handPoint; public static UIPlayerMenu instance; public bool IsShownToPlayer = true, IsPinned, IgnoreClose, AnimatedClose; public void ToggleMenu(bool show, bool animateHiding) { if (!IgnoreClose) { IsShownToPlayer = show; AnimatedClose = !show && animateHiding; } } }
    public class Pointer : Component
    {
        public static Side activeSide = Side.Right; public static Pointer left, right;
        public bool isPointingUI;
        public void StopPointing() { isPointingUI = false; PointerInputModule.local.Pointer = null; }
    }
    public class PointerInputModule : Component
    {
        public static PointerInputModule local;
        public bool Active;
        public Pointer Pointer;
        public Camera uiCamera = new Camera();
        public void ReleaseAll() { }
        public void Process() { }
    }
}
namespace UnityEngine.EventSystems
{
    public interface IPointerClickHandler { }
    public interface IDragHandler { }
    public class BaseRaycaster { public Camera eventCamera; }
    public struct RaycastResult { public Vector3 worldPosition; public GameObject gameObject; public float distance; public BaseRaycaster module; }
    public class PointerEventData
    {
        public PointerEventData(EventSystem e) { }
        public Vector2 position, pressPosition;
        public RaycastResult pointerCurrentRaycast, pointerPressRaycast;
        public GameObject pointerPress, pointerDrag;
    }
    public class EventSystem
    {
        public static EventSystem current;
        public Func<PointerEventData, RaycastResult> getHit;
        public Func<PointerEventData, IEnumerable<RaycastResult>> getHits;
        public void RaycastAll(PointerEventData data, List<RaycastResult> results) { if (getHits != null) { results.AddRange(getHits(data)); return; } var hit = getHit(data); if (hit.gameObject != null) results.Add(hit); }
    }
    public static class ExecuteEvents
    {
        public static string pointerDownHandler = "down", pointerUpHandler = "up", pointerEnterHandler = "enter", pointerExitHandler = "exit", pointerClickHandler = "click", endDragHandler = "end", beginDragHandler = "begin", dragHandler = "drag", initializePotentialDrag = "init";
        public static Action<GameObject, string> observe;
        public static bool Execute(GameObject go, PointerEventData data, string handler) { if (go == null) return false; go.events.Add(handler); if (handler == "click") { go.GetComponentInParent<ThunderRoad.UICustomisableButton>()?.Click(); go.GetComponentInParent<UnityEngine.UI.Button>()?.onClick.Invoke(); } observe?.Invoke(go, handler); return true; }
        public static GameObject ExecuteHierarchy(GameObject go, PointerEventData data, string handler) { Execute(go, data, handler); return go; }
        public static GameObject GetEventHandler<T>(GameObject go) => typeof(T) == typeof(IPointerClickHandler) ? go.nonClickable ? null : go.clickHandler ?? go : go;
    }
}

internal static class MenuRegression
{
    internal static void Run(Action<bool, string> check)
    {
        TestTouchPolicies(check);
        TestOffsets(check);
        TestSpeed(check);
        var menu = new ThunderRoad.UIPlayerMenu();
        ThunderRoad.UIPlayerMenu.instance = menu;
        ThunderRoad.Player.local = new ThunderRoad.Player();
        ThunderRoad.Player.local.head.transform.position = new Vector3 { y = 1.8f };
        ThunderRoad.Player.currentCreature = new ThunderRoad.Creature();
        ImmersiveGestures.GestureScript.MenuAnchorMode = ImmersiveGestures.MenuAnchor.Fixed;
        var pose = new ImmersiveGestures.MenubookPose();
        pose.UpdatePose(menu);
        check(Math.Abs(menu.transform.position.y - 1.5f) < .001f, "fixed menu at chest height");
        check(Math.Abs(Math.Abs(menu.transform.rotation.yaw) - 180) < .001f, "fixed menu faces the player instead of exposing its back");
        check(Math.Abs(menu.transform.position.z - .5f) < .001f, "fixed menu within arm reach");
        ThunderRoad.Player.local.head.transform.position = new Vector3 { x = 1, y = 2 };
        pose.UpdatePose(menu);
        check(menu.transform.position.x == 0, "fixed menu does not follow player movement");
        Vector3 anchor = menu.transform.position;
        ThunderRoad.Player.local.head.transform.position = anchor + new Vector3 { x = 1.999f };
        pose.UpdatePose(menu);
        check(menu.IsShownToPlayer, "fixed menu stays open below two meters");
        ThunderRoad.Player.local.head.transform.position = anchor + new Vector3 { x = 2 };
        menu.IgnoreClose = true;
        pose.UpdatePose(menu);
        check(menu.IsShownToPlayer && menu.transform.position.x == anchor.x, "opening menu retains the anchor when native Close is not yet accepted");
        menu.IgnoreClose = false;
        pose.UpdatePose(menu);
        check(!menu.IsShownToPlayer, "fixed menu closes at exactly two meters");
        check(menu.AnimatedClose, "distance closure uses the native animated path that plays the closing sound");
        ThunderRoad.Player.local.head.transform.position = new Vector3 { x = 4, y = 2 };
        menu.IsShownToPlayer = false; pose.UpdatePose(menu);
        menu.IsShownToPlayer = true; pose.UpdatePose(menu);
        check(menu.transform.position.x == 4, "reopen captures the new player location");
        ImmersiveGestures.GestureScript.MenuAnchorMode = ImmersiveGestures.MenuAnchor.Hand;
        menu.transform.position = Vector3.zero; pose.UpdatePose(menu);
        check(menu.transform.position.y == 0, "hand mode leaves native pose intact");
        check(menu.IsShownToPlayer, "hand mode does not close a distant menu");
        ImmersiveGestures.GestureScript.MenuAnchorMode = ImmersiveGestures.MenuAnchor.Fixed;
        menu.IsPinned = true; pose.UpdatePose(menu);
        check(menu.transform.position.y == 0, "stationary game menus retain their native anchor");
        check(menu.IsShownToPlayer, "game-pinned menus do not close by fixed-mode distance");
        menu.IsPinned = false;
        var module = new ThunderRoad.PointerInputModule();
        ThunderRoad.PointerInputModule.local = module;
        ThunderRoad.Pointer.right = new ThunderRoad.Pointer { isPointingUI = true };
        module.Pointer = ThunderRoad.Pointer.right;
        ImmersiveGestures.GestureScript.MenuInput = ImmersiveGestures.MenuInteraction.Touch;
        ImmersiveGestures.MenubookTouch.SyncInput();
        check(module.enabled && module.Active && !ThunderRoad.Pointer.right.isPointingUI, "touch takes over native input and stops the ray");
        var button = new GameObject(); button.parentComponent = new ThunderRoad.UICustomisableButton(); button.transform.parent = menu.transform;
        float distance = .04f;
        var events = new UnityEngine.EventSystems.EventSystem();
        UnityEngine.EventSystems.EventSystem.current = events;
        events.getHit = data => new UnityEngine.EventSystems.RaycastResult { gameObject = button, distance = distance, worldPosition = module.uiCamera.transform.position + module.uiCamera.transform.forward * distance, module = new UnityEngine.EventSystems.BaseRaycaster { eventCamera = module.uiCamera } };
        var cameraPosition = new Vector3 { x = 99 };
        module.uiCamera.transform.position = cameraPosition;
        int beforeRipple = ImmersiveGestures.TouchRipple.Count;
        ImmersiveGestures.MenubookTouch.Process(module);
        check(ImmersiveGestures.TouchRipple.Count == beforeRipple + 1, "initial contact produces one ripple");
        check(ImmersiveGestures.TouchContactPoint.Visible, "valid contact displays the touch point");
        check(button.events.FindAll(e => e == "click").Count == 1, "finger contact clicks without a trigger button");
        check(module.uiCamera.transform.position.x == 99, "touch restores the shared UI camera");
        for (int i = 0; i < 20; i++) ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.FindAll(e => e == "click").Count == 1, "held contact never repeats clicks");
        check(ImmersiveGestures.TouchRipple.Count == beforeRipple + 1, "held contact does not repeat the ripple");
        check(button.events.Contains("drag"), "contact supports native slider drag events");
        distance = .1f; ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.Contains("up") && button.events.Contains("end"), "leaving contact releases press and drag");
        check(!ImmersiveGestures.TouchContactPoint.Visible, "leaving the hit range hides the touch point");
        distance = .04f; ImmersiveGestures.MenubookTouch.Process(module);
        check(ImmersiveGestures.TouchRipple.Count == beforeRipple + 2, "new contact produces a new ripple");
        check(button.events.FindAll(e => e == "click").Count == 2, "lifting and touching again clicks once");
        ImmersiveGestures.GestureScript.MenuInput = ImmersiveGestures.MenuInteraction.Ray;
        ImmersiveGestures.MenubookTouch.SyncInput();
        check(!module.Active && !module.enabled, "ray mode releases custom input ownership");
        check(!ImmersiveGestures.TouchContactPoint.Visible, "ray mode hides the touch point");
        check(!ImmersiveGestures.MenubookTouchInput.Process(module), "no native process with a null pointer after mode switch");
        module.Pointer = new ThunderRoad.Pointer();
        check(ImmersiveGestures.MenubookTouchInput.Process(module), "native ray processing resumes with a valid pointer");
        ImmersiveGestures.GestureScript.MenuInput = ImmersiveGestures.MenuInteraction.Touch;
        ImmersiveGestures.MenubookTouch.SyncInput();
        button.events.Clear();
        var outside = new GameObject();
        events.getHit = data => new UnityEngine.EventSystems.RaycastResult { gameObject = outside, distance = .04f, module = new UnityEngine.EventSystems.BaseRaycaster { eventCamera = module.uiCamera } };
        ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.Count == 0 && outside.events.Count == 0, "touch does not activate UI outside the menu");
        events.getHit = data => new UnityEngine.EventSystems.RaycastResult { gameObject = button, distance = .04f, module = new UnityEngine.EventSystems.BaseRaycaster { eventCamera = module.uiCamera } };
        ThunderRoad.Player.currentCreature.handRight.grabbedHandle = new ThunderRoad.Handle();
        ThunderRoad.Player.currentCreature.handLeft.grabbedHandle = new ThunderRoad.Handle();
        ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.Count == 0, "occupied hands cannot tap the menu");
        ThunderRoad.Player.currentCreature.handLeft.grabbedHandle = null;
        ImmersiveGestures.GestureScript.TouchBothHands = true;
        ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.Contains("click"), "left index finger can operate the menu when both hands are enabled");
        menu.IsShownToPlayer = false; ImmersiveGestures.MenubookTouch.SyncInput();
        check(button.events.Contains("up") && !module.Active, "closing menu releases pending touch");
        menu.IsShownToPlayer = true; ImmersiveGestures.MenubookTouch.SyncInput();
        ThunderRoad.Player.currentCreature.handLeft.grabbedHandle = null;
        UnityEngine.EventSystems.ExecuteEvents.observe = (go, handler) =>
        {
            if (handler == "drag") check(module.uiCamera.transform.position.x != 99, "drag uses the finger camera pose before restoration");
        };
        ImmersiveGestures.MenubookTouch.Process(module);
        UnityEngine.EventSystems.ExecuteEvents.observe = null;
        ImmersiveGestures.MenubookTouch.Release();
        UnityEngine.EventSystems.ExecuteEvents.observe = (go, handler) =>
        {
            if (handler == "click") ImmersiveGestures.GestureScript.MenuInput = ImmersiveGestures.MenuInteraction.Ray;
        };
        ImmersiveGestures.MenubookTouch.Process(module);
        UnityEngine.EventSystems.ExecuteEvents.observe = null;
        check(button.events.FindAll(e => e == "up").Count >= 2, "a touch can switch interaction mode and release safely");
        ImmersiveGestures.MenubookTouch.SyncInput();
        ImmersiveGestures.MenubookTouch.Shutdown();
        check(!module.Active && !module.enabled, "disabling the mod releases the input module");
        ImmersiveGestures.GestureScript.MenuInput = ImmersiveGestures.MenuInteraction.Touch;
        var editorRoot = new Transform();
        ImmersiveGestures.MenuTouchContext.InputRoot = editorRoot;
        button.transform.parent = editorRoot;
        button.events.Clear();
        ImmersiveGestures.MenubookTouch.SyncInput();
        ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.Contains("click"), "touch can operate the separate editor panel root");
        ImmersiveGestures.MenubookTouch.Shutdown();
        ImmersiveGestures.MenuTouchContext.InputRoot = null;

        ImmersiveGestures.GestureScript.MenuInput = ImmersiveGestures.MenuInteraction.Ray;
    }


    private static void TestTouchPolicies(Action<bool, string> check)
    {
        check(!ImmersiveGestures.TouchHandPolicy.IsGameplayLevel("MainMenu"), "main menu is excluded from direct touch");
        check(!ImmersiveGestures.TouchHandPolicy.IsGameplayLevel("mainmenu"), "main menu exclusion ignores ID case");
        check(!ImmersiveGestures.TouchHandPolicy.IsGameplayLevel(null), "loading without a level is excluded");
        check(ImmersiveGestures.TouchHandPolicy.IsGameplayLevel("Home"), "gameplay books remain eligible");
        var origin = new Transform { rotation = Quaternion.Euler(0, 90, 0) };
        check(Math.Abs(ImmersiveGestures.TouchHandPolicy.ApproachSpeed(new Vector3 { z = .1f }, origin, new Vector3 { x = 1 }) - .1f) < .001f, "rotated tracking-space velocity is converted before testing inward press");
        origin.rotation = Quaternion.Euler(0, 180, 0);
        check(Math.Abs(ImmersiveGestures.TouchHandPolicy.ApproachSpeed(new Vector3 { z = .1f }, origin, new Vector3 { z = -1 }) - .1f) < .001f, "press sensitivity is independent of player heading");
        var gate = new ImmersiveGestures.TouchTapGate(0);
        check(ImmersiveGestures.TouchHandPolicy.WithinContactDepth(Vector3.zero, Vector3.zero, Vector3.forward), "finger at the recorded contact keeps contact");
        check(!ImmersiveGestures.TouchHandPolicy.WithinContactDepth(new Vector3 { z = .03f }, Vector3.zero, Vector3.forward), "withdrawn finger invalidates a cached contact immediately");
        check(!ImmersiveGestures.TouchHandPolicy.WithinContactDepth(new Vector3 { x = -.03f }, Vector3.zero, new Vector3 { x = -1 }), "withdrawal uses the UI normal instead of a fixed world axis");
        check(gate.TryCommit(0, 0), "a non-scroll button selects on contact without velocity or lift");
        check(!gate.TryCommit(.1f, 0) && !gate.TryRelease(0), "holding and lifting cannot repeat a selected button");
        gate = new ImmersiveGestures.TouchTapGate(0, true);
        check(!gate.TryCommit(0, 0), "scrollable contact gets a brief intent decision");
        check(!gate.TryCommit(.05f, .0042f) && !gate.Scrolling, "small contact wobble does not scroll");
        check(!gate.TryCommit(.09f, .0042f) && !gate.TryCommit(5f, .0042f), "a held scroll-list contact never selects by timeout");
        check(gate.TryRelease(.0042f) && !gate.TryRelease(0), "a stationary list tap selects exactly once on lift");
        gate = new ImmersiveGestures.TouchTapGate(0, true);
        check(!gate.TryCommit(.02f, 0, .1f) && !gate.TryCommit(.06f, .001f, .1f), "initial inward approach cannot select before scroll intent is known");
        check(!gate.TryCommit(.07f, .001f) && gate.TryCommit(.14f, .001f), "a settled inward press selects before lift");
        check(!gate.TryCommit(.2f, .03f, .1f) && !gate.Scrolling && !gate.TryRelease(.03f), "an inward press cannot also scroll or select twice");
        gate = new ImmersiveGestures.TouchTapGate(0, true);
        check(!gate.TryCommit(.04f, 0, .3f), "scroll approach with twelve millimeters of inward travel cannot click early");
        check(!gate.TryCommit(.08f, .013f, 0, .1f) && !gate.Scrolling, "ongoing lateral movement postpones a pending press before drag starts");
        check(!gate.TryCommit(.2f, .025f) && gate.Scrolling && !gate.TryRelease(0), "approach then scroll never selects on contact or release");
        gate = new ImmersiveGestures.TouchTapGate(0, true);
        gate.TryCommit(.04f, 0, .3f);
        for (int sample = 1; sample <= 10; sample++)
            check(!gate.TryCommit(.04f + sample * .01f, sample * .001f, 0, .1f), "slow ongoing lateral movement cannot settle into an accidental tap below the intent threshold");
        check(!gate.TryCommit(.3f, .025f, 0, .1f) && gate.Scrolling && !gate.TryRelease(.025f), "slow scroll remains usable after inward approach");
        gate = new ImmersiveGestures.TouchTapGate(0, true);
        check(!gate.TryCommit(.05f, .015f, .2f), "a mostly lateral diagonal movement does not press a list item");
        check(!gate.TryCommit(.1f, .025f, .2f) && gate.Scrolling && !gate.TryRelease(0), "diagonal scrolling never becomes a tap");
        gate = new ImmersiveGestures.TouchTapGate(0, true);
        gate.TryCommit(0, 0);
        check(!gate.TryCommit(.03f, .025f) && gate.Scrolling, "a prompt swipe claims the contact before selection");
        check(!gate.TryCommit(.2f, 0) && !gate.TryRelease(0), "scrolling never becomes a selection after pausing or lifting");
        gate = new ImmersiveGestures.TouchTapGate(0, true);
        check(!gate.TryCommit(.02f, .009f) && gate.TryRelease(.009f), "a quick light tap can still resolve before the intent delay");
        gate = new ImmersiveGestures.TouchTapGate(0, true); gate.SuppressClick();
        check(!gate.Scrolling && !gate.TryCommit(.1f, 0) && !gate.TryRelease(0), "target cancellation does not become scrolling or a delayed click");
        foreach (ThunderRoad.Side pointer in new[] { ThunderRoad.Side.Left, ThunderRoad.Side.Right })
        {
            check(ImmersiveGestures.TouchHandPolicy.Allows(pointer, pointer, false), "configured pointer hand is allowed");
            var opposite = pointer == ThunderRoad.Side.Left ? ThunderRoad.Side.Right : ThunderRoad.Side.Left;
            check(!ImmersiveGestures.TouchHandPolicy.Allows(opposite, pointer, false), "opposite hand is disabled by default");
            check(ImmersiveGestures.TouchHandPolicy.Allows(opposite, pointer, true), "both-hands option allows the opposite hand");
        }
        var menu = new ThunderRoad.UIPlayerMenu { IsShownToPlayer = false };
        ThunderRoad.UIPlayerMenu.instance = menu;
        ThunderRoad.Player.local = new ThunderRoad.Player();
        ThunderRoad.Player.currentCreature = new ThunderRoad.Creature();
        var module = new ThunderRoad.PointerInputModule();
        ThunderRoad.PointerInputModule.local = module;
        var root = new RectTransform { rect = new Rect(-.05f,-.05f,.1f,.1f) };
        var button = new GameObject(); button.transform.parent = root;
        var scroll = new UnityEngine.UI.ScrollRect(); var nativeButton = new ThunderRoad.UICustomisableButton(); button.parentComponent = new object[] { scroll, nativeButton };
        ImmersiveGestures.DirectTouchSurfaces.Roots = new[] { root };
        ImmersiveGestures.DirectTouchSurfaces.HasVisibleSurface = true;
        ImmersiveGestures.DirectTouchSurfaces.PointerHand = ThunderRoad.Side.Right;
        ImmersiveGestures.GestureScript.TouchBothHands = false;
        ImmersiveGestures.GestureScript.MenuInput = ImmersiveGestures.MenuInteraction.Touch;
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = new Vector3 { x = 1 };
        ThunderRoad.Player.currentCreature.handLeft.fingerIndex.tip.position = new Vector3 { x = -1 };
        var events = new UnityEngine.EventSystems.EventSystem(); UnityEngine.EventSystems.EventSystem.current = events;
        float distance = .04f; bool rightHit = false;
        void SetDistance(float value)
        {
            distance = value;
            foreach (var sampleHand in new[] { ThunderRoad.Player.currentCreature.handLeft, ThunderRoad.Player.currentCreature.handRight })
            {
                var p = sampleHand.fingerIndex.tip.position; p.z = .04f - value;
                sampleHand.fingerIndex.tip.position = p;
            }
        }
        events.getHit = data =>
        {
            check(ImmersiveGestures.DirectTouchSurfaces.Suspended, "contact colliders are excluded during UI raycast");
            bool right = module.uiCamera.transform.position.x > 0;
            if (right && !rightHit) return default;
            return new UnityEngine.EventSystems.RaycastResult { gameObject = button, distance = distance, worldPosition = module.uiCamera.transform.position + module.uiCamera.transform.forward * distance, module = new UnityEngine.EventSystems.BaseRaycaster { eventCamera = module.uiCamera } };
        };
        ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.Count == 0, "unconfigured left-hand touch cannot activate a scene book");
        ImmersiveGestures.GestureScript.TouchBothHands = true;
        ImmersiveGestures.MenubookTouch.Process(module);
        UnityEngine.Time.unscaledTime += .06f; ImmersiveGestures.MenubookTouch.Process(module);
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module); SetDistance(.04f);
        check(button.events.Contains("click"), "both-hands option enables touch on a non-menu book");
        check(ThunderRoad.Pointer.activeSide == ThunderRoad.Side.Right, "temporary touch-hand routing preserves the native pointer setting");
        check(!ImmersiveGestures.DirectTouchSurfaces.Suspended, "contact collider queries are restored after processing");
        ImmersiveGestures.MenubookTouch.Release(); button.events.Clear();
        ImmersiveGestures.GestureScript.TouchBothHands = false;
        ImmersiveGestures.DirectTouchSurfaces.PointerHand = ThunderRoad.Side.Left;
        ThunderRoad.PlayerControl.GetHand(ThunderRoad.Side.Left).velocity = Vector3.zero;
        UnityEngine.Time.unscaledTime = 1;
        int haptics = ImmersiveGestures.DirectTouchSurfaces.Haptics;
        ImmersiveGestures.MenubookTouch.Process(module);
        check(!button.events.Contains("click") && !scroll.gameObject.events.Contains("begin"), "light contact waits for lateral intent instead of starting scroll");
        check(ImmersiveGestures.DirectTouchSurfaces.Haptics > haptics, "light contact provides haptic feedback");
        ThunderRoad.Player.currentCreature.handLeft.fingerIndex.tip.position = new Vector3 { x = -.975f };
        UnityEngine.Time.unscaledTime = 1.05f;
        ImmersiveGestures.MenubookTouch.Process(module);
        ThunderRoad.PlayerControl.GetHand(ThunderRoad.Side.Left).velocity = new Vector3 { z = 1 };
        UnityEngine.Time.unscaledTime = 1.06f; ImmersiveGestures.MenubookTouch.Process(module);
        check(!button.events.Contains("click"), "scrolling cannot become a button press after a fast motion");
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(scroll.gameObject.events.Contains("end"), "leaving scene book ends soft-contact scrolling");
        SetDistance(.049f); ImmersiveGestures.MenubookTouch.Process(module);
        UnityEngine.Time.unscaledTime += .06f; ImmersiveGestures.MenubookTouch.Process(module);
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module); SetDistance(.04f);
        check(button.events.Contains("click"), "firm retap confirms at the finger collider contact radius without penetrating the surface");
        ImmersiveGestures.DirectTouchSurfaces.PointerHand = ThunderRoad.Side.Right;
        rightHit = true; ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.FindAll(e => e == "up").Count > 0, "pointer-hand change releases the previous contact");
        ThunderRoad.Level.current.data.id = "MainMenu";
        check(!ImmersiveGestures.MenubookTouch.Active, "touch remains disabled in main menu even with registered book surfaces");
        module.Pointer = new ThunderRoad.Pointer();
        ImmersiveGestures.MenubookTouch.SyncInput();
        module.Pointer = new ThunderRoad.Pointer();
        check(ImmersiveGestures.MenubookTouchInput.Process(module), "main menu keeps native pointer processing");
        ThunderRoad.Level.current.data.id = "Home";
        ImmersiveGestures.MenubookTouch.Shutdown();
        ImmersiveGestures.MenubookTouch.Release();
        nativeButton.AcceptClicks = false;
        ThunderRoad.PlayerControl.GetHand(ThunderRoad.Side.Right).velocity = Vector3.zero;
        UnityEngine.Time.unscaledTime = 2;
        rightHit = true; SetDistance(.04f);
        int rejectedRipple = ImmersiveGestures.TouchRipple.Count;
        ImmersiveGestures.MenubookTouch.Process(module);
        UnityEngine.Time.unscaledTime += .06f; ImmersiveGestures.MenubookTouch.Process(module);
        check(ImmersiveGestures.TouchContactPoint.Visible, "contact dot remains visible even when a click is rejected");
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module); SetDistance(.04f);
        check(ImmersiveGestures.TouchRipple.Count == rejectedRipple, "rejected or cooldown-blocked click never emits a ripple");
        ImmersiveGestures.MenubookTouch.Release(); nativeButton.AcceptClicks = true;
        ImmersiveGestures.MenubookTouch.Process(module);
        UnityEngine.Time.unscaledTime += .06f; ImmersiveGestures.MenubookTouch.Process(module);
        check(ImmersiveGestures.TouchRipple.Count == rejectedRipple, "scroll-region tap waits for lift before showing confirmation");
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module); SetDistance(.04f);
        check(ImmersiveGestures.TouchRipple.Count == rejectedRipple + 1, "accepted native control event emits exactly one ripple");
        ImmersiveGestures.MenubookTouch.Release();
        ImmersiveGestures.DirectTouchSurfaces.PhysicalRoot = root;
        ImmersiveGestures.DirectTouchSurfaces.PhysicalPoint = new Vector3 { x = -1 };
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = new Vector3 { x = 5 };
        rightHit = false;
        int physicalClicks = button.events.FindAll(e => e == "click").Count;
        ImmersiveGestures.MenubookTouch.Process(module);
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = new Vector3 { x = 5.04f };
        UnityEngine.Time.unscaledTime += .06f; ImmersiveGestures.MenubookTouch.Process(module);
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module); SetDistance(.04f);
        check(button.events.FindAll(e => e == "click").Count > physicalClicks, "physical contact point selects the button without forcing the finger tip through the surface");
        ImmersiveGestures.DirectTouchSurfaces.PhysicalRoot = null;
        ImmersiveGestures.MenubookTouch.Release();
        rightHit = true;
        var secondButton = new GameObject(); secondButton.transform.parent = root;
        secondButton.parentComponent = new ThunderRoad.UICustomisableButton();
        GameObject currentButton = button;
        events.getHit = data => new UnityEngine.EventSystems.RaycastResult { gameObject = currentButton, distance = distance, worldPosition = module.uiCamera.transform.position + module.uiCamera.transform.forward * distance, module = new UnityEngine.EventSystems.BaseRaycaster { eventCamera = module.uiCamera } };
        ThunderRoad.PlayerControl.GetHand(ThunderRoad.Side.Right).velocity = Vector3.zero;
        ImmersiveGestures.MenubookTouch.Process(module);
        int exits = button.events.FindAll(e => e == "exit").Count;
        currentButton = secondButton;
        ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.FindAll(e => e == "exit").Count == exits + 1 && secondButton.events.Contains("enter"), "hover follows the current hit instead of leaving the first button highlighted");
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(!secondButton.events.Contains("click"), "sliding from another button cannot activate the new highlighted target");
        SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        UnityEngine.Time.unscaledTime += .5f; ImmersiveGestures.MenubookTouch.Process(module);
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(secondButton.events.FindAll(e => e == "click").Count == 1, "stationary non-scroll scene button activates exactly once when the finger lifts");
        currentButton = button;
        int beforeFastLift = button.events.FindAll(e => e == "click").Count;
        SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        ImmersiveGestures.DirectTouchSurfaces.HasVisibleSurface = false;
        SetDistance(.1f);
        check(ImmersiveGestures.MenubookTouch.Active, "captured scene-book tap survives loss of proximity until release is processed");
        ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.FindAll(e => e == "click").Count == beforeFastLift + 1, "fast withdrawal from a scrollable scene button still confirms once");
        check(!ImmersiveGestures.MenubookTouch.Active, "completed contact does not keep touch input captured");
        ImmersiveGestures.DirectTouchSurfaces.HasVisibleSurface = true;
        SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        int beforeGrab = button.events.FindAll(e => e == "click").Count;
        ThunderRoad.Player.currentCreature.handRight.grabbedHandle = new ThunderRoad.Handle();
        ImmersiveGestures.DirectTouchSurfaces.HasVisibleSurface = false;
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.FindAll(e => e == "click").Count == beforeGrab, "grabbing an object cancels a captured tap instead of confirming it");
        check(!ImmersiveGestures.MenubookTouch.Active, "cancelled tap releases input ownership");
        ThunderRoad.Player.currentCreature.handRight.grabbedHandle = null;
        ImmersiveGestures.DirectTouchSurfaces.HasVisibleSurface = true;
        var labelA = new GameObject { clickHandler = button }; labelA.transform.parent = button.transform;
        check(!UnityEngine.Debug.Messages.Exists(m => m.StartsWith("[GestureControllers.Touch]")), "touch diagnostics remain silent when debug is disabled");
        ImmersiveGestures.GestureScript.DebugLog = true;
        var labelB = new GameObject { clickHandler = button }; labelB.transform.parent = button.transform;
        int beforeLabelSwap = button.events.FindAll(e => e == "click").Count;
        currentButton = labelA; SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        labelA.destroyed = true;
        currentButton = labelB; ImmersiveGestures.MenubookTouch.Process(module);
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(button.events.FindAll(e => e == "click").Count == beforeLabelSwap + 1, "replacing a highlighted label preserves its parent button tap");
        var viewport = new GameObject { nonClickable = true, parentComponent = scroll }; viewport.transform.parent = root;
        var stableButton = new GameObject { transform = new RectTransform { rect = new Rect(-.1f,-.1f,.2f,.2f) }, parentComponent = new object[] { scroll, new ThunderRoad.UICustomisableButton() } };
        stableButton.transform.parent = viewport.transform;
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = Vector3.zero;
        currentButton = viewport; SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        currentButton = stableButton; ImmersiveGestures.MenubookTouch.Process(module);
        var wobble = ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position; wobble.x = .0142f;
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = wobble;
        foreach (var target in new[] { viewport, stableButton, viewport, stableButton })
        { currentButton = target; ImmersiveGestures.MenubookTouch.Process(module); }
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "click").Count == 1, "recorded Viewport-button alternation and 14mm wobble confirm one button tap");
        int entered = stableButton.events.FindAll(e => e == "enter").Count;
        int viewportEntered = viewport.events.FindAll(e => e == "enter").Count;
        events.getHits = eventData => new[] {
            new UnityEngine.EventSystems.RaycastResult { gameObject = viewport, distance = distance, worldPosition = module.uiCamera.transform.position + module.uiCamera.transform.forward * distance, module = new UnityEngine.EventSystems.BaseRaycaster { eventCamera = module.uiCamera } },
            new UnityEngine.EventSystems.RaycastResult { gameObject = stableButton, distance = distance, worldPosition = module.uiCamera.transform.position + module.uiCamera.transform.forward * distance, module = new UnityEngine.EventSystems.BaseRaycaster { eventCamera = module.uiCamera } }
        };
        SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "enter").Count == entered + 1 && viewport.events.FindAll(e => e == "enter").Count == viewportEntered, "a scroll viewport cannot hide its own raycast button child");
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        events.getHits = null;
        ((RectTransform)stableButton.transform).rect = new Rect(-.004f,-.1f,.008f,.2f);
        var adjacent = new GameObject { transform = new RectTransform { rect = new Rect(-.004f,-.1f,.008f,.2f), position = new Vector3 { x = .012f } }, parentComponent = new object[] { scroll, new ThunderRoad.UICustomisableButton() } };
        adjacent.transform.parent = viewport.transform;
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = Vector3.zero;
        currentButton = stableButton; SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        var between = ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position; between.x = .008f;
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = between;
        currentButton = viewport; ImmersiveGestures.MenubookTouch.Process(module);
        between.x = .012f; ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = between;
        currentButton = adjacent; ImmersiveGestures.MenubookTouch.Process(module);
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(!adjacent.events.Contains("click"), "button-background-button travel cannot reset an already cancelled tap");
        var siblingBackdrop = new GameObject { nonClickable = true, parentComponent = scroll }; siblingBackdrop.transform.parent = root;
        int beforeSiblingBackground = stableButton.events.FindAll(e => e == "click").Count;
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = Vector3.zero;
        currentButton = stableButton; SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        var glyphGap = ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position; glyphGap.x = .0096f;
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = glyphGap;
        foreach (var target in new[] { siblingBackdrop, stableButton, siblingBackdrop, stableButton, siblingBackdrop })
        { currentButton = target; ImmersiveGestures.MenubookTouch.Process(module); }
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "click").Count == beforeSiblingBackground + 1, "sibling viewport hits outside the text rectangle do not cancel a 9.6mm tap");
        int beforeSiblingEnter = stableButton.events.FindAll(e => e == "enter").Count;
        events.getHits = eventData => new[] {
            new UnityEngine.EventSystems.RaycastResult { gameObject = siblingBackdrop, distance = distance, worldPosition = module.uiCamera.transform.position + module.uiCamera.transform.forward * distance, module = new UnityEngine.EventSystems.BaseRaycaster { eventCamera = module.uiCamera } },
            new UnityEngine.EventSystems.RaycastResult { gameObject = stableButton, distance = distance, worldPosition = module.uiCamera.transform.position + module.uiCamera.transform.forward * distance, module = new UnityEngine.EventSystems.BaseRaycaster { eventCamera = module.uiCamera } }
        };
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = Vector3.zero;
        SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "enter").Count == beforeSiblingEnter + 1, "a sibling background in the same scroll view cannot mask the button hit behind it");
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module); events.getHits = null;
        currentButton = stableButton;
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = Vector3.zero;
        int beforeHeldSelection = stableButton.events.FindAll(e => e == "click").Count;
        int beforeHeldDrag = scroll.gameObject.events.FindAll(e => e == "begin").Count;
        SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        UnityEngine.Time.unscaledTime += .1f; ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "click").Count == beforeHeldSelection, "a list contact cannot select before scroll intent is known");
        check(scroll.gameObject.events.FindAll(e => e == "begin").Count == beforeHeldDrag, "selecting a list button does not start a scroll drag");
        ImmersiveGestures.MenubookTouch.Process(module);
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "click").Count == beforeHeldSelection + 1, "held selection and lift produce exactly one click");
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = Vector3.zero;
        SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        ThunderRoad.PlayerControl.GetHand(ThunderRoad.Side.Right).velocity = new Vector3 { z = .3f };
        UnityEngine.Time.unscaledTime += .5f;
        ImmersiveGestures.MenubookTouch.Process(module);
        ThunderRoad.PlayerControl.GetHand(ThunderRoad.Side.Right).velocity = Vector3.zero;
        var scrollMove = ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position; scrollMove.x = .025f;
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = scrollMove;
        ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "click").Count == beforeHeldSelection + 1 && scroll.gameObject.events.FindAll(e => e == "begin").Count == beforeHeldDrag + 1, "a delayed swipe scrolls without selecting the list item");
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "click").Count == beforeHeldSelection + 1, "lifting after a delayed scroll does not select the list item");
        ThunderRoad.Player.currentCreature.handRight.fingerIndex.tip.position = Vector3.zero;
        SetDistance(.04f); ImmersiveGestures.MenubookTouch.Process(module);
        ThunderRoad.PlayerControl.GetHand(ThunderRoad.Side.Right).velocity = new Vector3 { z = .2f };
        UnityEngine.Time.unscaledTime += .04f;
        ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "click").Count == beforeHeldSelection + 1, "initial inward approach does not prematurely select a list item");
        ThunderRoad.PlayerControl.GetHand(ThunderRoad.Side.Right).velocity = Vector3.zero;
        UnityEngine.Time.unscaledTime += .01f; ImmersiveGestures.MenubookTouch.Process(module);
        UnityEngine.Time.unscaledTime += .07f; ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "click").Count == beforeHeldSelection + 2, "settled inward controller motion clicks before lift while the avatar finger remains at the surface");
        SetDistance(.1f); ImmersiveGestures.MenubookTouch.Process(module);
        check(stableButton.events.FindAll(e => e == "click").Count == beforeHeldSelection + 2, "lifting after an inward press does not click twice");
        check(UnityEngine.Debug.Messages.Exists(m => m.Contains("begin build=")), "touch diagnostics identify the executing build");
        check(UnityEngine.Debug.Messages.Exists(m => m.Contains("lift target=")), "touch diagnostics record lift acceptance conditions");
        check(UnityEngine.Debug.Messages.Exists(m => m.Contains("dispatched=True accepted=True")), "touch diagnostics distinguish dispatched and accepted clicks");
        for (int entry = 0; entry < 200; entry++) ImmersiveGestures.TouchDiagnostics.Write("bounded diagnostic test");
        check(!ImmersiveGestures.TouchDiagnostics.Enabled, "touch diagnostics stop after the session limit");
        check(ImmersiveGestures.TouchDiagnostics.SwipeEnabled, "tap diagnostics cannot exhaust the swipe diagnostic allowance");
        for (int entry = 0; entry < 130; entry++) ImmersiveGestures.TouchDiagnostics.WriteSwipe("bounded swipe diagnostic test");
        check(!ImmersiveGestures.TouchDiagnostics.SwipeEnabled, "swipe diagnostics also have a bounded allowance");
        ImmersiveGestures.TouchDiagnostics.Reset();
        check(ImmersiveGestures.TouchDiagnostics.Enabled, "a new session can capture diagnostics again");
        check(ImmersiveGestures.TouchDiagnostics.SwipeEnabled, "a new session resets swipe diagnostics as well");
        ImmersiveGestures.GestureScript.DebugLog = false;
        events.getHit = data => throw new InvalidOperationException("raycast test failure");
        bool threw = false;
        try { ImmersiveGestures.MenubookTouch.Process(module); } catch (InvalidOperationException) { threw = true; }
        check(threw && !ImmersiveGestures.DirectTouchSurfaces.Suspended, "raycast exceptions still restore contact collider state");
        ImmersiveGestures.GestureScript.TouchBothHands = false;
        ImmersiveGestures.DirectTouchSurfaces.HasVisibleSurface = false;
        ImmersiveGestures.DirectTouchSurfaces.Roots = new Transform[0];
        ThunderRoad.PlayerControl.GetHand(ThunderRoad.Side.Left).velocity = new Vector3 { z = 1 };
        UnityEngine.Time.unscaledTime = 0;
        ThunderRoad.PlayerControl.GetHand(ThunderRoad.Side.Right).velocity = new Vector3 { z = 1 };
    }
    private static void TestOffsets(Action<bool, string> check)
    {
        ThunderRoad.Player.local = new ThunderRoad.Player();
        ThunderRoad.Player.local.head.transform.position = new Vector3 { y = 1.8f };
        var menu = new ThunderRoad.UIPlayerMenu();
        var pose = new ImmersiveGestures.MenubookPose();
        ImmersiveGestures.GestureScript.MenuAnchorMode = ImmersiveGestures.MenuAnchor.Fixed;
        ImmersiveGestures.GestureScript.MenuAnchorOffset = 0;
        pose.UpdatePose(menu);
        check(Math.Abs(menu.transform.position.y - 1.5f) < .001f, "zero offset preserves the default fixed height");
        foreach (int cm in new[] { -20, -1, 0, 1, 20 })
        {
            ImmersiveGestures.GestureScript.MenuAnchorOffset = cm;
            for (int frame = 0; frame < 10; frame++) pose.UpdatePose(menu);
            check(Math.Abs(menu.transform.position.y - (1.5f + cm * .01f)) < .001f, "fixed offset applies immediately without accumulating");
            check(menu.transform.position.x == 0 && Math.Abs(menu.transform.position.z - .5f) < .001f, "vertical offset leaves horizontal position unchanged");
            check(Math.Abs(Math.Abs(menu.transform.rotation.yaw) - 180) < .001f, "offset preserves facing direction");
            var target = new Vector3 { x = 2, y = 3, z = 4 };
            ImmersiveGestures.MenubookAnchorOffset.Postfix(menu, ref target);
            check(Math.Abs(target.y - (3 + cm * .01f)) < .001f && target.x == 2 && target.z == 4, "hand target receives exactly one world-up offset");
        }
        menu.IsPinned = true;
        var pinned = new Vector3 { y = 3 };
        ImmersiveGestures.MenubookAnchorOffset.Postfix(menu, ref pinned);
        check(pinned.y == 3, "stationary game menus are not offset");
        foreach (int value in new[] { -100, 100 })
        {
            ImmersiveGestures.GestureScript.MenuAnchorOffset = value;
            check(Math.Abs(Math.Abs(ImmersiveGestures.MenubookPose.AnchorOffset.y) - .2f) < .0001f, "offset is clamped to twenty centimeters");
        }
        ImmersiveGestures.GestureScript.MenuAnchorOffset = 0;
    }

    private static void TestSpeed(Action<bool, string> check)
    {
        ThunderRoad.Player.local = new ThunderRoad.Player();
        var menu = new ThunderRoad.UIPlayerMenu { handPoint = new Vector3 { x = 10 } };
        var pose = new ImmersiveGestures.MenubookPose();
        ImmersiveGestures.GestureScript.MenuFastOpen = true;
        ImmersiveGestures.GestureScript.MenuAnchorMode = ImmersiveGestures.MenuAnchor.Hand;
        foreach (float dt in new[] { 1f / 90, 1f / 60, 1f / 30 })
        {
            UnityEngine.Time.unscaledDeltaTime = dt;
            float elapsed = 0;
            pose.Prepare(menu, 0, ref elapsed);
            menu.transform.position = Vector3.Lerp(Vector3.zero, menu.handPoint, Math.Min(1, dt * 4));
            pose.Finish(menu, 0);
            check(Math.Abs(menu.transform.position.x - 10 * Math.Min(1, dt * 40)) < .001f, "hand follow totals 10x native speed at varying frame rates");
        }
        float timer = 0;
        UnityEngine.Time.unscaledDeltaTime = .01f;
        menu.transform.position = Vector3.zero;
        pose.Prepare(menu, 1, ref timer); timer += .01f; pose.Finish(menu, timer);
        check(Math.Abs(timer - .1f) < .001f, "opening timer runs at 10x");
        check(Math.Abs(menu.transform.position.x - 10 * .1f / .75f) < .001f, "opening interpolates from captured initial position");
        for (int frame = 1; frame < 8; frame++) { pose.Prepare(menu, 1, ref timer); timer = Math.Min(.75f, timer + .01f); pose.Finish(menu, timer); }
        check(Math.Abs(menu.transform.position.x - 10) < .001f, "fast opening reaches target within 80ms");
        timer = 0; pose.Prepare(menu, 3, ref timer);
        check(Math.Abs(timer - .09f) < .001f, "closing receives the same speed boost");
        ImmersiveGestures.GestureScript.MenuFastOpen = false;
        timer = 0; pose.Prepare(menu, 1, ref timer);
        menu.transform.position = new Vector3 { x = 3 }; pose.Finish(menu, timer);
        check(timer == 0 && menu.transform.position.x == 3, "disabled speed preserves native opening and pose");
        ImmersiveGestures.GestureScript.MenuFastOpen = true; menu.IsPinned = true;
        timer = 0; pose.Prepare(menu, 1, ref timer); pose.Finish(menu, timer);
        check(timer == 0 && menu.transform.position.x == 3, "pinned menus preserve native timing and pose");
        menu.IsPinned = false;
        ImmersiveGestures.GestureScript.MenuAnchorMode = ImmersiveGestures.MenuAnchor.Fixed;
        pose = new ImmersiveGestures.MenubookPose();
        timer = 0; pose.Prepare(menu, 0, ref timer); pose.Finish(menu, timer);
        for (int frame = 0; frame < 30; frame++)
        {
            UnityEngine.Time.unscaledDeltaTime = frame % 2 == 0 ? 1f / 90 : 1f / 30;
            ThunderRoad.Player.local.head.transform.position = new Vector3 { x = frame * .04f };
            menu.handPoint = new Vector3 { x = -frame };
            pose.Prepare(menu, 0, ref timer);
            menu.transform.position = new Vector3 { x = 99 }; // native hand movement before the postfix
            menu.transform.rotation = Quaternion.Euler(0, 90, 0);
            pose.Finish(menu, timer);
            check(menu.transform.position.x == 0, "fixed anchor remains stable with fast mode, moving head/hand and variable FPS");
            check(Math.Abs(Math.Abs(menu.transform.rotation.yaw) - 180) < .001f, "fixed front face points toward the player and remains stable during fast mode");
        }
        UnityEngine.Time.unscaledDeltaTime = .01f; timer = 0;
        pose.Prepare(menu, 1, ref timer);
        check(Math.Abs(timer - .09f) < .001f, "fixed anchor also receives fast opening timing");
        timer = .74f; pose.Prepare(menu, 3, ref timer);
        check(timer == .75f, "long frame caps closing timer at native completion threshold");
    }

}

namespace ImmersiveGestures { internal static class MenuTouchContext { internal static bool IsHolding; internal static bool KeyboardOpen; internal static UnityEngine.Transform InputRoot; } }

namespace ImmersiveGestures { internal static class TouchRipple { internal static int Count; internal static void Play(UnityEngine.Transform target, UnityEngine.Vector3 point, UnityEngine.Camera camera) { Count++; } } }

namespace UnityEngine.UI { public class ScrollRect : UnityEngine.Component { } }
namespace ImmersiveGestures { internal static class DirectTouchSurfaces { internal static bool Contains(Transform root, Vector3 point, float margin = 0) => true; internal static void EnsureMenu(ThunderRoad.UIPlayerMenu menu) { } internal static ThunderRoad.Side PointerHand = ThunderRoad.Side.Right; internal static bool HasVisibleSurface; internal static UnityEngine.Transform[] Roots = new UnityEngine.Transform[0]; internal static Transform PhysicalRoot; internal static Vector3 PhysicalPoint; internal static bool TryContact(ThunderRoad.Side side, out Transform root, out Vector3 point) { root = PhysicalRoot; point = PhysicalPoint; return root != null && Allows(side); } internal static int Haptics; internal static bool Suspended; internal static void SuspendColliders() => Suspended = true; internal static void RestoreColliders() => Suspended = false; internal static bool Allows(ThunderRoad.Side side) => TouchHandPolicy.Allows(side, PointerHand, GestureScript.TouchBothHands); internal static void Pulse(ThunderRoad.Side side, bool decision = false) { if (Allows(side)) Haptics++; } } }

namespace ThunderRoad { public class LevelData { public string id; } public class Level { public LevelData data = new LevelData { id = "Home" }; public static Level current = new Level(); } }

namespace ImmersiveGestures { internal static class TouchContactPoint { internal static bool Visible; internal static UnityEngine.Vector3 Point; internal static void Show(UnityEngine.Transform target, UnityEngine.Vector3 point, UnityEngine.Camera camera) { Visible = true; Point = point; } internal static void Hide() { Visible = false; } } }
