using System.Collections;
using Colosseum.Core;
using Colosseum.Environment;
using Colosseum.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Colosseum.Combat
{
    public enum ArenaMatchState
    {
        PreGate,
        BossIntro,
        Phase2Cutscene,
        Fighting,
        BossDeathCutscene,
        Paused,
        Victory,
        PostVictoryRoam,
        GraceMenu,
        Defeat
    }

    public class ColosseumMatchManager : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private GameConfig gameConfig;
        [SerializeField] private GladiatorController gladiator;
        [SerializeField] private MinotaurBossController boss;
        [SerializeField] private ColosseumCameraController cameraRig;
        [SerializeField] private FreeInspectCameraController freeInspectCam;
        [SerializeField] private ColosseumHudController hud;
        [SerializeField] private Volume arenaPostProcessVolume;
        [SerializeField] private DestructiblePillar[] pillars;
        [SerializeField] private BreakableArenaProp[] breakableProps;

        [Header("Fog Gate, Windstorm & Spawn Points")]
        [SerializeField] private GameObject fogGateBarrierVisual;
        [SerializeField] private Collider fogGateSolidCollider;
        [SerializeField] private MeshRenderer fogGateCurtainRenderer;
        [SerializeField] private ParticleSystem fogGateParticles;
        [SerializeField] private GameObject fogGateSunShaft;
        [SerializeField] private ArenaWindStormController windStormController;
        [SerializeField] private Transform corridorSpawnPoint;
        [SerializeField] private Transform postGateArenaSpawnPoint;
        [SerializeField] private float fogGateTriggerZ = -30.6f;

        private static readonly int OpenProgressId = Shader.PropertyToID("_OpenProgress");
        private static readonly int TraverseRippleId = Shader.PropertyToID("_TraverseRipple");
        private static readonly int TraverseOriginId = Shader.PropertyToID("_TraverseOrigin");
        private MaterialPropertyBlock _fogCurtainMpb;

        private ArenaMatchState _state = ArenaMatchState.PreGate;
        private ArenaMatchState _stateBeforePause = ArenaMatchState.Fighting;
        private InputAction _interactAction;
        private InputAction _pauseAction;
        private bool _hasSeenIntroOnce;
        private float _duelElapsedSeconds;
        private float _endStateDelayTimer;
        private Coroutine _activeCutsceneRoutine;
        private Coroutine _stairwayFallRoutine;
        private ArenaSiteOfGrace _siteOfGrace;
        private float _graceInteractCooldown;
        private bool _graceBannerShownThisVictory;
        private bool _freeInspectFromGrace;
        private bool _isRetrying;
        private static int s_sessionDeaths;
        private static int s_sessionAttempts = 1;

        public ArenaMatchState State => _state;
        public float DuelElapsedSeconds => _duelElapsedSeconds;
        public GameConfig Config => gameConfig;
        public bool IsInspectModeActive => freeInspectCam != null && freeInspectCam.IsInspecting;

        private void Awake()
        {
            GraphicsSettingsManager.EnsureInstance().ApplyGraphicsNow();
            if (Application.isBatchMode && Camera.main != null) Camera.main.aspect = 16f / 9f;
            if (InputSystem.actions != null)
            {
                _interactAction = InputSystem.actions.FindAction("Player/Interact");
                _pauseAction = InputSystem.actions.FindAction("Player/Pause");
            }
            if (boss != null)
                boss.OnPhase2CutsceneTriggered += HandlePhase2CutsceneTriggered;
            if (gladiator != null)
                gladiator.OnStairwayFell += HandleStairwayFell;
        }

        private void OnDestroy()
        {
            if (boss != null)
                boss.OnPhase2CutsceneTriggered -= HandlePhase2CutsceneTriggered;
            if (gladiator != null)
                gladiator.OnStairwayFell -= HandleStairwayFell;
        }

        private void HandleStairwayFell(Vector3 respawnLanding)
        {
            if (_stairwayFallRoutine != null) return;
            _stairwayFallRoutine = StartCoroutine(StairwayFallRespawnRoutine(respawnLanding));
        }

        private IEnumerator StairwayFallRespawnRoutine(Vector3 respawnLanding)
        {
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayKnightHurt();
                AudioDirector.Instance.PlayDeath();
            }
            if (hud != null)
            {
                hud.SetFogGatePromptVisible(false);
                hud.PlayScreenFade(0f, 1f, 0.35f);
                hud.ShowStairwayFellOverlay(true);
            }

            yield return new WaitForSecondsRealtime(1.15f);

            if (gladiator != null)
                gladiator.ResetGladiator(respawnLanding, Quaternion.identity, arenaSealed: false);
            if (cameraRig != null)
                cameraRig.ResetBehindPlayer();

            if (hud != null)
            {
                hud.ShowStairwayFellOverlay(false);
                hud.PlayScreenFade(1f, 0f, 0.35f);
            }
            yield return new WaitForSecondsRealtime(0.25f);
            _stairwayFallRoutine = null;
        }

        private void Start()
        {
            Time.timeScale = 1f;
            SetupPreGateStart();
            if (hud != null)
                hud.PlayScreenFade(fromAlpha: 1f, toAlpha: 0f, duration: 0.45f);
        }

        private void ResetArenaEnvironment()
        {
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.ResetFeelImmediate();
            if (CombatVfxPool.Instance != null)
                CombatVfxPool.Instance.ClearAllActiveVfx();

            if (pillars != null)
            {
                for (int i = 0; i < pillars.Length; i++)
                    if (pillars[i] != null) pillars[i].ResetPillar();
            }
            if (breakableProps != null)
            {
                for (int i = 0; i < breakableProps.Length; i++)
                    if (breakableProps[i] != null) breakableProps[i].ResetProp();
            }
            if (ArenaDecalPool.Instance != null)
                ArenaDecalPool.Instance.ClearAllDecals();
            if (windStormController != null)
                windStormController.ResetImmediate();
            if (boss != null)
                boss.SetArenaBraziersPhase2(false);
            if (_siteOfGrace != null)
                _siteOfGrace.SetGraceActive(false);
            _graceBannerShownThisVictory = false;
            _freeInspectFromGrace = false;
            if (hud != null && hud.GraceMenu != null)
                hud.GraceMenu.CloseMenu();
            SetFogGateBarrierState(visible: true, solidColliderEnabled: false, openProgress: 0f);
            ApplyEldenRingPhaseGrading(isPhase2Bloodflame: false);
        }

        private ArenaSiteOfGrace EnsureSiteOfGrace()
        {
            if (_siteOfGrace == null)
                _siteOfGrace = FindFirstObjectByType<ArenaSiteOfGrace>();
            if (_siteOfGrace == null)
            {
                GameObject go = new GameObject("ArenaSiteOfGrace");
                go.transform.position = new Vector3(0f, 0.02f, 4.5f);
                _siteOfGrace = go.AddComponent<ArenaSiteOfGrace>();
            }
            return _siteOfGrace;
        }

        private void SetFogGateBarrierState(bool visible, bool solidColliderEnabled, float openProgress, float traverseRipple = 0f, Vector2? traverseOriginUv = null)
        {
            if (fogGateBarrierVisual != null)
                fogGateBarrierVisual.SetActive(visible);
            if (fogGateSolidCollider != null)
                fogGateSolidCollider.enabled = solidColliderEnabled;
            if (fogGateSunShaft != null)
                fogGateSunShaft.SetActive(visible);

            if (fogGateParticles != null)
            {
                if (visible && openProgress < 0.05f)
                {
                    if (!fogGateParticles.isPlaying) fogGateParticles.Play(true);
                }
                else if (fogGateParticles.isPlaying)
                {
                    fogGateParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            if (fogGateCurtainRenderer != null)
            {
                if (_fogCurtainMpb == null) _fogCurtainMpb = new MaterialPropertyBlock();
                fogGateCurtainRenderer.GetPropertyBlock(_fogCurtainMpb);
                _fogCurtainMpb.SetFloat(OpenProgressId, Mathf.Clamp01(openProgress));
                _fogCurtainMpb.SetFloat(TraverseRippleId, Mathf.Clamp01(traverseRipple));
                if (traverseOriginUv.HasValue)
                    _fogCurtainMpb.SetVector(TraverseOriginId, new Vector4(traverseOriginUv.Value.x, traverseOriginUv.Value.y, 0f, 0f));
                fogGateCurtainRenderer.SetPropertyBlock(_fogCurtainMpb);
            }
        }

        // Dynamic Two-Phase Enir-Ilim Palette (Phase 1 Bright Limestone Gold -> Phase 2 Windblown Deeper Amber, NO Red Scene Grading)
        public void ApplyEldenRingPhaseGrading(bool isPhase2Bloodflame)
        {
            if (arenaPostProcessVolume == null || arenaPostProcessVolume.profile == null) return;
            VolumeProfile prof = arenaPostProcessVolume.profile;

            if (prof.TryGet(out SplitToning st))
            {
                st.shadows.overrideState = true;
                st.highlights.overrideState = true;
                st.balance.overrideState = true;
                st.shadows.value = isPhase2Bloodflame ? new Color(0.14f, 0.30f, 0.28f) : new Color(0.18f, 0.36f, 0.34f);
                st.highlights.value = isPhase2Bloodflame ? new Color(1.00f, 0.80f, 0.38f) : new Color(1.00f, 0.86f, 0.52f);
                st.balance.value = isPhase2Bloodflame ? 4f : -4f;
            }

            if (prof.TryGet(out ColorAdjustments ca))
            {
                ca.postExposure.overrideState = true;
                ca.contrast.overrideState = true;
                ca.saturation.overrideState = true;
                ca.colorFilter.overrideState = true;
                ca.postExposure.value = isPhase2Bloodflame ? 0.04f : 0.06f;
                ca.contrast.value = isPhase2Bloodflame ? 16f : 13f;
                ca.saturation.value = isPhase2Bloodflame ? 2f : 0f;
                ca.colorFilter.value = isPhase2Bloodflame ? new Color(0.98f, 0.96f, 0.88f) : new Color(0.98f, 1.00f, 0.97f);
            }

            if (prof.TryGet(out ChromaticAberration chr))
            {
                chr.intensity.overrideState = true;
                chr.intensity.value = isPhase2Bloodflame ? 0.020f : 0.015f;
            }

            if (prof.TryGet(out Vignette vig))
            {
                vig.intensity.overrideState = true;
                vig.intensity.value = isPhase2Bloodflame ? 0.24f : 0.18f;
            }
        }

        private void SetupPreGateStart()
        {
            _state = ArenaMatchState.PreGate;
            _duelElapsedSeconds = 0f;
            _endStateDelayTimer = 0f;

            Vector3 spawnPos = corridorSpawnPoint != null ? corridorSpawnPoint.position : new Vector3(0f, 0f, -36.5f);
            Quaternion spawnRot = corridorSpawnPoint != null ? corridorSpawnPoint.rotation : Quaternion.identity;

            ResetArenaEnvironment();
            if (gladiator != null)
                gladiator.ResetGladiator(spawnPos, spawnRot, arenaSealed: false);
            if (boss != null)
                boss.ResetBoss(dormant: true);

            if (fogGateBarrierVisual != null)
                fogGateBarrierVisual.SetActive(true);
            if (cameraRig != null)
            {
                cameraRig.SetLockOnAllowed(false);
                cameraRig.ResetBehindPlayer();
            }

            SetCursorForGameplay(true);
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.StopVoiceLine();
                AudioDirector.Instance.SetPausedDuck(false);
                AudioDirector.Instance.PlayMenuAmbience();
            }
            if (hud != null)
            {
                hud.SetCinemaLetterbox(false);
                hud.SetBossBarVisible(false);
                hud.HideAllOverlays();
            }
        }

        private void Update()
        {
            bool graceBackPressed = _state == ArenaMatchState.GraceMenu
                                    && ((_pauseAction != null && _pauseAction.WasPressedThisFrame())
                                        || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                                        || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame));
            if (graceBackPressed)
            {
                if (hud != null && hud.GraceMenu != null)
                    hud.GraceMenu.OnLeaveClicked();
                else
                    CloseGraceMenuToRoam();
            }
            else if (_pauseAction != null && _pauseAction.WasPressedThisFrame())
            {
                if (_freeInspectFromGrace && freeInspectCam != null && freeInspectCam.IsInspecting)
                {
                    ExitFreeInspectToRoam();
                }
                else if (_state == ArenaMatchState.Paused)
                {
                    if (freeInspectCam != null && freeInspectCam.IsInspecting)
                        ExitFreeInspectToPause();
                    else
                        ResumeFromPause();
                }
                else if (_state == ArenaMatchState.PreGate || _state == ArenaMatchState.Fighting || _state == ArenaMatchState.PostVictoryRoam)
                {
                    OpenPause();
                }
            }

            switch (_state)
            {
                case ArenaMatchState.PreGate:
                    TickPreGate();
                    break;
                case ArenaMatchState.Fighting:
                    TickFighting();
                    break;
                case ArenaMatchState.PostVictoryRoam:
                    TickPostVictoryRoam();
                    break;
            }
        }

        private void TickPostVictoryRoam()
        {
            if (_graceInteractCooldown > 0f)
                _graceInteractCooldown = Mathf.Max(0f, _graceInteractCooldown - Time.deltaTime);

            if (gladiator == null)
            {
                if (hud != null) hud.SetGracePromptVisible(false);
                return;
            }

            bool graceReady = _siteOfGrace != null && _siteOfGrace.IsGraceActive;
            bool nearGrace = false;
            if (graceReady)
            {
                Vector3 delta = gladiator.transform.position - _siteOfGrace.transform.position;
                delta.y = 0f;
                nearGrace = delta.magnitude <= 3.35f;
            }

            bool nearPlantedAxe = false;
            if (!nearGrace && boss != null && boss.IsGreataxePlanted)
            {
                Vector3 axeDelta = gladiator.transform.position - boss.PlantedAxeGroundPoint;
                axeDelta.y = 0f;
                nearPlantedAxe = axeDelta.magnitude <= 3.15f;
            }

            bool anyInteract = nearGrace || nearPlantedAxe;
            gladiator.SetSuppressJumpForInteract(anyInteract);
            if (hud != null)
            {
                if (nearGrace && _graceInteractCooldown <= 0.01f)
                    hud.SetCustomInteractPromptVisible(true, "[ E ]   REST AT SITE OF GRACE");
                else if (nearPlantedAxe && _graceInteractCooldown <= 0.01f)
                    hud.SetCustomInteractPromptVisible(true, "[ E ]   EXAMINE ASTERION'S GREATAXE");
                else
                    hud.SetCustomInteractPromptVisible(false, null);
            }

            bool pressedInteract = (_interactAction != null && _interactAction.WasPressedThisFrame())
                                   || (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame);
            if (_graceInteractCooldown <= 0.01f && pressedInteract)
            {
                if (nearGrace)
                {
                    _graceInteractCooldown = 0.45f;
                    if (hud != null && hud.GraceMenu != null)
                        OpenGraceMenu();
                    else
                        PerformGraceRestAction();
                }
                else if (nearPlantedAxe)
                {
                    _graceInteractCooldown = 0.85f;
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
                    if (hud != null)
                    {
                        hud.ShowLoreWhisper(
                            "REMEMBRANCE OF ASTERION",
                            "\"Executioner's Greataxe of the Colosseum Lord. Its cursed Bloodflame slumbers now, cooled by the fall of its master.\"",
                            5.6f);
                    }
                }
            }
        }

        private void OpenGraceMenu()
        {
            _state = ArenaMatchState.GraceMenu;
            if (gladiator != null)
            {
                gladiator.SetSuppressJumpForInteract(false);
                gladiator.SetInputLocked(true);
            }
            if (hud != null)
            {
                hud.SetGracePromptVisible(false);
                hud.GraceMenu.OpenMenu(this);
            }
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            SetCursorForGameplay(false);
        }

        public void PerformGraceRestAction()
        {
            if (gladiator != null) gladiator.RestAtSiteOfGrace();
            if (_siteOfGrace != null) _siteOfGrace.TriggerRestPulse();
            if (AudioDirector.Instance != null)
                AudioDirector.Instance.PlayGraceRestChime();
            if (hud != null)
                hud.TriggerOverlayFlashPublic(new Color(1.0f, 0.86f, 0.42f, 0.30f), 0.55f);
            if (CombatFeelDirector.Instance != null && _siteOfGrace != null)
                CombatFeelDirector.Instance.SpawnWorldPopup(
                    _siteOfGrace.transform.position + Vector3.up * 1.85f,
                    "GRACE RESTORED",
                    new Color(1.0f, 0.90f, 0.48f),
                    1.32f);
        }

        public void CloseGraceMenuToRoam()
        {
            _state = ArenaMatchState.PostVictoryRoam;
            _graceInteractCooldown = 0.45f;
            if (gladiator != null)
                gladiator.SetInputLocked(false);
            SetCursorForGameplay(true);
        }

        public void RechallengeFromGrace()
        {
            _freeInspectFromGrace = false;
            InstantRetry();
        }

        public void EnterFreeInspectFromGrace()
        {
            if (freeInspectCam == null)
            {
                CloseGraceMenuToRoam();
                return;
            }
            _state = ArenaMatchState.PostVictoryRoam;
            _freeInspectFromGrace = true;
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            if (hud != null) hud.SetInspectHiddenMode(true);
            if (gladiator != null) gladiator.SetInputLocked(true);
            freeInspectCam.EnterInspectMode();
        }

        private void ExitFreeInspectToRoam()
        {
            _freeInspectFromGrace = false;
            if (freeInspectCam != null && freeInspectCam.IsInspecting)
                freeInspectCam.ExitInspectMode();
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            if (hud != null) hud.SetInspectHiddenMode(false);
            if (gladiator != null) gladiator.SetInputLocked(false);
            SetCursorForGameplay(true);
        }

        private void TickPreGate()
        {
            if (gladiator == null) return;
            bool nearGate = gladiator.transform.position.z >= (fogGateTriggerZ - 3.8f)
                            && gladiator.transform.position.y >= -1.2f
                            && Mathf.Abs(gladiator.transform.position.x) <= 6.2f;

            gladiator.SetSuppressJumpForInteract(nearGate);
            if (hud != null)
                hud.SetFogGatePromptVisible(nearGate);

            if (nearGate && _interactAction != null && _interactAction.WasPressedThisFrame())
                TraverseFogGate();
        }

        private static bool CheckSkipPressedThisFrame()
        {
            return (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                   || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
        }

        // Seamless physical fog-gate walk-through and intro cutscene (zero teleport)
        public void TraverseFogGate()
        {
            if (_state != ArenaMatchState.PreGate) return;
            if (gladiator != null) gladiator.SetSuppressJumpForInteract(false);
            if (hud != null) hud.SetFogGatePromptVisible(false);

            if (_activeCutsceneRoutine != null) StopCoroutine(_activeCutsceneRoutine);
            _activeCutsceneRoutine = StartCoroutine(RunFogGateAndBossIntroCutscene(fullBossMonologue: !_hasSeenIntroOnce));
            _hasSeenIntroOnce = true;
        }

        private IEnumerator RunFogGateAndBossIntroCutscene(bool fullBossMonologue)
        {
            _state = ArenaMatchState.BossIntro;
            Vector3 walkInsideGoal = postGateArenaSpawnPoint != null ? postGateArenaSpawnPoint.position : new Vector3(0f, 0f, -23.0f);

            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayFogGateTraverse();
                AudioDirector.Instance.PlayBossPhase1();
            }

            // 1. BEAT 1 (0.0s -> 3.0s): Knight physically walks step-by-step from his exact spot right THROUGH the Golden Mist!
            if (gladiator != null)
                gladiator.BeginScriptedWalkTo(walkInsideGoal, speed: 2.85f);

            if (hud != null)
                hud.SetCinemaLetterbox(true, fullBossMonologue ? "[ SPACE ]  SKIP CUTSCENE" : "");
            if (cameraRig != null)
                cameraRig.EnterCutsceneCameraMode();

            bool mistPartedBehind = false;
            bool playedCrossFlash = false;
            float rippleElapsed = -1f;
            const float rippleDuration = 1.65f;
            Vector2 rippleOriginUv = new Vector2(0.5f, 0.11f);
            float tWalk = 0f;
            const float walkDur = 3.05f;
            Vector3 startCam = Camera.main != null ? Camera.main.transform.position : (gladiator.transform.position + new Vector3(0.8f, 1.6f, -3.4f));

            while (tWalk < walkDur)
            {
                tWalk += Time.deltaTime;
                float u = Mathf.Clamp01(tWalk / walkDur);
                float smoothU = u * u * (3f - 2f * u);

                Vector3 kPos = gladiator != null ? gladiator.transform.position : walkInsideGoal;
                // Low cinematic over-the-shoulder tracking dolly moving WITH the Knight right through the Golden Veil!
                Vector3 desiredCam = Vector3.Lerp(
                    startCam,
                    kPos + new Vector3(1.15f, 1.42f, -3.15f),
                    smoothU);
                Vector3 lookTarget = Vector3.Lerp(
                    kPos + new Vector3(0f, 1.55f, 3.5f),
                    new Vector3(0f, 3.2f, 12.0f),
                    smoothU * 0.65f);

                if (cameraRig != null)
                    cameraRig.SetCutsceneShot(desiredCam, Quaternion.LookRotation((lookTarget - desiredCam).normalized, Vector3.up), Mathf.Lerp(58f, 52f, smoothU));

                // Elden Ring Golden Fog Veil Wave Feedback: concentric shader ripples + 3D golden shockwave + ember mist burst right as Knight steps through!
                if (!playedCrossFlash && kPos.z >= fogGateTriggerZ - 0.85f)
                {
                    playedCrossFlash = true;
                    rippleElapsed = 0f;
                    rippleOriginUv = new Vector2(Mathf.Clamp(0.5f + kPos.x / 15.6f, 0.25f, 0.75f), 0.11f);
                    Vector3 gateCrossPt = new Vector3(kPos.x, Mathf.Max(0.05f, kPos.y), fogGateTriggerZ);

                    if (hud != null)
                        hud.TriggerOverlayFlashPublic(new Color(1.0f, 0.86f, 0.44f, 0.44f), 0.55f);
                    if (AudioDirector.Instance != null)
                        AudioDirector.Instance.PlayFogGateCrossRumble();
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.ShakeCamera(0.28f);
                        CombatFeelDirector.Instance.TriggerRumble(0.42f, 0.28f, 0.35f);
                        CombatFeelDirector.Instance.SpawnEmberBurst(gateCrossPt + Vector3.up * 1.35f, 36);
                        CombatFeelDirector.Instance.SpawnGroundDust(gateCrossPt, 18);
                    }
                    if (CombatVfxPool.Instance != null)
                    {
                        CombatVfxPool.Instance.SpawnShockwaveRing(gateCrossPt + Vector3.up * 0.35f, endRadius: 8.6f, duration: 0.68f, fieryInferno: false, heightScale: 1.55f);
                        CombatVfxPool.Instance.SpawnClashLight(gateCrossPt + Vector3.up * 1.45f, new Color(1.0f, 0.86f, 0.44f), 9.5f, 7.5f, 0.32f);
                    }
                }

                if (rippleElapsed >= 0f)
                {
                    rippleElapsed += Time.deltaTime;
                    float ripU = Mathf.Clamp01(rippleElapsed / rippleDuration);
                    SetFogGateBarrierState(visible: true, solidColliderEnabled: mistPartedBehind, openProgress: 0f, traverseRipple: ripU, traverseOriginUv: rippleOriginUv);
                }

                // Seal the Golden Fog Gate solidly AFTER the Knight steps inside the arena (stays closed until boss dies!)
                if (!mistPartedBehind && kPos.z > fogGateTriggerZ + 1.8f)
                {
                    mistPartedBehind = true;
                    float curRip = rippleElapsed >= 0f ? Mathf.Clamp01(rippleElapsed / rippleDuration) : 0f;
                    SetFogGateBarrierState(visible: true, solidColliderEnabled: true, openProgress: 0f, traverseRipple: curRip, traverseOriginUv: rippleOriginUv);
                    if (gladiator != null) gladiator.SetArenaSealed(true);
                }

                if (tWalk > 0.6f && CheckSkipPressedThisFrame())
                    break;

                yield return null;
            }

            SetFogGateBarrierState(visible: true, solidColliderEnabled: true, openProgress: 0f);
            if (gladiator != null)
            {
                gladiator.SetArenaSealed(true);
                if (gladiator.transform.position.z < fogGateTriggerZ + 2.2f)
                {
                    // Only if player manually pressed Skip mid-doorway, place smoothly past threshold
                    gladiator.ResetGladiator(walkInsideGoal, Quaternion.identity, arenaSealed: true);
                    gladiator.SetInputLocked(true);
                }
                else
                {
                    gladiator.StopScriptedWalkImmediate();
                }
            }

            if (fullBossMonologue && !CheckSkipPressedThisFrame())
            {
                Vector3 bPos = boss != null ? boss.transform.position : new Vector3(0f, 0f, 13.5f);

                // 2. BEAT 2 (2.85s): Continuous Flowing Crane Sweep from Knight's shoulder up toward Shattered Throne & Towering Erdtree!
                if (boss != null) boss.SetCutsceneScriptedPose("BossIdle", 0.2f, 0.85f);
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayVoiceBossIntro();

                Vector3 vistaStartCam = Camera.main != null ? Camera.main.transform.position : new Vector3(1.1f, 1.45f, -25.5f);
                float tVista = 0f;
                const float vistaDur = 2.85f;
                bool skipped = false;
                while (tVista < vistaDur)
                {
                    tVista += Time.deltaTime;
                    float u = Mathf.Clamp01(tVista / vistaDur);
                    float e = u * u * (3f - 2f * u);

                    Vector3 cPos = Vector3.Lerp(vistaStartCam, new Vector3(-2.4f, 1.85f, -4.5f), e);
                    Vector3 lPos = Vector3.Lerp(bPos + Vector3.up * 2.2f, bPos + Vector3.up * 4.2f, e);
                    if (cameraRig != null)
                        cameraRig.SetCutsceneShot(cPos, Quaternion.LookRotation((lPos - cPos).normalized, Vector3.up), Mathf.Lerp(53f, 47f, e));

                    if (CheckSkipPressedThisFrame()) { skipped = true; break; }
                    yield return null;
                }

                // 3. BEAT 3 (4.8s): Terrifying Hero Low-Angle Close-Up on Colossal 5.1m Asterion Roaring!
                if (!skipped)
                {
                    float tHero = 0f;
                    const float heroDur = 4.65f;
                    bool roared = false;
                    while (tHero < heroDur)
                    {
                        tHero += Time.deltaTime;
                        float u = Mathf.Clamp01(tHero / heroDur);
                        float e = u * u * (3f - 2f * u);

                        if (!roared && tHero >= 2.35f)
                        {
                            roared = true;
                            if (boss != null) boss.TriggerIntroRoar();
                        }

                        Vector3 cPos = Vector3.Lerp(bPos + new Vector3(2.9f, 1.55f, -8.8f), bPos + new Vector3(-2.1f, 1.95f, -10.2f), e);
                        Vector3 lPos = bPos + new Vector3(0f, Mathf.Lerp(2.85f, 3.35f, e), 0f);
                        if (cameraRig != null)
                            cameraRig.SetCutsceneShot(cPos, Quaternion.LookRotation((lPos - cPos).normalized, Vector3.up), Mathf.Lerp(47f, 52f, e));

                        if (CheckSkipPressedThisFrame()) break;
                        yield return null;
                    }
                }
            }

            // 4. Smooth 1.05s Cubic Camera Handoff right onto the Knight's Shoulder Lock-On View (ZERO snap!)
            if (hud != null)
            {
                hud.SetCinemaLetterbox(false);
                hud.SetBossBarVisible(true);
            }
            if (cameraRig != null)
            {
                cameraRig.SetLockOnAllowed(true, autoEngage: true);
                yield return cameraRig.BlendBackToGameplayCamera(0.95f);
            }

            if (boss != null && boss.State != MinotaurState.Chase)
                boss.BeginFightingImmediate();
            EnterActiveFighting();
            _activeCutsceneRoutine = null;
        }

        // Mid-fight 50% hp phase 2 cutscene: lord of bloodflame awakening
        private void HandlePhase2CutsceneTriggered()
        {
            if (_state != ArenaMatchState.Fighting) return;
            if (_activeCutsceneRoutine != null) StopCoroutine(_activeCutsceneRoutine);
            _activeCutsceneRoutine = StartCoroutine(RunPhase2AwakeningCutscene());
        }

        private IEnumerator RunPhase2AwakeningCutscene()
        {
            _state = ArenaMatchState.Phase2Cutscene;
            if (gladiator != null) gladiator.SetInputLocked(true);
            if (hud != null)
            {
                hud.SetBossBarVisible(false);
                hud.SetCinemaLetterbox(true, "[ SPACE ]  SKIP CUTSCENE");
            }
            if (cameraRig != null) cameraRig.EnterCutsceneCameraMode();

            Vector3 bPos = boss != null ? boss.transform.position : Vector3.zero;
            Vector3 bFwd = boss != null ? boss.transform.forward : Vector3.back;

            // Keep Knight at safe dramatic viewing distance (9.5m in front of Asterion) so eruption doesn't clip camera
            if (gladiator != null)
            {
                Vector3 toK = gladiator.transform.position - bPos;
                toK.y = 0f;
                if (toK.magnitude < 8.0f)
                {
                    Vector3 pushDir = toK.sqrMagnitude > 0.05f ? toK.normalized : bFwd;
                    Vector3 safePos = bPos + pushDir * 9.2f;
                    Vector2 cl = new Vector2(safePos.x, safePos.z);
                    if (cl.magnitude > 27.5f) cl = cl.normalized * 27.5f;
                    gladiator.RepositionForCutsceneWithoutReset(new Vector3(cl.x, 0f, cl.y), Quaternion.LookRotation((bPos - new Vector3(cl.x, 0f, cl.y)).normalized, Vector3.up));
                    gladiator.SetInputLocked(true);
                }
            }

            // Shot 1 (0.0s -> 3.8s): Close-up on kneeling wounded Demigod swearing the Bloodflame Oath!
            if (boss != null) boss.SetCutsceneScriptedPose("PoiseKneel", 0.22f, 0.9f);
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayVoiceBossPhase2();

            float t1 = 0f;
            bool skipped = false;
            while (t1 < 3.85f)
            {
                t1 += Time.deltaTime;
                float u = Mathf.Clamp01(t1 / 3.85f);
                Vector3 camPos = bPos + bFwd * Mathf.Lerp(5.4f, 4.4f, u) + Vector3.Cross(Vector3.up, bFwd) * Mathf.Lerp(-1.8f, 1.4f, u) + Vector3.up * 1.65f;
                Vector3 lookAt = bPos + Vector3.up * 2.55f;
                if (cameraRig != null)
                    cameraRig.SetCutsceneShot(camPos, Quaternion.LookRotation((lookAt - camPos).normalized, Vector3.up), Mathf.Lerp(46f, 42f, u));

                if (t1 > 0.45f && CheckSkipPressedThisFrame()) { skipped = true; break; }
                yield return null;
            }

            // Shot 2 (3.8s -> 7.6s): Golden Windstorm Gust, Amber Shift & Boss Bloodflame Awakening!
            ApplyEldenRingPhaseGrading(isPhase2Bloodflame: true);
            if (windStormController != null)
                windStormController.SetPhase2Windstorm(true);
            if (boss != null)
            {
                boss.ActivatePhase2VisualsFromCutscene();
                boss.SetCutsceneScriptedPose("Phase2Roar", 0.16f, 0.95f);
            }
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayBossPhase2();
                AudioDirector.Instance.PlayRoar();
                AudioDirector.Instance.PlayHeavySlamAt(bPos);
                AudioDirector.Instance.PlayWindGust();
            }
            if (hud != null)
                hud.TriggerOverlayFlashPublic(new Color(0.95f, 0.78f, 0.36f, 0.22f), 0.32f);
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.ShakeCamera(1.05f);
                CombatFeelDirector.Instance.SpawnEmberBurst(bPos + Vector3.up * 1.2f, 65);
                CombatFeelDirector.Instance.SpawnGroundDust(bPos, 42, leaveCrater: true, craterSize: 6.8f, fieryMagma: true);
            }
            if (CombatVfxPool.Instance != null)
            {
                CombatVfxPool.Instance.SpawnShockwaveRing(bPos, endRadius: 15.0f, duration: 0.56f, fieryInferno: true, heightScale: 2.3f);
                CombatVfxPool.Instance.SpawnRedLightningBurst(bPos, boltCount: 8, spreadRadius: 5.5f, heightScale: 1.5f);
                CombatVfxPool.Instance.SpawnTectonicSpikeRing(bPos, radius: 6.2f, count: 10, delay: 0.05f, scaleBase: 1.28f, fiery: true);
            }

            if (!skipped)
            {
                float t2 = 0f;
                while (t2 < 3.65f)
                {
                    t2 += Time.deltaTime;
                    float u = Mathf.Clamp01(t2 / 3.65f);
                    float e = u * u * (3f - 2f * u);
                    Vector3 camPos = bPos + bFwd * Mathf.Lerp(6.8f, 9.4f, e) + Vector3.up * Mathf.Lerp(1.35f, 2.25f, e);
                    Vector3 lookAt = bPos + Vector3.up * Mathf.Lerp(3.2f, 3.9f, e);
                    if (cameraRig != null)
                        cameraRig.SetCutsceneShot(camPos, Quaternion.LookRotation((lookAt - camPos).normalized, Vector3.up), Mathf.Lerp(50f, 58f, e));

                    if (CheckSkipPressedThisFrame()) break;
                    yield return null;
                }
            }

            if (hud != null)
            {
                hud.SetCinemaLetterbox(false);
                hud.SetBossBarVisible(true);
            }
            if (cameraRig != null)
            {
                cameraRig.SetLockOnAllowed(true, autoEngage: true);
                yield return cameraRig.BlendBackToGameplayCamera(0.90f);
            }

            if (boss != null) boss.BeginFightingImmediate();
            EnterActiveFighting();
            _activeCutsceneRoutine = null;
        }

        private void EnterActiveFighting()
        {
            _state = ArenaMatchState.Fighting;
            if (gladiator != null) gladiator.SetInputLocked(false);
            if (cameraRig != null) cameraRig.SetLockOnAllowed(true, autoEngage: true);
            if (hud != null) hud.SetBossBarVisible(true);
        }

        private void TickFighting()
        {
            _duelElapsedSeconds += Time.unscaledDeltaTime * Mathf.Clamp01(Time.timeScale > 0.01f ? 1f : 0f);

            if (boss != null && boss.IsDead)
            {
                if (_activeCutsceneRoutine != null) StopCoroutine(_activeCutsceneRoutine);
                _activeCutsceneRoutine = StartCoroutine(RunBossDeathCutscene());
                return;
            }

            if (gladiator != null && gladiator.IsDead)
            {
                if (_endStateDelayTimer <= 0.001f && AudioDirector.Instance != null)
                    AudioDirector.Instance.PlayVoiceBossKillTaunt();

                _endStateDelayTimer += Time.unscaledDeltaTime;
                if (_endStateDelayTimer >= 2.25f)
                    TriggerDefeat();
            }
        }

        // Boss death cutscene & farewell monologue -> demigod felled
        private IEnumerator RunBossDeathCutscene()
        {
            _state = ArenaMatchState.BossDeathCutscene;
            if (gladiator != null) gladiator.SetInputLocked(true);
            if (hud != null)
            {
                hud.SetBossBarVisible(false);
                hud.SetCinemaLetterbox(true, "");
            }
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.StopMusic();
                AudioDirector.Instance.PlayVoiceBossDeath();
            }

            yield return new WaitForSecondsRealtime(0.55f);
            if (cameraRig != null) cameraRig.EnterCutsceneCameraMode();

            Vector3 bPos = boss != null ? boss.transform.position : Vector3.zero;
            Vector3 bFwd = boss != null ? boss.transform.forward : Vector3.back;

            if (windStormController != null)
                windStormController.SetPhase2Windstorm(false);
            ApplyEldenRingPhaseGrading(isPhase2Bloodflame: false);
            if (boss != null)
                boss.SetArenaBraziersPhase2(false);

            float t = 0f;
            const float dur = 3.85f;
            bool playedGateOpen = false;
            bool summonedGrace = false;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / dur);

                if (t >= 1.5f)
                {
                    if (!playedGateOpen)
                    {
                        playedGateOpen = true;
                        if (AudioDirector.Instance != null)
                            AudioDirector.Instance.PlayFogGateDissipate();
                    }
                    if (!summonedGrace)
                    {
                        summonedGrace = true;
                        EnsureSiteOfGrace().SetGraceActive(true, summonBurst: true);
                    }
                    float gatePartU = Mathf.Clamp01((t - 1.5f) / (dur - 1.5f));
                    SetFogGateBarrierState(visible: gatePartU < 0.99f, solidColliderEnabled: false, openProgress: gatePartU);
                }

                // Smooth Elden Ring death tableau: first frame Asterion's dissolving body & axe plunge,
                // then pan heroically across BOTH his newly planted colossal battleaxe and the glowing golden Site of Grace!
                Vector3 graceSpot = _siteOfGrace != null ? _siteOfGrace.transform.position : new Vector3(0f, 0.02f, 4.5f);
                Vector3 axeSpot = (boss != null && boss.IsGreataxePlanted) ? boss.PlantedAxeGroundPoint : bPos;
                float monumentBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.36f) / 0.56f));
                Vector3 tableauCenter = Vector3.Lerp(axeSpot, (axeSpot + graceSpot) * 0.5f, 0.55f);

                Vector3 earlyLook = bPos + Vector3.up * Mathf.Lerp(2.15f, 1.35f, u);
                Vector3 lateLook = tableauCenter + Vector3.up * 1.15f;
                Vector3 lookAt = Vector3.Lerp(earlyLook, lateLook, monumentBlend);

                Vector3 earlyCam = bPos + bFwd * Mathf.Lerp(5.8f, 6.8f, u) + Vector3.Cross(Vector3.up, bFwd) * 2.2f + Vector3.up * Mathf.Lerp(1.55f, 2.20f, u);
                Vector3 toTableau = (tableauCenter - graceSpot);
                toTableau.y = 0f;
                Vector3 perp = toTableau.sqrMagnitude > 0.05f ? Vector3.Cross(Vector3.up, toTableau.normalized) : Vector3.back;
                if (Vector3.Dot(perp, Vector3.back) < 0f) perp = -perp;
                Vector3 lateCam = tableauCenter + perp * 6.4f + Vector3.up * 2.35f;
                Vector3 camPos = Vector3.Lerp(earlyCam, lateCam, monumentBlend);

                if (cameraRig != null)
                    cameraRig.SetCutsceneShot(camPos, Quaternion.LookRotation((lookAt - camPos).normalized, Vector3.up), Mathf.Lerp(48f, 44f, monumentBlend));
                yield return null;
            }

            SetFogGateBarrierState(visible: false, solidColliderEnabled: false, openProgress: 1f);
            if (gladiator != null)
                gladiator.SetPostVictoryOpen(true);

            _activeCutsceneRoutine = null;
            TriggerVictory();
        }

        public void ContinueAfterVictory()
        {
            if (_state != ArenaMatchState.Victory) return;
            _state = ArenaMatchState.PostVictoryRoam;
            if (hud != null)
            {
                hud.HideAllOverlays();
                hud.SetBossBarVisible(false);
                hud.SetCinemaLetterbox(false);
            }
            SetFogGateBarrierState(visible: false, solidColliderEnabled: false, openProgress: 1f);
            ApplyEldenRingPhaseGrading(isPhase2Bloodflame: false);
            if (boss != null)
                boss.SetArenaBraziersPhase2(false);
            EnsureSiteOfGrace().SetGraceActive(true, summonBurst: false);
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayMenuAmbience();
                if (!_graceBannerShownThisVictory)
                    AudioDirector.Instance.PlayGraceRestChime();
            }
            if (!_graceBannerShownThisVictory && hud != null)
            {
                _graceBannerShownThisVictory = true;
                hud.ShowLostGraceDiscoveredBanner();
            }
            if (gladiator != null)
            {
                gladiator.SetPostVictoryOpen(true);
                gladiator.SetInputLocked(false);
            }
            if (cameraRig != null)
            {
                cameraRig.SetLockOnAllowed(false);
                cameraRig.BlendBackToGameplayCamera(0.55f);
            }
            SetCursorForGameplay(true);
        }

        private void TriggerVictory()
        {
            _state = ArenaMatchState.Victory;
            SetCursorForGameplay(false);
            if (cameraRig != null) cameraRig.SetLockOnAllowed(false);
            if (AudioDirector.Instance != null)
                AudioDirector.Instance.PlayVictory();
            if (hud != null)
            {
                hud.ShowVictoryBanner(
                    _duelElapsedSeconds,
                    gladiator != null ? gladiator.VialsRemaining : 0,
                    gladiator != null ? gladiator.DeflectsLanded : 0);
            }
        }

        private void TriggerDefeat()
        {
            _state = ArenaMatchState.Defeat;
            s_sessionDeaths++;
            SetCursorForGameplay(false);
            if (cameraRig != null) cameraRig.SetLockOnAllowed(false);
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.StopMusic();
                AudioDirector.Instance.PlayDeath();
            }
            if (hud != null)
                hud.ShowDefeatBanner(s_sessionDeaths, s_sessionAttempts);
        }

        public void OpenPause()
        {
            if (_state == ArenaMatchState.Paused) return;
            _stateBeforePause = _state;
            _state = ArenaMatchState.Paused;
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SetGamePaused(true);
            else
                Time.timeScale = 0f;

            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.SetPausedDuck(true);
                AudioDirector.Instance.PlayUiClick();
            }
            SetCursorForGameplay(false);
            if (hud != null) hud.SetPauseVisible(true);
        }

        public void EnterFreeInspectFromPause()
        {
            if (_state != ArenaMatchState.Paused || freeInspectCam == null) return;
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            if (hud != null) hud.SetInspectHiddenMode(true);
            freeInspectCam.EnterInspectMode();
        }

        public void ExitFreeInspectToPause()
        {
            if (freeInspectCam == null || !freeInspectCam.IsInspecting) return;
            freeInspectCam.ExitInspectMode();
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            if (hud != null)
            {
                hud.SetInspectHiddenMode(false);
                hud.SetPauseVisible(true);
            }
        }

        public void ResumeFromPause()
        {
            if (_state != ArenaMatchState.Paused) return;
            if (freeInspectCam != null && freeInspectCam.IsInspecting)
                freeInspectCam.ExitInspectMode();
            if (hud != null) hud.SetInspectHiddenMode(false);

            _state = _stateBeforePause;
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.ResetFeelImmediate();
            else
                Time.timeScale = 1f;

            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.SetPausedDuck(false);
                AudioDirector.Instance.PlayUiClick();
            }
            SetCursorForGameplay(true);
            if (hud != null) hud.SetPauseVisible(false);
        }

        public void InstantRetry()
        {
            if (_isRetrying) return;
            _isRetrying = true;
            if (_activeCutsceneRoutine != null)
            {
                StopCoroutine(_activeCutsceneRoutine);
                _activeCutsceneRoutine = null;
            }
            if (freeInspectCam != null && freeInspectCam.IsInspecting)
                freeInspectCam.ExitInspectMode();
            if (hud != null)
            {
                hud.SetInspectHiddenMode(false);
                hud.SetCinemaLetterbox(false);
            }

            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.ResetFeelImmediate();
            else
                Time.timeScale = 1f;

            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.StopVoiceLine();
                AudioDirector.Instance.SetPausedDuck(false);
                AudioDirector.Instance.PlayUiClick();
            }
            StartCoroutine(InstantRetryRoutine());
        }

        private IEnumerator InstantRetryRoutine()
        {
            if (hud != null)
                hud.PlayScreenFade(0f, 1f, 0.16f);
            yield return new WaitForSecondsRealtime(0.16f);

            _duelElapsedSeconds = 0f;
            _endStateDelayTimer = 0f;
            _hasSeenIntroOnce = true;
            s_sessionAttempts++;

            ResetArenaEnvironment();
            Vector3 insidePos = postGateArenaSpawnPoint != null ? postGateArenaSpawnPoint.position : new Vector3(0f, 0f, -23.0f);
            if (gladiator != null)
                gladiator.ResetGladiator(insidePos, Quaternion.identity, arenaSealed: true);
            if (boss != null)
            {
                boss.ResetBoss(dormant: false);
                boss.BeginFightingImmediate();
            }
            SetFogGateBarrierState(visible: true, solidColliderEnabled: true, openProgress: 0f);
            if (cameraRig != null)
            {
                cameraRig.ResetBehindPlayer();
                cameraRig.SetLockOnAllowed(true, autoEngage: true);
            }
            if (hud != null)
            {
                hud.HideAllOverlays();
                hud.SetBossBarVisible(true);
                hud.PlayScreenFade(1f, 0f, 0.22f);
            }
            if (AudioDirector.Instance != null)
                AudioDirector.Instance.PlayBossPhase1();

            _state = ArenaMatchState.Fighting;
            _isRetrying = false;
            SetCursorForGameplay(true);
        }

        public void ReturnToMainMenu()
        {
            _isRetrying = false;
            s_sessionDeaths = 0;
            s_sessionAttempts = 1;
            if (_activeCutsceneRoutine != null)
            {
                StopCoroutine(_activeCutsceneRoutine);
                _activeCutsceneRoutine = null;
            }
            if (freeInspectCam != null && freeInspectCam.IsInspecting)
                freeInspectCam.ExitInspectMode();
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SetGamePaused(false);
            Time.timeScale = 1f;
            SetCursorForGameplay(false);
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.StopVoiceLine();
                AudioDirector.Instance.SetPausedDuck(false);
                AudioDirector.Instance.PlayUiClick();
            }
            SceneManager.LoadScene("MainMenuScene");
        }

        private static void SetCursorForGameplay(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
