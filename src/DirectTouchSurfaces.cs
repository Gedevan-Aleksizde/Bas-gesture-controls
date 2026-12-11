using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using UnityEngine.UI;

namespace ImmersiveGestures
{
    internal sealed class DirectTouchSurfaces : ThunderBehaviour
    {
        private static DirectTouchSurfaces driver;
        private static readonly Canvas[] contactCanvas = new Canvas[2];
        private static readonly Vector3[] contactPoint = new Vector3[2];
        private static readonly float[] contactTime = { -1, -1 };
        internal static bool Contains(Transform root, Vector3 point, float margin = 0)
        {
            var canvas = root == null ? null : root.GetComponent<Canvas>();
            if (driver == null || canvas == null || !driver.surfaces.TryGetValue(canvas, out var surface)) return true;
            var local = root.InverseTransformPoint(point);
            var scale = root.lossyScale;
            var bounds = surface.ContentRect;
            return HandPanelConstraintMath.NearRectangle(local, bounds.xMin, bounds.xMax, bounds.yMin, bounds.yMax,
                margin / Mathf.Max(.000001f, Mathf.Abs(scale.x)), margin / Mathf.Max(.000001f, Mathf.Abs(scale.y)));
        }
        internal static bool VisualPlane(Transform root, Vector3 probe, out Vector3 point, out Vector3 normal)
        {
            point = Vector3.zero; normal = Vector3.forward;
            var canvas = root == null ? null : root.GetComponent<Canvas>();
            return driver != null && canvas != null && driver.surfaces.TryGetValue(canvas, out var surface) &&
                surface != null && surface.VisualPlane(probe, out point, out normal);
        }
        internal static void RecordContact(Side side, Canvas canvas, Vector3 worldPoint)
        {
            int i = (int)side;
            contactCanvas[i] = canvas;
            contactPoint[i] = canvas.transform.InverseTransformPoint(worldPoint);
            contactTime[i] = Time.unscaledTime;
        }
        internal static void EndContact(Side side, Canvas canvas)
        {
            int i = (int)side;
            if (contactCanvas[i] == canvas) { contactCanvas[i] = null; contactTime[i] = -1; }
        }
        internal static bool TryContact(Side side, out Transform root, out Vector3 point)
        {
            int i = (int)side;
            var canvas = contactCanvas[i];
            root = null; point = Vector3.zero;
            if (!TouchHandPolicy.InGameplay || !Allows(side) || canvas == null ||
                Time.unscaledTime - contactTime[i] > .08f || !IsAvailable(canvas)) return false;
            root = canvas.transform;
            point = root.TransformPoint(contactPoint[i]);
            var hand = side == Side.Left ? Player.currentCreature?.handLeft : Player.currentCreature?.handRight;
            var tip = hand?.fingerIndex?.tip;
            Vector3 outward = root.forward;
            if (Player.local != null && Vector3.Dot(Player.local.head.transform.position - point, outward) < 0) outward = -outward;
            // A recently recorded contact is not a current contact after withdrawal.
            if (tip == null || hand.grabbedHandle != null || !TouchHandPolicy.WithinContactDepth(tip.position, point, outward))
            { EndContact(side, canvas); root = null; point = Vector3.zero; return false; }
            return true;
        }
        private static readonly List<Collider> suspended = new List<Collider>();
        private static readonly List<int> savedLayers = new List<int>();
        private static readonly List<GraphicRaycaster> raycasters = new List<GraphicRaycaster>();
        private static readonly List<LayerMask> blockingMasks = new List<LayerMask>();
        private static int queryDepth;
        internal static void SuspendColliders()
        {
            if (queryDepth++ > 0 || driver == null) return;
            foreach (var surface in driver.surfaces.Values)
            {
                if (surface == null) continue;
                var collider = surface.GetComponent<BoxCollider>();
                if (collider == null || !collider.enabled) continue;
                // Do not disable solid colliders: that recreates shapes and can
                // discard hand/body IgnoreCollision pairs between physics ticks.
                suspended.Add(collider); savedLayers.Add(collider.gameObject.layer);
                collider.gameObject.layer = 2; // Unity's Ignore Raycast layer, only during this query.
                var raycaster = surface.Canvas == null ? null : surface.Canvas.GetComponent<GraphicRaycaster>();
                if (raycaster != null)
                {
                    raycasters.Add(raycaster); blockingMasks.Add(raycaster.blockingMask);
                    raycaster.blockingMask = (int)raycaster.blockingMask & ~(1 << 2);
                }
            }
        }
        internal static void RestoreColliders()
        {
            if (--queryDepth > 0) return;
            for (int i = 0; i < suspended.Count; i++)
                if (suspended[i] != null) suspended[i].gameObject.layer = savedLayers[i];
            for (int i = 0; i < raycasters.Count; i++)
                if (raycasters[i] != null) raycasters[i].blockingMask = blockingMasks[i];
            suspended.Clear(); savedLayers.Clear(); raycasters.Clear(); blockingMasks.Clear(); queryDepth = 0;
        }
        private readonly Dictionary<Canvas, DirectTouchSurface> surfaces = new Dictionary<Canvas, DirectTouchSurface>();
        private readonly List<Transform> roots = new List<Transform>();
        private UIPlayerMenu registeredMenu;
        private Transform registeredPanel;
        internal static void EnsureMenu(UIPlayerMenu menu)
        {
            if (driver == null || menu == null || driver.registeredMenu == menu) return;
            driver.Register(menu);
            driver.registeredMenu = menu;
            if (GestureScript.DebugLog) Debug.Log($"[GestureControllers] Menu touch surfaces registered: {driver.surfaces.Count}.");
        }
        private readonly Queue<Canvas> pending = new Queue<Canvas>();
        private readonly HashSet<Canvas> queued = new HashSet<Canvas>();
        private readonly List<Canvas> stale = new List<Canvas>();
        internal static void QueueCanvas(Canvas canvas)
        {
            if (driver == null || canvas == null || canvas.rootCanvas.renderMode != RenderMode.WorldSpace ||
                driver.surfaces.ContainsKey(canvas) || !driver.queued.Add(canvas)) return;
            driver.pending.Enqueue(canvas);
        }
        private void RegisterPending()
        {
            // At most one newly created canvas per frame, never a scene-wide poll.
            if (pending.Count == 0) return;
            var canvas = pending.Dequeue(); queued.Remove(canvas);
            if (canvas == null) return;
            var editor = MenuTouchContext.InputRoot;
            if (canvas.GetComponentInParent<UIPlayerMenu>() != null || canvas.GetComponentInParent<UIWaveSpawner>() != null ||
                canvas.GetComponentInParent<UIItemSpawner>() != null || canvas.GetComponentInParent<UIWorldMapBoard>() != null ||
                canvas.GetComponentInParent<UIWorldMap>() != null ||
                (editor != null && canvas.transform.IsChildOf(editor))) Add(canvas);
        }
        internal static IReadOnlyList<Transform> Roots => driver != null ? driver.roots : empty;
        // Suppress gesture acquisition on approach without owning native UI input early.
        internal static bool BlocksGestures => TouchHandPolicy.InGameplay && GestureScript.MenuInput == MenuInteraction.Touch
            && (Roots.Count > 0 || MenubookTouch.Active);
        private static readonly Transform[] empty = new Transform[0];
        private static readonly Side[] sides = { Side.Left, Side.Right };
        internal static Side PointerHand => GameManager.options != null ? GameManager.options.uiPointerHand : Pointer.activeSide;
        internal static bool Allows(Side side) => TouchHandPolicy.Allows(side, PointerHand, GestureScript.TouchBothHands);
        private static int visibilityFrame = -1;
        private static bool visibleSurface, visibleBoth;
        private static Side visibleHand;
        private static Creature visiblePlayer;
        internal static bool HasVisibleSurface
        {
            get
            {
                if (visibilityFrame != Time.frameCount || visiblePlayer != Player.currentCreature || visibleBoth != GestureScript.TouchBothHands || visibleHand != PointerHand)
                {
                    visibilityFrame = Time.frameCount; visiblePlayer = Player.currentCreature;
                    visibleBoth = GestureScript.TouchBothHands; visibleHand = PointerHand;
                    visibleSurface = ComputeHasVisibleSurface;
                }
                return visibleSurface;
            }
        }
        private static bool ComputeHasVisibleSurface
        {
            get
            {
                if (!TouchHandPolicy.InGameplay || driver == null || driver.roots.Count == 0 || Player.currentCreature == null) return false;
                foreach (Side side in sides)
                {
                    if (!Allows(side)) continue;
                    var hand = side == Side.Left ? Player.currentCreature.handLeft : Player.currentCreature.handRight;
                    var tip = hand?.fingerIndex?.tip;
                    if (tip != null)
                        foreach (var root in driver.roots)
                        {
                            if (root == null) continue;
                            var rect = root as RectTransform;
                            if (rect != null && Mathf.Abs(Vector3.Dot(tip.position - root.position, root.forward)) < .08f &&
                                Contains(root, tip.position)) return true;
                        }

                }
                return false;
            }
        }

