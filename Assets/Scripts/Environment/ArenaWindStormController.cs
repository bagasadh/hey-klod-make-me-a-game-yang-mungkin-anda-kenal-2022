using Colosseum.Combat;
using Colosseum.Core;
using UnityEngine;

namespace Colosseum.Environment
{
    /// <summary>
    /// Cosmetic Phase 2 Enir-Ilim golden windstorm controller (no gameplay pushback).
    /// Drives global wind shader strength, particle gusts, god-ray sway, cape flutter,
    /// directional sun tilt, skybox warmth, downwind sand-drift fade, and wind audio.
    /// </summary>
    public class ArenaWindStormController : MonoBehaviour
    {
        private static readonly int WindStrengthId = Shader.PropertyToID("_ColosseumWindStrength");
        private static readonly int WindDirId = Shader.PropertyToID("_ColosseumWindDir");
        private static readonly int ErdtreeGlowPulseId = Shader.PropertyToID("_ErdtreeGlowPulse");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int ErdtreeDirId = Shader.PropertyToID("_ErdtreeDir");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Scene Lighting & Skybox")]
        [SerializeField] private Light directionalSun;
        [SerializeField] private Material skyboxMaterial;

        [Header("Wind-Reactive Systems")]
        [SerializeField] private SpringCapeController playerCape;
        [SerializeField] private ColosseumCameraController cameraController;
        [SerializeField] private ParticleSystem dustStreaksPs;
        [SerializeField] private ParticleSystem leavesClothPs;
        [SerializeField] private ParticleSystem groundDebrisPs;
        [SerializeField] private ParticleSystem stairwayMistPs;
        [SerializeField] private ParticleSystem erdtreePollenPs;
        [SerializeField] private ParticleSystem fallingLeavesPs;
        [SerializeField] private ParticleSystem groundMistPs;
        [SerializeField] private MeshRenderer sandDriftFloorRenderer;
        [SerializeField] private MeshRenderer[] carvedRuneRenderers;
        [SerializeField] private Transform[] godRayShafts;

        private float _stormTarget;
        private float _stormBlend;
        private float _gustTimer = 6.5f;
        private float _gustProgress = -1f;
        private Quaternion[] _godRayBaseRotations;
        private float[] _godRayBaseScalesX;
        private Material _runtimeSkybox;
        private MaterialPropertyBlock _sandDriftMpb;
        private bool _subscribedGfx;
        private Quaternion _erdtreeSunRot;
        private Vector3 _erdtreeSkyDir = new Vector3(0.24f, 0.38f, 0.89f).normalized;

        // Directional light dynamically locked directly FROM the 3D Erdtree canopy toward the arena center
        private static readonly Color Phase1SunColor = new Color(1.00f, 0.92f, 0.72f);
        private static readonly Color Phase2SunColor = new Color(1.00f, 0.84f, 0.50f);

        private static readonly Color Phase1SkyTint = new Color(0.50f, 0.52f, 0.50f, 1f);
        private static readonly Color Phase2SkyTint = new Color(0.36f, 0.44f, 0.40f, 1f);

        public static Vector3 FindErdtreeCanopyCenter()
        {
            GameObject erdtree = GameObject.Find("ErdtreeLandmark");
            if (erdtree != null)
            {
                MeshRenderer[] mrs = erdtree.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i] != null && mrs[i].gameObject.name.IndexOf("Canopy", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return mrs[i].bounds.center;
                }
                return erdtree.transform.position + new Vector3(0f, 195f, 0f);
            }
            return new Vector3(112f, 185f, 405f);
        }

        public static Quaternion ComputeErdtreeSunRotation(out Vector3 dirToErdtree)
        {
            Vector3 canopyCenter = FindErdtreeCanopyCenter();
            Vector3 arenaCenter = new Vector3(0f, 4f, 0f);
            Vector3 fromErdtree = (arenaCenter - canopyCenter).normalized;
            dirToErdtree = -fromErdtree;
            return Quaternion.LookRotation(fromErdtree, Vector3.up);
        }

