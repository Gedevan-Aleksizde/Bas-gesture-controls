using System;
using ThunderRoad;
using UnityEngine;

namespace ImmersiveGestures
{
    // The spell wheel renders iconEffectData, rather than a texture thumbnail.
    // Own a separate instance; never borrow or change the wheel's live effects.
    internal sealed class SpellSelectionFeedback : IDisposable
    {
        private readonly Transform anchor;
        private EffectInstance effect;
        private RagdollHand hand;
        private Transform head;
        private float expires, scale;

        internal SpellSelectionFeedback(Transform parent)
        {
            anchor = new GameObject("Selected spell icon").transform;
            anchor.SetParent(parent, false);
        }

        internal void Show(EffectData icon, RagdollHand selectedHand, Transform eyes, float playerScale)
        {
            Hide();
            if (icon == null || !selectedHand || !eyes) return;
            hand = selectedHand; head = eyes; scale = playerScale;
            expires = Time.unscaledTime + .6f;
            Position();
            effect = icon.Spawn(anchor);
            if (effect == null) return;
            effect.blockPoolSteal = true;
            effect.onEffectFinished += Finished;
            WheelMenuSpell wheel = WheelMenuSpell.GetSide(selectedHand.side);
            effect.SetLayer(wheel ? wheel.layer : LayerMask.NameToLayer("UI"));
            effect.Play();
            effect.SetIntensity(1f);
        }

        private void Position()
        {
            anchor.SetPositionAndRotation(hand.transform.position + Vector3.up * (.12f * scale), head.rotation);
            anchor.localScale = Vector3.one * scale;
        }

        internal void Tick()
        {
            if (effect == null) return;
            if (!hand || !head || Time.unscaledTime >= expires) { Hide(); return; }
            Position();
        }

        private void Finished(EffectInstance instance)
        {
            instance.onEffectFinished -= Finished;
            instance.blockPoolSteal = false;
            if (ReferenceEquals(instance, effect)) effect = null;
        }

        internal void Hide()
        {
            var previous = effect; effect = null;
            hand = null; head = null;
            if (previous == null) return;
            previous.onEffectFinished -= Finished;
            previous.blockPoolSteal = false;
            previous.Despawn();
        }

        public void Dispose() { Hide(); UnityEngine.Object.Destroy(anchor.gameObject); }
    }
}
