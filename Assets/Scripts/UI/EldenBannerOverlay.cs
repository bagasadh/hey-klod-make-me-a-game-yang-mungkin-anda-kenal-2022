using System.Collections;
using Colosseum.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Full-width Elden Ring dramatic center banner with feathered dark vignette band
    /// and subtle expanding double-text echo animation (LOST GRACE DISCOVERED, DEMIGOD FELLED, YOU DIED).
    /// </summary>
    public class EldenBannerOverlay : MonoBehaviour
    {
        [SerializeField] private CanvasGroup rootGroup;
        [SerializeField] private Image bandImage;
        [SerializeField] private TextMeshProUGUI mainHeadline;
        [SerializeField] private TextMeshProUGUI echoHeadline;
        [SerializeField] private CanvasGroup subContentGroup;

        private Coroutine _animRoutine;

        public void Configure(
            CanvasGroup rootCg,
            Image band,
            TextMeshProUGUI mainTxt,
            TextMeshProUGUI echoTxt,
            CanvasGroup subContent = null)
        {
            rootGroup = rootCg;
            bandImage = band;
            mainHeadline = mainTxt;
            echoHeadline = echoTxt;
            subContentGroup = subContent;
        }

        public void PlayPersistentBanner(string headline, Color mainColor, Color echoColor, float startSpacing = 2f, float endSpacing = 14f)
        {
            gameObject.SetActive(true);
            if (_animRoutine != null) StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(AnimateRoutine(headline, mainColor, echoColor, startSpacing, endSpacing, autoHideAfterSec: 0f));
        }

        public void PlayTransientBanner(string headline, Color mainColor, Color echoColor, float holdSeconds = 2.4f)
        {
            gameObject.SetActive(true);
            if (_animRoutine != null) StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(AnimateRoutine(headline, mainColor, echoColor, 1f, 12f, autoHideAfterSec: Mathf.Max(1.0f, holdSeconds)));
        }

        public void HideImmediate()
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }
            if (rootGroup != null) rootGroup.alpha = 0f;
            if (subContentGroup != null)
            {
                subContentGroup.alpha = 0f;
                subContentGroup.blocksRaycasts = false;
                subContentGroup.interactable = false;
            }
            gameObject.SetActive(false);
        }

        private IEnumerator AnimateRoutine(
            string headline,
            Color mainColor,
            Color echoColor,
            float startSpacing,
            float endSpacing,
            float autoHideAfterSec)
        {
            if (mainHeadline != null)
            {
                mainHeadline.text = headline;
                mainHeadline.color = mainColor;
                mainHeadline.characterSpacing = startSpacing;
                mainHeadline.alpha = 0f;
            }
            if (echoHeadline != null)
            {
                echoHeadline.text = headline;
                echoHeadline.color = echoColor;
                echoHeadline.characterSpacing = startSpacing + 2f;
                echoHeadline.rectTransform.localScale = Vector3.one;
                echoHeadline.alpha = 0f;
            }
            if (rootGroup != null) rootGroup.alpha = 0f;
            if (subContentGroup != null)
            {
                subContentGroup.alpha = 0f;
                subContentGroup.blocksRaycasts = false;
                subContentGroup.interactable = false;
            }

            // Phase 1: Feathered dark band & luminous serif headline + expanding double-text echo sweep in (1.15s)
            const float inDur = 1.15f;
            float elapsed = 0f;
            while (elapsed < inDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / inDur);
                float ease = 1f - (1f - u) * (1f - u) * (1f - u);

                if (rootGroup != null)
                    rootGroup.alpha = Mathf.Clamp01(u * 2.2f);
                if (mainHeadline != null)
                {
                    mainHeadline.alpha = Mathf.Clamp01(u * 1.45f);
                    mainHeadline.characterSpacing = Mathf.Lerp(startSpacing, endSpacing, ease);
                }
                if (echoHeadline != null)
                {
                    // Ghost duplicate text flares cleanly behind headline and drifts wider outward
                    float echoEnv = Mathf.Sin(Mathf.Min(1f, u * 1.05f) * Mathf.PI);
                    echoHeadline.alpha = echoEnv * 0.42f;
                    echoHeadline.characterSpacing = Mathf.Lerp(startSpacing + 3f, endSpacing + 14f, ease);
                    float sc = Mathf.Lerp(1.01f, 1.09f, ease);
                    echoHeadline.rectTransform.localScale = new Vector3(sc, Mathf.Lerp(1.0f, 1.04f, ease), 1f);
                }
                yield return null;
            }

            if (mainHeadline != null)
            {
                mainHeadline.alpha = 1f;
                mainHeadline.characterSpacing = endSpacing;
            }
            if (echoHeadline != null)
                echoHeadline.alpha = 0.14f;

            // Fade in optional stats & action buttons smoothly for Victory/Defeat screens
            if (subContentGroup != null)
            {
                float subT = 0f;
                while (subT < 0.42f)
                {
                    subT += Time.unscaledDeltaTime;
                    float sa = Mathf.Clamp01(subT / 0.42f);
                    subContentGroup.alpha = sa;
                    if (sa >= 0.8f)
                    {
                        subContentGroup.blocksRaycasts = true;
                        subContentGroup.interactable = true;
                    }
                    yield return null;
                }
                subContentGroup.alpha = 1f;
                subContentGroup.blocksRaycasts = true;
                subContentGroup.interactable = true;
            }

            if (autoHideAfterSec > 0.05f)
            {
                yield return new WaitForSecondsRealtime(autoHideAfterSec);
                float outT = 0f;
                const float outDur = 0.72f;
                while (outT < outDur)
                {
                    outT += Time.unscaledDeltaTime;
                    float a = 1f - Mathf.Clamp01(outT / outDur);
                    if (rootGroup != null) rootGroup.alpha = a;
                    if (echoHeadline != null) echoHeadline.alpha = 0.14f * a;
                    yield return null;
                }
                gameObject.SetActive(false);
            }
            _animRoutine = null;
        }
    }
}

