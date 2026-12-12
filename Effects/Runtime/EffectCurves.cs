using UnityEngine;

namespace GGFramework.GGRendering.Effects
{
    internal static class EffectCurves
    {
        internal static float ClampedProgress(double elapsed, float duration) =>
            Mathf.Clamp01((float)(elapsed / duration));

        internal static float QuadraticFadeOut(float progress)
        {
            float remaining = 1 - progress;
            return remaining * remaining;
        }

        internal static float SinePulse(float progress) => Mathf.Sin(Mathf.PI * progress);
    }
}