        private void Awake()
        {
            _sandDriftMpb = new MaterialPropertyBlock();
            _erdtreeSunRot = ComputeErdtreeSunRotation(out _erdtreeSkyDir);

            if (skyboxMaterial != null)
            {
                _runtimeSkybox = new Material(skyboxMaterial);
                if (_runtimeSkybox.HasProperty(ErdtreeDirId))
                    _runtimeSkybox.SetVector(ErdtreeDirId, new Vector4(_erdtreeSkyDir.x, _erdtreeSkyDir.y, _erdtreeSkyDir.z, 0f));
                RenderSettings.skybox = _runtimeSkybox;
            }

            if (godRayShafts != null && godRayShafts.Length > 0)
            {
                _godRayBaseRotations = new Quaternion[godRayShafts.Length];
                _godRayBaseScalesX = new float[godRayShafts.Length];
                for (int i = 0; i < godRayShafts.Length; i++)
                {
                    if (godRayShafts[i] != null)
                    {
                        _godRayBaseRotations[i] = godRayShafts[i].localRotation;
                        _godRayBaseScalesX[i] = godRayShafts[i].localScale.x;
                    }
                }
            }

            Shader.SetGlobalVector(WindDirId, new Vector4(0.86f, 0f, -0.51f, 0f));
            ResetImmediate();
        }

        private void OnEnable()
        {
            TrySubscribeGfx();
            ApplyParticleBudget();
        }

        private void OnDestroy()
        {
            if (_subscribedGfx && GraphicsSettingsManager.Instance != null)
                GraphicsSettingsManager.Instance.OnSettingsChanged -= ApplyParticleBudget;
            Shader.SetGlobalFloat(WindStrengthId, 0f);
            Shader.SetGlobalFloat(ErdtreeGlowPulseId, 1.0f);
            if (_runtimeSkybox != null)
                Destroy(_runtimeSkybox);
        }

        private void TrySubscribeGfx()
        {
            if (!_subscribedGfx && GraphicsSettingsManager.Instance != null)
            {
                GraphicsSettingsManager.Instance.OnSettingsChanged += ApplyParticleBudget;
                _subscribedGfx = true;
            }
        }

        public void SetPhase2Windstorm(bool active)
        {
            _stormTarget = active ? 1f : 0f;
            if (active)
                _gustTimer = 2.0f;
            else
                _gustProgress = -1f;
        }

        public void ResetImmediate()
        {
            _stormTarget = 0f;
            _stormBlend = 0f;
            _gustProgress = -1f;
            _gustTimer = 7.5f;
            ApplyAtmosphereState(0f, 0f);
            ApplyParticleBudget();
        }

