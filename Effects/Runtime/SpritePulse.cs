using UnityEngine;

namespace GGFramework.GGRendering.Effects
{
    /// <summary>Expands and fades a sprite each time a pooled effect is activated.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpritePulse : MonoBehaviour
    {
        [SerializeField, Min(.01f)] private float duration = .7f;
        [SerializeField, Min(.01f)] private float scaleMultiplier = 4;
        private SpriteRenderer sprite;
        private Vector3 startScale;
        private Color startColor;
        private double start;

        private void OnEnable()
        {
            sprite = GetComponent<SpriteRenderer>();
            startScale = transform.localScale;
            startColor = sprite.color;
            start = Time.unscaledTimeAsDouble;
        }

        private void Update()
        {
            float progress = EffectCurves.ClampedProgress(Time.unscaledTimeAsDouble - start, duration);
            transform.localScale = startScale * Mathf.Lerp(1, scaleMultiplier, Mathf.Sqrt(progress));
            var color = startColor;
            color.a *= EffectCurves.QuadraticFadeOut(progress);
            sprite.color = color;
        }

        private void OnDisable()
        {
            if (!sprite) return;
            transform.localScale = startScale;
            sprite.color = startColor;
        }
    }
}
