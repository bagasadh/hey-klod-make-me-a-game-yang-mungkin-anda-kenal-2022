using System.Collections;
using Colosseum.Environment;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Colosseum.Core
{
    public class CombatFeelDirector : MonoBehaviour
    {
        public static CombatFeelDirector Instance { get; private set; }

        public event System.Action<Vector3, string, Color, float> OnWorldFeedbackPopup;
        public event System.Action<Vector3, Color, float> OnDirectionalThreatPing;

        [Header("Impulse & Non-Blob Particle Pools")]
        [SerializeField] private CinemachineImpulseSource impulseSource;
        [SerializeField] private ParticleSystem hitSparkPool;
        [SerializeField] private ParticleSystem deflectSparkPool;
        [SerializeField] private ParticleSystem bloodSprayPool;
        [SerializeField] private ParticleSystem dustSlamPool;
        [SerializeField] private ParticleSystem emberBurstPool;
        [SerializeField] private ParticleSystem healGlowPool;
        [SerializeField] private ParticleSystem footstepDustPool;
        [SerializeField] private ParticleSystem bossSteamPool;

        private Coroutine _hitstopRoutine;
        private Coroutine _slowMoRoutine;
        private Coroutine _rumbleRoutine;
        private bool _isGamePaused;

        // Animator-Local Hitstop Multiplier(World, Camera, Cloth, & Sparks keep moving at 60fps!)
        public float HitstopAnimMultiplier { get; private set; } = 1f;
        public bool IsInAnimatorHitstop => HitstopAnimMultiplier < 0.25f;

        private void Awake()
        {
            Instance = this;
            HitstopAnimMultiplier = 1f;
        }

        private void OnDisable()
        {
            StopGamepadRumble();
            HitstopAnimMultiplier = 1f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetGamePaused(bool paused)
        {
            _isGamePaused = paused;
            if (paused)
            {
                if (_hitstopRoutine != null)
                {
                    StopCoroutine(_hitstopRoutine);
                    _hitstopRoutine = null;
                }
                if (_slowMoRoutine != null)
                {
                    StopCoroutine(_slowMoRoutine);
                    _slowMoRoutine = null;
                }
                HitstopAnimMultiplier = 1f;
                StopGamepadRumble();
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = 1f;
            }
        }

        public void TriggerHitstop(float durationSec = 0.068f, float animSlowScale = 0.03f)
        {
            if (_isGamePaused) return;
            if (_hitstopRoutine != null) StopCoroutine(_hitstopRoutine);
            _hitstopRoutine = StartCoroutine(AnimatorLocalHitstopRoutine(durationSec, animSlowScale));
        }

        public void CancelHitstopImmediate()
        {
            if (_hitstopRoutine != null)
            {
                StopCoroutine(_hitstopRoutine);
                _hitstopRoutine = null;
            }
            HitstopAnimMultiplier = 1f;
        }

        public void ResetFeelImmediate()
        {
            _isGamePaused = false;
            CancelHitstopImmediate();
            if (_slowMoRoutine != null)
            {
                StopCoroutine(_slowMoRoutine);
                _slowMoRoutine = null;
            }
            Time.timeScale = 1f;
            StopGamepadRumble();
        }

        public void TriggerKillSlowMo(float durationSec = 0.85f, float slowScale = 0.22f)
        {
            if (_isGamePaused) return;
            if (_slowMoRoutine != null) StopCoroutine(_slowMoRoutine);
            _slowMoRoutine = StartCoroutine(KillSlowMoRoutine(durationSec, slowScale));
        }

        private IEnumerator AnimatorLocalHitstopRoutine(float durationSec, float animSlowScale)
        {
            // Keep Time.timeScale = 1f so stretched sparks, shockwaves, camera, and Verlet cape never freeze!
            HitstopAnimMultiplier = Mathf.Clamp(animSlowScale, 0.01f, 0.2f);
            float elapsed = 0f;
            while (elapsed < durationSec)
            {
                if (_isGamePaused)
                {
                    HitstopAnimMultiplier = 1f;
                    _hitstopRoutine = null;
                    yield break;
                }
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            HitstopAnimMultiplier = 1f;
            _hitstopRoutine = null;
        }

        private IEnumerator KillSlowMoRoutine(float durationSec, float slowScale)
        {
            Time.timeScale = slowScale;
            float elapsed = 0f;
            while (elapsed < durationSec)
            {
                if (_isGamePaused)
                {
                    _slowMoRoutine = null;
                    yield break;
                }
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / durationSec);
                Time.timeScale = Mathf.Lerp(slowScale, 1f, u * u);
                yield return null;
            }
            if (!_isGamePaused) Time.timeScale = 1f;
            _slowMoRoutine = null;
        }

        public void TriggerRumble(float lowFreq, float highFreq, float durationSec = 0.14f)
        {
            if (_isGamePaused || Gamepad.current == null) return;
            if (_rumbleRoutine != null) StopCoroutine(_rumbleRoutine);
            _rumbleRoutine = StartCoroutine(RumbleRoutine(Mathf.Clamp01(lowFreq), Mathf.Clamp01(highFreq), durationSec));
        }

        private IEnumerator RumbleRoutine(float low, float high, float dur)
        {
            if (Gamepad.current != null)
                Gamepad.current.SetMotorSpeeds(low, high);
            float t = 0f;
            while (t < dur)
            {
                if (_isGamePaused) break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            StopGamepadRumble();
            _rumbleRoutine = null;
        }

        public static void StopGamepadRumble()
        {
            if (Gamepad.current != null)
                Gamepad.current.SetMotorSpeeds(0f, 0f);
        }

        public void ShakeCamera(float force = 0.35f)
        {
            if (impulseSource != null)
                impulseSource.GenerateImpulseWithForce(force);
        }

        public void SpawnWorldPopup(Vector3 worldPos, string text, Color color, float scale = 1.0f)
        {
            OnWorldFeedbackPopup?.Invoke(worldPos, text, color, scale);
        }

        public void PingDirectionalThreat(Vector3 sourceWorldPos, Color color, float strength = 1.0f)
        {
            OnDirectionalThreatPing?.Invoke(sourceWorldPos, color, strength);
        }

        public void SpawnHitSparks(Vector3 worldPos, int count = 18, bool spawnBlood = true, Vector3 directionalSpray = default)
        {
            Vector3 dir = directionalSpray.sqrMagnitude > 0.01f ? directionalSpray.normalized : Vector3.up;
            EmitDirectional(hitSparkPool, worldPos, dir, ScaleCountByPreset(count));

            if (CombatVfxPool.Instance != null)
                CombatVfxPool.Instance.SpawnClashLight(worldPos, new Color(1.0f, 0.62f, 0.22f), 5.6f, 4.8f, 0.08f);

            if (spawnBlood)
            {
                if (bloodSprayPool != null)
                    EmitDirectional(bloodSprayPool, worldPos, (dir + Vector3.up * 0.28f).normalized, ScaleCountByPreset(Mathf.Max(8, count / 2)));
                if (ArenaDecalPool.Instance != null)
                    ArenaDecalPool.Instance.SpawnBloodSplat(worldPos, Random.Range(1.5f, 2.5f));
            }
        }

        public void SpawnDeflectSparks(Vector3 worldPos, int count = 32, Vector3 normalDir = default)
        {
            Vector3 dir = normalDir.sqrMagnitude > 0.01f ? normalDir.normalized : Vector3.up;
            EmitDirectional(deflectSparkPool, worldPos, dir, ScaleCountByPreset(count));

            if (CombatVfxPool.Instance != null)
            {
                CombatVfxPool.Instance.SpawnClashLight(worldPos, new Color(1.0f, 0.85f, 0.42f), 11.5f, 7.2f, 0.14f);
                CombatVfxPool.Instance.SpawnShockwaveRing(worldPos, endRadius: 2.6f, duration: 0.22f, fieryInferno: false, heightScale: 0.65f);
            }
        }

        public void SpawnAxeDragSparks(Vector3 groundWorldPos, Vector3 dragTangent, int sparkCount = 6)
        {
            Vector3 sprayDir = (-dragTangent.normalized + Vector3.up * 0.55f).normalized;
            EmitDirectional(hitSparkPool, groundWorldPos + Vector3.up * 0.06f, sprayDir, ScaleCountByPreset(sparkCount));
            SpawnFootstepDust(groundWorldPos + Vector3.up * 0.04f, 3);
            if (CombatVfxPool.Instance != null && Random.value < 0.35f)
                CombatVfxPool.Instance.SpawnClashLight(groundWorldPos + Vector3.up * 0.25f, new Color(1.0f, 0.55f, 0.18f), 4.0f, 3.4f, 0.06f);
        }

        public void SpawnGroundDust(Vector3 worldPos, int count = 26, bool leaveCrater = false, float craterSize = 3.6f, bool fieryMagma = false)
        {
            EmitAt(dustSlamPool, worldPos, ScaleCountByPreset(count));
            if (leaveCrater)
            {
                if (ArenaDecalPool.Instance != null)
                    ArenaDecalPool.Instance.SpawnCrater(worldPos, craterSize, fieryMagma);
                if (CombatVfxPool.Instance != null)
                {
                    CombatVfxPool.Instance.SpawnShockwaveRing(worldPos, endRadius: craterSize * 1.32f, duration: 0.34f, fieryInferno: fieryMagma);
                    CombatVfxPool.Instance.SpawnStoneShrapnel(worldPos, count: fieryMagma ? 16 : 11, speedScale: fieryMagma ? 1.18f : 0.95f);
                    CombatVfxPool.Instance.SpawnClashLight(worldPos + Vector3.up * 0.7f,
                        fieryMagma ? new Color(1.0f, 0.38f, 0.10f) : new Color(1.0f, 0.72f, 0.42f),
                        fieryMagma ? 10.5f : 5.5f, craterSize * 1.9f, 0.16f);
                }
            }
        }

        public void SpawnFootstepDust(Vector3 worldPos, int count = 4)
        {
            EmitAt(footstepDustPool != null ? footstepDustPool : dustSlamPool, worldPos, ScaleCountByPreset(count));
        }

        public void SpawnBossSteam(Vector3 worldPos, int count = 10)
        {
            EmitAt(bossSteamPool != null ? bossSteamPool : dustSlamPool, worldPos, ScaleCountByPreset(count));
        }

        public void SpawnBladeShedSparks(Vector3 bladeWorldPos, Vector3 swingTangentDir, bool bloodflame, float intensity = 1f)
        {
            ParticleSystem ps = bloodflame
                ? (bloodSprayPool != null ? bloodSprayPool : emberBurstPool)
                : (deflectSparkPool != null ? deflectSparkPool : hitSparkPool);
            if (ps == null) return;

            Vector3 tangent = swingTangentDir.sqrMagnitude > 0.001f ? swingTangentDir.normalized : Vector3.forward;
            int count = ScaleCountByPreset(Mathf.Clamp(Mathf.RoundToInt((bloodflame ? 3f : 2f) * intensity), 1, 6));
            var ep = new ParticleSystem.EmitParams
            {
                applyShapeToPosition = false
            };

            for (int i = 0; i < count; i++)
            {
                Vector3 jitter = Random.insideUnitSphere * 0.045f;
                Vector3 vel = tangent * Random.Range(2.4f, 5.2f) * Mathf.Lerp(0.85f, 1.35f, Mathf.Clamp01(intensity - 0.5f))
                            + Random.insideUnitSphere * (bloodflame ? 1.15f : 0.85f)
                            + Vector3.up * Random.Range(0.15f, 0.75f);
                ep.position = bladeWorldPos + jitter;
                ep.velocity = vel;
                ep.startSize = bloodflame ? Random.Range(0.032f, 0.068f) : Random.Range(0.022f, 0.048f);
                ep.startLifetime = bloodflame ? Random.Range(0.18f, 0.34f) : Random.Range(0.12f, 0.24f);
                ep.startColor = bloodflame
                    ? (i == 0 ? new Color(1.0f, 0.16f, 0.10f, 0.96f) : new Color(0.52f, 0.02f, 0.04f, 0.94f))
                    : new Color(0.84f, 0.92f, 1.0f, 0.92f);
                ps.Emit(ep, 1);
            }
        }

        public void SpawnBladeIgnitionSweep(Vector3 bladeBasePos, Vector3 bladeTipPos, bool bloodflame = true)
        {
            ParticleSystem sparkPs = bloodflame
                ? (emberBurstPool != null ? emberBurstPool : hitSparkPool)
                : (deflectSparkPool != null ? deflectSparkPool : hitSparkPool);
            ParticleSystem bloodPs = bloodflame ? bloodSprayPool : null;

            Vector3 axis = bladeTipPos - bladeBasePos;
            Vector3 bladeDir = axis.sqrMagnitude > 0.0001f ? axis.normalized : Vector3.up;
            int steps = ScaleCountByPreset(14);
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };

            for (int i = 0; i < steps; i++)
            {
                float t = Mathf.Lerp(0.08f, 1.0f, i / (float)Mathf.Max(1, steps - 1));
                Vector3 pt = Vector3.Lerp(bladeBasePos, bladeTipPos, t);
                Vector3 vel = bladeDir * Random.Range(1.2f, 3.2f) + Random.insideUnitSphere * 0.45f;

                if (sparkPs != null)
                {
                    ep.position = pt + Random.insideUnitSphere * 0.018f;
                    ep.velocity = vel;
                    ep.startSize = Random.Range(0.026f, 0.056f);
                    ep.startLifetime = Random.Range(0.16f, 0.32f);
                    ep.startColor = bloodflame
                        ? new Color(1.0f, 0.18f, 0.10f, 0.98f)
                        : new Color(0.86f, 0.94f, 1.0f, 0.95f);
                    sparkPs.Emit(ep, 1);
                }

                if (bloodPs != null && (i % 2 == 0))
                {
                    ep.position = pt + Random.insideUnitSphere * 0.022f;
                    ep.velocity = vel * 0.75f + Vector3.up * 0.35f;
                    ep.startSize = Random.Range(0.036f, 0.064f);
                    ep.startLifetime = Random.Range(0.20f, 0.36f);
                    ep.startColor = new Color(0.45f, 0.015f, 0.035f, 0.94f);
                    bloodPs.Emit(ep, 1);
                }
            }

            if (CombatVfxPool.Instance != null)
            {
                Vector3 mid = Vector3.Lerp(bladeBasePos, bladeTipPos, 0.62f);
                CombatVfxPool.Instance.SpawnClashLight(
                    mid,
                    bloodflame ? new Color(1.0f, 0.12f, 0.09f) : new Color(0.82f, 0.90f, 1.0f),
                    7.5f,
                    4.2f,
                    0.16f);
            }
        }

        public void SpawnEmberBurst(Vector3 worldPos, int count = 28)
        {
            EmitDirectional(emberBurstPool, worldPos, Vector3.up, ScaleCountByPreset(count));
        }

        public void SpawnHealGlow(Vector3 worldPos, int count = 16, Transform followTarget = null)
        {
            EmitAt(healGlowPool, worldPos, ScaleCountByPreset(count));
            if (CombatVfxPool.Instance != null && followTarget != null)
                CombatVfxPool.Instance.TriggerHealSpiral(followTarget, 0.95f);
        }

        private static int ScaleCountByPreset(int baseCount)
        {
            int preset = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.PresetIndex : 0;
            if (preset == 0) return Mathf.Max(2, Mathf.RoundToInt(baseCount * 0.65f));
            if (preset == 2) return Mathf.RoundToInt(baseCount * 1.25f);
            return baseCount;
        }

        private static void EmitAt(ParticleSystem ps, Vector3 worldPos, int count)
        {
            if (ps == null || count <= 0) return;
            ps.transform.position = worldPos;
            ps.Emit(count);
        }

        private static void EmitDirectional(ParticleSystem ps, Vector3 worldPos, Vector3 dir, int count)
        {
            if (ps == null || count <= 0) return;
            ps.transform.position = worldPos;
            if (dir.sqrMagnitude > 0.001f)
                ps.transform.rotation = Quaternion.LookRotation(dir.normalized);
            ps.Emit(count);
        }
    }
}
