using Colosseum.Core;
using UnityEngine;

namespace Colosseum.Combat
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WeaponSlashTrail : MonoBehaviour
    {
        [SerializeField] private Transform bladeBase;
        [SerializeField] private Transform bladeTip;
        [SerializeField] private float trailLifetime = 0.23f;
        [SerializeField] private int maxSamples = 52;
        [SerializeField] private bool isBloodflameStyle = true;
        [SerializeField] private Color normalHdrTint = new Color(2.45f, 0.11f, 0.09f, 0.96f);
        [SerializeField] private Color fieryHdrTint = new Color(3.95f, 0.15f, 0.10f, 1.00f);
        [SerializeField] private Color coreDarkColor = new Color(0.045f, 0.004f, 0.008f, 1.0f);
        [SerializeField] private Color edgeHdrColor = new Color(5.10f, 0.24f, 0.13f, 1.0f);
        [SerializeField] private Color boostedEdgeHdrColor = new Color(7.20f, 0.30f, 0.14f, 1.0f);
        [SerializeField] private float maxDynamicTipExtension = 0.24f;

        private static readonly int TintColorProp = Shader.PropertyToID("_TintColor");
        private static readonly int EdgeGlowColorProp = Shader.PropertyToID("_EdgeGlowColor");
        private static readonly int CoreDarkColorProp = Shader.PropertyToID("_CoreDarkColor");
        private static readonly int SlashStyleProp = Shader.PropertyToID("_SlashStyle");
        private static readonly int BoostIntensityProp = Shader.PropertyToID("_BoostIntensity");

        private struct Sample
        {
            public Vector3 basePos;
            public Vector3 tipPos;
            public float time;
        }

        private Sample[] _samples;
        private int _count;
        private bool _emitting;
        private float _boostLevel;

        // Rolling pose history for Catmull-Rom spline subdivision and live blade kinematics
        private int _rawCount;
        private Vector3 _rBase0, _rBase1, _rBase2;
        private Vector3 _rTip0, _rTip1, _rTip2;
        private float _rTime2;
        private float _sparkDistAccum;

        public Vector3 LatestTipVelocity { get; private set; }
        public Vector3 LatestTipPosition => bladeTip != null ? bladeTip.position : transform.position;
        public Vector3 LatestBasePosition => bladeBase != null ? bladeBase.position : transform.position;
        public Vector3 LatestMidPosition => (LatestBasePosition + LatestTipPosition) * 0.5f;
        public bool HasValidSwingKinematics => _rawCount >= 2 && LatestTipVelocity.sqrMagnitude > 4.0f;
        public Transform BladeBase => bladeBase;
        public Transform BladeTip => bladeTip;

        private Mesh _mesh;
        private MeshRenderer _mr;
        private MaterialPropertyBlock _mpb;
        private Vector3[] _verts;
        private Vector2[] _uvs;
        private Color[] _colors;
        private int[] _tris;

        public void ConfigureAnchors(Transform baseAnchor, Transform tipAnchor, Color normalTint, Color fieryTint)
        {
            bladeBase = baseAnchor;
            bladeTip = tipAnchor;
            normalHdrTint = normalTint;
            fieryHdrTint = fieryTint;
        }

        public void ConfigureStyle(
            bool bloodflameStyle,
            Color darkCore,
            Color edgeNormal,
            Color edgeBoosted,
            float dynamicTipExt = 0.24f)
        {
            isBloodflameStyle = bloodflameStyle;
            coreDarkColor = darkCore;
            edgeHdrColor = edgeNormal;
            boostedEdgeHdrColor = edgeBoosted;
            maxDynamicTipExtension = Mathf.Max(0f, dynamicTipExt);
            ApplyShaderProperties(_boostLevel > 0.35f, _boostLevel);
        }

        private void Awake()
        {
            _samples = new Sample[Mathf.Max(16, maxSamples)];
            _verts = new Vector3[_samples.Length * 2];
            _uvs = new Vector2[_samples.Length * 2];
            _colors = new Color[_samples.Length * 2];
            _tris = new int[(_samples.Length - 1) * 6];

            _mesh = new Mesh { name = "WeaponSlashRibbonMesh" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            _mr = GetComponent<MeshRenderer>();
            _mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mr.receiveShadows = false;
            _mpb = new MaterialPropertyBlock();
            ApplyShaderProperties(false, 0f);
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
                _mesh = null;
            }
        }

        public void SetEmitting(bool active, bool fieryEmber = false, float boostLevel = -1f)
        {
            if (_emitting != active)
            {
                _emitting = active;
                if (active)
                {
                    _rawCount = 0;
                    _sparkDistAccum = 0f;
                    LatestTipVelocity = Vector3.zero;
                }
            }

            float targetBoost = boostLevel >= 0f ? Mathf.Clamp(boostLevel, 0f, 1.5f) : (fieryEmber ? 1.0f : 0.0f);
            _boostLevel = targetBoost;
            ApplyShaderProperties(fieryEmber || targetBoost > 0.35f, targetBoost);
        }

        private void ApplyShaderProperties(bool boosted, float boost)
        {
            if (_mr == null || _mpb == null) return;
            _mr.GetPropertyBlock(_mpb);
            float tBoost = Mathf.Clamp01(boost);
            Color midCol = Color.Lerp(normalHdrTint, fieryHdrTint, boosted ? Mathf.Max(0.75f, tBoost) : tBoost);
            Color edgeCol = Color.Lerp(edgeHdrColor, boostedEdgeHdrColor, boosted ? Mathf.Max(0.65f, tBoost) : tBoost);
            _mpb.SetColor(TintColorProp, midCol);
            _mpb.SetColor(EdgeGlowColorProp, edgeCol);
            _mpb.SetColor(CoreDarkColorProp, coreDarkColor);
            _mpb.SetFloat(SlashStyleProp, isBloodflameStyle ? 1f : 0f);
            _mpb.SetFloat(BoostIntensityProp, boost);
            _mr.SetPropertyBlock(_mpb);
        }

        public void ClearImmediate()
        {
            _emitting = false;
            _count = 0;
            _rawCount = 0;
            _sparkDistAccum = 0f;
            LatestTipVelocity = Vector3.zero;
            if (_mesh != null) _mesh.Clear();
        }

        private void LateUpdate()
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;

            float now = Time.time;

            if (_emitting && bladeBase != null && bladeTip != null)
            {
                Vector3 rawB = bladeBase.position;
                Vector3 rawT = bladeTip.position;
                // Anchor inner ribbon cleanly 22% up the steel so the arc sweeps strictly off the blade edge and never cuts through the Knight's chest/helm!
                Vector3 curB = Vector3.Lerp(rawB, rawT, 0.22f);
                Vector3 bladeDir = rawT - rawB;
                float bladeLen = bladeDir.magnitude;
                Vector3 bladeAxis = bladeLen > 0.001f ? (bladeDir / bladeLen) : Vector3.up;

                float tipSpeed = 0f;
                if (_rawCount > 0)
                {
                    float segDt = Mathf.Max(0.004f, now - _rTime2);
                    Vector3 rawDelta = rawT - _rTip2;
                    tipSpeed = rawDelta.magnitude / segDt;
                    if (rawDelta.sqrMagnitude > 0.0001f)
                        LatestTipVelocity = Vector3.Lerp(LatestTipVelocity, rawDelta / segDt, 0.65f);
                }

                // Dynamic energy flare past blade tip proportional to real swing velocity & boost while keeping hilt strictly anchored
                float speedFactor = Mathf.Clamp01((tipSpeed - 4.0f) / 14.0f);
                float extDist = maxDynamicTipExtension * speedFactor * (0.55f + 0.55f * _boostLevel);
                Vector3 curT = rawT + bladeAxis * extDist;

                if (_rawCount == 0)
                {
                    _rBase0 = _rBase1 = _rBase2 = curB;
                    _rTip0 = _rTip1 = _rTip2 = rawT;
                    _rTime2 = now;
                    _rawCount = 1;
                    PushSample(curB, curT, now);
                }
                else
                {
                    float tipDist = Vector3.Distance(_rTip2, rawT);
                    if (tipDist > 0.008f)
                    {
                        Vector3 prevExtT = _rTip2 + bladeAxis * (extDist * 0.7f);
                        Vector3 p0B = _rawCount >= 2 ? _rBase1 : _rBase2;
                        Vector3 p1B = _rBase2;
                        Vector3 p2B = curB;
                        Vector3 p3B = curB + (curB - _rBase2);

                        Vector3 p0T = _rawCount >= 2 ? (_rTip1 + bladeAxis * (extDist * 0.45f)) : prevExtT;
                        Vector3 p1T = prevExtT;
                        Vector3 p2T = curT;
                        Vector3 p3T = curT + (curT - prevExtT);

                        int subSteps = Mathf.Clamp(Mathf.CeilToInt(tipDist / 0.095f), 2, 7);
                        for (int s = 1; s <= subSteps; s++)
                        {
                            float u = s / (float)subSteps;
                            Vector3 sb = CatmullRom(p0B, p1B, p2B, p3B, u);
                            Vector3 st = CatmullRom(p0T, p1T, p2T, p3T, u);
                            PushSample(sb, st, Mathf.Lerp(_rTime2, now, u));
                        }

                        // Tangential spark / bloodflame droplet shedding straight off the moving blade edge!
                        if (tipSpeed > 5.8f && CombatFeelDirector.Instance != null)
                        {
                            _sparkDistAccum += tipDist;
                            float shedStep = _boostLevel > 0.4f ? 0.16f : 0.26f;
                            if (_sparkDistAccum >= shedStep)
                            {
                                _sparkDistAccum = 0f;
                                Vector3 tangent = (rawT - _rTip2).normalized;
                                Vector3 emitPt = Vector3.Lerp(curB, rawT, Random.Range(0.68f, 1.0f));
                                CombatFeelDirector.Instance.SpawnBladeShedSparks(
                                    emitPt,
                                    tangent,
                                    isBloodflameStyle,
                                    0.75f + _boostLevel * 0.65f);
                            }
                        }

                        _rBase0 = _rBase1; _rBase1 = _rBase2; _rBase2 = curB;
                        _rTip0 = _rTip1; _rTip1 = _rTip2; _rTip2 = rawT;
                        _rTime2 = now;
                        _rawCount = Mathf.Min(3, _rawCount + 1);
                    }
                }
            }
            else
            {
                _rawCount = 0;
                _sparkDistAccum = 0f;
            }

            float activeLife = trailLifetime * (1.0f + _boostLevel * 0.22f);
            int expired = 0;
            while (expired < _count && (now - _samples[expired].time) > activeLife)
                expired++;

            if (expired > 0)
            {
                int remain = _count - expired;
                for (int i = 0; i < remain; i++)
                    _samples[i] = _samples[i + expired];
                _count = remain;
            }

            RebuildRibbonMesh(now, activeLife);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }

        private void PushSample(Vector3 b, Vector3 t, float timestamp)
        {
            if (_count == _samples.Length)
            {
                for (int i = 0; i < _count - 1; i++)
                    _samples[i] = _samples[i + 1];
                _count--;
            }
            _samples[_count++] = new Sample { basePos = b, tipPos = t, time = timestamp };
        }

        private void RebuildRibbonMesh(float now, float activeLife)
        {
            if (_count < 2)
            {
                if (_mesh.vertexCount > 0) _mesh.Clear();
                if (_mr != null && _mr.enabled) _mr.enabled = false;
                return;
            }

            if (_mr != null && !_mr.enabled) _mr.enabled = true;

            int vCount = _count * 2;
            for (int i = 0; i < _count; i++)
            {
                float uAlong = i / (float)(_count - 1);
                float ageFade = 1f - Mathf.Clamp01((now - _samples[i].time) / Mathf.Max(0.02f, activeLife));
                float alpha = ageFade * ageFade * Mathf.SmoothStep(0f, 1f, uAlong);

                int v0 = i * 2;
                int v1 = v0 + 1;
                // Taper inner edge gently toward the blade tip at the oldest tail for a clean calligraphy crescent point
                float tailPinch = Mathf.SmoothStep(0f, 1f, uAlong);
                _verts[v0] = Vector3.Lerp(_samples[i].tipPos, _samples[i].basePos, Mathf.Lerp(0.32f, 1.0f, tailPinch));
                _verts[v1] = _samples[i].tipPos;
                _uvs[v0] = new Vector2(uAlong, 0f);
                _uvs[v1] = new Vector2(uAlong, 1f);
                _colors[v0] = new Color(1f, 1f, 1f, alpha * 0.45f);
                _colors[v1] = new Color(1f, 1f, 1f, alpha);
            }

            Vector3 lastPt = _samples[_count - 1].tipPos;
            for (int i = vCount; i < _verts.Length; i++)
            {
                _verts[i] = lastPt;
                _colors[i] = Color.clear;
            }

            int triIdx = 0;
            for (int i = 0; i < _count - 1; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                _tris[triIdx++] = a; _tris[triIdx++] = b; _tris[triIdx++] = c;
                _tris[triIdx++] = c; _tris[triIdx++] = b; _tris[triIdx++] = d;
            }
            for (int i = triIdx; i < _tris.Length; i++)
                _tris[i] = 0;

            _mesh.Clear();
            _mesh.vertices = _verts;
            _mesh.uv = _uvs;
            _mesh.colors = _colors;
            _mesh.triangles = _tris;
            _mesh.RecalculateBounds();
        }
    }
}
