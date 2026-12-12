using Colosseum.Core;
using UnityEngine;

namespace Colosseum.Environment
{
    public class ArenaDecalPool : MonoBehaviour
    {
        public static ArenaDecalPool Instance { get; private set; }

        private static readonly int HeatGlowProp = Shader.PropertyToID("_HeatGlow");
        private static readonly int BaseColorProp = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Material craterDecalMaterial;
        [SerializeField] private Material bloodDecalMaterial;
        [SerializeField] private Material magmaDecalMaterial;
        [SerializeField] private int maxPoolSize = 32;

        private GameObject[] _craterQuads;
        private MeshRenderer[] _craterRenderers;
        private float[] _craterAges;
        private GameObject[] _bloodQuads;
        private MeshRenderer[] _bloodRenderers;
        private float[] _bloodAges;
        private float[] _bloodMaxAlphas;
        private GameObject[] _magmaQuads;
        private MeshRenderer[] _magmaRenderers;
        private float[] _magmaHeatTimers;
        private int _craterCursor;
        private int _bloodCursor;
        private int _magmaCursor;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            Instance = this;
            _mpb = new MaterialPropertyBlock();
            int n = Mathf.Max(8, maxPoolSize);
            _craterQuads = CreateQuadPool("CraterDecal", craterDecalMaterial, n, out _craterRenderers);
            _craterAges = new float[n];
            _bloodQuads = CreateQuadPool("BloodDecal", bloodDecalMaterial, n, out _bloodRenderers);
            _bloodAges = new float[n];
            _bloodMaxAlphas = new float[n];

            int mn = Mathf.Max(6, n / 2);
            _magmaQuads = CreateQuadPool("MagmaCrackDecal", magmaDecalMaterial != null ? magmaDecalMaterial : craterDecalMaterial, mn, out _magmaRenderers);
            _magmaHeatTimers = new float[mn];
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private GameObject[] CreateQuadPool(string prefix, Material mat, int count, out MeshRenderer[] renderers)
        {
            GameObject[] arr = new GameObject[count];
            renderers = new MeshRenderer[count];
            if (mat == null) return arr;

            for (int i = 0; i < count; i++)
            {
                GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = $"{prefix}_{i:00}";
                q.transform.SetParent(transform, false);
                Collider col = q.GetComponent<Collider>();
                if (col != null) Destroy(col);
                MeshRenderer mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                renderers[i] = mr;
                q.SetActive(false);
                arr[i] = q;
            }
            return arr;
        }

        private int ActiveBudget()
        {
            int preset = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.PresetIndex : 0;
            if (preset == 0) return 16;
            if (preset == 1) return 24;
            return _craterQuads != null ? _craterQuads.Length : 32;
        }

        public void SpawnCrater(Vector3 worldPos, float diameter = 3.6f, bool fieryMagma = false)
        {
            if (fieryMagma && _magmaQuads != null && _magmaQuads.Length > 0)
            {
                SpawnMagmaCrater(worldPos, diameter);
                return;
            }
            PlaceFromPool(_craterQuads, _craterRenderers, _craterAges, null, ref _craterCursor, worldPos, diameter, 0.032f, 1.0f);
        }

        public void SpawnFootScuff(Vector3 worldPos, float diameter = 0.85f)
        {
            PlaceFromPool(_craterQuads, _craterRenderers, _craterAges, null, ref _craterCursor, worldPos, diameter, 0.022f, 0.36f);
        }

        public void SpawnMagmaCrater(Vector3 worldPos, float diameter = 4.2f)
        {
            if (_magmaQuads == null || _magmaQuads.Length == 0) return;
            int budget = Mathf.Min(_magmaQuads.Length, Mathf.Max(4, ActiveBudget() / 2));
            int idx = _magmaCursor % budget;
            _magmaCursor = (_magmaCursor + 1) % budget;

            GameObject q = _magmaQuads[idx];
            if (q == null) return;

            Vector2 flat = new Vector2(worldPos.x, worldPos.z);
            if (flat.magnitude > 23.0f) flat = flat.normalized * 23.0f;

            q.transform.position = new Vector3(flat.x, 0.036f + (idx * 0.0007f), flat.y);
            q.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            q.transform.localScale = new Vector3(diameter, diameter, 1f);
            q.SetActive(true);

            _magmaHeatTimers[idx] = 8.0f;
            if (_magmaRenderers[idx] != null && _mpb != null)
            {
                _magmaRenderers[idx].GetPropertyBlock(_mpb);
                _mpb.SetFloat(HeatGlowProp, 1.0f);
                _magmaRenderers[idx].SetPropertyBlock(_mpb);
            }
        }

