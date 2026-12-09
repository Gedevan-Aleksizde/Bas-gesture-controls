using System;
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ImmersiveGestures
{
    // Observe actual control events, not merely the presence of an event handler.
    // In particular, UICustomisableButton can reject OnPointerClick during its cooldown.
    internal sealed class TouchActivationFeedback : IDisposable
    {
        private readonly List<Action> unsubscribe = new List<Action>();
        internal bool Confirmed { get; private set; }
        internal static TouchActivationFeedback Begin(GameObject target)
        {
            var feedback = new TouchActivationFeedback();
            if (target == null) return feedback;
            UnityAction accepted = () => feedback.Confirmed = true;
            var native = target.GetComponentInParent<UICustomisableButton>();
            if (native != null && native.onPointerClick != null)
            {
                var action = native.onPointerClick;
                action.AddListener(accepted);
                feedback.unsubscribe.Add(() => action.RemoveListener(accepted));
            }
            var button = target.GetComponentInParent<Button>();
            if (button != null)
            {
                var action = button.onClick;
                action.AddListener(accepted);
                feedback.unsubscribe.Add(() => action.RemoveListener(accepted));
            }
            var toggle = target.GetComponentInParent<Toggle>();
            if (toggle != null)
            {
                UnityAction<bool> changed = value => feedback.Confirmed = true;
                var action = toggle.onValueChanged;
                action.AddListener(changed);
                feedback.unsubscribe.Add(() => action.RemoveListener(changed));
            }
            var slider = target.GetComponentInParent<Slider>();
            if (slider != null)
            {
                UnityAction<float> changed = value => feedback.Confirmed = true;
                var action = slider.onValueChanged;
                action.AddListener(changed);
                feedback.unsubscribe.Add(() => action.RemoveListener(changed));
            }
            return feedback;
        }
        public void Dispose() { foreach (var remove in unsubscribe) remove(); unsubscribe.Clear(); }
    }
}
