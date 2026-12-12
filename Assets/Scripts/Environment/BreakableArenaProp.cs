using Colosseum.Core;
using UnityEngine;

namespace Colosseum.Environment
{
    public class BreakableArenaProp : MonoBehaviour
    {
        public static event System.Action<Vector3, float> OnVolatileOilExplosion;

        [SerializeField] private GameObject intactMesh;
        [SerializeField] private Transform[] shardPieces;
        [SerializeField] private float breakRadius = 1.35f;
        [SerializeField] private bool isVolatileOilUrn;
        [SerializeField] private ParticleSystem volatileWispParticles;

        private Vector3[] _initLocalPos;
        private Quaternion[] _initLocalRot;
        private Vector3[] _velocities;
        private Vector3[] _angVelocities;
        private int[] _bounces;
        private bool _broken;
        private float _simTimer;

        public bool IsBroken => _broken;
        public float BreakRadius => breakRadius;

        private void Awake()
        {
            if (shardPieces == null) return;
            int n = shardPieces.Length;
            _initLocalPos = new Vector3[n];
            _initLocalRot = new Quaternion[n];
            _velocities = new Vector3[n];
            _angVelocities = new Vector3[n];
            _bounces = new int[n];

            for (int i = 0; i < n; i++)
            {
                if (shardPieces[i] == null) continue;
                _initLocalPos[i] = shardPieces[i].localPosition;
                _initLocalRot[i] = shardPieces[i].localRotation;
                shardPieces[i].gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (!_broken || _simTimer <= 0f || shardPieces == null) return;
            float dt = Time.deltaTime;
            _simTimer -= dt;

            for (int i = 0; i < shardPieces.Length; i++)
            {
                Transform s = shardPieces[i];
                if (s == null || !s.gameObject.activeSelf) continue;

                _velocities[i].y -= 20f * dt;
                Vector3 p = s.position + _velocities[i] * dt;

                if (p.y <= 0.09f)
                {
                    p.y = 0.09f;
                    if (_bounces[i] < 2 && Mathf.Abs(_velocities[i].y) > 1.0f)
                    {
                        _velocities[i].y = -_velocities[i].y * (_bounces[i] == 0 ? 0.44f : 0.22f);
                        _velocities[i].x *= 0.65f;
                        _velocities[i].z *= 0.65f;
                        _angVelocities[i] *= 0.62f;
                        _bounces[i]++;
                    }
                    else
                    {
                        _velocities[i].y = 0f;
                        _velocities[i] = Vector3.Lerp(_velocities[i], Vector3.zero, 9f * dt);
                        _angVelocities[i] = Vector3.Lerp(_angVelocities[i], Vector3.zero, 11f * dt);
                    }
                }
                s.position = p;
                if (_angVelocities[i].sqrMagnitude > 0.2f)
                    s.Rotate(_angVelocities[i] * dt, Space.World);
            }
        }

        public bool TrySmashNear(Vector3 actorPos, float actorRadius, Vector3 impulseDir)
        {
            if (_broken) return false;
            Vector3 diff = transform.position - actorPos;
            diff.y = 0f;
            float combined = breakRadius + actorRadius;
            if (diff.sqrMagnitude > combined * combined) return false;

            _broken = true;
            _simTimer = 2.8f;
            if (intactMesh != null) intactMesh.SetActive(false);

            Vector3 dir = impulseDir.sqrMagnitude > 0.01f ? impulseDir.normalized : (diff.sqrMagnitude > 0.01f ? diff.normalized : Vector3.forward);
            dir.y = 0f;

            if (shardPieces != null)
            {
                for (int i = 0; i < shardPieces.Length; i++)
                {
                    Transform s = shardPieces[i];
                    if (s == null) continue;
                    s.localPosition = _initLocalPos[i];
                    s.localRotation = _initLocalRot[i];
                    s.gameObject.SetActive(true);
                    _bounces[i] = 0;
                    Vector3 spread = Quaternion.Euler(0f, (i - 1.5f) * 48f + Random.Range(-12f, 12f), 0f) * dir;
                    _velocities[i] = spread * Random.Range(3.6f, 7.6f) + Vector3.up * Random.Range(2.2f, 5.0f);
                    _angVelocities[i] = new Vector3(Random.Range(-320f, 320f), Random.Range(-260f, 260f), Random.Range(-320f, 320f));
                }
            }

            if (isVolatileOilUrn)
            {
                if (volatileWispParticles != null)
                    volatileWispParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (AudioDirector.Instance != null)
                {
                    AudioDirector.Instance.PlayPotBreak();
                    AudioDirector.Instance.PlayHeavySlamAt(transform.position);
                }
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.72f);
                    CombatFeelDirector.Instance.TriggerRumble(0.68f, 0.52f, 0.24f);
                    CombatFeelDirector.Instance.SpawnEmberBurst(transform.position + Vector3.up * 0.65f, 38);
                    CombatFeelDirector.Instance.SpawnGroundDust(transform.position, 26, leaveCrater: true, craterSize: 4.2f, fieryMagma: true);
                }
                if (CombatVfxPool.Instance != null)
                {
                    CombatVfxPool.Instance.SpawnShockwaveRing(transform.position, endRadius: 5.4f, duration: 0.36f, fieryInferno: true, heightScale: 1.45f);
                    CombatVfxPool.Instance.SpawnStoneShrapnel(transform.position + Vector3.up * 0.55f, 12, 1.15f);
                }
                OnVolatileOilExplosion?.Invoke(transform.position, 5.4f);
            }
            else
            {
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayPotBreak();
                if (CombatFeelDirector.Instance != null)
                    CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.45f, 10);
                if (CombatVfxPool.Instance != null)
                    CombatVfxPool.Instance.SpawnStoneShrapnel(transform.position + Vector3.up * 0.5f, 8, 0.85f);
            }
            return true;
        }

        public void ResetProp()
        {
            _broken = false;
            _simTimer = 0f;
            if (intactMesh != null) intactMesh.SetActive(true);
            if (isVolatileOilUrn && volatileWispParticles != null && !volatileWispParticles.isPlaying)
                volatileWispParticles.Play();
            if (shardPieces != null)
            {
                for (int i = 0; i < shardPieces.Length; i++)
                {
                    if (shardPieces[i] == null) continue;
                    shardPieces[i].localPosition = _initLocalPos[i];
                    shardPieces[i].localRotation = _initLocalRot[i];
                    shardPieces[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
