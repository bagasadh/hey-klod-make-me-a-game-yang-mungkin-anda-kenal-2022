using Colosseum.Core;
using UnityEngine;

namespace Colosseum.Environment
{
    public class DestructiblePillar : MonoBehaviour
    {
        public static event System.Action<Vector3, Vector3> OnAnyPillarCollapsed;

        private static readonly int ObstructionFadeProp = Shader.PropertyToID("_ObstructionFade");
        private static readonly int HitFlashProp = Shader.PropertyToID("_HitFlash");

        [SerializeField] private GameObject intactVisual;
        [SerializeField] private Collider intactCollider;
        [SerializeField] private Transform[] rubbleChunks;

        private Renderer[] _intactRenderers;
        private MaterialPropertyBlock _mpb;
        private float _currentObstructionFade;
        private float _targetObstructionFade;
        private float _crackFlash;
        private int _integrityHits = 2;

        private Vector3[] _chunkInitialLocalPos;
        private Quaternion[] _chunkInitialLocalRot;
        private Vector3[] _chunkInitialScale;
        private Rigidbody[] _chunkRigidbodies;
        private bool[] _chunkDustSpawned;
        private bool _isBroken;
        private float _settleTimer;
        private float _collapseImpactDelay;
        private Vector3 _collapseFallDir;
        private bool _collapseImpactDone;

        public bool IsBroken => _isBroken;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (intactVisual != null)
                _intactRenderers = intactVisual.GetComponentsInChildren<Renderer>(true);

            if (rubbleChunks != null)
            {
                int n = rubbleChunks.Length;
                _chunkInitialLocalPos = new Vector3[n];
                _chunkInitialLocalRot = new Quaternion[n];
                _chunkInitialScale = new Vector3[n];
                _chunkRigidbodies = new Rigidbody[n];
                _chunkDustSpawned = new bool[n];
                for (int i = 0; i < n; i++)
                {
                    if (rubbleChunks[i] == null) continue;
                    _chunkInitialLocalPos[i] = rubbleChunks[i].localPosition;
                    _chunkInitialLocalRot[i] = rubbleChunks[i].localRotation;
                    _chunkInitialScale[i] = rubbleChunks[i].localScale;
                    if (rubbleChunks[i].GetComponent<Collider>() == null)
                    {
                        BoxCollider bc = rubbleChunks[i].gameObject.AddComponent<BoxCollider>();
                        bc.size = new Vector3(0.55f, 0.48f, 0.55f);
                    }
                    Rigidbody rb = rubbleChunks[i].GetComponent<Rigidbody>();
                    if (rb == null) rb = rubbleChunks[i].gameObject.AddComponent<Rigidbody>();
                    rb.mass = 35f;
                    rb.drag = 0.28f;
                    rb.angularDrag = 0.45f;
                    rb.useGravity = true;
                    rb.isKinematic = true;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    _chunkRigidbodies[i] = rb;
                    rubbleChunks[i].gameObject.SetActive(false);
                }
            }
        }

        public void MarkCameraObstructedThisFrame()
        {
            _targetObstructionFade = 0.74f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (!_isBroken && _intactRenderers != null)
            {
                float nextFade = Mathf.MoveTowards(_currentObstructionFade, _targetObstructionFade, 4.2f * Time.unscaledDeltaTime);
                float nextFlash = Mathf.MoveTowards(_crackFlash, 0f, 7.5f * Time.unscaledDeltaTime);
                if (Mathf.Abs(nextFade - _currentObstructionFade) > 0.002f || Mathf.Abs(nextFlash - _crackFlash) > 0.002f)
                {
                    _currentObstructionFade = nextFade;
                    _crackFlash = nextFlash;
                    ApplyObstructionDither(_currentObstructionFade);
                }
                _targetObstructionFade = 0f;
            }

            if (!_isBroken) return;

            // Delayed directional falling column impact along fallDir(directional crush & lingering debris trail!)
            if (!_collapseImpactDone)
            {
                _collapseImpactDelay -= dt;
                if (_collapseImpactDelay <= 0f)
                {
                    _collapseImpactDone = true;
                    Vector3 midImpact = transform.position + _collapseFallDir * 3.0f;
                    Vector3 farImpact = transform.position + _collapseFallDir * 5.6f;
                    if (ArenaDecalPool.Instance != null)
                    {
                        ArenaDecalPool.Instance.SpawnCrater(midImpact, diameter: 3.4f, fieryMagma: false);
                        ArenaDecalPool.Instance.SpawnCrater(farImpact, diameter: 2.8f, fieryMagma: false);
                    }
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.ShakeCamera(0.45f);
                        CombatFeelDirector.Instance.SpawnGroundDust(farImpact + Vector3.up * 0.4f, 22, leaveCrater: false);
                    }
                    if (CombatVfxPool.Instance != null)
                        CombatVfxPool.Instance.SpawnStoneShrapnel(midImpact + Vector3.up * 0.8f, 12, 1.0f);
                }
            }

