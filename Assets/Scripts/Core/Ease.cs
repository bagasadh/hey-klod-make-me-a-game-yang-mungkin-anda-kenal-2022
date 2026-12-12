using System;
using System.Collections;
using UnityEngine;

namespace Colosseum.Core
{
    public static class Ease
    {
        public static float OutCubic(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }

        public static float OutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float p = t - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        public static float InOutSine(float t)
        {
            t = Mathf.Clamp01(t);
            return -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;
        }

        public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> curve, bool unscaled = true)
        {
            if (duration <= 0.0001f)
            {
                apply(1f);
                yield break;
            }

            for (float t = 0f; t < 1f; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / duration)
            {
                apply(curve(Mathf.Clamp01(t)));
                yield return null;
            }

            apply(1f);
        }
    }
}

