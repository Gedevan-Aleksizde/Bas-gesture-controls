using System.Collections.Generic;
using HarmonyLib;
using ThunderRoad;
using UnityEngine;
using UnityEngine.EventSystems;
using PointerInputModule = ThunderRoad.PointerInputModule;

namespace ImmersiveGestures
{
    internal static class TouchDiagnostics
    {
        private const int Limit = 160;
        private static int remaining = Limit;
        private static int remainingSwipe = 120;
#if TOUCH_DIAGNOSTICS
        internal static readonly bool Automatic = true;
#else
        internal static readonly bool Automatic = false;
#endif
        internal static bool Enabled => remaining > 0 && (Automatic || GestureScript.DebugLog);
        internal static bool SwipeEnabled => remainingSwipe > 0 && (Automatic || GestureScript.DebugLog);
        internal static void Reset() { remaining = Limit; remainingSwipe = 120; }
        internal static void WriteSwipe(string message)
        {
            if (!SwipeEnabled) return;
            remainingSwipe--;
            Debug.Log(message);
            if (remainingSwipe == 0) Debug.Log("[GestureControllers.Swipe] Diagnostic limit reached; further swipe logs suppressed.");
        }
        internal static void Write(string message)
        {
            if (!Enabled) return;
            remaining--;
            Debug.Log(message);
            if (remaining == 0) Debug.Log("[GestureControllers.Touch] Diagnostic limit reached; further touch logs suppressed.");
        }
    }
    // Keep the game's opening/closing state machine and only override the pose.
    internal sealed class MenubookPose : MonoBehaviour
    {
        internal static Vector3 AnchorOffset => Vector3.up * (System.Math.Max(-20, System.Math.Min(20, GestureScript.MenuAnchorOffset)) * .01f);
        private bool anchored;
        private Vector3 position;
        private Quaternion rotation;

        private bool openingFrame;
        private bool wasOpening;
        private Vector3 openingPosition;
        private Quaternion openingRotation;

        internal static float FollowCorrection(float dt)
        {
            float standard = Mathf.Clamp01(dt * 4f);
            float desired = Mathf.Clamp01(dt * 40f);
            return standard >= 1f ? 0f : (desired - standard) / (1f - standard);
        }

        internal void Prepare(UIPlayerMenu menu, int state, ref float elapsed)
        {
            if (state == 1 || menu.IsShownToPlayer) DirectTouchSurfaces.EnsureMenu(menu);
            openingFrame = state == 1;
            if (openingFrame && !wasOpening)
            {
                openingPosition = menu.transform.position;
                openingRotation = menu.transform.rotation;
            }
            wasOpening = openingFrame;
            if (Player.local == null || menu.IsPinned || !GestureScript.MenuFastOpen) return;
            // The original update contributes the remaining one frame of elapsed time.
            if (state == 1 || state == 3)
                elapsed = Mathf.Min(.75f, elapsed + Mathf.Max(0f, Time.unscaledDeltaTime) * 9f);
        }

        internal void Finish(UIPlayerMenu menu, float elapsed)
        {
            UpdatePose(menu);
            if (Player.local == null || menu.IsPinned || !menu.IsShownToPlayer ||
                GestureScript.MenuAnchorMode == MenuAnchor.Fixed || !GestureScript.MenuFastOpen) return;
            var hand = Player.local.GetHand(menu.handSide);
            if (hand == null || hand.grip == null) return;
            Quaternion target = Quaternion.LookRotation(-hand.grip.transform.forward, hand.grip.transform.up);
            if (openingFrame)
            {
                float progress = Mathf.Clamp01(elapsed / .75f);
                menu.transform.position = Vector3.Lerp(openingPosition, menu.GetPlayerHandPoint(), progress);
                menu.transform.rotation = Quaternion.Lerp(openingRotation, target, progress);
            }
            else
            {
                float correction = FollowCorrection(Time.unscaledDeltaTime);
                menu.transform.position = Vector3.Lerp(menu.transform.position, menu.GetPlayerHandPoint(), correction);
                menu.transform.rotation = Quaternion.Lerp(menu.transform.rotation, target, correction);
            }
        }

