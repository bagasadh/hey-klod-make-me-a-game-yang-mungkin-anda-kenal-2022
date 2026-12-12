using System;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Colosseum.Core
{
    public class GraphicsSettingsManager : MonoBehaviour
    {
        public static GraphicsSettingsManager Instance { get; private set; }

        private const string PrefPreset = "Colosseum_GfxPreset";
        private const string PrefRenderScale = "Colosseum_RenderScaleIdx";
        private const string PrefVSync = "Colosseum_VSync";
        private const string PrefFpsCap = "Colosseum_FpsCapIdx";
        private const string PrefMotionBlur = "Colosseum_MotionBlur";
        private const string PrefShowFps = "Colosseum_ShowFps";
        private const string PrefDifficulty = "Colosseum_Difficulty";
        private const string PrefHudMode = "Colosseum_HudMode";
        private const string PrefPopups = "Colosseum_CombatPopups";
        private const string PrefWindFog = "Colosseum_WindFogDetail";
        private const string PrefBestTime = "Colosseum_BestClearSec";
        private const string PrefBestRank = "Colosseum_BestRank";

        // Crisp scaling even on 60FPS Perf (old 0.67f caused blurry ~360p sub-native output inside Editor Game View!)
        private static readonly float[] RenderScales = { 0.92f, 1.00f, 1.00f };
        private static readonly int[] FpsCaps = { 30, 60, 120, -1 };

        [SerializeField] private UniversalRenderPipelineAsset[] tierPipelineAssets;

        private int _presetIndex;      // 0 = 60FPS Performance, 1 = Balanced, 2 = Ultra Realistic
        private int _renderScaleIdx;   // 0 = 80% FSR, 1 = 90%, 2 = 100% Native
        private bool _vsyncEnabled;
        private int _fpsCapIdx = 1;    // 0 = 30, 1 = 60, 2 = 120, 3 = Uncapped
        private bool _motionBlurEnabled;
        private bool _showFpsCounter;
        private int _difficultyIdx = 1; // 0 = Exhibition Demo, 1 = Standard Souls, 2 = Unforgiving
        private int _hudModeIdx;        // 0 = Standard, 1 = Auto-Hide, 2 = Cinematic No-HUD
        private bool _showCombatPopups = true;
        private bool _windFogDetailHigh;

        public event Action OnSettingsChanged;

        private float _fpsAccum;
        private int _fpsFrames;
        private float _fpsTimer;
        private float _currentFps = 60f;
        private float _currentMs = 16.6f;
        private GUIStyle _fpsStyle;

        public int PresetIndex => _presetIndex;
        public int RenderScaleIndex => _renderScaleIdx;
        public bool VSyncEnabled => _vsyncEnabled;
        public int FpsCapIndex => _fpsCapIdx;
        public bool MotionBlurEnabled => _motionBlurEnabled;
        public bool ShowFpsCounter => _showFpsCounter;
        public int DifficultyIndex => _difficultyIdx;
        public int HudModeIndex => _hudModeIdx;
        public bool ShowCombatPopups => _showCombatPopups;
        public bool WindFogDetailHigh => _windFogDetailHigh;
        public bool IsPerformanceTier => _presetIndex == 0;
        public bool IsBalancedOrUltra => _presetIndex >= 1;
        public bool IsFullscreen => Screen.fullScreen;
        public float CurrentFps => _currentFps;

        public static GraphicsSettingsManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            GraphicsSettingsManager existing = FindFirstObjectByType<GraphicsSettingsManager>();
            if (existing != null)
            {
                Instance = existing;
                if (existing.transform.parent == null && existing.transform.childCount == 0)
                    DontDestroyOnLoad(existing.gameObject);
                existing.LoadAndApplyAll();
                return existing;
            }
            GameObject go = new GameObject("GraphicsSettingsManager");
            DontDestroyOnLoad(go);
            return go.AddComponent<GraphicsSettingsManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if ((Instance.tierPipelineAssets == null || Instance.tierPipelineAssets.Length == 0) &&
                    tierPipelineAssets != null && tierPipelineAssets.Length > 0)
                {
                    Instance.tierPipelineAssets = tierPipelineAssets;
                    Instance.ApplyGraphicsNow();
                }
                // Never destroy a shared parent container (e.g. Systems / MenuSystems); only remove duplicate component or standalone empty object
                if (transform.parent == null && transform.childCount == 0)
                    Destroy(gameObject);
                else
                    Destroy(this);
                return;
            }
            Instance = this;
            if (transform.parent == null && transform.childCount == 0)
                DontDestroyOnLoad(gameObject);
            LoadAndApplyAll();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void LoadAndApplyAll()
        {
            _presetIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefPreset, 0), 0, 2);
            int defaultScale = _presetIndex == 0 ? 0 : (_presetIndex == 1 ? 1 : 2);
            _renderScaleIdx = Mathf.Clamp(PlayerPrefs.GetInt(PrefRenderScale, defaultScale), 0, RenderScales.Length - 1);
            _vsyncEnabled = PlayerPrefs.GetInt(PrefVSync, 0) == 1;
            _fpsCapIdx = Mathf.Clamp(PlayerPrefs.GetInt(PrefFpsCap, 1), 0, FpsCaps.Length - 1);
            _motionBlurEnabled = PlayerPrefs.GetInt(PrefMotionBlur, _presetIndex == 2 ? 1 : 0) == 1;
            _showFpsCounter = PlayerPrefs.GetInt(PrefShowFps, 1) == 1;
            _difficultyIdx = Mathf.Clamp(PlayerPrefs.GetInt(PrefDifficulty, 1), 0, 2);
            _hudModeIdx = Mathf.Clamp(PlayerPrefs.GetInt(PrefHudMode, 0), 0, 2);
            _showCombatPopups = PlayerPrefs.GetInt(PrefPopups, 1) == 1;
            _windFogDetailHigh = PlayerPrefs.GetInt(PrefWindFog, _presetIndex >= 1 ? 1 : 0) == 1;

            ApplyGraphicsNow();
        }

        public void SetPreset(int presetIndex)
        {
            _presetIndex = Mathf.Clamp(presetIndex, 0, 2);
            // Align default sub-toggles cleanly to the chosen preset(60FPS Perf stays lean)
            _renderScaleIdx = _presetIndex == 0 ? 0 : (_presetIndex == 1 ? 1 : 2);
            _motionBlurEnabled = _presetIndex == 2;
            _windFogDetailHigh = _presetIndex >= 1;
            PlayerPrefs.SetInt(PrefPreset, _presetIndex);
            PlayerPrefs.SetInt(PrefRenderScale, _renderScaleIdx);
            PlayerPrefs.SetInt(PrefMotionBlur, _motionBlurEnabled ? 1 : 0);
            PlayerPrefs.SetInt(PrefWindFog, _windFogDetailHigh ? 1 : 0);
            PlayerPrefs.Save();
            ApplyGraphicsNow();
        }

        public void CyclePreset()
        {
            SetPreset((_presetIndex + 1) % 3);
        }

        public void CycleRenderScale()
        {
            _renderScaleIdx = (_renderScaleIdx + 1) % RenderScales.Length;
            PlayerPrefs.SetInt(PrefRenderScale, _renderScaleIdx);
            ApplyGraphicsNow();
        }

        public void ToggleVSync()
        {
            _vsyncEnabled = !_vsyncEnabled;
            PlayerPrefs.SetInt(PrefVSync, _vsyncEnabled ? 1 : 0);
            ApplyGraphicsNow();
        }

        public void CycleFpsCap()
        {
            _fpsCapIdx = (_fpsCapIdx + 1) % FpsCaps.Length;
            PlayerPrefs.SetInt(PrefFpsCap, _fpsCapIdx);
            ApplyGraphicsNow();
        }

        public void ToggleMotionBlur()
        {
            _motionBlurEnabled = !_motionBlurEnabled;
            PlayerPrefs.SetInt(PrefMotionBlur, _motionBlurEnabled ? 1 : 0);
            ApplyGraphicsNow();
        }

        public void ToggleFpsCounter()
        {
            _showFpsCounter = !_showFpsCounter;
            PlayerPrefs.SetInt(PrefShowFps, _showFpsCounter ? 1 : 0);
        }

        public void CycleDifficulty()
        {
            _difficultyIdx = (_difficultyIdx + 1) % 3;
            PlayerPrefs.SetInt(PrefDifficulty, _difficultyIdx);
        }

        public void CycleHudMode()
        {
            _hudModeIdx = (_hudModeIdx + 1) % 3;
            PlayerPrefs.SetInt(PrefHudMode, _hudModeIdx);
        }

        public void ToggleCombatPopups()
        {
            _showCombatPopups = !_showCombatPopups;
            PlayerPrefs.SetInt(PrefPopups, _showCombatPopups ? 1 : 0);
        }

        public void ToggleWindFogDetail()
        {
            _windFogDetailHigh = !_windFogDetailHigh;
            PlayerPrefs.SetInt(PrefWindFog, _windFogDetailHigh ? 1 : 0);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public void ToggleFullscreen()
        {
            if (Screen.fullScreen)
                Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            else
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            OnSettingsChanged?.Invoke();
        }

        public string GetFullscreenLabel()
        {
            return Screen.fullScreen ? "FULLSCREEN" : "WINDOWED";
        }

        public void ApplyGraphicsNow()
        {
            int qCount = QualitySettings.names.Length;
            if (qCount >= 1)
            {
                int targetQ = Mathf.Clamp(_presetIndex, 0, qCount - 1);
                if (QualitySettings.GetQualityLevel() != targetQ)
                    QualitySettings.SetQualityLevel(targetQ, true);
            }

            if (tierPipelineAssets != null && _presetIndex >= 0 && _presetIndex < tierPipelineAssets.Length && tierPipelineAssets[_presetIndex] != null)
            {
                QualitySettings.renderPipeline = tierPipelineAssets[_presetIndex];
                GraphicsSettings.defaultRenderPipeline = tierPipelineAssets[_presetIndex];
            }

            QualitySettings.vSyncCount = _vsyncEnabled ? 1 : 0;
            QualitySettings.skinWeights = SkinWeights.FourBones;
            Application.targetFrameRate = _vsyncEnabled ? -1 : FpsCaps[_fpsCapIdx];

            UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                float scale = RenderScales[_renderScaleIdx];
                urp.renderScale = scale;
                urp.upscalingFilter = scale < 0.99f ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
                urp.msaaSampleCount = 2;
                urp.shadowDistance = _presetIndex == 2 ? 72f : (_presetIndex == 1 ? 56f : 42f);
                urp.shadowCascadeCount = _presetIndex >= 1 ? 2 : 1;
            }

            // Enable soft-particle depth fade for 3D volumetric cloud banks on Balanced/Ultra (zero depth-pass cost on 60FPS Perf)
            if (_presetIndex >= 1)
                Shader.EnableKeyword("_CLOUD_SOFT_DEPTH");
            else
                Shader.DisableKeyword("_CLOUD_SOFT_DEPTH");

            // Preserve curated custom HDRI cubemaps (ArenaReflectionProbe / MenuReflectionProbe) across all tiers so Balanced/Ultra reflections never darken
            ReflectionProbe[] probes = FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            for (int i = 0; i < probes.Length; i++)
            {
                ReflectionProbe pr = probes[i];
                if (pr == null || pr.name == "KnightV2SteelProbe") continue;
                if (pr.customBakedTexture != null)
                {
                    pr.mode = ReflectionProbeMode.Custom;
                }
                else if (pr.bakedTexture != null)
                {
                    pr.mode = ReflectionProbeMode.Baked;
                }
            }

            // Sync Motion Blur & Bokeh DoF overrides on active Global Volumes
            Volume[] volumes = FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                Volume v = volumes[i];
                if (v == null || v.profile == null) continue;
                if (v.profile.TryGet(out MotionBlur mb))
                {
                    mb.active = _motionBlurEnabled;
                    mb.intensity.overrideState = true;
                    mb.intensity.value = _motionBlurEnabled ? 0.18f : 0f;
                }
                if (v.profile.TryGet(out DepthOfField dof))
                {
                    // Menu Bokeh DoF active on Balanced/Ultra, disabled on 60FPS Performance for peak iGPU framerate
                    dof.active = _presetIndex >= 1;
                }
                if (v.profile.TryGet(out ChromaticAberration chr))
                {
                    chr.active = _presetIndex >= 1;
                }
                if (v.profile.TryGet(out Bloom bl))
                {
                    bl.highQualityFiltering.overrideState = true;
                    bl.highQualityFiltering.value = _presetIndex >= 1;
                    bl.maxIterations.overrideState = true;
                    bl.maxIterations.value = _presetIndex == 0 ? 3 : 6;
                }
            }
            OnSettingsChanged?.Invoke();
        }

        public void SetInspectQualityOverride(bool inspecting)
        {
            if (!inspecting)
            {
                ApplyGraphicsNow();
                return;
            }

            if (tierPipelineAssets != null && tierPipelineAssets.Length > 1 && _presetIndex == 0 && tierPipelineAssets[1] != null)
            {
                QualitySettings.renderPipeline = tierPipelineAssets[1];
                GraphicsSettings.defaultRenderPipeline = tierPipelineAssets[1];
            }

            UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.renderScale = Mathf.Max(0.90f, RenderScales[_renderScaleIdx]);
                urp.shadowDistance = 95f;
                urp.shadowCascadeCount = 2;
            }
        }

        // Difficulty Multipliers
        public float GetIncomingDamageMultiplier()
        {
            if (_difficultyIdx == 0) return 0.42f; // Exhibition / Demo
            if (_difficultyIdx == 2) return 1.38f; // Unforgiving
            return 1.0f;                           // Standard Souls
        }

        public float GetBossHpMultiplier()
        {
            if (_difficultyIdx == 0) return 0.72f;
            if (_difficultyIdx == 2) return 1.25f;
            return 1.0f;
        }

        public int GetBonusCrimsonVials()
        {
            if (_difficultyIdx == 0) return 2;     // 5 vials in Exhibition Demo
            if (_difficultyIdx == 2) return -1;    // 2 vials in Unforgiving
            return 0;                              // 3 vials in Standard Souls
        }

        public string GetPresetLabel()
        {
            if (_presetIndex == 0) return "60FPS PERFORMANCE";
            if (_presetIndex == 1) return "BALANCED";
            return "ULTRA REALISTIC";
        }

        public string GetRenderScaleLabel()
        {
            return $"{Mathf.RoundToInt(RenderScales[_renderScaleIdx] * 100f)}%" + (_renderScaleIdx < 2 ? " (FSR)" : " (NATIVE)");
        }

        public string GetFpsCapLabel()
        {
            int cap = FpsCaps[_fpsCapIdx];
            return cap < 0 ? "UNCAPPED" : $"{cap} FPS";
        }

        public string GetDifficultyLabel()
        {
            if (_difficultyIdx == 0) return "EXHIBITION (DEMO)";
            if (_difficultyIdx == 2) return "UNFORGIVING";
            return "STANDARD SOULS";
        }

        public string GetHudModeLabel()
        {
            if (_hudModeIdx == 1) return "AUTO-HIDE";
            if (_hudModeIdx == 2) return "CINEMATIC NO-HUD";
            return "STANDARD";
        }

        // Personal Best & Mastery Rank S / A / B / C
        public static string ComputeMasteryRank(float clearSec, int vialsLeft, int deflects)
        {
            int score = 0;
            if (clearSec <= 95f) score += 3;
            else if (clearSec <= 150f) score += 2;
            else if (clearSec <= 220f) score += 1;

            if (vialsLeft >= 2) score += 2;
            else if (vialsLeft >= 1) score += 1;

            if (deflects >= 2) score += 2;
            else if (deflects >= 1) score += 1;

            if (score >= 5) return "S";
            if (score >= 3) return "A";
            if (score >= 2) return "B";
            return "C";
        }

        public static string RecordVictoryAndFormatBest(float clearSec, int vialsLeft, int deflects, out string rank, out bool isNewBest)
        {
            rank = ComputeMasteryRank(clearSec, vialsLeft, deflects);
            float prevBest = PlayerPrefs.GetFloat(PrefBestTime, -1f);
            isNewBest = prevBest <= 0f || clearSec < prevBest;
            if (isNewBest)
            {
                prevBest = clearSec;
                PlayerPrefs.SetFloat(PrefBestTime, clearSec);
            }

            string prevRank = PlayerPrefs.GetString(PrefBestRank, "C");
            if (RankOrder(rank) > RankOrder(prevRank) || prevBest <= 0f)
            {
                prevRank = rank;
                PlayerPrefs.SetString(PrefBestRank, rank);
            }
            PlayerPrefs.Save();

            int bMin = Mathf.FloorToInt(prevBest / 60f);
            float bSec = prevBest - bMin * 60f;
            return $"{bMin:00}:{bSec:00.0}  (RANK {prevRank})";
        }

        public static string GetSavedBestSummary()
        {
            float best = PlayerPrefs.GetFloat(PrefBestTime, -1f);
            if (best <= 0f) return "";
            string rank = PlayerPrefs.GetString(PrefBestRank, "B");
            int mins = Mathf.FloorToInt(best / 60f);
            float secs = best - mins * 60f;
            return $"PERSONAL BEST :  {mins:00}:{secs:00.0}   |   MASTERY RANK {rank}";
        }

        private static int RankOrder(string r)
        {
            if (r == "S") return 4;
            if (r == "A") return 3;
            if (r == "B") return 2;
            return 1;
        }

        private void Update()
        {
            // F11 or Alt+Enter toggles crisp Fullscreen in standalone builds
            if (UnityEngine.InputSystem.Keyboard.current != null)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                bool f11 = kb.f11Key.wasPressedThisFrame;
                bool altEnter = (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed) && kb.enterKey.wasPressedThisFrame;
                if (f11 || altEnter)
                    ToggleFullscreen();
            }

            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f && dt < 0.5f)
            {
                _fpsAccum += 1f / dt;
                _fpsFrames++;
                _fpsTimer += dt;
                if (_fpsTimer >= 0.35f)
                {
                    _currentFps = _fpsAccum / Mathf.Max(1, _fpsFrames);
                    _currentMs = 1000f / Mathf.Max(1f, _currentFps);
                    _fpsAccum = 0f;
                    _fpsFrames = 0;
                    _fpsTimer = 0f;
                }
            }
        }

        private void OnGUI()
        {
            if (!_showFpsCounter) return;
            if (_fpsStyle == null)
            {
                _fpsStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleRight
                };
            }

            Color col = _currentFps >= 55f
                ? new Color(0.90f, 0.85f, 0.72f, 0.94f)
                : (_currentFps >= 35f ? new Color(0.90f, 0.72f, 0.36f, 0.94f) : new Color(0.86f, 0.28f, 0.24f, 0.96f));
            _fpsStyle.normal.textColor = col;

            string presetShort = _presetIndex == 0 ? "60FPS PERF" : (_presetIndex == 1 ? "BALANCED" : "ULTRA");
            string label = $"{Mathf.RoundToInt(_currentFps)} FPS  ({(_currentMs):0.0} ms)   |   {presetShort}";
            Rect bg = new Rect(Screen.width - 278f, 14f, 260f, 26f);
            GUI.color = new Color(0.08f, 0.075f, 0.058f, 0.80f);
            GUI.DrawTexture(bg, Texture2D.whiteTexture);
            GUI.color = new Color(0.62f, 0.52f, 0.32f, 0.72f);
            GUI.DrawTexture(new Rect(bg.x, bg.y, bg.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(bg.x, bg.yMax - 1f, bg.width, 1f), Texture2D.whiteTexture);

            Rect rect = new Rect(bg.x, bg.y, bg.width - 10f, bg.height);
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), label, _fpsStyle);
            GUI.color = Color.white;
            GUI.Label(rect, label, _fpsStyle);
        }
    }
}

