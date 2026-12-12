using System.Collections;
using Colosseum.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Colosseum.UI
{
    public class MainMenuController : MonoBehaviour
    {
        [Header("Config & Backdrop")]
        [SerializeField] private GameConfig gameConfig;
        [SerializeField] private Transform backdropOrbitPivot;
        [SerializeField] private float orbitDegreesPerSec = 3.2f;

        [Header("Title & Footer Labels")]
        [SerializeField] private TextMeshProUGUI titleEyebrowText;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI subtitleText;
        [SerializeField] private TextMeshProUGUI personalBestText;
        [SerializeField] private TextMeshProUGUI promptPulseText;
        [SerializeField] private TextMeshProUGUI creditsBodyText;

        [Header("Main Navigation & Tabbed System Overlay")]
        [SerializeField] private GameObject mainButtonsRoot;
        [SerializeField] private Selectable primaryEnterButton;
        [SerializeField] private GameObject systemOverlayRoot;
        [SerializeField] private TextMeshProUGUI systemTabHeaderText;
        [SerializeField] private TextMeshProUGUI systemFooterHintText;
        [SerializeField] private GameObject[] systemTabPages;
        [SerializeField] private Image[] systemTabGlows;
        [SerializeField] private Image[] systemTabIcons;
        [SerializeField] private Selectable[] systemTabDefaultSelects;

        // Legacy fallback refs kept serialized for clean compatibility
        [SerializeField] private GameObject controlsPanel;
        [SerializeField] private Selectable controlsCloseButton;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Selectable settingsCloseButton;
        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private Selectable creditsCloseButton;
        [SerializeField] private CanvasGroup fadeOverlay;

        [Header("Settings Sliders & Option Value Labels")]
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TextMeshProUGUI musicValueLabel;
        [SerializeField] private TextMeshProUGUI sfxValueLabel;
        [SerializeField] private TextMeshProUGUI sensitivityValueLabel;
        [SerializeField] private TextMeshProUGUI activePresetSummaryLabel;
        [SerializeField] private TextMeshProUGUI renderScaleButtonLabel;
        [SerializeField] private TextMeshProUGUI vsyncButtonLabel;
        [SerializeField] private TextMeshProUGUI fpsCapButtonLabel;
        [SerializeField] private TextMeshProUGUI motionBlurButtonLabel;
        [SerializeField] private TextMeshProUGUI fpsOverlayButtonLabel;
        [SerializeField] private TextMeshProUGUI difficultyButtonLabel;
        [SerializeField] private TextMeshProUGUI hudModeButtonLabel;
        [SerializeField] private TextMeshProUGUI windFogButtonLabel;
        [SerializeField] private TextMeshProUGUI fullscreenButtonLabel;

        private static readonly string[] TabTitles =
        {
            "Display & Graphics Settings",
            "Sound & Gameplay Settings",
            "Controller & Keyboard Bindings",
            "About & Credits"
        };

        private static readonly string[] TabHints =
        {
            "Adjust visual quality, resolution scaling, frame rate cap, and fullscreen display.",
            "Tune music, sound effects, camera sensitivity, HUD density, and duel difficulty.",
            "Dual-katana stance, agile jump evade, Sekiro timed deflect, and Photo Mode bindings.",
            "Built for Projek Akhir Praktikum Grafik Komputer with Unity 2022.3 LTS & Blender 5.3."
        };

        private int _activeTabIndex;
        private bool _isTransitioning;

        private void Awake()
        {
            GraphicsSettingsManager.EnsureInstance().ApplyGraphicsNow();
            if (Application.isBatchMode && Camera.main != null) Camera.main.aspect = 16f / 9f;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Start()
        {
            if (gameConfig != null)
            {
                if (titleEyebrowText != null)
                {
                    titleEyebrowText.text = "HEY KLOD, MAKE ME A";
                    if (titleText != null) titleText.text = "GAME YANG MUNGKIN ANDA KENAL";
                }
                else if (titleText != null)
                {
                    titleText.text = gameConfig.gameTitle;
                }

                if (subtitleText != null) subtitleText.text = gameConfig.gameSubtitle;
                if (creditsBodyText != null)
                {
                    string teamBlock = !string.IsNullOrWhiteSpace(gameConfig.teamCreditsBlock)
                        ? gameConfig.teamCreditsBlock
                        : "Muhammad Bagas Adhyaksa  (51424419)  -  Project Lead & Unity Integration\n" +
                          "Keny Groban  (50424617)  -  3D Character & Weapon Modeler\n" +
                          "Hilmi Muammar Dzakwan  (50424541)  -  3D Environment & Prop Modeler\n" +
                          "Zaki Padantya Setiawan  (51424401)  -  3D Boss Modeler & QA Playtest";
                    creditsBodyText.text =
                        $"{gameConfig.gameTitle}\n" +
                        $"{gameConfig.courseLabel}   |   Kelas {gameConfig.authorClass}   |   PJ: Aden Teguh\n\n" +
                        $"{teamBlock}\n\n" +
                        "Engine   :   Unity 2022.3 LTS (URP 3D PBR) & Blender 5.3";
                }
            }

            if (personalBestText != null)
                personalBestText.text = GraphicsSettingsManager.GetSavedBestSummary();

            BindSliders();
            RefreshSettingsLabels();
            CloseAllSubPanels();

            if (AudioDirector.Instance != null)
                AudioDirector.Instance.PlayMenuAmbience();

            if (fadeOverlay != null)
            {
                fadeOverlay.alpha = 1f;
                StartCoroutine(Ease.Tween(0.45f, t => fadeOverlay.alpha = 1f - t, Ease.OutCubic, unscaled: true));
            }
        }

        private void BindSliders()
        {
            float mVol = PlayerPrefs.GetFloat("Colosseum_MusicVol", 0.75f);
            float sVol = PlayerPrefs.GetFloat("Colosseum_SfxVol", 0.85f);
            float sens = PlayerPrefs.GetFloat("Colosseum_Sensitivity", 1.0f);

            if (musicSlider != null)
            {
                musicSlider.SetValueWithoutNotify(mVol);
                musicSlider.onValueChanged.RemoveAllListeners();
                musicSlider.onValueChanged.AddListener(v =>
                {
                    if (AudioDirector.Instance != null) AudioDirector.Instance.SetMusicVolume(v);
                    else PlayerPrefs.SetFloat("Colosseum_MusicVol", v);
                    RefreshSliderValueLabels();
                });
            }

            if (sfxSlider != null)
            {
                sfxSlider.SetValueWithoutNotify(sVol);
                sfxSlider.onValueChanged.RemoveAllListeners();
                sfxSlider.onValueChanged.AddListener(v =>
                {
                    if (AudioDirector.Instance != null) AudioDirector.Instance.SetSfxVolume(v);
                    else PlayerPrefs.SetFloat("Colosseum_SfxVol", v);
                    RefreshSliderValueLabels();
                });
            }

            if (sensitivitySlider != null)
            {
                sensitivitySlider.SetValueWithoutNotify(sens);
                sensitivitySlider.onValueChanged.RemoveAllListeners();
                sensitivitySlider.onValueChanged.AddListener(v =>
                {
                    PlayerPrefs.SetFloat("Colosseum_Sensitivity", v);
                    RefreshSliderValueLabels();
                });
            }

            RefreshSliderValueLabels();
        }

        private void RefreshSliderValueLabels()
        {
            if (musicValueLabel != null && musicSlider != null)
                musicValueLabel.text = $"{Mathf.RoundToInt(musicSlider.value * 100f)}%";
            if (sfxValueLabel != null && sfxSlider != null)
                sfxValueLabel.text = $"{Mathf.RoundToInt(sfxSlider.value * 100f)}%";
            if (sensitivityValueLabel != null && sensitivitySlider != null)
                sensitivityValueLabel.text = $"{sensitivitySlider.value:0.00}x";
        }

        // Settings callbacks
        public void OnCycleQualityPreset()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager gfx = GraphicsSettingsManager.EnsureInstance();
            gfx.SetPreset((gfx.PresetIndex + 1) % 3);
            RefreshSettingsLabels();
        }

        public void OnSelectPreset60Fps()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().SetPreset(0);
            RefreshSettingsLabels();
        }

        public void OnSelectPresetBalanced()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().SetPreset(1);
            RefreshSettingsLabels();
        }

        public void OnSelectPresetUltra()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().SetPreset(2);
            RefreshSettingsLabels();
        }

        public void OnCycleRenderScale()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().CycleRenderScale();
            RefreshSettingsLabels();
        }

        public void OnToggleVSync()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().ToggleVSync();
            RefreshSettingsLabels();
        }

        public void OnCycleFpsCap()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().CycleFpsCap();
            RefreshSettingsLabels();
        }

        public void OnToggleMotionBlur()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().ToggleMotionBlur();
            RefreshSettingsLabels();
        }

        public void OnToggleFpsOverlay()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().ToggleFpsCounter();
            RefreshSettingsLabels();
        }

        public void OnCycleDifficulty()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().CycleDifficulty();
            RefreshSettingsLabels();
        }

        public void OnCycleHudMode()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().CycleHudMode();
            RefreshSettingsLabels();
        }

        public void OnToggleWindFogDetail()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().ToggleWindFogDetail();
            RefreshSettingsLabels();
        }

        public void OnToggleFullscreen()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            GraphicsSettingsManager.EnsureInstance().ToggleFullscreen();
            RefreshSettingsLabels();
        }

        private void RefreshSettingsLabels()
        {
            GraphicsSettingsManager gfx = GraphicsSettingsManager.EnsureInstance();
            bool twoCol = systemOverlayRoot != null;

            if (activePresetSummaryLabel != null)
                activePresetSummaryLabel.text = twoCol ? gfx.GetPresetLabel() : $"ACTIVE QUALITY :  {gfx.GetPresetLabel()}";
            if (renderScaleButtonLabel != null)
                renderScaleButtonLabel.text = twoCol ? gfx.GetRenderScaleLabel() : $"RENDER SCALE :  {gfx.GetRenderScaleLabel()}";
            if (vsyncButtonLabel != null)
                vsyncButtonLabel.text = twoCol ? (gfx.VSyncEnabled ? "ON" : "OFF") : $"VSYNC :  {(gfx.VSyncEnabled ? "ON" : "OFF")}";
            if (fpsCapButtonLabel != null)
                fpsCapButtonLabel.text = twoCol ? gfx.GetFpsCapLabel() : $"FRAME CAP :  {gfx.GetFpsCapLabel()}";
            if (motionBlurButtonLabel != null)
                motionBlurButtonLabel.text = twoCol ? (gfx.MotionBlurEnabled ? "ON" : "OFF") : $"MOTION BLUR :  {(gfx.MotionBlurEnabled ? "ON" : "OFF")}";
            if (fpsOverlayButtonLabel != null)
                fpsOverlayButtonLabel.text = twoCol ? (gfx.ShowFpsCounter ? "ON" : "OFF") : $"FPS OVERLAY :  {(gfx.ShowFpsCounter ? "ON" : "OFF")}";
            if (difficultyButtonLabel != null)
                difficultyButtonLabel.text = twoCol ? gfx.GetDifficultyLabel() : $"DIFFICULTY :  {gfx.GetDifficultyLabel()}";
            if (hudModeButtonLabel != null)
                hudModeButtonLabel.text = twoCol ? gfx.GetHudModeLabel() : $"HUD DISPLAY :  {gfx.GetHudModeLabel()}";
            if (windFogButtonLabel != null)
                windFogButtonLabel.text = twoCol ? (gfx.WindFogDetailHigh ? "HIGH" : "LOW") : $"WIND & FOG :  {(gfx.WindFogDetailHigh ? "HIGH" : "LOW")}";
            if (fullscreenButtonLabel != null)
                fullscreenButtonLabel.text = twoCol ? gfx.GetFullscreenLabel() : $"DISPLAY :  {gfx.GetFullscreenLabel()} [F11]";

            RefreshSliderValueLabels();
        }

        private void Update()
        {
            if (backdropOrbitPivot != null)
                backdropOrbitPivot.Rotate(0f, orbitDegreesPerSec * Time.unscaledDeltaTime, 0f, Space.World);

            if (systemOverlayRoot != null && systemOverlayRoot.activeSelf && systemTabPages != null && systemTabPages.Length > 1)
            {
                bool prevTab = (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame)
                               || (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame);
                bool nextTab = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                               || (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame);
                if (prevTab) SelectSystemTab((_activeTabIndex + systemTabPages.Length - 1) % systemTabPages.Length);
                else if (nextTab) SelectSystemTab((_activeTabIndex + 1) % systemTabPages.Length);
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CloseAllSubPanels();
            else if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)
                CloseAllSubPanels();
        }

        public void OnEnterArenaClicked()
        {
            if (_isTransitioning) return;
            _isTransitioning = true;
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            StartCoroutine(LoadArenaRoutine());
        }

        private IEnumerator LoadArenaRoutine()
        {
            if (fadeOverlay != null)
                yield return Ease.Tween(0.32f, t => fadeOverlay.alpha = t, Ease.OutCubic, unscaled: true);
            SceneManager.LoadScene("ColosseumArenaScene");
        }

        public void OpenSettingsPanel()
        {
            RefreshSettingsLabels();
            if (systemOverlayRoot != null)
            {
                OpenSystemOverlayAtTab(0);
                return;
            }
            ShowLegacySubPanel(settingsPanel, settingsCloseButton);
        }

        public void OpenControlsPanel()
        {
            if (systemOverlayRoot != null)
            {
                OpenSystemOverlayAtTab(2);
                return;
            }
            ShowLegacySubPanel(controlsPanel, controlsCloseButton);
        }

        public void OpenCreditsPanel()
        {
            if (systemOverlayRoot != null)
            {
                OpenSystemOverlayAtTab(3);
                return;
            }
            ShowLegacySubPanel(creditsPanel, creditsCloseButton);
        }

        public void SelectSystemTab(int tabIndex)
        {
            if (systemTabPages == null || systemTabPages.Length == 0) return;
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            _activeTabIndex = Mathf.Clamp(tabIndex, 0, systemTabPages.Length - 1);
            ApplySystemTabVisuals();
        }

        private void OpenSystemOverlayAtTab(int tabIndex)
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            _activeTabIndex = systemTabPages != null && systemTabPages.Length > 0
                ? Mathf.Clamp(tabIndex, 0, systemTabPages.Length - 1)
                : 0;
            if (mainButtonsRoot != null) mainButtonsRoot.SetActive(false);
            if (systemOverlayRoot != null) systemOverlayRoot.SetActive(true);
            RefreshSettingsLabels();
            ApplySystemTabVisuals();
        }

        private void ApplySystemTabVisuals()
        {
            if (systemTabPages != null)
            {
                for (int i = 0; i < systemTabPages.Length; i++)
                    if (systemTabPages[i] != null) systemTabPages[i].SetActive(i == _activeTabIndex);
            }
            if (systemTabGlows != null)
            {
                for (int i = 0; i < systemTabGlows.Length; i++)
                {
                    if (systemTabGlows[i] == null) continue;
                    Color c = systemTabGlows[i].color;
                    c.a = (i == _activeTabIndex) ? 0.96f : 0f;
                    systemTabGlows[i].color = c;
                }
            }
            if (systemTabIcons != null)
            {
                for (int i = 0; i < systemTabIcons.Length; i++)
                {
                    if (systemTabIcons[i] == null) continue;
                    systemTabIcons[i].color = (i == _activeTabIndex)
                        ? new Color(0.98f, 0.92f, 0.74f, 1.0f)
                        : new Color(0.64f, 0.58f, 0.44f, 0.72f);
                }
            }
            if (systemTabHeaderText != null && _activeTabIndex < TabTitles.Length)
                systemTabHeaderText.text = TabTitles[_activeTabIndex];
            if (systemFooterHintText != null && _activeTabIndex < TabHints.Length)
                systemFooterHintText.text = TabHints[_activeTabIndex];

            Canvas.ForceUpdateCanvases();
            if (systemTabDefaultSelects != null && _activeTabIndex < systemTabDefaultSelects.Length)
                SelectButton(systemTabDefaultSelects[_activeTabIndex]);
        }

        public void CloseAllSubPanels()
        {
            if (systemOverlayRoot != null) systemOverlayRoot.SetActive(false);
            if (controlsPanel != null) controlsPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (creditsPanel != null) creditsPanel.SetActive(false);
            if (mainButtonsRoot != null) mainButtonsRoot.SetActive(true);
            SelectButton(primaryEnterButton);
        }

        private void ShowLegacySubPanel(GameObject panel, Selectable focusTarget)
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            if (controlsPanel != null) controlsPanel.SetActive(panel == controlsPanel);
            if (settingsPanel != null) settingsPanel.SetActive(panel == settingsPanel);
            if (creditsPanel != null) creditsPanel.SetActive(panel == creditsPanel);
            if (mainButtonsRoot != null) mainButtonsRoot.SetActive(panel == null);
            Canvas.ForceUpdateCanvases();
            SelectButton(focusTarget);
        }

        public void OnQuitClicked()
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void SelectButton(Selectable sel)
        {
            if (sel != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(sel.gameObject);
        }
    }
}