        /// <summary>
        /// Forces Phase 2 windstorm visuals immediately (used by headless verification captures to validate Phase 2 rendering).
        /// </summary>
        public void ApplyEditorPhase2Preview(bool active)
        {
            if (_sandDriftMpb == null) _sandDriftMpb = new MaterialPropertyBlock();
            _erdtreeSunRot = ComputeErdtreeSunRotation(out _erdtreeSkyDir);
            float storm = active ? 1f : 0f;
            float gust = active ? 0.5f : 0f;
            Shader.SetGlobalVector(WindDirId, new Vector4(0.86f, 0f, -0.51f, 0f));
            Shader.SetGlobalFloat(WindStrengthId, active ? 0.76f : 0.24f);
            Shader.SetGlobalFloat(ErdtreeGlowPulseId, active ? 1.82f : 1.0f);

            if (skyboxMaterial != null)
            {
                skyboxMaterial.SetColor(TintId, active ? Phase2SkyTint : Phase1SkyTint);
                skyboxMaterial.SetFloat(ExposureId, active ? 0.80f : 0.94f);
                if (skyboxMaterial.HasProperty(ErdtreeDirId))
                    skyboxMaterial.SetVector(ErdtreeDirId, new Vector4(_erdtreeSkyDir.x, _erdtreeSkyDir.y, _erdtreeSkyDir.z, 0f));
            }

            if (directionalSun != null)
            {
                directionalSun.transform.rotation = _erdtreeSunRot;
                directionalSun.color = active ? Phase2SunColor : Phase1SunColor;
                directionalSun.intensity = active ? 2.95f : 2.85f;
            }

            UpdateCarvedRunesGlow(active ? 1f : 0f, active ? 0.5f : 0f);

            if (sandDriftFloorRenderer != null)
            {
                sandDriftFloorRenderer.enabled = active;
                sandDriftFloorRenderer.GetPropertyBlock(_sandDriftMpb);
                _sandDriftMpb.SetColor(BaseColorId, new Color(0.82f, 0.74f, 0.56f, storm * 0.42f));
                _sandDriftMpb.SetVector(BaseMapStId, new Vector4(3.2f, 3.2f, active ? 0.35f : 0f, active ? -0.18f : 0f));
                sandDriftFloorRenderer.SetPropertyBlock(_sandDriftMpb);
            }

            if (active)
            {
                SimulatePreviewParticles(dustStreaksPs, 24f, 1.4f);
                SimulatePreviewParticles(leavesClothPs, 12f, 1.2f);
                SimulatePreviewParticles(groundDebrisPs, 14f, 1.0f);
                SimulatePreviewParticles(erdtreePollenPs, 28f, 1.8f);
            }
            else
            {
                ClearPreviewParticles(dustStreaksPs);
                ClearPreviewParticles(leavesClothPs);
                ClearPreviewParticles(groundDebrisPs);
                ClearPreviewParticles(erdtreePollenPs);
            }
        }

