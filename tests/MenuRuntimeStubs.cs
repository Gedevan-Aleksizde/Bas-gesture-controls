// Minimal Unity/ThunderRoad doubles for deterministic tests outside the game.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class SerializeField : Attribute { }
    public class Object
    {
        public string name;
        public bool destroyed; public bool activeInHierarchy = true;
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.destroyed;
            bool bn = ReferenceEquals(b, null) || b.destroyed;
            return an || bn ? an == bn : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => base.GetHashCode();
        public static void Destroy(Object obj) { if (obj != null) obj.destroyed = true; }
    }
    public class Component : Object
    {
        public Transform transform = new Transform(); public bool enabled = true;
        public GameObject gameObject = new GameObject();
        public bool isActiveAndEnabled => enabled && gameObject.activeInHierarchy;
        public object attachedComponent;
        public T GetComponent<T>() where T : class => attachedComponent as T;
        public T GetComponentInChildren<T>() where T : class => null;
    }
    public class MonoBehaviour : Component { }
    public class GameObject : Object
    {
        public GameObject clickHandler;
        public bool nonClickable;
        public object parentComponent; public T GetComponentInParent<T>() where T : class { if (parentComponent is T value) return value; if (parentComponent is object[] values) foreach (var item in values) if (item is T match) return match; return null; }

        public Transform transform = new Transform();
        public readonly List<string> events = new List<string>();
        public T AddComponent<T>() where T : Component, new() => new T { gameObject = this, transform = transform };
    }
    public class RectTransform : Transform { public Rect rect = new Rect(-1,-1,2,2); }
    public static class RectTransformUtility
    {
        public static bool ScreenPointToWorldPointInRectangle(RectTransform area, Vector3 point, Camera camera, out Vector3 world)
        { world = point; return true; }
    }
    public class Transform : Object
    {
        public Transform transform => this;
        public Vector3 position;
        public Quaternion rotation;
        public Transform parent;
        public Vector3 localPosition;
        public Vector3 forward => new Vector3 { z = 1 };
        public Vector3 up => Vector3.up;
        public void SetPositionAndRotation(Vector3 p, Quaternion q) { position = p; rotation = q; }
        public bool IsChildOf(Transform root) => this == root || (parent != null && parent.IsChildOf(root));
        public Vector3 TransformPoint(Vector3 point) => position + point;
        public Vector3 InverseTransformPoint(Vector3 point) => point - position;
        public Vector3 localScale;
        public Vector3 lossyScale = Vector3.one;
        public int childCount => 0;
        public Object gameObject = new Object();
        public Transform GetChild(int index) => null;
        public T GetComponent<T>() where T : class => null;
        public float yaw;
        public Vector3 TransformVector(Vector3 v)
        {
            double radians = yaw * Math.PI / 180;
            return new Vector3 { x = (float)(v.x * Math.Cos(radians) + v.z * Math.Sin(radians)), y = v.y, z = (float)(v.z * Math.Cos(radians) - v.x * Math.Sin(radians)) };
        }
        private Vector3 angles;
        public Vector3 eulerAngles
        {
            get { if (destroyed) throw new InvalidOperationException("Destroyed transform accessed"); return angles; }
            set => angles = value;
        }
    }
    public class Camera : Component
    {
        public int cullingMask = -1; public static Camera main = new Camera(); public int pixelWidth = 100, pixelHeight = 100;
        public Vector3 WorldToViewportPoint(Vector3 point) => new Vector3 { x = .5f + point.x / point.z, y = .5f + point.y / point.z, z = point.z };
        public Vector3 WorldToScreenPoint(Vector3 point) => WorldToViewportPoint(point);
    }
    public struct Ray
    {
        public Vector3 origin, direction;
        public Ray(Vector3 origin, Vector3 direction) { this.origin = origin; this.direction = direction / direction.magnitude; }
        public Vector3 GetPoint(float distance) => origin + direction * distance;
    }
    public struct Plane
    {
        private Vector3 normal, point;
        public Plane(Vector3 normal, Vector3 point) { this.normal = normal; this.point = point; }
        public bool Raycast(Ray ray, out float distance)
        {
            float denominator = ray.direction.z;
            distance = denominator == 0 ? 0 : (point.z - ray.origin.z) / denominator;
            return distance > 0;
        }
    }
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } public static Vector2 zero => new Vector2(); }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 down => new Vector3 { y = -1 };
        public static Vector3 forward => new Vector3 { z = 1 };
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 operator -(Vector3 a) => a * -1;
        public static Vector3 zero => new Vector3();
        public static Vector3 one => new Vector3 { x = 1, y = 1, z = 1 };
        public static Vector3 up => new Vector3 { y = 1 };
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3 { x = a.x * b.x, y = a.y * b.y, z = a.z * b.z };
        public static Vector3 operator *(Vector3 a, float b) => new Vector3 { x = a.x * b, y = a.y * b, z = a.z * b };
        public float magnitude => (float)Math.Sqrt(x * x + y * y + z * z);
        public float this[int index] => index == 0 ? x : index == 1 ? y : z;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3 { x = a.x + b.x, y = a.y + b.y, z = a.z + b.z };
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3 { x = a.x - b.x, y = a.y - b.y, z = a.z - b.z };
        public static Vector3 operator /(Vector3 a, float b) => new Vector3 { x = a.x / b, y = a.y / b, z = a.z / b };
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => new Vector3 { x = a.x + (b.x - a.x) * t, y = a.y + (b.y - a.y) * t, z = a.z + (b.z - a.z) * t };
    }
    public struct Quaternion
    {
        public float yaw;
        public static Quaternion Euler(float x, float y, float z) => new Quaternion { yaw = y };
        public static Vector3 operator *(Quaternion q, Vector3 v) { double r = q.yaw * Math.PI / 180; return new Vector3 { x = (float)(v.x * Math.Cos(r) + v.z * Math.Sin(r)), y = v.y, z = (float)(v.z * Math.Cos(r) - v.x * Math.Sin(r)) }; }
        public static Quaternion LookRotation(Vector3 v, Vector3 up) => new Quaternion { yaw = (float)(Math.Atan2(v.x, v.z) * 180 / Math.PI) };
        public static Quaternion Lerp(Quaternion a, Quaternion b, float t) => b;
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => b;
        public static Quaternion LookRotation(Vector3 v) => new Quaternion();
    }
    public struct Color { public float r; public static Color red => new Color { r = 1f }; }
    public struct Rect { private float x,y,w,h; public Rect(float x, float y, float w, float h) { this.x=x;this.y=y;this.w=w;this.h=h; } public bool Contains(Vector3 p) => p.x>=x && p.x<=x+w && p.y>=y && p.y<=y+h; }
    public class Texture2D : Object { public int width = 32, height = 32; }
    public class Sprite : Object
    {
        public static int Created;
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot) { Created++; return new Sprite(); }
    }
    public static class Mathf
    {
        public static float Abs(float v) => Math.Abs(v);
        public static float Clamp01(float v) => Math.Max(0f, Math.Min(1f, v));
        public static float Pow(float x, float p) => (float)Math.Pow(x, p);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
    }
    public static class Time { public static float unscaledDeltaTime; public static float unscaledTime; public static int frameCount; }
    public static class Debug { public static readonly List<string> Messages = new List<string>(); public static void Log(string text) { Messages.Add(text); } public static void LogWarning(string text) { } }
}
namespace UnityEngine.UI { public class Image : UnityEngine.Component { public UnityEngine.Sprite sprite; } }
namespace TMPro { public class TextMeshProUGUI : UnityEngine.Component { public string text; public UnityEngine.Color color; } }
namespace ThunderRoad
{
    public enum ManagedLoops { Update }
    public class ThunderBehaviour : UnityEngine.Component
    {
        public virtual ManagedLoops EnabledManagedLoops => ManagedLoops.Update;
        protected virtual void ManagedUpdate() { }
    }
    public enum Side { Left, Right }
    public enum EventTime { OnStart, OnEnd }
    public class HandlePose { }
    public class Handle { public Item item; }
    public class ItemData { public UnityEngine.Sprite icon; public string iconAddress; public string id; }
    public class Item : UnityEngine.Component { public ItemData data = new ItemData(); public RagdollHand lastHandler; }
    public class RagdollHand
    {
        public class Finger { public UnityEngine.Transform tip = new UnityEngine.Transform(); }
        public Finger fingerIndex = new Finger();
        public Creature creature;
        public SpellCaster caster;
        public Handle grabbedHandle;
        public event Action<Side, Handle, float, HandlePose, EventTime> OnGrabEvent;
        public event Action<Side, Handle, bool, EventTime> OnUnGrabEvent;
        public int GrabListeners => OnGrabEvent?.GetInvocationList().Length ?? 0;
        public int UngrabListeners => OnUnGrabEvent?.GetInvocationList().Length ?? 0;
        public void Grab(Item item) { grabbedHandle = new Handle { item = item }; OnGrabEvent?.Invoke(Side.Left, grabbedHandle, 0, null, EventTime.OnEnd); }
        public void Ungrab() { var handle = grabbedHandle; grabbedHandle = null; OnUnGrabEvent?.Invoke(Side.Left, handle, false, EventTime.OnEnd); }
    }
    public class Holder
    {
        public string name;
        public List<Item> items = new List<Item>();
        public event Action<Item> Snapped;
        public event Action<Item> UnSnapped;
        public int SnapListeners => Snapped?.GetInvocationList().Length ?? 0;
        public int UnsnapListeners => UnSnapped?.GetInvocationList().Length ?? 0;
        public void Set(Item item) { items.Clear(); if (item != null) items.Add(item); if (item == null) UnSnapped?.Invoke(null); else Snapped?.Invoke(item); }
    }
    public class Creature : UnityEngine.Component
    {
        public Ragdoll ragdoll;
        public event Action<EventTime> OnDespawnEvent;
        public int DespawnListeners => OnDespawnEvent?.GetInvocationList().Length ?? 0;
        public void Despawn() => OnDespawnEvent?.Invoke(EventTime.OnStart);
        public bool isPlayer, isKilled;
        public RagdollHand handLeft = new RagdollHand(), handRight = new RagdollHand();
        public List<Holder> holders = new List<Holder>();
    }
    public class Locomotion { public UnityEngine.Vector3 velocity; }
    public class Player : UnityEngine.Component
    {
        public static Creature currentCreature;
        public PlayerHand hand = new PlayerHand(); public PlayerHand GetHand(Side side) => hand;
        public static Player local; public UnityEngine.Component head = new UnityEngine.Component();
        public Locomotion locomotion = new Locomotion();
    }
    public class PlayerControl : UnityEngine.Object
    {
        public static PlayerControl local; public static bool vrEnabled = true; public class Hand { public UnityEngine.Vector3 velocity = new UnityEngine.Vector3 { z = 1 }; public UnityEngine.Vector3 GetHandVelocity() => velocity; }
        private static Hand[] hands = { new Hand(), new Hand() }; public static Hand GetHand(Side side) => hands[(int)side];
        public bool tracking = true;
        public UnityEngine.Vector3 position;
        public bool TryGetHeadLocalPositionAndRotation(out UnityEngine.Vector3 p, out UnityEngine.Quaternion q)
        { p = position; q = new UnityEngine.Quaternion(); return tracking; }
    }
    public class Ragdoll : UnityEngine.Object { public Creature creature; public RagdollPart rootPart; public RagdollPart headPart; }
    public class RagdollPart : UnityEngine.Component { public Ragdoll ragdoll; }
    public class SpellCaster : UnityEngine.Object { public RagdollHand ragdollHand; public Skill.SpellPower.SpellTelekinesis telekinesis; }
    public class ItemMagicProjectile : UnityEngine.MonoBehaviour
    {
        public bool homing, directedHoming;
        public Creature targetCreature;
        public event Action<ItemMagicProjectile, CollisionInstance> OnProjectileCollisionEvent;
        public void Hit() => OnProjectileCollisionEvent?.Invoke(this, null);
        public int CollisionListeners => OnProjectileCollisionEvent?.GetInvocationList().Length ?? 0;
    }
    public class Spectator { public static Spectator local; public UnityEngine.Camera cam; }
    public static class LivManager { public static Liv liv; }
    public class Liv { public Render render; }
    public class Render { public UnityEngine.Camera cameraInstance; }
    public class CollisionHandler { public Item item; public RagdollPart ragdollPart; }
    public class ColliderGroup { public CollisionHandler collisionHandler; }
    public class CollisionInstance { public SpellCaster casterHand; public ColliderGroup sourceColliderGroup; }
    public static class EventManager
    {
        public static event Action<Creature> onCreatureSpawn;
        public static event Action<Creature, Player, CollisionInstance, EventTime> onCreatureKill;
        public static event Action<Creature, CollisionInstance, EventTime> onCreatureHit;
        public static void Spawn(Creature c) => onCreatureSpawn?.Invoke(c);
        public static void Kill(Creature c) => onCreatureKill?.Invoke(c, null, null, EventTime.OnEnd);
        public static void Hit(Creature c, CollisionInstance hit, EventTime time = EventTime.OnEnd) => onCreatureHit?.Invoke(c, hit, time);
    }
    public static class Catalog
    {
        public static readonly List<Action<UnityEngine.Texture2D>> Pending = new List<Action<UnityEngine.Texture2D>>();
        public static void LoadAssetAsync(string address, Action<UnityEngine.Texture2D> callback, string context) => Pending.Add(callback);
    }
}
namespace ThunderRoad.Skill.SpellPower
{
    public class SpellTelekinesis : UnityEngine.Object
    {
        public event Action<ThunderRoad.SpellCaster, SpellTelekinesis, ThunderRoad.Side, ThunderRoad.Handle, bool> OnUngrabEvent;
        public int Listeners => OnUngrabEvent?.GetInvocationList().Length ?? 0;
        public void Release(ThunderRoad.Item item, bool thrown) => OnUngrabEvent?.Invoke(null, this, ThunderRoad.Side.Left, new ThunderRoad.Handle { item = item }, thrown);
    }
}
namespace ImmersiveGestures
{
    public enum HUDMode { HMD, Spectator, LIV }
    public static class GestureScript { public static bool DebugLog; public static bool TouchBothHands; public static int MenuAnchorOffset; public static bool MenuFastOpen = true; public static float OptTrackingSpeed = .35f; public static MenuAnchor MenuAnchorMode = MenuAnchor.Fixed; public static MenuInteraction MenuInput; }
}
namespace ImmersiveGestures.Components
{
    public enum AxisType { X, Y, Z, Norm }
    public class HUDComponent : ThunderRoad.ThunderBehaviour { }
    public class CurvedBar3D : HUDComponent { public ThunderRoad.Creature creature; }
}
