using System.Collections.Generic;
namespace UnityEngine.Events
{
    public delegate void UnityAction();
    public delegate void UnityAction<T>(T value);
    public class UnityEvent
    {
        private readonly List<UnityAction> callbacks = new List<UnityAction>();
        public int ListenerCount => callbacks.Count;
        public void AddListener(UnityAction value) => callbacks.Add(value);
        public void RemoveListener(UnityAction value) => callbacks.Remove(value);
        public void Invoke() { foreach (var value in callbacks.ToArray()) value(); }
    }
    public class UnityEvent<T>
    {
        private readonly List<UnityAction<T>> callbacks = new List<UnityAction<T>>();
        public int ListenerCount => callbacks.Count;
        public void AddListener(UnityAction<T> value) => callbacks.Add(value);
        public void RemoveListener(UnityAction<T> value) => callbacks.Remove(value);
        public void Invoke(T arg) { foreach (var value in callbacks.ToArray()) value(arg); }
    }
}
namespace UnityEngine.UI
{
    public class Button : UnityEngine.Component { public UnityEngine.Events.UnityEvent onClick = new UnityEngine.Events.UnityEvent(); }
    public class Toggle : UnityEngine.Component { public UnityEngine.Events.UnityEvent<bool> onValueChanged = new UnityEngine.Events.UnityEvent<bool>(); }
    public class Slider : UnityEngine.Component { public UnityEngine.Events.UnityEvent<float> onValueChanged = new UnityEngine.Events.UnityEvent<float>(); }
}
namespace ThunderRoad
{
    public class UICustomisableButton : UnityEngine.Component
    {
        public bool AcceptClicks = true;
        public UnityEngine.Events.UnityEvent onPointerClick = new UnityEngine.Events.UnityEvent();
        public void Click() { if (AcceptClicks) onPointerClick.Invoke(); }
    }
}