        internal void UpdatePose(UIPlayerMenu menu)
        {
            bool fix = GestureScript.MenuAnchorMode == MenuAnchor.Fixed && menu.IsShownToPlayer && !menu.IsPinned && Player.local != null;
            if (!fix) { anchored = false; return; }
            if (!anchored)
            {
                Transform head = Player.local.head.transform;
                Vector3 forward = Quaternion.Euler(0, head.eulerAngles.y, 0) * Vector3.forward;
                position = head.position + Vector3.down * 0.3f + forward * 0.5f;
                // Menu graphics face along local +Z; aim that side toward the player.
                rotation = Quaternion.LookRotation(head.position - position, Vector3.up);
                anchored = true;
            }
            Vector3 anchor = position + AnchorOffset;
            Vector3 distance = Player.local.head.transform.position - anchor;
            if (Vector3.Dot(distance, distance) >= 4f)
            {
                menu.ToggleMenu(false, true);
                if (!menu.IsShownToPlayer) { anchored = false; return; }
            }
            menu.transform.SetPositionAndRotation(anchor, rotation);
        }
    }

    [HarmonyPatch(typeof(UIPlayerMenu), nameof(UIPlayerMenu.GetPlayerHandPoint))]
    internal static class MenubookAnchorOffset
    {
        [HarmonyPostfix]
        internal static void Postfix(UIPlayerMenu __instance, ref Vector3 __result)
        {
            if (!__instance.IsPinned) __result += MenubookPose.AnchorOffset;
        }
    }

    [HarmonyPatch(typeof(UIPlayerMenu), "ManagedUpdate")]
    internal static class ModifyMenubook
    {
        private static MenubookPose GetPose(UIPlayerMenu menu)
        {
            var pose = menu.GetComponent<MenubookPose>();
            return pose != null ? pose : menu.gameObject.AddComponent<MenubookPose>();
        }

        [HarmonyPrefix]
        internal static void BeforeUpdate(UIPlayerMenu __instance, int ___currentState, ref float ___openCloseElapsedTime)
        {
            GetPose(__instance).Prepare(__instance, ___currentState, ref ___openCloseElapsedTime);
        }

        [HarmonyPostfix]
        internal static void Update(UIPlayerMenu __instance, float ___openCloseElapsedTime)
        {
            GetPose(__instance).Finish(__instance, ___openCloseElapsedTime);
        }
    }
    internal static class MenubookTouch
    {
        private static readonly List<RaycastResult> results = new List<RaycastResult>();
        private static ThunderRoad.PointerEventData data;
        private static GameObject pressed;
        private static GameObject dragging;
        private static GameObject hovered;
        private static Side side;
        private static bool touching;
        internal static bool HasContact => touching;
        private static TouchTapGate tapGate;
        private static Transform hitSurface;
        private static Transform contactSurface;
        private static Vector3 contactOrigin, contactNormal;
        private static string TouchName(UnityEngine.Object value) => value == null ? "<none>" : value.name;
        private static bool CapturedContact
        {
            get
            {
                if (!touching || contactSurface == null || hovered == null || !hovered.activeInHierarchy || !contactSurface.gameObject.activeInHierarchy) return false;
                var menu = UIPlayerMenu.instance;
                return menu == null || !contactSurface.IsChildOf(menu.transform) || menu.IsShownToPlayer;
            }
        }
        internal static bool Active => TouchHandPolicy.InGameplay && GestureScript.MenuInput == MenuInteraction.Touch &&
            ((UIPlayerMenu.instance != null && UIPlayerMenu.instance.IsShownToPlayer) || DirectTouchSurfaces.HasVisibleSurface || CapturedContact) &&
            Player.currentCreature != null && Player.local != null && PlayerControl.vrEnabled;