            if (_settleTimer <= 0f || _chunkRigidbodies == null) return;

            _settleTimer -= dt;
            if (_settleTimer <= 0f)
            {
                for (int i = 0; i < _chunkRigidbodies.Length; i++)
                {
                    Rigidbody rb = _chunkRigidbodies[i];
                    if (rb == null || !rb.gameObject.activeSelf) continue;
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true;
                }
            }
        }

        private void FixedUpdate()
        {
            if (!_isBroken || _settleTimer <= 0f || _chunkRigidbodies == null) return;

            for (int i = 0; i < _chunkRigidbodies.Length; i++)
            {
                Rigidbody rb = _chunkRigidbodies[i];
                if (rb == null || rb.isKinematic || !rb.gameObject.activeSelf) continue;

                float restY = 0.24f + (i % 3) * 0.06f;
                Vector3 pos = rb.position;
                if (pos.y < restY)
                {
                    pos.y = restY;
                    rb.position = pos;
                    Vector3 v = rb.velocity;
                    if (v.y < -1.4f)
                    {
                        v.y = -v.y * 0.34f;
                        v.x *= 0.65f;
                        v.z *= 0.65f;
                        rb.velocity = v;
                        if (!_chunkDustSpawned[i] && CombatFeelDirector.Instance != null)
                        {
                            _chunkDustSpawned[i] = true;
                            CombatFeelDirector.Instance.SpawnFootstepDust(pos, 5);
                        }
                    }
                    else if (v.y < 0f)
                    {
                        v.y = 0f;
                        rb.velocity = v;
                    }
                }
            }
        }

        private void ApplyObstructionDither(float fade)
        {
            if (_intactRenderers == null || _mpb == null) return;
            for (int i = 0; i < _intactRenderers.Length; i++)
            {
                Renderer r = _intactRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(ObstructionFadeProp, fade);
                _mpb.SetFloat(HitFlashProp, _crackFlash);
                r.SetPropertyBlock(_mpb);
            }
        }

        public bool TryStrikePillar(Vector3 attackerPos, float reachRadius, Vector3 fallDir, int structuralDamage = 1)
        {
            if (_isBroken) return false;
            Vector3 diff = transform.position - attackerPos;
            diff.y = 0f;
            float maxR = reachRadius + 1.15f;
            if (diff.sqrMagnitude > maxR * maxR) return false;

            _integrityHits -= Mathf.Max(1, structuralDamage);
            if (_integrityHits <= 0)
            {
                Vector3 dir = fallDir.sqrMagnitude > 0.01f ? fallDir : (diff.sqrMagnitude > 0.01f ? diff.normalized : Vector3.forward);
                return Shatter(dir);
            }

            _crackFlash = 0.85f;
            ApplyObstructionDither(_currentObstructionFade);
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayPotBreak();
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.ShakeCamera(0.35f);
                CombatFeelDirector.Instance.SpawnGroundDust(transform.position + Vector3.up * 1.4f, 16);
                CombatFeelDirector.Instance.SpawnWorldPopup(transform.position + Vector3.up * 2.4f, "PILLAR CRACKED!", new Color(1.0f, 0.86f, 0.55f), 0.92f);
            }
            if (CombatVfxPool.Instance != null)
                CombatVfxPool.Instance.SpawnStoneShrapnel(transform.position + Vector3.up * 1.6f, 10, 0.95f);
            return true;
        }

        public bool Shatter(Vector3 impactDir)
        {
            if (_isBroken) return false;
            _isBroken = true;
            _settleTimer = 4.6f;

            if (intactVisual != null) intactVisual.SetActive(false);
            if (intactCollider != null) intactCollider.enabled = false;

            Vector3 flatDir = new Vector3(impactDir.x, 0f, impactDir.z);
            if (flatDir.sqrMagnitude < 0.01f) flatDir = transform.forward;
            flatDir.Normalize();
            _collapseFallDir = flatDir;
            _collapseImpactDelay = 0.22f;
            _collapseImpactDone = false;

            if (rubbleChunks != null)
            {
                for (int i = 0; i < rubbleChunks.Length; i++)
                {
                    Transform c = rubbleChunks[i];
                    if (c == null) continue;
                    c.localPosition = _chunkInitialLocalPos[i] + new Vector3(Random.Range(-0.18f, 0.18f), i * 0.35f, Random.Range(-0.18f, 0.18f));
                    c.localRotation = _chunkInitialLocalRot[i];
                    c.localScale = new Vector3(
                        _chunkInitialScale[i].x * Random.Range(0.78f, 1.28f),
                        _chunkInitialScale[i].y * Random.Range(0.68f, 1.18f),
                        _chunkInitialScale[i].z * Random.Range(0.78f, 1.28f));
                    c.gameObject.SetActive(true);
                    _chunkDustSpawned[i] = false;

                    Vector3 spread = Quaternion.Euler(0f, (i - 2f) * 24f + Random.Range(-8f, 8f), 0f) * flatDir;
                    float heightFactor = 0.85f + i * 0.28f;
                    Vector3 launchVel = spread * (Random.Range(5.4f, 10.2f) * heightFactor) + Vector3.up * Random.Range(2.2f, 5.0f);
                    Rigidbody rb = _chunkRigidbodies != null ? _chunkRigidbodies[i] : null;
                    if (rb != null)
                    {
                        rb.isKinematic = false;
                        rb.velocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.AddForce(launchVel, ForceMode.VelocityChange);
                        rb.AddExplosionForce(420f, transform.position + Vector3.up * 1.1f, 6.5f, 1.2f);
                        rb.AddTorque(new Vector3(Random.Range(-6f, 6f), Random.Range(-5f, 5f), Random.Range(-6f, 6f)), ForceMode.VelocityChange);
                    }
                }
            }

            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayPillarShatter();
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.ShakeCamera(0.88f);
                CombatFeelDirector.Instance.TriggerRumble(0.75f, 0.52f, 0.30f);
                CombatFeelDirector.Instance.SpawnGroundDust(transform.position + Vector3.up * 1.6f, 36, leaveCrater: true, craterSize: 4.6f);
            }
            if (CombatVfxPool.Instance != null)
                CombatVfxPool.Instance.SpawnStoneShrapnel(transform.position + Vector3.up * 2.2f, 18, 1.25f);

            OnAnyPillarCollapsed?.Invoke(transform.position, flatDir);
            return true;
        }

        public void ResetPillar()
        {
            _isBroken = false;
            _integrityHits = 2;
            _crackFlash = 0f;
            _settleTimer = 0f;
            _collapseImpactDelay = 0f;
            _collapseImpactDone = true;
            _currentObstructionFade = 0f;
            _targetObstructionFade = 0f;
            ApplyObstructionDither(0f);

            if (intactVisual != null) intactVisual.SetActive(true);
            if (intactCollider != null) intactCollider.enabled = true;

            if (rubbleChunks != null)
            {
                for (int i = 0; i < rubbleChunks.Length; i++)
                {
                    if (rubbleChunks[i] == null) continue;
                    Rigidbody rb = _chunkRigidbodies != null ? _chunkRigidbodies[i] : null;
                    if (rb != null)
                    {
                        if (!rb.isKinematic)
                        {
                            rb.velocity = Vector3.zero;
                            rb.angularVelocity = Vector3.zero;
                        }
                        rb.isKinematic = true;
                    }
                    rubbleChunks[i].localPosition = _chunkInitialLocalPos[i];
                    rubbleChunks[i].localRotation = _chunkInitialLocalRot[i];
                    rubbleChunks[i].localScale = _chunkInitialScale[i];
                    rubbleChunks[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