        public void SpawnBloodSplat(Vector3 worldPos, float diameter = 2.1f)
        {
            PlaceFromPool(_bloodQuads, _bloodRenderers, _bloodAges, _bloodMaxAlphas, ref _bloodCursor, worldPos, diameter, 0.026f, 0.92f);
        }

        private void Update()
        {
            if (_mpb == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            if (_magmaQuads != null && _magmaRenderers != null)
            {
                for (int i = 0; i < _magmaQuads.Length; i++)
                {
                    if (_magmaHeatTimers[i] <= 0f || _magmaQuads[i] == null || !_magmaQuads[i].activeSelf) continue;
                    _magmaHeatTimers[i] = Mathf.Max(0f, _magmaHeatTimers[i] - dt);
                    float glow = Mathf.Clamp01(_magmaHeatTimers[i] / 8.0f);
                    if (_magmaRenderers[i] != null)
                    {
                        _magmaRenderers[i].GetPropertyBlock(_mpb);
                        _mpb.SetFloat(HeatGlowProp, glow * glow);
                        _magmaRenderers[i].SetPropertyBlock(_mpb);
                    }
                }
            }

            TickFadePool(_bloodQuads, _bloodRenderers, _bloodAges, _bloodMaxAlphas, dt, holdSec: 45f, fadeSec: 18f);
            TickFadePool(_craterQuads, _craterRenderers, _craterAges, null, dt, holdSec: 42f, fadeSec: 16f);
        }

        private void TickFadePool(GameObject[] quads, MeshRenderer[] renderers, float[] ages, float[] maxAlphas, float dt, float holdSec, float fadeSec)
        {
            if (quads == null || renderers == null || ages == null) return;
            for (int i = 0; i < quads.Length; i++)
            {
                if (quads[i] == null || !quads[i].activeSelf) continue;
                ages[i] += dt;
                if (ages[i] > holdSec)
                {
                    float fadeU = Mathf.Clamp01((ages[i] - holdSec) / fadeSec);
                    if (fadeU >= 1f)
                    {
                        quads[i].SetActive(false);
                        continue;
                    }
                    float baseA = maxAlphas != null ? Mathf.Max(0.25f, maxAlphas[i]) : 1.0f;
                    if (renderers[i] != null)
                    {
                        renderers[i].GetPropertyBlock(_mpb);
                        _mpb.SetColor(BaseColorProp, new Color(1f, 1f, 1f, baseA * (1f - fadeU)));
                        renderers[i].SetPropertyBlock(_mpb);
                    }
                }
            }
        }

        private void PlaceFromPool(GameObject[] pool, MeshRenderer[] renderers, float[] ages, float[] maxAlphas, ref int cursor, Vector3 worldPos, float size, float yLift, float alpha)
        {
            if (pool == null || pool.Length == 0) return;
            int budget = Mathf.Min(pool.Length, ActiveBudget());
            if (budget <= 0) return;

            int idx = cursor % budget;
            cursor = (cursor + 1) % budget;
            GameObject q = pool[idx];
            if (q == null) return;

            Vector2 flat = new Vector2(worldPos.x, worldPos.z);
            if (flat.magnitude > 23.0f) flat = flat.normalized * 23.0f;

            q.transform.position = new Vector3(flat.x, yLift + (idx * 0.0006f), flat.y);
            q.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            q.transform.localScale = new Vector3(size, size, 1f);
            if (ages != null && idx < ages.Length) ages[idx] = 0f;
            if (maxAlphas != null && idx < maxAlphas.Length) maxAlphas[idx] = alpha;
            if (renderers != null && idx < renderers.Length && renderers[idx] != null && _mpb != null)
            {
                renderers[idx].GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorProp, new Color(1f, 1f, 1f, alpha));
                renderers[idx].SetPropertyBlock(_mpb);
            }
            q.SetActive(true);
        }

        public void ClearAllDecals()
        {
            _craterCursor = 0;
            _bloodCursor = 0;
            _magmaCursor = 0;
            HidePool(_craterQuads);
            HidePool(_bloodQuads);
            HidePool(_magmaQuads);
            if (_magmaHeatTimers != null)
            {
                for (int i = 0; i < _magmaHeatTimers.Length; i++)
                    _magmaHeatTimers[i] = 0f;
            }
        }

        private static void HidePool(GameObject[] pool)
        {
            if (pool == null) return;
            for (int i = 0; i < pool.Length; i++)
                if (pool[i] != null) pool[i].SetActive(false);
        }
    }
}