        private static void SimulatePreviewParticles(ParticleSystem ps, float rate, float simTime)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
            ps.Simulate(simTime, true, true);
        }

        private static void ClearPreviewParticles(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void ApplyParticleBudget()
        {
            bool high = GraphicsSettingsManager.Instance == null || GraphicsSettingsManager.Instance.WindFogDetailHigh;
            bool isPerf = GraphicsSettingsManager.Instance != null && GraphicsSettingsManager.Instance.IsPerformanceTier;
            UpdatePsEmission(dustStreaksPs, Mathf.Lerp(isPerf ? 1.5f : 3f, high ? 24f : 6f, _stormBlend), active: true);
            UpdatePsEmission(leavesClothPs, high ? Mathf.Lerp(0f, 11f, _stormBlend) : 0f, active: high && _stormBlend > 0.05f);
            UpdatePsEmission(groundDebrisPs, high ? Mathf.Lerp(0f, 14f, _stormBlend) : 0f, active: high && _stormBlend > 0.05f);
            UpdatePsEmission(stairwayMistPs, high ? 4.5f : 0f, active: high);
            UpdatePsEmission(erdtreePollenPs, Mathf.Lerp(isPerf ? 4f : 8f, high ? 24f : 11f, _stormBlend), active: true);
            UpdatePsEmission(fallingLeavesPs, Mathf.Lerp(isPerf ? 4.5f : 9f, high ? 18f : 8f, _stormBlend), active: true);
            UpdatePsEmission(groundMistPs, high ? Mathf.Lerp(5.5f, 8.5f, _stormBlend) : 0f, active: high);

            if (sandDriftFloorRenderer != null)
                sandDriftFloorRenderer.enabled = high || _stormBlend > 0.05f && !isPerf;

            if (godRayShafts != null)
            {
                int maxRays = isPerf ? 3 : godRayShafts.Length;
                for (int i = 0; i < godRayShafts.Length; i++)
                {
                    if (godRayShafts[i] != null)
                        godRayShafts[i].gameObject.SetActive(i < maxRays);
                }
            }
        }

        private static void UpdatePsEmission(ParticleSystem ps, float rate, bool active)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
            if (!active || rate <= 0.01f)
            {
                if (ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            else if (!ps.isPlaying)
            {
                ps.Play(true);
            }
        }

        private void Update()
        {
            TrySubscribeGfx();
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            _stormBlend = Mathf.MoveTowards(_stormBlend, _stormTarget, dt * 0.36f);

            float gustEnvelope = 0f;
            if (_stormBlend > 0.25f)
            {
                if (_gustProgress >= 0f)
                {
                    _gustProgress += dt / 2.6f;
                    if (_gustProgress >= 1f)
                    {
                        _gustProgress = -1f;
                        _gustTimer = Random.Range(6.5f, 9.5f);
                    }
                    else
                    {
                        gustEnvelope = Mathf.Sin(_gustProgress * Mathf.PI);
                    }
                }
                else
                {
                    _gustTimer -= dt;
                    if (_gustTimer <= 0f)
                    {
                        _gustProgress = 0f;
                        if (AudioDirector.Instance != null)
                            AudioDirector.Instance.PlayWindGust();
                    }
                }
            }

            ApplyAtmosphereState(_stormBlend, gustEnvelope);
        }

        private void ApplyAtmosphereState(float storm, float gust)
        {
            // Subtle high-altitude ambient breeze in Phase 1 (~0.18..0.30) ramping smoothly to a controlled Phase 2 storm
            float t = Time.time;
            float baseBreeze = 0.24f + Mathf.Sin(t * 0.55f) * 0.055f + Mathf.Sin(t * 1.37f) * 0.025f;
            float effectiveWind = Mathf.Clamp(Mathf.Lerp(baseBreeze, 0.72f, storm) + gust * 0.16f, 0f, 0.90f);
            Shader.SetGlobalFloat(WindStrengthId, effectiveWind);

            float erdtreePulse = 1.0f + storm * 0.58f + gust * 0.24f + Mathf.Sin(t * 2.1f) * (0.04f + storm * 0.07f);
            Shader.SetGlobalFloat(ErdtreeGlowPulseId, erdtreePulse);

            if (playerCape != null)
                playerCape.SetWindStrengthMultiplier(1.0f + effectiveWind * 1.65f);

            // Zero camera sway during Phase 1 exploration/combat; restrained sway only in Phase 2 storm
            bool balancedOrUltra = GraphicsSettingsManager.Instance == null || GraphicsSettingsManager.Instance.IsBalancedOrUltra;
            float camWindSway = (balancedOrUltra && storm > 0.02f) ? Mathf.Clamp(storm * 0.26f + gust * 0.09f, 0f, 0.35f) : 0f;
            if (cameraController != null)
                cameraController.SetWindCameraSway(camWindSway);

            if (directionalSun != null)
            {
                directionalSun.transform.rotation = _erdtreeSunRot;
                directionalSun.color = Color.Lerp(Phase1SunColor, Phase2SunColor, storm);
                directionalSun.intensity = Mathf.Lerp(2.85f, 3.00f, storm);
            }

            if (_runtimeSkybox != null)
            {
                _runtimeSkybox.SetColor(TintId, Color.Lerp(Phase1SkyTint, Phase2SkyTint, storm));
                _runtimeSkybox.SetFloat(ExposureId, Mathf.Lerp(0.94f, 0.80f, storm));
            }

            UpdateCarvedRunesGlow(storm, gust);

            bool high = GraphicsSettingsManager.Instance == null || GraphicsSettingsManager.Instance.WindFogDetailHigh;
            bool isPerf = GraphicsSettingsManager.Instance != null && GraphicsSettingsManager.Instance.IsPerformanceTier;
            UpdatePsEmission(dustStreaksPs, Mathf.Lerp(isPerf ? 1.5f : 3.2f, (high ? 20f : 6f) + gust * (high ? 10f : 3f), storm), active: true);
            UpdatePsEmission(leavesClothPs, high ? Mathf.Lerp(1.8f, 10f + gust * 6f, storm) : 0f, active: high);
            UpdatePsEmission(groundDebrisPs, high ? Mathf.Lerp(0f, 11f + gust * 10f, storm) : 0f, active: high && storm > 0.05f);
            UpdatePsEmission(stairwayMistPs, high ? 4.5f : 0f, active: high);
            UpdatePsEmission(erdtreePollenPs, Mathf.Lerp(isPerf ? 4f : 8f, (high ? 24f : 11f) + gust * (high ? 10f : 4f), storm), active: true);
            UpdatePsEmission(fallingLeavesPs, Mathf.Lerp(isPerf ? 4.5f : 9f, (high ? 18f : 8f) + gust * 6f, storm), active: true);
            UpdatePsEmission(groundMistPs, high ? Mathf.Lerp(5.5f, 8.5f, storm) : 0f, active: high);

            if (sandDriftFloorRenderer != null && _sandDriftMpb != null)
            {
                bool showSandQuad = high && storm > 0.01f;
                if (sandDriftFloorRenderer.enabled != showSandQuad)
                    sandDriftFloorRenderer.enabled = showSandQuad;
                if (showSandQuad)
                {
                    float driftT = t * (0.28f + effectiveWind * 0.48f);
                    sandDriftFloorRenderer.GetPropertyBlock(_sandDriftMpb);
                    _sandDriftMpb.SetColor(BaseColorId, new Color(0.82f, 0.74f, 0.56f, storm * 0.40f));
                    _sandDriftMpb.SetVector(BaseMapStId, new Vector4(3.2f, 3.2f, -driftT * 0.86f, driftT * 0.51f));
                    sandDriftFloorRenderer.SetPropertyBlock(_sandDriftMpb);
                }
            }

            if (godRayShafts != null && _godRayBaseRotations != null)
            {
                for (int i = 0; i < godRayShafts.Length; i++)
                {
                    Transform shaft = godRayShafts[i];
                    if (shaft == null) continue;
                    // Subtle atmospheric shimmer only so shafts stay visually anchored inside the Erdtree canopy
                    float swayDeg = Mathf.Sin(t * (0.65f + storm * 0.9f) + i * 1.1f) * (0.35f + effectiveWind * 0.75f);
                    shaft.localRotation = _godRayBaseRotations[i] * Quaternion.Euler(0f, 0f, swayDeg);
                    Vector3 sc = shaft.localScale;
                    sc.x = _godRayBaseScalesX[i] * (1.0f + effectiveWind * 0.08f);
                    shaft.localScale = sc;
                }
            }

            if (AudioDirector.Instance != null)
                AudioDirector.Instance.SetWindAmbienceLevel(Mathf.Clamp01(0.22f + storm * 0.36f + gust * 0.14f));
        }

        private void UpdateCarvedRunesGlow(float storm, float gust)
        {
            if (carvedRuneRenderers == null || carvedRuneRenderers.Length == 0 || _sandDriftMpb == null) return;
            float glow = Mathf.Lerp(0.32f, 2.85f, storm) + gust * 0.85f;
            Color col = new Color(1.0f * glow, 0.72f * glow, 0.22f * glow, Mathf.Lerp(0.38f, 0.96f, storm));
            for (int i = 0; i < carvedRuneRenderers.Length; i++)
            {
                MeshRenderer mr = carvedRuneRenderers[i];
                if (mr == null) continue;
                mr.GetPropertyBlock(_sandDriftMpb);
                _sandDriftMpb.SetColor(BaseColorId, col);
                _sandDriftMpb.SetColor(EmissionColorId, col);
                mr.SetPropertyBlock(_sandDriftMpb);
            }
        }
    }
}

