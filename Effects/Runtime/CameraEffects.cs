using System;
using UnityEngine;

namespace GGFramework.GGRendering.Effects
{
    /// <summary>Temporary local shake and lens punch on a dedicated camera rig.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraEffects : MonoBehaviour
    {
        private Camera lens;
        private Vector3 restingPosition;
        private float restingSize;
        private bool orthographic;
        private float shakeStrength, shakeSeconds, zoomFraction, zoomSeconds;
        private double shakeStart, zoomStart;

        public bool IsShaking => shakeSeconds > 0;
        public bool IsZooming => zoomSeconds > 0;

        public void Shake(float strength, float seconds)
        {
            if (!(strength > 0) || float.IsInfinity(strength)) throw new ArgumentOutOfRangeException(nameof(strength));
            ValidateDuration(seconds);
            if (!IsShaking) restingPosition = transform.localPosition;
            shakeStrength = strength;
            shakeSeconds = seconds;
            shakeStart = Time.unscaledTimeAsDouble;
        }

        public void PunchZoom(float fraction, float seconds)
        {
            if (!(fraction > 0 && fraction < .9f)) throw new ArgumentOutOfRangeException(nameof(fraction));
            ValidateDuration(seconds);
            if (!lens) lens = GetComponent<Camera>();
            if (!IsZooming)
            {
                orthographic = lens.orthographic;
                restingSize = orthographic ? lens.orthographicSize : lens.fieldOfView;
            }
            zoomFraction = fraction;
            zoomSeconds = seconds;
            zoomStart = Time.unscaledTimeAsDouble;
        }

        private void LateUpdate()
        {
            double now = Time.unscaledTimeAsDouble;
            if (IsShaking)
            {
                float progress = (float)((now - shakeStart) / shakeSeconds);
                if (progress >= 1) StopShake();
                else
                {
                    float phase = progress * shakeSeconds * 85f;
                    transform.localPosition = restingPosition +
                        new Vector3(Mathf.Sin(phase), Mathf.Cos(phase * .77f), 0) * (shakeStrength * (1 - progress));
                }
            }

            if (IsZooming)
            {
                float progress = (float)((now - zoomStart) / zoomSeconds);
                if (progress >= 1) StopZoom();
                else SetLens(restingSize * (1 - zoomFraction * EffectCurves.SinePulse(progress)));
            }
        }

        public void Stop()
        {
            StopShake();
            StopZoom();
        }

        private void StopShake()
        {
            if (!IsShaking) return;
            shakeSeconds = 0;
            transform.localPosition = restingPosition;
        }

        private void StopZoom()
        {
            if (!IsZooming) return;
            zoomSeconds = 0;
            if (lens) SetLens(restingSize);
        }

        private void SetLens(float size)
        {
            if (orthographic) lens.orthographicSize = size;
            else lens.fieldOfView = size;
        }

        private static void ValidateDuration(float seconds)
        {
            if (!(seconds > 0) || float.IsInfinity(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        private void OnDisable() => Stop();
    }
}