        internal static void StartTracking()
        {
            if (driver != null) return;
            var go = new GameObject("GestureControllers direct-touch surfaces");
            DontDestroyOnLoad(go);
            driver = go.AddComponent<DirectTouchSurfaces>();
            driver.Refresh();
        }
        internal static void StopTracking()
        {
            visibilityFrame = -1;
            if (driver == null) return;
            foreach (var surface in driver.surfaces.Values)
                if (surface != null) { surface.gameObject.SetActive(false); Destroy(surface.gameObject); }
            driver.surfaces.Clear(); driver.roots.Clear();
            Destroy(driver.gameObject); driver = null;
        }
        public override ManagedLoops EnabledManagedLoops => ManagedLoops.Update | ManagedLoops.LateUpdate;

        protected override void ManagedLateUpdate() { ConstrainHands(); }
        private static void ConstrainHands()
        {
            if (Player.local == null) return;
            HandPanelConstraint.Apply(Player.local.GetHand(Side.Left));
            HandPanelConstraint.Apply(Player.local.GetHand(Side.Right));
        }
        protected override void ManagedUpdate()
        {
            var panel = MenuTouchContext.InputRoot;
            if (panel != null && panel != registeredPanel) { Register(panel); registeredPanel = panel; }
            visibilityFrame = -1;
            RegisterPending();
            stale.Clear();
            roots.Clear();
            foreach (var pair in surfaces)
            {
                var surface = pair.Value;
                if (surface == null || pair.Key == null) { stale.Add(pair.Key); continue; }
                bool enabled = TouchHandPolicy.InGameplay && GestureScript.MenuInput == MenuInteraction.Touch && IsAvailable(pair.Key) && NearPlayerHands(pair.Key, surface.gameObject.activeSelf);
                if (surface.gameObject.activeSelf != enabled) surface.gameObject.SetActive(enabled);
                if (enabled) surface.Resize(pair.Key);
                if (enabled) roots.Add(pair.Key.transform);
            }
            foreach (var key in stale)
            {
                if (surfaces.TryGetValue(key, out var old) && old != null) Destroy(old.gameObject);
                surfaces.Remove(key);
            }
        }
        private static bool NearPlayerHands(Canvas canvas, bool wasActive)
        {
            if (Player.currentCreature == null || canvas == null) return false;
            var rect = canvas.transform as RectTransform;
            if (rect == null) return false;
            float depth = wasActive ? .45f : .35f, margin = wasActive ? .25f : .2f;
            foreach (var side in sides)
            {
                if (!Allows(side)) continue;
                var hand = side == Side.Left ? Player.currentCreature.handLeft : Player.currentCreature.handRight;
                var tip = hand?.fingerIndex?.tip;
                if (tip == null || hand.grabbedHandle != null) continue;
                if (NearCanvasPoint(rect, tip.position, depth, margin)) return true;
                var tracked = Player.local?.GetHand(side);
                if (tracked?.grip != null && NearCanvasPoint(rect, tracked.grip.transform.position, depth, margin)) return true;
            }
            return false;
        }
        private static bool NearCanvasPoint(RectTransform rect, Vector3 point, float depth, float margin)
        {
            if (Mathf.Abs(Vector3.Dot(point - rect.position, rect.forward)) > depth) return false;
            return Contains(rect, point, margin);
        }
        private static bool IsAvailable(Canvas canvas)
        {
            return driver != null && canvas != null && driver.surfaces.TryGetValue(canvas, out var surface) &&
                surface != null && surface.Available;
        }
        private void Refresh()
        {
            foreach (var owner in Resources.FindObjectsOfTypeAll<UIPlayerMenu>()) Register(owner);
            foreach (var owner in Resources.FindObjectsOfTypeAll<UIWaveSpawner>()) Register(owner);
            foreach (var owner in Resources.FindObjectsOfTypeAll<UIItemSpawner>()) Register(owner);
            foreach (var owner in Resources.FindObjectsOfTypeAll<UIWorldMapBoard>()) Register(owner);
            foreach (var owner in Resources.FindObjectsOfTypeAll<UIWorldMap>()) Register(owner);
            if (MenuTouchContext.InputRoot != null) Register(MenuTouchContext.InputRoot);
            var stale = new List<Canvas>();
            foreach (var pair in surfaces) if (pair.Key == null || pair.Value == null) stale.Add(pair.Key);
            foreach (var key in stale)
            {
                if (surfaces.TryGetValue(key, out var surface) && surface != null)
                { surface.gameObject.SetActive(false); Destroy(surface.gameObject); }
                surfaces.Remove(key);
            }
        }
        private void Register(Component owner)
        {
            if (owner == null || !owner.gameObject.scene.IsValid()) return;
            foreach (var canvas in owner.GetComponentsInChildren<Canvas>(true)) Add(canvas);
            Add(owner.GetComponentInParent<Canvas>());
        }
        private void Add(Canvas canvas)
        {
            if (canvas == null || canvas.rootCanvas.renderMode != RenderMode.WorldSpace || surfaces.ContainsKey(canvas)) return;
            // Exclude the visual-only ripples and non-interactive helper canvases.
            if (canvas.GetComponentInChildren<Graphic>(true) == null) return;
            var go = new GameObject("GestureControllers touch contact");
            go.transform.SetParent(transform, false);
            go.layer = GameManager.GetLayer(LayerName.MovingItem);
            go.AddComponent<Rigidbody>();
            go.AddComponent<BoxCollider>();
            var surface = go.AddComponent<DirectTouchSurface>();
            surface.Initialize(canvas);
            surfaces[canvas] = surface;
            go.SetActive(false);
        }
        internal static void Pulse(Side side, bool decision = false)
        {
            if (!TouchHandPolicy.InGameplay || !Allows(side)) return;
            var hand = PlayerControl.GetHand(side);
            if (hand != null) hand.HapticShort(decision ? .7f : .25f);
        }
    }
    [HarmonyLib.HarmonyPatch(typeof(GraphicRegistry), nameof(GraphicRegistry.RegisterGraphicForCanvas))]
    internal static class TouchCanvasRegistration
    {
        [HarmonyLib.HarmonyPostfix]
        private static void Postfix(Canvas __0) { DirectTouchSurfaces.QueueCanvas(__0); }
    }
    internal sealed class DirectTouchSurface : ThunderBehaviour
    {
        internal Canvas Canvas { get; private set; }
        private readonly Vector3[] corners = new Vector3[4];
        private int boundsFrame = -1;
        private Rect contentRect;
        internal Rect ContentRect
        {
            get
            {
                if (boundsFrame == Time.frameCount) return contentRect;
                boundsFrame = Time.frameCount;
                bool found = false;
                Vector2 min = default, max = default;
                var graphics = GraphicRegistry.GetGraphicsForCanvas(Canvas);
                for (int i = 0; i < graphics.Count; i++)
                {
                    var graphic = graphics[i];
                    if (graphic == null || !graphic.isActiveAndEnabled || graphic.color.a < .01f) continue;
                    graphic.rectTransform.GetWorldCorners(corners);
                    for (int c = 0; c < 4; c++)
                    {
                        Vector2 point = Canvas.transform.InverseTransformPoint(corners[c]);
                        if (!found) { min = max = point; found = true; }
                        else { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
                    }
                }
                contentRect = found ? Rect.MinMaxRect(min.x, min.y, max.x, max.y) : ((RectTransform)Canvas.transform).rect;
                return contentRect;
            }
        }
        private Rigidbody body;
        private BoxCollider box;
        private sealed class VisualEntry
        {
            internal Graphic graphic;
            internal Transform parent;
            internal readonly List<RectMask2D> rectangles = new List<RectMask2D>();
            internal readonly List<Mask> masks = new List<Mask>();
            internal readonly List<CanvasGroup> groups = new List<CanvasGroup>();
        }
        private readonly Dictionary<Graphic, VisualEntry> visualCache = new Dictionary<Graphic, VisualEntry>();
        private readonly List<CanvasGroup> canvasGroups = new List<CanvasGroup>();
        private UIPlayerMenu menu;
        private Transform canvasParent;
        internal bool Available
        {
            get
            {
                if (Canvas == null || !Canvas.isActiveAndEnabled || !Canvas.gameObject.scene.IsValid()) return false;
                if (canvasParent != Canvas.transform.parent) CacheParents();
                var scale = Canvas.transform.lossyScale;
                if (Mathf.Abs(scale.x) < .000001f || Mathf.Abs(scale.y) < .000001f || (menu != null && !menu.IsShownToPlayer)) return false;
                foreach (var group in canvasGroups)
                    if (group != null && (!group.interactable || !group.blocksRaycasts || group.alpha < .05f)) return false;
                return true;
            }
        }
        private void CacheParents()
        {
            canvasParent = Canvas.transform.parent;
            menu = Canvas.GetComponentInParent<UIPlayerMenu>();
            Canvas.GetComponentsInParent<CanvasGroup>(true, canvasGroups);
        }
        internal bool VisualPlane(Vector3 probe, out Vector3 point, out Vector3 normal)
        {
            var root = Canvas.transform;
            var rect = (RectTransform)root;
            Vector3 origin = root.TransformPoint(rect.rect.center);
            Vector3 outward = root.forward;
            if (Vector3.Dot(Player.local.head.transform.position - origin, outward) < 0) outward = -outward;
            point = origin; normal = outward;
            bool found = false;
            float nearest = float.NegativeInfinity;
            // Unity maintains this live list; disabled/destroyed graphics disappear automatically.
            var graphics = GraphicRegistry.GetGraphicsForCanvas(Canvas);
            for (int i = 0; i < graphics.Count; i++)
            {
                var graphic = graphics[i];
                if (graphic == null || !graphic.isActiveAndEnabled || graphic.color.a < .01f) continue;
                if (!visualCache.TryGetValue(graphic, out var entry))
                {
                    entry = new VisualEntry { graphic = graphic };
                    visualCache.Add(graphic, entry);
                }
                if (entry.parent != graphic.transform.parent || entry.parent == null)
                {
                    entry.parent = graphic.transform.parent;
                    graphic.GetComponentsInParent<RectMask2D>(true, entry.rectangles);
                    graphic.GetComponentsInParent<Mask>(true, entry.masks);
                    graphic.GetComponentsInParent<CanvasGroup>(true, entry.groups);
                }
                bool visible = true;
                foreach (var group in entry.groups)
                    if (group != null && group.alpha < .05f) { visible = false; break; }
                if (!visible) continue;
                var face = graphic.rectTransform;
                Vector3 faceNormal = face.forward;
                float denominator = Vector3.Dot(outward, faceNormal);
                if (Mathf.Abs(denominator) < .5f) continue;
                Vector3 projection = probe + outward * (Vector3.Dot(face.position - probe, faceNormal) / denominator);
                if (!face.rect.Contains(face.InverseTransformPoint(projection))) continue;
                foreach (var mask in entry.rectangles)
                    if (mask != null && mask.isActiveAndEnabled && !mask.rectTransform.rect.Contains(mask.rectTransform.InverseTransformPoint(projection)))
                    { visible = false; break; }
                foreach (var mask in entry.masks)
                    if (mask != null && mask.isActiveAndEnabled && !mask.rectTransform.rect.Contains(mask.rectTransform.InverseTransformPoint(projection)))
                    { visible = false; break; }
                if (!visible) continue;
                float depth = Vector3.Dot(projection - origin, outward);
                if (depth < nearest) continue;
                nearest = depth; found = true; point = projection;
                normal = denominator < 0 ? -faceNormal : faceNormal;
            }
            return found;
        }
        private Vector3 targetPosition;
        private Quaternion targetRotation;
        private bool initialized, policySet;
        private Creature policyCreature;
        private Side policyHand;
        private bool policyBoth;
        private readonly float[] lastPulse = { -1, -1 };
        private readonly HashSet<Collider>[] contacts = { new HashSet<Collider>(), new HashSet<Collider>() };

        internal void Initialize(Canvas canvas)
        {
            Canvas = canvas;
            CacheParents();
            body = GetComponent<Rigidbody>();
            box = GetComponent<BoxCollider>();
            body.isKinematic = true; body.useGravity = false;
            body.detectCollisions = false;
            box.enabled = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            box.isTrigger = false;
            box.contactOffset = .001f;
            Resize(canvas);
        }
        internal void Resize(Canvas canvas)
        {
            var rect = (RectTransform)canvas.transform;
            var scale = canvas.transform.lossyScale;
            const float thickness = .012f;
            Vector3 size = new Vector3(Mathf.Abs(rect.rect.width * scale.x), Mathf.Abs(rect.rect.height * scale.y), thickness);
            if (box.size != size) box.size = size;
            Vector3 forward = canvas.transform.forward;
            float face = Player.local != null && Vector3.Dot(Player.local.head.transform.position - canvas.transform.position, forward) < 0 ? -1 : 1;
            // Put the slab behind the visible UI, leaving its front face at the UI plane.
            targetPosition = canvas.transform.TransformPoint(rect.rect.center) - forward * face * thickness * .5f;
            targetRotation = canvas.transform.rotation;
            if (!initialized || !gameObject.activeInHierarchy)
            {
                body.position = targetPosition; body.rotation = targetRotation;
                initialized = true;
            }
            // Interaction uses the constrained fingertip and UGUI raycasts, not physics contacts.
        }
        public override ManagedLoops EnabledManagedLoops => ManagedLoops.FixedUpdate;
        protected override void ManagedOnEnable() { base.ManagedOnEnable(); initialized = false; policySet = false; }
        protected override void ManagedFixedUpdate()
        {
            if (Canvas == null) { gameObject.SetActive(false); return; }
            if (body.position != targetPosition) body.MovePosition(targetPosition);
            if (body.rotation != targetRotation) body.MoveRotation(targetRotation);
        }
        private void ConfigureHands()
        {
            var player = Player.currentCreature;
            var selected = DirectTouchSurfaces.PointerHand;
            if (player == null || (policySet && policyCreature == player && policyHand == selected && policyBoth == GestureScript.TouchBothHands)) return;
            policySet = true; policyCreature = player; policyHand = selected; policyBoth = GestureScript.TouchBothHands;
            var colliders = new HashSet<Collider>(player.GetComponentsInChildren<Collider>(true));
            if (Player.local != null)
                foreach (var collider in Player.local.GetComponentsInChildren<Collider>(true)) colliders.Add(collider);
            foreach (var collider in colliders)
            {
                if (collider == null || collider == box) continue;
                var hand = collider.GetComponentInParent<RagdollHand>();
                bool allowed = hand != null && hand.creature == player && DirectTouchSurfaces.Allows(hand.side);
                if (Physics.GetIgnoreCollision(box, collider) == allowed) Physics.IgnoreCollision(box, collider, !allowed);
            }
        }
        private void OnCollisionEnter(Collision collision) { Contact(collision); }
        private void OnCollisionStay(Collision collision) { Contact(collision); }
        private void OnCollisionExit(Collision collision)
        {
            var hand = collision.collider.GetComponentInParent<RagdollHand>();
            if (hand == null || hand.creature != Player.currentCreature) return;
            int side = (int)hand.side;
            contacts[side].Remove(collision.collider);
            if (contacts[side].Count == 0) DirectTouchSurfaces.EndContact(hand.side, Canvas);
        }
        private void Contact(Collision collision)
        {
            if (!TouchHandPolicy.InGameplay || GestureScript.MenuInput != MenuInteraction.Touch || Canvas == null || collision.contactCount == 0) return;
            var other = collision.collider;
            var hand = other.GetComponentInParent<RagdollHand>();
            if (hand == null || hand.creature != Player.currentCreature || hand.grabbedHandle != null || !DirectTouchSurfaces.Allows(hand.side)) return;
            var index = hand.fingerIndex;
            Vector3 point = collision.GetContact(0).point;
            bool indexContact = other == index.distal.collider || other == index.intermediate.collider || other == index.proximal.collider;
            if (!indexContact && (index.tip == null || Vector3.Distance(index.tip.position, point) > .035f)) return;
            int side = (int)hand.side;
            contacts[side].Add(other);
            DirectTouchSurfaces.RecordContact(hand.side, Canvas, point);
            if (Time.unscaledTime - lastPulse[side] < .1f) return;
            lastPulse[side] = Time.unscaledTime;
            DirectTouchSurfaces.Pulse(hand.side);
        }
        protected override void ManagedOnDisable()
        {
            DirectTouchSurfaces.EndContact(Side.Left, Canvas); DirectTouchSurfaces.EndContact(Side.Right, Canvas);
            base.ManagedOnDisable();
            contacts[0].Clear(); contacts[1].Clear();
            visualCache.Clear();
        }
    }
}
