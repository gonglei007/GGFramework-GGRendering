using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GGFramework.GGRendering.Effects
{
    /// <summary>Full-screen overlays for the main display. The most recent effect owns the overlay.</summary>
    public sealed class ScreenEffects : MonoBehaviour
    {
        private enum Shape { Flash, Fade, Vignette }

        private Shape shape;
        private Color tint;
        private double start;
        private float seconds;
        private Texture2D vignette;

        public bool IsPlaying => seconds > 0;

        public void Flash(Color color, float duration) => Play(Shape.Flash, color, duration);
        public void FadePulse(Color color, float duration) => Play(Shape.Fade, color, duration);
        public void VignettePulse(Color color, float duration) => Play(Shape.Vignette, color, duration);
        public void Stop() => seconds = 0;

        private void Play(Shape effect, Color color, float duration)
        {
            if (!(duration > 0) || float.IsInfinity(duration)) throw new ArgumentOutOfRangeException(nameof(duration));
            shape = effect;
            tint = color;
            start = Time.unscaledTimeAsDouble;
            seconds = duration;
        }

        private void Update()
        {
            if (IsPlaying && Time.unscaledTimeAsDouble - start >= seconds) Stop();
        }

        private void OnGUI()
        {
            if (!IsPlaying || Event.current.type != EventType.Repaint) return;
            float t = EffectCurves.ClampedProgress(Time.unscaledTimeAsDouble - start, seconds);
            float envelope = shape == Shape.Flash ? EffectCurves.QuadraticFadeOut(t) : EffectCurves.SinePulse(t);
            var color = tint;
            color.a *= Mathf.Clamp01(envelope);
            var previousColor = GUI.color;
            var previousMatrix = GUI.matrix;
            int previousDepth = GUI.depth;
            try
            {
                GUI.color = color;
                GUI.matrix = Matrix4x4.identity;
                GUI.depth = -1000;
                var texture = shape == Shape.Vignette ? GetVignette() : Texture2D.whiteTexture;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), texture);
            }
            finally
            {
                GUI.color = previousColor;
                GUI.matrix = previousMatrix;
                GUI.depth = previousDepth;
            }
        }

        private Texture2D GetVignette()
        {
            if (vignette) return vignette;
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float radius = new Vector2(x / (size - 1f) * 2 - 1, y / (size - 1f) * 2 - 1).magnitude;
                float alpha = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.42f, 1.12f, radius));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
            vignette = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Effects vignette",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            vignette.SetPixels32(pixels);
            vignette.Apply(false, true);
            return vignette;
        }

        private void OnDisable() => Stop();

        private void OnDestroy()
        {
            if (!vignette) return;
            if (Application.isPlaying) Object.Destroy(vignette);
            else Object.DestroyImmediate(vignette);
        }
    }
}
