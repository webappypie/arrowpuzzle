using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowPuzzle.Presentation
{
    public static class Ease
    {
        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);
        public static float InCubic(float t) => t * t * t;
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float OutBack(float t)
        {
            const float c1 = 1.45f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
        public static float InOutSine(float t) => 0.5f * (1f - Mathf.Cos(Mathf.PI * t));
    }

    /// <summary>
    /// Lightweight coroutine-based tween runner for crisp 60/120fps board and UI animations.
    /// </summary>
    public sealed class TweenRunner : MonoBehaviour
    {
        public Coroutine Animate(float duration, Func<float, float> easing, Action<float> onUpdate, Action onComplete = null)
        {
            return StartCoroutine(RunRoutine(duration, easing, onUpdate, onComplete));
        }

        private static IEnumerator RunRoutine(float duration, Func<float, float> easing, Action<float> onUpdate, Action onComplete)
        {
            if (duration <= 0f)
            {
                onUpdate?.Invoke(1f);
                onComplete?.Invoke();
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                onUpdate?.Invoke(easing != null ? easing(t) : t);
                yield return null;
            }

            onUpdate?.Invoke(1f);
            onComplete?.Invoke();
        }
    }
}
