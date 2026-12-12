using System.Collections;
using Colosseum.Combat;
using Colosseum.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Colosseum.UI
{
    public class ColosseumHudController : MonoBehaviour
    {
        [Header("Scene Links")]
        [SerializeField] private ColosseumMatchManager matchManager;
        [SerializeField] private GladiatorController gladiator;
        [SerializeField] private MinotaurBossController boss;
        [SerializeField] private ColosseumCameraController cameraController;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private RectTransform canvasRect;
        [SerializeField] private CanvasGroup masterHudCanvasGroup;
        [SerializeField] private CanvasGroup combatBarsCanvasGroup;

        [Header("Player HUD (Top-Left & 4-Slot Cross)")]
        [SerializeField] private RectTransform playerHpFill;
        [SerializeField] private RectTransform playerHpTrail;
        [SerializeField] private RectTransform playerStaminaFill;
        [SerializeField] private Image playerStaminaFillImage;
        [SerializeField] private TextMeshProUGUI vialCountText;
        [SerializeField] private RectTransform vialBadgeRect;
        [SerializeField] private TextMeshProUGUI ashOfWarStatusText;
        [SerializeField] private Image ashSlotIconImage;
        [SerializeField] private Image leftHandSlotIconImage;
        [SerializeField] private Image rightHandSlotIconImage;
        [SerializeField] private TextMeshProUGUI compassLabelText;
        [SerializeField] private bool eldenCrossHudLayout;

        [Header("Boss HUD (Bottom-Center)")]
        [SerializeField] private CanvasGroup bossBarGroup;
        [SerializeField] private TextMeshProUGUI bossNameText;
        [SerializeField] private TextMeshProUGUI bossRecentDamageText;
        [SerializeField] private RectTransform bossHpFill;
        [SerializeField] private RectTransform bossHpTrail;
        [SerializeField] private RectTransform bossPoiseFill;
        [SerializeField] private Image bossPoiseFillImage;

        [Header("Cinema 21:9 Letterbox & Elden Ring Subtitles")]
        [SerializeField] private CanvasGroup cinemaLetterboxGroup;
        [SerializeField] private TextMeshProUGUI skipCutsceneHintText;
        [SerializeField] private CanvasGroup subtitleGroup;
        [SerializeField] private TextMeshProUGUI subtitleSpeakerText;
        [SerializeField] private TextMeshProUGUI subtitleBodyText;

        [Header("World Prompts & Tension Overlays")]
        [SerializeField] private RectTransform lockOnReticle;
        [SerializeField] private Image lockOnReticleImage;
        [SerializeField] private GameObject ripostePromptObj;
        [SerializeField] private GameObject perilousWarningObj;
        [SerializeField] private GameObject guardCounterPromptObj;
        [SerializeField] private GameObject fogGatePromptObj;
        [SerializeField] private Image criticalVignetteImage;
        [SerializeField] private RectTransform threatDirectionArcRect;
        [SerializeField] private Image threatDirectionArcImage;

        [Header("Fullscreen Fades & Overlays")]
        [SerializeField] private CanvasGroup screenFadeGroup;
        [SerializeField] private Image impactFlashImage;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Selectable pauseDefaultButton;
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private Selectable victoryDefaultButton;
        [SerializeField] private TextMeshProUGUI victoryHeadlineText;
        [SerializeField] private TextMeshProUGUI victoryStatsText;
        [SerializeField] private GameObject defeatPanel;
        [SerializeField] private Selectable defeatDefaultButton;
        [SerializeField] private TextMeshProUGUI defeatHeadlineText;
        [SerializeField] private TextMeshProUGUI defeatStatsText;
        [SerializeField] private GameObject stairwayFellPanel;
        [SerializeField] private TextMeshProUGUI stairwayFellHeadlineText;

        [Header("Pause Controls, Tabs & Elden Overlays")]
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TextMeshProUGUI pauseMusicValueLabel;
        [SerializeField] private TextMeshProUGUI pauseSfxValueLabel;
        [SerializeField] private TextMeshProUGUI pauseSensValueLabel;
        [SerializeField] private TextMeshProUGUI pausePresetButtonLabel;
        [SerializeField] private TextMeshProUGUI pauseHudModeButtonLabel;
        [SerializeField] private TextMeshProUGUI pausePopupsButtonLabel;
        [SerializeField] private TextMeshProUGUI pauseFpsButtonLabel;
        [SerializeField] private TextMeshProUGUI pauseWindFogButtonLabel;
        [SerializeField] private TextMeshProUGUI pauseFullscreenSerializedLabel;
        [SerializeField] private TextMeshProUGUI pauseCardStatsText;
        [SerializeField] private TextMeshProUGUI pauseTabHeaderText;
        [SerializeField] private GameObject[] pauseTabPages;
        [SerializeField] private Image[] pauseTabGlows;
        [SerializeField] private Image[] pauseTabIcons;
        [SerializeField] private Selectable[] pauseTabDefaultSelects;
        [SerializeField] private EldenGraceMenuController graceMenuController;
        [SerializeField] private EldenBannerOverlay lostGraceBannerOverlay;
        [SerializeField] private EldenBannerOverlay victoryBannerOverlay;
        [SerializeField] private EldenBannerOverlay defeatBannerOverlay;
        [SerializeField] private EldenBannerOverlay stairwayFellBannerOverlay;

        private int _activePauseTab;
        private static readonly string[] PauseTabTitles =
        {
            "Status & Quit Game",
            "System Settings",
            "Controller & Keyboard Bindings"
        };

        public EldenGraceMenuController GraceMenu => graceMenuController;

        private float _playerTrailRatio = 1f;
        private float _playerTrailDelay;
        private float _lastPlayerRatio = 1f;

        private float _bossTrailRatio = 1f;
        private float _bossTrailDelay;
        private float _lastBossHp;
        private float _accumulatedComboDamage;
        private float _comboDamageTimer;
        private int _lastVialCount = -1;
        private Vector3 _vialBaseScale = Vector3.one;
        private Vector2 _vialBaseAnchoredPos;
        private float _staminaFlashTimer;
        private bool _bossBarRequested;
        private bool _inspectHidden;
        private bool _cinemaLetterboxActive;
        private float _subtitleTimer;
        private bool _subscribedToAudio;
        private bool _subscribedToFeel;
        private bool _wasAshOnCooldown;
        private RectTransform _ashBadgeRect;
        private Vector3 _ashBaseScale = Vector3.one;
        private CanvasGroup _bossBleedGroup;
        private RectTransform _bossBleedFill;
        private Image _bossBleedFillImage;
        private int _lastBleedProcCount;
        private float _bleedProcFlashTimer;
        private int _lastDeflectCount;
        private bool _wasLockedOnPrev;
        private float _lockOnPopTimer;
        private TextMeshProUGUI _pauseFullscreenLabel;

        private Vector3 _threatWorldSource;
        private float _threatTimer;
        private Color _threatBaseColor = new Color(1f, 0.25f, 0.16f, 0.85f);

        private struct FloatingPopupItem
        {
            public RectTransform rt;
            public TextMeshProUGUI tmp;
            public Vector3 worldOrigin;
            public float elapsed;
            public float duration;
            public float risePixels;
            public Color baseColor;
            public float baseScale;
            public bool active;
        }

        private FloatingPopupItem[] _popups;
        private int _popupCursor;

        private Coroutine _fadeRoutine;
        private Coroutine _vialShakeRoutine;

        private void Start()
        {
            if (worldCamera == null) worldCamera = Camera.main;
            if (vialBadgeRect != null)
            {
                _vialBaseScale = vialBadgeRect.localScale;
                _vialBaseAnchoredPos = vialBadgeRect.anchoredPosition;
            }
            if (ashSlotIconImage != null && ashSlotIconImage.transform.parent is RectTransform ashSlotRt)
            {
                _ashBadgeRect = ashSlotRt;
                _ashBaseScale = _ashBadgeRect.localScale;
            }
            else if (ashOfWarStatusText != null && ashOfWarStatusText.transform.parent is RectTransform ashParent)
            {
                _ashBadgeRect = ashParent;
                _ashBaseScale = _ashBadgeRect.localScale;
            }
            if (boss != null) _lastBossHp = boss.CurrentHp;

            if (gladiator != null)
            {
                gladiator.OnEmptyVialAttempt += HandleEmptyVialAttempt;
                gladiator.OnStaminaExhaustedAttempt += HandleStaminaExhausted;
            }

            BuildFloatingPopupPool();
            BuildBossBleedGauge();
            EnsurePauseFullscreenButton();
            TrySubscribeAudioSubtitles();
            TrySubscribeFeelEvents();
            BindSliders();
            RefreshPauseOptionLabels();
            HideAllOverlays();
            SetCinemaLetterbox(false);
            if (subtitleGroup != null) subtitleGroup.alpha = 0f;
            if (threatDirectionArcImage != null) threatDirectionArcImage.color = new Color(1f, 0.2f, 0.15f, 0f);
        }

        private void OnDestroy()
        {
            if (gladiator != null)
            {
                gladiator.OnEmptyVialAttempt -= HandleEmptyVialAttempt;
                gladiator.OnStaminaExhaustedAttempt -= HandleStaminaExhausted;
            }
            if (_subscribedToAudio && AudioDirector.Instance != null)
                AudioDirector.Instance.OnSubtitleTriggered -= HandleSubtitleTriggered;
            if (_subscribedToFeel && CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.OnWorldFeedbackPopup -= HandleWorldFeedbackPopup;
                CombatFeelDirector.Instance.OnDirectionalThreatPing -= HandleDirectionalThreatPing;
            }
        }

        private void BuildFloatingPopupPool()
        {
            if (canvasRect == null) return;
            GameObject poolRoot = new GameObject("FloatingCombatPopupsRoot", typeof(RectTransform));
            poolRoot.transform.SetParent(canvasRect, false);
            poolRoot.transform.SetSiblingIndex(2);
            RectTransform prt = poolRoot.GetComponent<RectTransform>();
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;

            TMP_FontAsset sharedFont = bossNameText != null ? bossNameText.font : null;
            _popups = new FloatingPopupItem[14];
            for (int i = 0; i < _popups.Length; i++)
            {
                GameObject go = new GameObject($"CombatPopup_{i:00}", typeof(RectTransform), typeof(TextMeshProUGUI));
                go.transform.SetParent(poolRoot.transform, false);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(420f, 48f);
                TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
                if (sharedFont != null) tmp.font = sharedFont;
                tmp.fontSize = 21f;
                tmp.characterSpacing = 3.0f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.enableWordWrapping = false;
                tmp.raycastTarget = false;
                go.SetActive(false);
                _popups[i] = new FloatingPopupItem { rt = rt, tmp = tmp, active = false };
            }
        }

        private void TrySubscribeFeelEvents()
        {
            if (!_subscribedToFeel && CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.OnWorldFeedbackPopup += HandleWorldFeedbackPopup;
                CombatFeelDirector.Instance.OnDirectionalThreatPing += HandleDirectionalThreatPing;
                _subscribedToFeel = true;
            }
        }

        private void HandleWorldFeedbackPopup(Vector3 worldPos, string text, Color color, float scale)
        {
            if (_popups == null || _popups.Length == 0 || string.IsNullOrEmpty(text)) return;
            if (GraphicsSettingsManager.Instance != null && (!GraphicsSettingsManager.Instance.ShowCombatPopups || GraphicsSettingsManager.Instance.HudModeIndex == 2))
                return;
            if (_cinemaLetterboxActive || _inspectHidden) return;

            int idx = _popupCursor % _popups.Length;
            _popupCursor++;
            FloatingPopupItem item = _popups[idx];
            item.worldOrigin = worldPos + new Vector3(UnityEngine.Random.Range(-0.28f, 0.28f), UnityEngine.Random.Range(0.05f, 0.35f), 0f);
            item.elapsed = 0f;
            item.duration = scale > 1.15f ? 1.15f : 0.88f;
            item.risePixels = scale > 1.15f ? 68f : 48f;
            item.baseColor = color;
            item.baseScale = Mathf.Clamp(scale, 0.75f, 1.55f);
            item.active = true;
            item.tmp.text = text;
            item.tmp.color = color;
            item.rt.localScale = Vector3.one * (item.baseScale * 1.25f);
            item.rt.gameObject.SetActive(true);
            _popups[idx] = item;
        }

        private void HandleDirectionalThreatPing(Vector3 sourceWorldPos, Color color, float strength)
        {
            _threatWorldSource = sourceWorldPos;
            _threatBaseColor = color;
            _threatTimer = Mathf.Clamp(0.55f * strength, 0.35f, 0.85f);
        }

        private void TrySubscribeAudioSubtitles()
        {
            if (!_subscribedToAudio && AudioDirector.Instance != null)
            {
                AudioDirector.Instance.OnSubtitleTriggered += HandleSubtitleTriggered;
                _subscribedToAudio = true;
            }
        }

        private void HandleSubtitleTriggered(string speaker, string line, float duration)
        {
            if (IsEndBannerActive() || string.IsNullOrEmpty(line) || duration <= 0.05f)
            {
                ClearSubtitleImmediate();
                return;
            }
            if (subtitleSpeakerText != null) subtitleSpeakerText.text = speaker;
            if (subtitleBodyText != null) subtitleBodyText.text = line;
            _subtitleTimer = duration;
        }

        private bool IsEndBannerActive()
        {
            if (matchManager != null && (matchManager.State == ArenaMatchState.Victory || matchManager.State == ArenaMatchState.Defeat))
                return true;
            if (victoryPanel != null && victoryPanel.activeSelf) return true;
            if (defeatPanel != null && defeatPanel.activeSelf) return true;
            return false;
        }

        public void ClearSubtitleImmediate()
        {
            _subtitleTimer = 0f;
            if (subtitleGroup != null) subtitleGroup.alpha = 0f;
        }

        public void SetCinemaLetterbox(bool active, string skipHint = "")
        {
            _cinemaLetterboxActive = active;
            if (skipCutsceneHintText != null)
                skipCutsceneHintText.text = active ? skipHint : "";
        }

        private void BindSliders()
        {
            if (musicSlider != null)
            {
                musicSlider.SetValueWithoutNotify(AudioDirector.Instance != null ? AudioDirector.Instance.MusicVolume : 0.78f);
                musicSlider.onValueChanged.RemoveAllListeners();
                musicSlider.onValueChanged.AddListener(v =>
                {
                    if (AudioDirector.Instance != null) AudioDirector.Instance.SetMusicVolume(v);
                    if (pauseMusicValueLabel != null) pauseMusicValueLabel.text = $"{Mathf.RoundToInt(v * 100f)}%";
                });
                if (pauseMusicValueLabel != null) pauseMusicValueLabel.text = $"{Mathf.RoundToInt(musicSlider.value * 100f)}%";
            }

            if (sfxSlider != null)
            {
                sfxSlider.SetValueWithoutNotify(AudioDirector.Instance != null ? AudioDirector.Instance.SfxVolume : 0.88f);
                sfxSlider.onValueChanged.RemoveAllListeners();
                sfxSlider.onValueChanged.AddListener(v =>
                {
                    if (AudioDirector.Instance != null) AudioDirector.Instance.SetSfxVolume(v);
                    if (pauseSfxValueLabel != null) pauseSfxValueLabel.text = $"{Mathf.RoundToInt(v * 100f)}%";
                });
                if (pauseSfxValueLabel != null) pauseSfxValueLabel.text = $"{Mathf.RoundToInt(sfxSlider.value * 100f)}%";
            }

            if (sensitivitySlider != null)
            {
                sensitivitySlider.SetValueWithoutNotify(cameraController != null ? cameraController.LookSensitivity : 1.0f);
                sensitivitySlider.onValueChanged.RemoveAllListeners();
                sensitivitySlider.onValueChanged.AddListener(v =>
                {
                    if (cameraController != null) cameraController.SetSensitivity(v);
                    if (pauseSensValueLabel != null) pauseSensValueLabel.text = $"{v:0.00}x";
                });
                if (pauseSensValueLabel != null) pauseSensValueLabel.text = $"{sensitivitySlider.value:0.00}x";
            }
        }

        public void OnPauseCycleGraphicsClicked()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().CyclePreset();
            RefreshPauseOptionLabels();
        }

        public void OnPauseCycleHudModeClicked()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().CycleHudMode();
            RefreshPauseOptionLabels();
        }

        public void OnPauseTogglePopupsClicked()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().ToggleCombatPopups();
            RefreshPauseOptionLabels();
        }

        public void OnPauseToggleFpsClicked()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().ToggleFpsCounter();
            RefreshPauseOptionLabels();
        }

        public void OnPauseToggleWindFogClicked()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().ToggleWindFogDetail();
            RefreshPauseOptionLabels();
        }

        public void OnPauseToggleFullscreenClicked()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().ToggleFullscreen();
            RefreshPauseOptionLabels();
        }

        private void EnsurePauseFullscreenButton()
        {
            if (pauseFullscreenSerializedLabel != null)
            {
                _pauseFullscreenLabel = pauseFullscreenSerializedLabel;
                return;
            }
            if (_pauseFullscreenLabel != null || pauseWindFogButtonLabel == null) return;
            Button srcBtn = pauseWindFogButtonLabel.GetComponentInParent<Button>();
            if (srcBtn == null) return;

            if (srcBtn.transform is RectTransform wfRect)
            {
                wfRect.anchoredPosition = new Vector2(-118f, wfRect.anchoredPosition.y);
                wfRect.sizeDelta = new Vector2(224f, wfRect.sizeDelta.y);
            }

            GameObject fsObj = Instantiate(srcBtn.gameObject, srcBtn.transform.parent);
            fsObj.name = "PauseFullscreenBtn";
            RectTransform fsRect = fsObj.GetComponent<RectTransform>();
            fsRect.anchoredPosition = new Vector2(118f, ((RectTransform)srcBtn.transform).anchoredPosition.y);
            fsRect.sizeDelta = new Vector2(224f, ((RectTransform)srcBtn.transform).sizeDelta.y);

            Button fsBtn = fsObj.GetComponent<Button>();
            fsBtn.onClick = new Button.ButtonClickedEvent();
            fsBtn.onClick.AddListener(OnPauseToggleFullscreenClicked);
            _pauseFullscreenLabel = fsObj.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        private void BuildBossBleedGauge()
        {
            if (_bossBleedFill != null || bossPoiseFill == null || bossPoiseFill.parent == null) return;
            RectTransform poiseTrack = bossPoiseFill.parent as RectTransform;
            if (poiseTrack == null || poiseTrack.parent == null) return;

            bool wrappedInBorder = poiseTrack.parent.name.EndsWith("_Border", System.StringComparison.OrdinalIgnoreCase)
                                   && poiseTrack.parent.parent != null;
            RectTransform cloneSource = wrappedInBorder ? (poiseTrack.parent as RectTransform) : poiseTrack;
            Transform targetParent = cloneSource.parent;

            GameObject trackObj = Instantiate(cloneSource.gameObject, targetParent);
            trackObj.name = "BossBleedTrack";
            RectTransform tr = trackObj.GetComponent<RectTransform>();
            tr.anchoredPosition = cloneSource.anchoredPosition + new Vector2(0f, wrappedInBorder ? -10f : -11f);
            tr.sizeDelta = new Vector2(cloneSource.sizeDelta.x, Mathf.Max(wrappedInBorder ? 9f : 5f, cloneSource.sizeDelta.y));

            _bossBleedGroup = trackObj.GetComponent<CanvasGroup>();
            if (_bossBleedGroup == null)
                _bossBleedGroup = trackObj.AddComponent<CanvasGroup>();
            _bossBleedGroup.alpha = 0f;
            _bossBleedGroup.blocksRaycasts = false;

            Transform fillNode = null;
            if (wrappedInBorder && trackObj.transform.childCount > 0 && trackObj.transform.GetChild(0).childCount > 0)
                fillNode = trackObj.transform.GetChild(0).GetChild(0);
            else if (trackObj.transform.childCount > 0)
                fillNode = trackObj.transform.GetChild(0);

            _bossBleedFill = fillNode as RectTransform;
            if (_bossBleedFill != null)
            {
                _bossBleedFillImage = _bossBleedFill.GetComponent<Image>();
                if (_bossBleedFillImage != null)
                    _bossBleedFillImage.color = new Color(0.84f, 0.10f, 0.14f, 1f);
                SetHorizontalBarFill(_bossBleedFill, 0f);
            }
        }

        public void SelectPauseTab(int tabIndex)
        {
            if (pauseTabPages == null || pauseTabPages.Length == 0) return;
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            _activePauseTab = Mathf.Clamp(tabIndex, 0, pauseTabPages.Length - 1);
            ApplyPauseTabVisuals();
        }

        private void ApplyPauseTabVisuals()
        {
            if (pauseTabPages != null)
            {
                for (int i = 0; i < pauseTabPages.Length; i++)
                    if (pauseTabPages[i] != null) pauseTabPages[i].SetActive(i == _activePauseTab);
            }
            if (pauseTabGlows != null)
            {
                for (int i = 0; i < pauseTabGlows.Length; i++)
                {
                    if (pauseTabGlows[i] == null) continue;
                    Color c = pauseTabGlows[i].color;
                    c.a = (i == _activePauseTab) ? 0.96f : 0f;
                    pauseTabGlows[i].color = c;
                }
            }
            if (pauseTabIcons != null)
            {
                for (int i = 0; i < pauseTabIcons.Length; i++)
                {
                    if (pauseTabIcons[i] == null) continue;
                    pauseTabIcons[i].color = (i == _activePauseTab)
                        ? new Color(0.98f, 0.92f, 0.74f, 1.0f)
                        : new Color(0.64f, 0.58f, 0.44f, 0.72f);
                }
            }
            if (pauseTabHeaderText != null && _activePauseTab < PauseTabTitles.Length)
                pauseTabHeaderText.text = PauseTabTitles[_activePauseTab];

            if (pauseTabDefaultSelects != null && _activePauseTab < pauseTabDefaultSelects.Length)
                SelectControl(pauseTabDefaultSelects[_activePauseTab]);
        }

        private void RefreshPauseOptionLabels()
        {
            GraphicsSettingsManager gfx = GraphicsSettingsManager.EnsureInstance();
            bool twoCol = pauseTabPages != null && pauseTabPages.Length > 0;
            if (pausePresetButtonLabel != null)
                pausePresetButtonLabel.text = twoCol ? gfx.GetPresetLabel() : $"GRAPHICS :  {gfx.GetPresetLabel()}";
            if (pauseHudModeButtonLabel != null)
                pauseHudModeButtonLabel.text = twoCol ? gfx.GetHudModeLabel() : $"HUD :  {gfx.GetHudModeLabel()}";
            if (pausePopupsButtonLabel != null)
                pausePopupsButtonLabel.text = twoCol ? (gfx.ShowCombatPopups ? "ON" : "OFF") : $"POPUPS :  {(gfx.ShowCombatPopups ? "ON" : "OFF")}";
            if (pauseFpsButtonLabel != null)
                pauseFpsButtonLabel.text = twoCol ? (gfx.ShowFpsCounter ? "ON" : "OFF") : $"FPS :  {(gfx.ShowFpsCounter ? "ON" : "OFF")}";
            if (pauseWindFogButtonLabel != null)
                pauseWindFogButtonLabel.text = twoCol ? (gfx.WindFogDetailHigh ? "HIGH" : "LOW") : $"WIND/FOG : {(gfx.WindFogDetailHigh ? "HIGH" : "LOW")}";
            if (_pauseFullscreenLabel != null)
                _pauseFullscreenLabel.text = twoCol ? gfx.GetFullscreenLabel() : $"DISPLAY : {gfx.GetFullscreenLabel()}";
            if (pauseCardStatsText != null)
            {
                float sec = matchManager != null ? matchManager.DuelElapsedSeconds : 0f;
                int mins = Mathf.FloorToInt(sec / 60f);
                int s = Mathf.FloorToInt(sec - mins * 60f);
                int vials = gladiator != null ? gladiator.VialsRemaining : 3;
                int defl = gladiator != null ? gladiator.DeflectsLanded : 0;
                pauseCardStatsText.text =
                    "Tarnished Knight\n\n" +
                    $"Time Elapsed     {mins:00}:{s:00}          Deflects     {defl}\n" +
                    $"Crimson Vials    {vials}              Enir-Ilim Colosseum";
            }
        }

        private void HandleEmptyVialAttempt()
        {
            if (vialBadgeRect != null)
            {
                if (_vialShakeRoutine != null) StopCoroutine(_vialShakeRoutine);
                _vialShakeRoutine = StartCoroutine(ShakeVialBadgeRoutine());
            }
        }

        private void HandleStaminaExhausted()
        {
            _staminaFlashTimer = 0.36f;
        }

        private IEnumerator ShakeVialBadgeRoutine()
        {
            float dur = 0.28f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float damp = 1f - Mathf.Clamp01(t / dur);
                float offX = Mathf.Sin(t * 58f) * 8.5f * damp;
                vialBadgeRect.anchoredPosition = _vialBaseAnchoredPos + new Vector2(offX, 0f);
                if (vialCountText != null)
                    vialCountText.color = Color.Lerp(Palette.TextBone, Palette.DefeatBlood, damp);
                yield return null;
            }
            vialBadgeRect.anchoredPosition = _vialBaseAnchoredPos;
            if (vialCountText != null)
                vialCountText.color = _lastVialCount <= 0 ? Palette.TextMuted : Palette.TextBone;
            _vialShakeRoutine = null;
        }

        private void Update()
        {
            TrySubscribeAudioSubtitles();
            TrySubscribeFeelEvents();
            float dt = Time.unscaledDeltaTime;
            UpdateHudModeAndCinemaBars(dt);
            UpdateSubtitles(dt);
            UpdatePlayerBars(dt);
            UpdateBossBars(dt);
            UpdateCompass();
            UpdateLockOnAndPrompts();
            UpdateFloatingPopupsAndThreatArc(dt);

            if (pausePanel != null && pausePanel.activeSelf && pauseTabPages != null && pauseTabPages.Length > 1)
            {
                bool prevTab = (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.qKey.wasPressedThisFrame)
                               || (UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.leftShoulder.wasPressedThisFrame);
                bool nextTab = (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.eKey.wasPressedThisFrame)
                               || (UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.rightShoulder.wasPressedThisFrame);
                if (prevTab) SelectPauseTab((_activePauseTab + pauseTabPages.Length - 1) % pauseTabPages.Length);
                else if (nextTab) SelectPauseTab((_activePauseTab + 1) % pauseTabPages.Length);
            }
        }

        private void UpdateCompass()
        {
            if (compassLabelText == null || worldCamera == null) return;
            float yaw = Mathf.Repeat(worldCamera.transform.eulerAngles.y, 360f);
            string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            int c = Mathf.RoundToInt(yaw / 45f) % 8;
            compassLabelText.text =
                $"{dirs[(c + 6) % 8]}     ·     {dirs[(c + 7) % 8]}     ·     <color=#F2E6C8>{dirs[c]}</color>     ·     {dirs[(c + 1) % 8]}     ·     {dirs[(c + 2) % 8]}";
        }

        private void UpdateHudModeAndCinemaBars(float dt)
        {
            if (masterHudCanvasGroup != null)
                masterHudCanvasGroup.alpha = _inspectHidden ? 0f : 1f;

            if (cinemaLetterboxGroup != null)
            {
                float lbGoal = _cinemaLetterboxActive ? 1f : 0f;
                cinemaLetterboxGroup.alpha = Mathf.MoveTowards(cinemaLetterboxGroup.alpha, lbGoal, 3.2f * dt);
            }

            if (combatBarsCanvasGroup == null) return;
            int hudMode = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.HudModeIndex : 0;
            bool modalOrEndState = matchManager != null &&
                                   (matchManager.State == ArenaMatchState.Defeat
                                    || matchManager.State == ArenaMatchState.Victory
                                    || matchManager.State == ArenaMatchState.Paused
                                    || matchManager.State == ArenaMatchState.GraceMenu
                                    || matchManager.State == ArenaMatchState.BossDeathCutscene);

            float targetAlpha = 1f;
            if (_cinemaLetterboxActive || modalOrEndState || hudMode == 2)
            {
                targetAlpha = 0f;
            }
            else if (hudMode == 1)
            {
                bool inCombat = matchManager != null && matchManager.State == ArenaMatchState.Fighting;
                bool hurtOrTired = gladiator != null && (gladiator.CurrentHp < gladiator.MaxHp - 1f || gladiator.CurrentStamina < gladiator.MaxStamina - 2f);
                targetAlpha = (inCombat || hurtOrTired) ? 1f : 0.12f;
            }
            combatBarsCanvasGroup.alpha = Mathf.MoveTowards(combatBarsCanvasGroup.alpha, targetAlpha, 4.5f * dt);
        }

        private void UpdateSubtitles(float dt)
        {
            if (subtitleGroup == null) return;
            if (IsEndBannerActive())
            {
                ClearSubtitleImmediate();
                return;
            }
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                float targetA = _subtitleTimer > 0.45f ? 1f : Mathf.Clamp01(_subtitleTimer / 0.45f);
                subtitleGroup.alpha = Mathf.MoveTowards(subtitleGroup.alpha, targetA, 5.5f * dt);
            }
            else
            {
                subtitleGroup.alpha = Mathf.MoveTowards(subtitleGroup.alpha, 0f, 5.5f * dt);
            }
        }

        private void UpdatePlayerBars(float dt)
        {
            if (gladiator == null) return;

            float hpRatio = Mathf.Clamp01(gladiator.CurrentHp / Mathf.Max(1f, gladiator.MaxHp));
            float stamRatio = Mathf.Clamp01(gladiator.CurrentStamina / Mathf.Max(1f, gladiator.MaxStamina));

            if (hpRatio < _lastPlayerRatio - 0.002f)
            {
                _playerTrailDelay = 0.42f;
                TriggerOverlayFlash(new Color(Palette.DefeatBlood.r, 0.08f, 0.08f, 0.34f), 0.22f);
            }
            _lastPlayerRatio = hpRatio;

            if (_playerTrailRatio > hpRatio)
            {
                if (_playerTrailDelay > 0f)
                    _playerTrailDelay -= dt;
                else
                    _playerTrailRatio = Mathf.MoveTowards(_playerTrailRatio, hpRatio, 0.65f * dt);
            }
            else
            {
                _playerTrailRatio = hpRatio;
            }

            SetHorizontalBarFill(playerHpFill, hpRatio);
            SetHorizontalBarFill(playerHpTrail, _playerTrailRatio);
            SetHorizontalBarFill(playerStaminaFill, stamRatio);

            if (playerStaminaFillImage != null)
            {
                if (_staminaFlashTimer > 0f)
                {
                    _staminaFlashTimer = Mathf.Max(0f, _staminaFlashTimer - dt);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 34f);
                    playerStaminaFillImage.color = Color.Lerp(Palette.StaminaJade, Palette.BlazingEmber, pulse);
                }
                else
                {
                    playerStaminaFillImage.color = Palette.StaminaJade;
                }
            }

            if (criticalVignetteImage != null)
            {
                bool critical = !gladiator.IsDead && hpRatio > 0f && hpRatio <= 0.25f && !_cinemaLetterboxActive;
                float targetVig = critical ? (0.32f + 0.20f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.8f))) : 0f;
                Color vc = criticalVignetteImage.color;
                vc.a = Mathf.MoveTowards(vc.a, targetVig, 2.5f * dt);
                criticalVignetteImage.color = vc;
            }

            if (gladiator.DeflectsLanded > _lastDeflectCount)
            {
                _lastDeflectCount = gladiator.DeflectsLanded;
                TriggerOverlayFlash(new Color(1.0f, 0.90f, 0.54f, 0.17f), 0.16f);
            }
            else if (gladiator.DeflectsLanded < _lastDeflectCount)
            {
                _lastDeflectCount = gladiator.DeflectsLanded;
            }

            if (vialCountText != null && gladiator.VialsRemaining != _lastVialCount)
            {
                bool usedVial = _lastVialCount >= 0 && gladiator.VialsRemaining < _lastVialCount;
                _lastVialCount = gladiator.VialsRemaining;
                vialCountText.text = eldenCrossHudLayout
                    ? $"{_lastVialCount}"
                    : $"[ R ] CRIMSON VIAL   {_lastVialCount} / {gladiator.MaxVials}";
                vialCountText.color = _lastVialCount <= 0 ? Palette.TextMuted : Palette.TextBone;
                if (usedVial && vialBadgeRect != null)
                    StartCoroutine(PopRect(vialBadgeRect, _vialBaseScale));
            }

            if (leftHandSlotIconImage != null && rightHandSlotIconImage != null)
            {
                float wAlpha = gladiator.AreWeaponsDrawn ? 0.96f : 0.45f;
                Color lc = leftHandSlotIconImage.color; lc.a = wAlpha; leftHandSlotIconImage.color = lc;
                Color rc = rightHandSlotIconImage.color; rc.a = wAlpha; rightHandSlotIconImage.color = rc;
            }

            if (ashOfWarStatusText != null)
            {
                Color bloodflameTint = new Color(1.0f, 0.34f, 0.26f);
                bool ashReady = gladiator.AshOfWarCooldownRemaining <= 0.05f;
                if (ashSlotIconImage != null)
                {
                    Color ac = ashSlotIconImage.color;
                    ac.a = ashReady ? 0.96f : 0.36f;
                    ashSlotIconImage.color = ac;
                }
                if (gladiator.CanChainCorpsePiler)
                {
                    ashOfWarStatusText.text = eldenCrossHudLayout ? "Corpse Piler  [F] Finisher" : "[ F ] CRIMSON ECLIPSE   FINISHER!";
                    ashOfWarStatusText.color = bloodflameTint;
                }
                else if (!ashReady)
                {
                    _wasAshOnCooldown = true;
                    ashOfWarStatusText.text = eldenCrossHudLayout
                        ? (gladiator.HasSacredBladeBuff ? $"Bloodflame  {gladiator.AshOfWarCooldownRemaining:0.0}s" : $"Corpse Piler  {gladiator.AshOfWarCooldownRemaining:0.0}s")
                        : (gladiator.HasSacredBladeBuff ? $"[ F ] BLOODFLAME   {gladiator.AshOfWarCooldownRemaining:0.0}s" : $"[ F ] CRIMSON ECLIPSE   {gladiator.AshOfWarCooldownRemaining:0.0}s");
                    ashOfWarStatusText.color = gladiator.HasSacredBladeBuff ? bloodflameTint : Palette.TextMuted;
                }
                else
                {
                    if (_wasAshOnCooldown)
                    {
                        _wasAshOnCooldown = false;
                        if (_ashBadgeRect != null) StartCoroutine(PopRect(_ashBadgeRect, _ashBaseScale));
                        if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
                    }
                    ashOfWarStatusText.text = eldenCrossHudLayout
                        ? (gladiator.HasSacredBladeBuff ? "Bloodflame Blade  [F]" : "Corpse Piler  [F]")
                        : (gladiator.HasSacredBladeBuff ? "[ F ] CRIMSON ECLIPSE   BLOODFLAME" : "[ F ] CRIMSON ECLIPSE   READY");
                    ashOfWarStatusText.color = gladiator.HasSacredBladeBuff ? bloodflameTint : Palette.TextBone;
                }
            }
        }

        private void UpdateBossBars(float dt)
        {
            if (boss == null) return;

            float hpRatio = Mathf.Clamp01(boss.CurrentHp / Mathf.Max(1f, boss.MaxHp));
            float hpDelta = _lastBossHp - boss.CurrentHp;
            if (hpDelta > 0.5f)
            {
                _bossTrailDelay = 0.48f;
                _accumulatedComboDamage += hpDelta;
                _comboDamageTimer = 1.85f;
            }
            else if (hpDelta < -10f)
            {
                _bossTrailRatio = hpRatio;
                _accumulatedComboDamage = 0f;
            }
            _lastBossHp = boss.CurrentHp;

            if (_bossTrailRatio > hpRatio)
            {
                if (_bossTrailDelay > 0f)
                    _bossTrailDelay -= dt;
                else
                    _bossTrailRatio = Mathf.MoveTowards(_bossTrailRatio, hpRatio, 0.48f * dt);
            }
            else
            {
                _bossTrailRatio = hpRatio;
            }

            SetHorizontalBarFill(bossHpFill, hpRatio);
            SetHorizontalBarFill(bossHpTrail, _bossTrailRatio);
            SetHorizontalBarFill(bossPoiseFill, boss.PoiseNormalized);

            if (bossPoiseFillImage != null)
            {
                if (boss.PoiseNormalized >= 0.70f || boss.IsVulnerableToRiposte)
                {
                    float pPulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 16f);
                    bossPoiseFillImage.color = Color.Lerp(Palette.VictoryGold, Color.white, pPulse * 0.65f);
                }
                else
                {
                    bossPoiseFillImage.color = Palette.VictoryGold;
                }
            }

            if (_bossBleedGroup != null && _bossBleedFill != null)
            {
                if (boss.BleedProcCount > _lastBleedProcCount)
                {
                    _bleedProcFlashTimer = 0.65f;
                    TriggerOverlayFlash(new Color(0.58f, 0.02f, 0.04f, 0.26f), 0.32f);
                }
                _lastBleedProcCount = boss.BleedProcCount;

                float bleedRatio = boss.BleedNormalized;
                if (_bleedProcFlashTimer > 0f)
                {
                    _bleedProcFlashTimer = Mathf.Max(0f, _bleedProcFlashTimer - dt);
                    SetHorizontalBarFill(_bossBleedFill, 1f);
                    _bossBleedGroup.alpha = Mathf.Clamp01(_bleedProcFlashTimer * 2.2f);
                    if (_bossBleedFillImage != null)
                    {
                        float flash = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 28f);
                        _bossBleedFillImage.color = Color.Lerp(new Color(0.95f, 0.10f, 0.14f, 1f), new Color(1.0f, 0.72f, 0.58f, 1f), flash);
                    }
                }
                else
                {
                    SetHorizontalBarFill(_bossBleedFill, bleedRatio);
                    float targetA = bleedRatio > 0.005f ? 0.94f : 0f;
                    _bossBleedGroup.alpha = Mathf.MoveTowards(_bossBleedGroup.alpha, targetA, 5.0f * dt);
                    if (_bossBleedFillImage != null)
                        _bossBleedFillImage.color = Color.Lerp(new Color(0.72f, 0.08f, 0.12f, 1f), new Color(1.0f, 0.18f, 0.20f, 1f), bleedRatio);
                }
            }

            if (bossNameText != null)
            {
                bossNameText.text = boss.IsPhase2
                    ? "ASTERION, LORD OF BLOODFLAME"
                    : "ASTERION, SCOURGE OF THE CURSED ARENA";
            }

            if (bossRecentDamageText != null)
            {
                if (_comboDamageTimer > 0f)
                {
                    _comboDamageTimer -= dt;
                    bossRecentDamageText.text = Mathf.RoundToInt(_accumulatedComboDamage).ToString();
                    bossRecentDamageText.alpha = Mathf.Clamp01(_comboDamageTimer * 2f);
                }
                else
                {
                    _accumulatedComboDamage = 0f;
                    bossRecentDamageText.alpha = 0f;
                }
            }
        }

        private void UpdateLockOnAndPrompts()
        {
            if (boss != null)
            {
                bool allowPrompts = !_inspectHidden && !_cinemaLetterboxActive && !boss.IsDead && (matchManager == null || matchManager.State == ArenaMatchState.Fighting);
                if (ripostePromptObj != null)
                    ripostePromptObj.SetActive(allowPrompts && boss.IsVulnerableToRiposte);
                if (perilousWarningObj != null)
                    perilousWarningObj.SetActive(allowPrompts && boss.IsPerilousWarningActive);
                if (guardCounterPromptObj != null && gladiator != null)
                    guardCounterPromptObj.SetActive(allowPrompts && !boss.IsVulnerableToRiposte && gladiator.IsGuardCounterWindowOpen);
            }

            if (lockOnReticle == null || cameraController == null || boss == null || worldCamera == null || canvasRect == null)
                return;

            int hudMode = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.HudModeIndex : 0;
            bool active = !_inspectHidden && !_cinemaLetterboxActive && hudMode != 2 && cameraController.IsLockedOn && !boss.IsDead;
            if (active && !_wasLockedOnPrev)
                _lockOnPopTimer = 0.16f;
            _wasLockedOnPrev = active;
            if (_lockOnPopTimer > 0f)
                _lockOnPopTimer = Mathf.Max(0f, _lockOnPopTimer - Time.unscaledDeltaTime);

            lockOnReticle.gameObject.SetActive(active);
            if (!active) return;

            Vector3 screenPt = worldCamera.WorldToScreenPoint(boss.LockOnAnchor.position);
            if (screenPt.z <= 0f)
            {
                lockOnReticle.gameObject.SetActive(false);
                return;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPt, null, out Vector2 localPt))
            {
                lockOnReticle.anchoredPosition = localPt;
                float popScale = 1f + (_lockOnPopTimer / 0.16f) * 0.55f;
                float pulse = boss.IsVulnerableToRiposte
                    ? (1.28f + 0.18f * Mathf.Sin(Time.unscaledTime * 10f))
                    : (1.0f + 0.05f * Mathf.Sin(Time.unscaledTime * 4.5f));
                lockOnReticle.localScale = Vector3.one * (pulse * popScale);
                if (lockOnReticleImage != null)
                    lockOnReticleImage.color = boss.IsVulnerableToRiposte
                        ? new Color(1.0f, 0.80f, 0.28f, 1.0f)
                        : Color.white;
            }
        }

        private static void SetHorizontalBarFill(RectTransform bar, float ratio)
        {
            if (bar == null) return;
            bar.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
        }

        public void SetInspectHiddenMode(bool hidden)
        {
            _inspectHidden = hidden;
            if (hidden && pausePanel != null)
                pausePanel.SetActive(false);
            if (masterHudCanvasGroup != null)
                masterHudCanvasGroup.alpha = hidden ? 0f : 1f;
        }

        public void SetBossBarVisible(bool visible)
        {
            _bossBarRequested = visible;
            if (bossBarGroup == null) return;
            bossBarGroup.alpha = visible ? 1f : 0f;
            bossBarGroup.blocksRaycasts = false;
        }

        private TextMeshProUGUI _interactPromptLabel;
        private string _defaultFogGatePromptText;

        private void EnsureInteractPromptLabel()
        {
            if (_interactPromptLabel != null || fogGatePromptObj == null) return;
            _interactPromptLabel = fogGatePromptObj.GetComponentInChildren<TextMeshProUGUI>(true);
            if (_interactPromptLabel != null && string.IsNullOrEmpty(_defaultFogGatePromptText))
                _defaultFogGatePromptText = _interactPromptLabel.text;
        }

        public void SetFogGatePromptVisible(bool visible)
        {
            if (fogGatePromptObj == null) return;
            EnsureInteractPromptLabel();
            if (visible && _interactPromptLabel != null && !string.IsNullOrEmpty(_defaultFogGatePromptText))
                _interactPromptLabel.text = _defaultFogGatePromptText;
            if (fogGatePromptObj.activeSelf != visible)
                fogGatePromptObj.SetActive(visible);
        }

        public void SetGracePromptVisible(bool visible)
        {
            SetCustomInteractPromptVisible(visible, "[ E ]   REST AT SITE OF GRACE");
        }

        public void SetCustomInteractPromptVisible(bool visible, string labelText)
        {
            if (fogGatePromptObj == null) return;
            EnsureInteractPromptLabel();
            if (visible && _interactPromptLabel != null && !string.IsNullOrEmpty(labelText))
                _interactPromptLabel.text = labelText;
            if (fogGatePromptObj.activeSelf != visible)
                fogGatePromptObj.SetActive(visible);
        }

        public void ShowLoreWhisper(string title, string body, float duration = 5.4f)
        {
            HandleSubtitleTriggered(title, body, duration);
        }

        public void HideAllOverlays()
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (defeatPanel != null) defeatPanel.SetActive(false);
            if (stairwayFellPanel != null) stairwayFellPanel.SetActive(false);
            if (lostGraceBannerOverlay != null) lostGraceBannerOverlay.HideImmediate();
            if (graceMenuController != null) graceMenuController.CloseMenu();
            if (fogGatePromptObj != null) fogGatePromptObj.SetActive(false);
            if (ripostePromptObj != null) ripostePromptObj.SetActive(false);
            if (perilousWarningObj != null) perilousWarningObj.SetActive(false);
            if (guardCounterPromptObj != null) guardCounterPromptObj.SetActive(false);
            ClearAllFloatingPopups();
        }

        private void ClearAllFloatingPopups()
        {
            _threatTimer = 0f;
            if (threatDirectionArcImage != null) threatDirectionArcImage.color = new Color(1f, 0.2f, 0.15f, 0f);
            if (_popups == null) return;
            for (int i = 0; i < _popups.Length; i++)
            {
                _popups[i].active = false;
                if (_popups[i].rt != null) _popups[i].rt.gameObject.SetActive(false);
            }
        }

        private void UpdateFloatingPopupsAndThreatArc(float dt)
        {
            if (worldCamera == null) worldCamera = Camera.main;

            // 1. Directional Threat Indicator Arc around Center Reticle
            if (threatDirectionArcRect != null && threatDirectionArcImage != null)
            {
                if (_threatTimer > 0f && !_cinemaLetterboxActive && !_inspectHidden && gladiator != null && !gladiator.IsDead && worldCamera != null)
                {
                    _threatTimer -= dt;
                    Vector3 toSrc = _threatWorldSource - gladiator.transform.position;
                    toSrc.y = 0f;
                    if (toSrc.sqrMagnitude > 0.05f)
                    {
                        Vector3 camFwd = worldCamera.transform.forward; camFwd.y = 0f; camFwd.Normalize();
                        Vector3 camRight = worldCamera.transform.right; camRight.y = 0f; camRight.Normalize();
                        float lx = Vector3.Dot(toSrc.normalized, camRight);
                        float ly = Vector3.Dot(toSrc.normalized, camFwd);
                        float angleDeg = Mathf.Atan2(-lx, ly) * Mathf.Rad2Deg;
                        threatDirectionArcRect.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
                        threatDirectionArcRect.anchoredPosition = new Vector2(lx * 135f, ly * 115f);
                    }
                    Color tc = _threatBaseColor;
                    tc.a = Mathf.Clamp01(_threatTimer * 2.4f) * 0.88f;
                    threatDirectionArcImage.color = tc;
                }
                else if (threatDirectionArcImage.color.a > 0.005f)
                {
                    Color tc = threatDirectionArcImage.color;
                    tc.a = Mathf.MoveTowards(tc.a, 0f, 4f * dt);
                    threatDirectionArcImage.color = tc;
                }
            }

            // 2. Pooled Screen-Projected World Damage & Tactical Callouts
            if (_popups == null || worldCamera == null || canvasRect == null) return;
            for (int i = 0; i < _popups.Length; i++)
            {
                if (!_popups[i].active) continue;
                FloatingPopupItem p = _popups[i];
                p.elapsed += dt;
                float u = Mathf.Clamp01(p.elapsed / p.duration);
                if (u >= 1f)
                {
                    p.active = false;
                    p.rt.gameObject.SetActive(false);
                    _popups[i] = p;
                    continue;
                }

                Vector3 sp = worldCamera.WorldToScreenPoint(p.worldOrigin);
                if (sp.z <= 0.1f)
                {
                    p.tmp.alpha = 0f;
                }
                else if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out Vector2 localPt))
                {
                    float easeRise = 1f - (1f - u) * (1f - u);
                    p.rt.anchoredPosition = localPt + new Vector2(0f, easeRise * p.risePixels);
                    float popScale = u < 0.14f ? Mathf.Lerp(1.32f, 1.0f, u / 0.14f) : 1.0f;
                    p.rt.localScale = Vector3.one * (p.baseScale * popScale);
                    float fade = u < 0.65f ? 1f : (1f - (u - 0.65f) / 0.35f);
                    Color c = p.baseColor;
                    c.a = fade;
                    p.tmp.color = c;
                }
                _popups[i] = p;
            }
        }

        public void SetPauseVisible(bool visible)
        {
            if (pausePanel == null) return;
            RefreshPauseOptionLabels();
            pausePanel.SetActive(visible);
            if (visible)
            {
                if (pauseTabPages != null && pauseTabPages.Length > 0)
                {
                    _activePauseTab = 0;
                    ApplyPauseTabVisuals();
                }
                else
                {
                    SelectControl(pauseDefaultButton);
                }
            }
        }

        public void ShowLostGraceDiscoveredBanner()
        {
            if (lostGraceBannerOverlay != null)
            {
                lostGraceBannerOverlay.PlayTransientBanner(
                    "LOST GRACE DISCOVERED",
                    new Color(0.95f, 0.78f, 0.38f, 1.0f),
                    new Color(1.0f, 0.86f, 0.44f, 0.55f),
                    holdSeconds: 2.35f);
            }
            TriggerOverlayFlash(new Color(1.0f, 0.86f, 0.44f, 0.24f), 0.50f);
        }

        public void TriggerOverlayFlashPublic(Color flashColor, float duration)
        {
            TriggerOverlayFlash(flashColor, duration);
        }

        public void ShowVictoryBanner(float elapsedSec, int vialsLeft, int deflects)
        {
            ClearSubtitleImmediate();
            HideAllOverlays();
            SetCinemaLetterbox(false);
            SetBossBarVisible(false);
            TriggerOverlayFlash(new Color(Palette.VictoryGold.r, Palette.VictoryGold.g, Palette.VictoryGold.b, 0.45f), 0.65f);

            string bestFormatted = GraphicsSettingsManager.RecordVictoryAndFormatBest(elapsedSec, vialsLeft, deflects, out string rank, out bool isNewBest);

            if (victoryPanel != null)
            {
                victoryPanel.SetActive(true);
                int mins = Mathf.FloorToInt(elapsedSec / 60f);
                float secs = elapsedSec - mins * 60f;
                if (victoryStatsText != null)
                {
                    string newTag = isNewBest ? "   [ NEW RECORD ]" : "";
                    victoryStatsText.text =
                        $"MASTERY RANK  :  {rank}     |     CLEAR TIME  {mins:00}:{secs:00.0}{newTag}\n" +
                        $"CRIMSON VIALS LEFT  {vialsLeft}     |     TIMED DEFLECTS  {deflects}     |     BEST  {bestFormatted}";
                }
                if (victoryBannerOverlay != null)
                    victoryBannerOverlay.PlayPersistentBanner("DEMIGOD FELLED", new Color(0.96f, 0.79f, 0.38f, 1f), new Color(1.0f, 0.88f, 0.48f, 0.55f), 1f, 15f);
                else if (victoryHeadlineText != null)
                    StartCoroutine(AnimateBannerTrackingRoutine(victoryHeadlineText, -4f, 16f, 0.92f));
                SelectControl(victoryDefaultButton);
            }
        }

        public void ShowStairwayFellOverlay(bool visible)
        {
            if (stairwayFellPanel == null) return;
            if (!visible)
            {
                if (stairwayFellBannerOverlay != null) stairwayFellBannerOverlay.HideImmediate();
                else stairwayFellPanel.SetActive(false);
                return;
            }
            if (stairwayFellBannerOverlay != null)
                stairwayFellBannerOverlay.PlayPersistentBanner("FALLEN INTO THE ABYSS", new Color(0.76f, 0.16f, 0.14f, 1f), new Color(0.88f, 0.22f, 0.18f, 0.50f), 2f, 14f);
            else
            {
                stairwayFellPanel.SetActive(true);
                if (stairwayFellHeadlineText != null)
                    StartCoroutine(AnimateBannerTrackingRoutine(stairwayFellHeadlineText, 2f, 18f, 0.55f));
            }
        }

        public void ShowDefeatBanner(int sessionDeaths = 1, int sessionAttempts = 1)
        {
            ClearSubtitleImmediate();
            HideAllOverlays();
            SetCinemaLetterbox(false);
            SetBossBarVisible(false);
            TriggerOverlayFlash(new Color(Palette.DefeatBlood.r, 0.04f, 0.04f, 0.52f), 0.65f);
            if (defeatPanel != null)
            {
                defeatPanel.SetActive(true);
                if (defeatStatsText != null)
                    defeatStatsText.text = $"THE CURSED COLOSSEUM CLAIMS ANOTHER CHALLENGER\nDEATHS THIS SESSION :  {sessionDeaths}     |     ATTEMPT #{sessionAttempts}";
                if (defeatBannerOverlay != null)
                    defeatBannerOverlay.PlayPersistentBanner("YOU DIED", new Color(0.72f, 0.14f, 0.12f, 1f), new Color(0.84f, 0.18f, 0.16f, 0.52f), 2f, 18f);
                else if (defeatHeadlineText != null)
                    StartCoroutine(AnimateBannerTrackingRoutine(defeatHeadlineText, -2f, 20f, 0.95f));
                SelectControl(defeatDefaultButton);
            }
        }

        private static IEnumerator AnimateBannerTrackingRoutine(TextMeshProUGUI label, float startSpace, float endSpace, float duration)
        {
            label.alpha = 0f;
            label.characterSpacing = startSpace;
            yield return Ease.Tween(duration, t =>
            {
                label.alpha = Mathf.Clamp01(t * 1.45f);
                label.characterSpacing = Mathf.Lerp(startSpace, endSpace, t);
            }, Ease.OutCubic, unscaled: true);
        }

        public void PlayScreenFade(float fromAlpha, float toAlpha, float duration)
        {
            if (screenFadeGroup == null) return;
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(Ease.Tween(duration, t =>
            {
                screenFadeGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            }, Ease.OutCubic, unscaled: true));
        }

        private void TriggerOverlayFlash(Color flashColor, float duration)
        {
            if (impactFlashImage == null) return;
            StartCoroutine(Ease.Tween(duration, t =>
            {
                Color c = flashColor;
                c.a = Mathf.Lerp(flashColor.a, 0f, t);
                impactFlashImage.color = c;
            }, Ease.OutCubic, unscaled: true));
        }

        private static IEnumerator PopRect(RectTransform rt, Vector3 baseScale)
        {
            yield return Ease.Tween(0.18f, t =>
            {
                float s = t < 0.5f ? Mathf.Lerp(1f, 1.24f, t * 2f) : Mathf.Lerp(1.24f, 1f, (t - 0.5f) * 2f);
                rt.localScale = baseScale * s;
            }, Ease.OutBack, unscaled: true);
            rt.localScale = baseScale;
        }

        private static void SelectControl(Selectable sel)
        {
            if (sel != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(sel.gameObject);
        }
    }
}