        internal static void Release()
        {
            if (touching && TouchDiagnostics.Enabled)
                TouchDiagnostics.Write($"[GestureControllers.Touch] release target={TouchName(hovered)} scrolling={tapGate?.Scrolling} pressed={TouchName(pressed)} active={Active}");
            var oldData = data; var oldDrag = dragging; var oldPress = pressed; var oldHover = hovered;
            pressed = dragging = hovered = null; touching = false; tapGate = null; contactSurface = null; data = null;
            TouchContactPoint.Hide();
            if (oldData == null) return;
            try { if (oldDrag != null) ExecuteEvents.Execute(oldDrag, oldData, ExecuteEvents.endDragHandler); }
            finally
            {
                try { if (oldPress != null) ExecuteEvents.Execute(oldPress, oldData, ExecuteEvents.pointerUpHandler); }
                finally { if (oldHover != null) ExecuteEvents.ExecuteHierarchy(oldHover, oldData, ExecuteEvents.pointerExitHandler); }
            }
        }

        internal static void Shutdown()
        {
            try { Release(); }
            finally
            {
                if (ownsInput && PointerInputModule.local != null)
                { PointerInputModule.local.Active = false; PointerInputModule.local.enabled = false; }
                ownsInput = false;
            }
        }

        private static bool ownsInput;
        internal static void SyncInput()
        {
            var module = PointerInputModule.local;
            if (module == null) return;
            if (Active)
            {
                if (!ownsInput)
                {
                    module.ReleaseAll();
                    if (Pointer.left != null && Pointer.left.isPointingUI) Pointer.left.StopPointing();
                    if (Pointer.right != null && Pointer.right.isPointingUI) Pointer.right.StopPointing();
                    ownsInput = true;
                }
                module.enabled = true;
                module.Active = true;
            }
            else if (ownsInput)
            {
                Shutdown();
            }
        }

        internal static void Process(PointerInputModule module)
        {
            var camera = module.uiCamera;
            if (camera == null) { Release(); return; }
            Vector3 oldPosition = camera.transform.position;
            Quaternion oldRotation = camera.transform.rotation;
            Side oldSide = Pointer.activeSide;
            try { ProcessContact(module); }
            finally { camera.transform.SetPositionAndRotation(oldPosition, oldRotation); Pointer.activeSide = oldSide; }
        }

        private static void ProcessContact(PointerInputModule module)
        {
            if (EventSystem.current == null || module.uiCamera == null) { Release(); return; }
            if (touching && !DirectTouchSurfaces.Allows(side)) Release();
            if (data == null) data = new ThunderRoad.PointerEventData(EventSystem.current);
            RaycastResult hit;
            Side candidate = touching ? side : DirectTouchSurfaces.PointerHand;
            bool found = FindHit(module, candidate, out hit);
            if (!found && !touching && GestureScript.TouchBothHands)
            {
                candidate = candidate == Side.Right ? Side.Left : Side.Right;
                found = FindHit(module, candidate, out hit);
            }
            if (!found)
            {
                if (touching && tapGate != null && data != null && contactSurface != null && hovered != null && Active)
                {
                    var previousHand = side == Side.Left ? Player.currentCreature.handLeft : Player.currentCreature.handRight;
                    var tipTransform = previousHand?.fingerIndex?.tip;
                    if (tipTransform != null && previousHand.grabbedHandle == null && hovered.activeInHierarchy && contactSurface.gameObject.activeInHierarchy)
                    {
                        Vector3 delta = contactSurface.TransformVector(contactSurface.InverseTransformPoint(data.pointerCurrentRaycast.worldPosition) - contactOrigin);
                        float tangent = (delta - contactNormal * Vector3.Dot(delta, contactNormal)).magnitude;
                        float withdrawal = Vector3.Dot(tipTransform.position - data.pointerCurrentRaycast.worldPosition, contactNormal);
                        bool commit = withdrawal < -.02f && tapGate.TryRelease(tangent);
                        if (TouchDiagnostics.Enabled)
                            TouchDiagnostics.Write($"[GestureControllers.Touch] lift target={TouchName(hovered)} withdrawal={withdrawal:F4} lateral={tangent:F4} scrolling={tapGate.Scrolling} commit={commit}");
                        if (commit) CommitTap(module, data.pointerCurrentRaycast, true);
                    }
                }
                Release(); return;
            }
            data.position = new Vector2(module.uiCamera.pixelWidth * .5f, module.uiCamera.pixelHeight * .5f);
            data.pointerCurrentRaycast = hit;
            data.current = hit.gameObject;
            TouchContactPoint.Show(hit.gameObject.transform, hit.worldPosition, module.uiCamera);
            Pointer.activeSide = candidate;
            if (!touching)
            {
                touching = true; side = candidate;
                contactSurface = hitSurface;
                contactOrigin = contactSurface.InverseTransformPoint(hit.worldPosition);
                contactNormal = module.uiCamera.transform.forward;
                tapGate = new TouchTapGate(Time.unscaledTime, hit.gameObject.GetComponentInParent<UnityEngine.UI.ScrollRect>() != null && hit.gameObject.GetComponentInParent<UnityEngine.UI.Slider>() == null);
                hovered = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject) ?? hit.gameObject;
                if (TouchDiagnostics.Enabled)
                    TouchDiagnostics.Write($"[GestureControllers.Touch] begin build={typeof(MenubookTouch).Assembly.ManifestModule.ModuleVersionId} side={candidate} surface={TouchName(contactSurface)} graphic={TouchName(hit.gameObject)} target={TouchName(hovered)} scroll={hit.gameObject.GetComponentInParent<UnityEngine.UI.ScrollRect>() != null} distance={hit.distance:F4}");
                ExecuteEvents.ExecuteHierarchy(hovered, data, ExecuteEvents.pointerEnterHandler);
                data.pressPosition = data.position;
                data.pointerPressRaycast = hit;
                DirectTouchSurfaces.Pulse(side);
                // Wait for deliberate sideways travel before beginning native scrolling.
            }
            if (contactSurface == null || hovered == null || !(contactSurface == hitSurface || contactSurface.IsChildOf(hitSurface) || hitSurface.IsChildOf(contactSurface))) { Release(); return; }
            var originalClick = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hovered);
            var currentClick = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject);
            // Non-clickable graphics are not a new control. A viewport can be a
            // sibling canvas and its hit can leave the label's small rectangle.
            // Preserve the acquired button; actual travel still cancels the tap.
            if (currentClick == null && originalClick != null) currentClick = originalClick;
            if (currentClick != originalClick || (currentClick == null && hit.gameObject != hovered))
            {
                if (TouchDiagnostics.Enabled)
                    TouchDiagnostics.Write($"[GestureControllers.Touch] target-change from={TouchName(hovered)} to={TouchName(currentClick != null ? currentClick : hit.gameObject)} cancel={originalClick != null}");
                if (originalClick != null) tapGate.SuppressClick();
                else if (currentClick != null && !tapGate.Scrolling && !tapGate.ClickSuppressed)
                {
                    contactOrigin = contactSurface.InverseTransformPoint(hit.worldPosition);
                    tapGate = new TouchTapGate(Time.unscaledTime, hit.gameObject.GetComponentInParent<UnityEngine.UI.ScrollRect>() != null
                        && hit.gameObject.GetComponentInParent<UnityEngine.UI.Slider>() == null);
                }
                ExecuteEvents.ExecuteHierarchy(hovered, data, ExecuteEvents.pointerExitHandler);
                hovered = currentClick ?? hit.gameObject;
                ExecuteEvents.ExecuteHierarchy(hovered, data, ExecuteEvents.pointerEnterHandler);
            }
            Vector3 movement = contactSurface.TransformVector(contactSurface.InverseTransformPoint(hit.worldPosition) - contactOrigin);
            Vector3 normal = module.uiCamera.transform.forward;
            float tangential = (movement - normal * Vector3.Dot(movement, normal)).magnitude;
            // Allow the index finger collider radius at the surface, not just the tip transform origin.
            bool wasScrolling = tapGate.Scrolling;
            // Device velocity remains available when the avatar finger is stopped by the panel.
            Vector3 velocity = Player.local.transform.rotation * PlayerControl.GetHand(side).GetHandVelocity();
            float inwardSpeed = Vector3.Dot(velocity, normal);
            float lateralSpeed = (velocity - normal * inwardSpeed).magnitude;
            bool commitPress = hit.distance <= .06f && tapGate.TryCommit(Time.unscaledTime, tangential, inwardSpeed, lateralSpeed);
            if (!wasScrolling && tapGate.Scrolling && TouchDiagnostics.Enabled)
                TouchDiagnostics.Write($"[GestureControllers.Touch] scroll target={TouchName(hovered)} lateral={tangential:F4}");
            if (commitPress)
            {
                CommitTap(module, hit, false);
                if (!Active || data == null) { Release(); return; }
            }
            if (dragging == null && tapGate.Scrolling)
            {
                var scroll = hovered.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                if (scroll != null) BeginDrag(scroll.gameObject);
            }
            if (dragging != null)
            {
                data.current = dragging;
                ExecuteEvents.Execute(dragging, data, ExecuteEvents.dragHandler);
            }
        }
        private static void CommitTap(PointerInputModule module, RaycastResult hit, bool finishing)
        {
            Pointer.activeSide = side;
            if (finishing && contactSurface != null)
                module.uiCamera.transform.SetPositionAndRotation(hit.worldPosition - contactNormal * .04f, Quaternion.LookRotation(contactNormal, contactSurface.up));
            var target = hovered;
            var eventData = data;
            var feedbackSurface = contactSurface;
            if (finishing && dragging != null)
            {
                ExecuteEvents.Execute(dragging, eventData, ExecuteEvents.endDragHandler);
                dragging = null; eventData.pointerDrag = null;
            }
            bool confirmed;
            bool dispatched = false;
            using (var feedback = TouchActivationFeedback.Begin(target))
            {
                var click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
                var drag = ExecuteEvents.GetEventHandler<IDragHandler>(target);
                bool directDrag = target.GetComponentInParent<UnityEngine.UI.ScrollRect>() == null
                    || target.GetComponentInParent<UnityEngine.UI.Slider>() != null;
                eventData.current = target;
                pressed = ExecuteEvents.ExecuteHierarchy(target, eventData, ExecuteEvents.pointerDownHandler);
                if (pressed == null) pressed = click;
                eventData.pointerPress = pressed; eventData.current = pressed;
                if (data != null && Active && click != null) dispatched = ExecuteEvents.Execute(click, eventData, ExecuteEvents.pointerClickHandler);
                if (!finishing && data != null && Active && drag != null && drag != dragging && directDrag) BeginDrag(drag);
                confirmed = feedback.Confirmed;
            }
            if (TouchDiagnostics.Enabled)
                TouchDiagnostics.Write($"[GestureControllers.Touch] click target={TouchName(target)} finishing={finishing} dispatched={dispatched} accepted={confirmed} active={Active}");
            if (confirmed && TouchHandPolicy.InGameplay)
            {
                TouchRipple.Play(feedbackSurface, hit.worldPosition, module.uiCamera);
                DirectTouchSurfaces.Pulse(side, true);
            }
        }
        private static void BeginDrag(GameObject target)
        {
            if (dragging != null) ExecuteEvents.Execute(dragging, data, ExecuteEvents.endDragHandler);
            dragging = target;
            data.pointerDrag = dragging;
            ExecuteEvents.Execute(dragging, data, ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.Execute(dragging, data, ExecuteEvents.beginDragHandler);
        }
        private static bool FindHit(PointerInputModule module, Side handSide, out RaycastResult hit)
        {
            hit = default;
            if (!DirectTouchSurfaces.Allows(handSide)) return false;
            var hand = handSide == Side.Left ? Player.currentCreature.handLeft : Player.currentCreature.handRight;
            Transform tip = hand?.fingerIndex?.tip;
            if (tip == null || hand.grabbedHandle != null) return false;
            if (DirectTouchSurfaces.TryContact(handSide, out Transform physicalRoot, out Vector3 physicalPoint))
                if (FindOnSurface(module, physicalPoint, physicalRoot, out hit)) return true;
            var editor = MenuTouchContext.InputRoot;
            if (editor != null) return FindOnSurface(module, tip.position, editor, out hit);
            var menu = UIPlayerMenu.instance;
            if (menu != null && menu.IsShownToPlayer && FindOnSurface(module, tip.position, menu.transform, out hit)) return true;
            foreach (var root in DirectTouchSurfaces.Roots)
                if (root != null && root.gameObject.activeInHierarchy && FindOnSurface(module, tip.position, root, out hit)) return true;
            return false;
        }
        private static bool FindOnSurface(PointerInputModule module, Vector3 tip, Transform surface, out RaycastResult hit)
        {
            hit = default;
            if (!DirectTouchSurfaces.Contains(surface, tip)) return false;
            Vector3 direction = surface.forward;
            if (Vector3.Dot(direction, surface.position - Player.local.head.transform.position) < 0) direction = -direction;
            var camera = module.uiCamera;
            camera.transform.SetPositionAndRotation(tip - direction * .04f, Quaternion.LookRotation(direction, surface.up));
            data.position = new Vector2(camera.pixelWidth * .5f, camera.pixelHeight * .5f);
            results.Clear();
            // Hide only our physical slabs from UI raycasts, without removing their physics shapes.
            int oldMask = camera.cullingMask;
            camera.cullingMask &= ~(1 << 2);
            DirectTouchSurfaces.SuspendColliders();
            try { EventSystem.current.RaycastAll(data, results); }
            finally { DirectTouchSurfaces.RestoreColliders(); camera.cullingMask = oldMask; }
            RaycastResult fallback = default;
            foreach (var result in results)
            {
                if (result.module.eventCamera != camera) continue;
                if (result.distance < .02f || result.distance > .06f ||
                    !result.gameObject.transform.IsChildOf(surface)) continue;
                if (fallback.gameObject == null) fallback = result;
                var backgroundScroll = fallback.gameObject.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                bool sameScroll = backgroundScroll != null && backgroundScroll == result.gameObject.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                if (ExecuteEvents.GetEventHandler<IPointerClickHandler>(result.gameObject) != null
                    && (result.gameObject.transform.IsChildOf(fallback.gameObject.transform) || sameScroll))
                { hitSurface = surface; hit = result; return true; }
            }
            if (fallback.gameObject != null) { hitSurface = surface; hit = fallback; return true; }
            return false;
        }
    }
    [HarmonyPatch(typeof(PointerInputModule), nameof(PointerInputModule.Process))]
    internal static class MenubookTouchInput
    {
        [HarmonyPrefix]
        internal static bool Process(PointerInputModule __instance)
        {
            if (!MenubookTouch.Active) { MenubookTouch.SyncInput(); return __instance.Pointer != null; }
            MenubookTouch.Process(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(Pointer), "ManagedUpdate")]
    internal static class MenubookTouchPointer
    {
        [HarmonyPrefix]
        internal static bool Update(Pointer __instance)
        {
            MenubookTouch.SyncInput();
            if (!MenubookTouch.Active) return true;
            if (__instance.isPointingUI) __instance.StopPointing();
            if (PointerInputModule.local != null)
            {
                PointerInputModule.local.enabled = true;
                PointerInputModule.local.Active = true;
            }
            return false;
        }
    }

    public enum MenuAnchor { Hand, Fixed }
    public enum MenuInteraction { Ray, Touch }
}
