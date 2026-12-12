using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Colosseum.Core
{
    public class CombatVfxPool : MonoBehaviour
    {
        public static CombatVfxPool Instance { get; private set; }

        [Header("Materials & Prefabs")]
        [SerializeField] private Material shockwaveMaterial;
        [SerializeField] private Material infernoWaveMaterial;
        [SerializeField] private Material healRibbonMaterial;
        [SerializeField] private Material stoneDebrisMaterial;
        [SerializeField] private Material crescentGoldMaterial;
        [SerializeField] private Material crescentBloodMaterial;
        [SerializeField] private Material redLightningMaterial;
        [SerializeField] private Material vialGlassMaterial;
        [SerializeField] private Material vialMetalMaterial;
        [SerializeField] private GameObject tectonicSpikePrefab;

        private struct ActiveWave
        {
            public Transform tr;
            public MeshRenderer mr;
            public float elapsed;
            public float duration;
            public float startRadius;
            public float endRadius;
            public float heightScale;
            public Color tint;
            public bool active;
        }

        private struct ShrapnelPiece
        {
            public Transform tr;
            public Vector3 vel;
            public Vector3 angVel;
            public float life;
            public int bounces;
            public bool active;
        }

        private struct TransientLight
        {
            public Light light;
            public float elapsed;
            public float duration;
            public float peakIntensity;
            public bool active;
        }

        private struct TectonicSpike
        {
            public Transform tr;
            public Vector3 groundPos;
            public float targetScale;
            public float delay;
            public float elapsed;
            public float holdDuration;
            public bool erupted;
            public bool fiery;
            public Action<Vector3> onEruptImpact;
            public bool active;
        }

        private struct CrescentWave
        {
            public Transform tr;
            public MeshRenderer mr;
            public Vector3 vel;
            public float elapsed;
            public float duration;
            public float widthScale;
            public bool goldenSacred;
            public bool hitDelivered;
            public Transform targetCheck;
            public float hitRadius;
            public Action<Vector3> onHitTarget;
            public bool active;
        }

        private struct LightningBolt
        {
            public Transform tr;
            public MeshRenderer mr;
            public float elapsed;
            public float duration;
            public float baseScaleY;
            public bool active;
        }

        private ActiveWave[] _waves;
        private int _waveCursor;

        private ShrapnelPiece[] _shrapnel;
        private int _shrapnelCursor;

        private TransientLight[] _lights;
        private int _lightCursor;

        private TectonicSpike[] _spikes;
        private int _spikeCursor;

        private CrescentWave[] _crescents;
        private int _crescentCursor;

        private struct TelegraphDecal
        {
            public Transform tr;
            public MeshRenderer mr;
            public float elapsed;
            public float duration;
            public bool isRing;
            public bool active;
        }

        private LightningBolt[] _bolts;
        private int _boltCursor;

        private TelegraphDecal[] _telegraphs;
        private int _telegraphCursor;

        private struct VialShard
        {
            public Transform tr;
            public Vector3 baseScale;
            public Vector3 vel;
            public Vector3 angVel;
            public float elapsed;
            public float lifetime;
            public float groundY;
            public int bounces;
            public bool active;
        }

        private struct CrimsonDroplet
        {
            public Transform tr;
            public Transform followRoot;
            public Vector3 spawnLocalOffset;
            public Vector3 baseScale;
            public Vector3 vel;
            public float delay;
            public float elapsed;
            public float lifetime;
            public float groundY;
            public bool spawned;
            public bool splashedShoulder;
            public bool hitGround;
            public bool active;
        }

        private VialShard[] _vialShards;
        private CrimsonDroplet[] _crimsonDrops;
        private Transform _vialCrushPoolRoot;
        private Material _crimsonLiquidMat;

        private Transform _healSpiralRoot;
        private MeshRenderer _healSpiralRenderer;
        private Transform _healFollowTarget;
        private float _healTimer;
        private float _healDuration;

        private MaterialPropertyBlock _mpb;
        private static readonly int CoreColorProp = Shader.PropertyToID("_CoreColor");
        private static readonly int EdgeColorProp = Shader.PropertyToID("_EdgeColor");

        private void Awake()
        {
            Instance = this;
            _mpb = new MaterialPropertyBlock();

            Mesh ringMesh = BuildBeveledShockwaveRingMesh(36);
            _waves = new ActiveWave[10];
            for (int i = 0; i < _waves.Length; i++)
            {
                GameObject go = new GameObject($"Shockwave3D_{i:00}");
                go.transform.SetParent(transform, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = ringMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = shockwaveMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                _waves[i] = new ActiveWave { tr = go.transform, mr = mr, active = false };
            }

            Mesh rockMesh = BuildJaggedRockShardMesh();
            _shrapnel = new ShrapnelPiece[42];
            for (int i = 0; i < _shrapnel.Length; i++)
            {
                GameObject go = new GameObject($"DebrisShard_{i:00}");
                go.transform.SetParent(transform, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = rockMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                if (stoneDebrisMaterial != null) mr.sharedMaterial = stoneDebrisMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                go.SetActive(false);
                _shrapnel[i] = new ShrapnelPiece { tr = go.transform, active = false };
            }

            _lights = new TransientLight[5];
            for (int i = 0; i < _lights.Length; i++)
            {
                GameObject go = new GameObject($"ClashPointLight_{i:00}");
                go.transform.SetParent(transform, false);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;
                go.SetActive(false);
                _lights[i] = new TransientLight { light = l, active = false };
            }

            // 36 Pooled 3D Tectonic Earth & Magma Spikes (Godfrey / Crucible / Radahn Eruptions!)
            Mesh fallbackSpikeMesh = BuildFallbackCrystalSpikeMesh();
            _spikes = new TectonicSpike[36];
            for (int i = 0; i < _spikes.Length; i++)
            {
                GameObject go;
                if (tectonicSpikePrefab != null)
                {
                    go = Instantiate(tectonicSpikePrefab, transform);
                    go.name = $"TectonicSpike3D_{i:00}";
                }
                else
                {
                    go = new GameObject($"TectonicSpike3D_{i:00}");
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = fallbackSpikeMesh;
                    MeshRenderer mr = go.AddComponent<MeshRenderer>();
                    if (stoneDebrisMaterial != null) mr.sharedMaterial = stoneDebrisMaterial;
                }
                Collider c = go.GetComponentInChildren<Collider>();
                if (c != null) Destroy(c);
                go.SetActive(false);
                _spikes[i] = new TectonicSpike { tr = go.transform, active = false };
            }

            // 12 Pooled 3D Volumetric Crescent Slash-Wave Projectiles (Sacred Lion's Cleave, Bloodflame Waves & Twin-X Finale!)
            Mesh crescentMesh = BuildCrescentBladeWaveMesh(28, 3.6f, 1.05f);
            _crescents = new CrescentWave[12];
            for (int i = 0; i < _crescents.Length; i++)
            {
                GameObject go = new GameObject($"CrescentSlashWave3D_{i:00}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = crescentMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = crescentGoldMaterial != null ? crescentGoldMaterial : infernoWaveMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                _crescents[i] = new CrescentWave { tr = go.transform, mr = mr, active = false };
            }

            // 14 Pooled 3D Jagged Ancient Red Lightning Bolts (Phase 2 Awakening & Bloodflame Meteor!)
            Mesh boltMesh = BuildJaggedLightningBoltMesh(16, 8.5f, 0.22f);
            _bolts = new LightningBolt[14];
            for (int i = 0; i < _bolts.Length; i++)
            {
                GameObject go = new GameObject($"RedLightningBolt3D_{i:00}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = boltMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = redLightningMaterial != null ? redLightningMaterial : infernoWaveMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                _bolts[i] = new LightningBolt { tr = go.transform, mr = mr, active = false };
            }

            // 6 Pooled Golden Ground Attack Telegraphs (4 Rings + 2 Charge Lanes)
            _telegraphs = new TelegraphDecal[6];
            for (int i = 0; i < _telegraphs.Length; i++)
            {
                bool isRing = i < 4;
                GameObject go = new GameObject(isRing ? $"GoldenSlamTelegraph_{i:00}" : $"GoldenChargeLane_{i - 4:00}");
                go.transform.SetParent(transform, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = isRing ? ringMesh : BuildChargeLaneMesh();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = crescentGoldMaterial != null ? crescentGoldMaterial : shockwaveMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                _telegraphs[i] = new TelegraphDecal { tr = go.transform, mr = mr, isRing = isRing, active = false };
            }

            BuildHealHelixObject();
            EnsureCrushPoolInitialized();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void BuildHealHelixObject()
        {
            GameObject go = new GameObject("CrimsonHealHelix3D");
            go.transform.SetParent(transform, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildDoubleHelixRibbonMesh(40, 1.75f, 0.56f, 0.13f);
            _healSpiralRenderer = go.AddComponent<MeshRenderer>();
            if (healRibbonMaterial != null) _healSpiralRenderer.sharedMaterial = healRibbonMaterial;
            _healSpiralRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _healSpiralRenderer.receiveShadows = false;
            _healSpiralRoot = go.transform;
            go.SetActive(false);
        }

        public void SpawnShockwaveRing(Vector3 worldPos, float endRadius = 4.5f, float duration = 0.34f, bool fieryInferno = false, float heightScale = 1.0f)
        {
            if (_waves == null || _waves.Length == 0) return;
            int idx = _waveCursor % _waves.Length;
            _waveCursor++;

            ActiveWave w = _waves[idx];
            if (w.tr == null) return;

            w.elapsed = 0f;
            w.duration = Mathf.Max(0.12f, duration);
            w.startRadius = Mathf.Max(0.35f, endRadius * 0.16f);
            w.endRadius = endRadius;
            w.heightScale = heightScale;
            w.tint = fieryInferno ? new Color(4.4f, 0.72f, 0.06f, 0.96f) : new Color(1.38f, 1.02f, 0.68f, 0.76f);
            w.active = true;

            if (w.mr != null)
            {
                Material mat = fieryInferno && infernoWaveMaterial != null ? infernoWaveMaterial : shockwaveMaterial;
                if (mat != null) w.mr.sharedMaterial = mat;
            }

            w.tr.position = new Vector3(worldPos.x, 0.04f, worldPos.z);
            w.tr.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            w.tr.localScale = new Vector3(w.startRadius, 0.25f * heightScale, w.startRadius);
            w.tr.gameObject.SetActive(true);
            _waves[idx] = w;
        }

        public void SpawnStoneShrapnel(Vector3 worldPos, int count = 12, float speedScale = 1f)
        {
            if (_shrapnel == null || _shrapnel.Length == 0) return;
            int preset = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.PresetIndex : 0;
            int scaledCount = preset == 0 ? Mathf.Max(4, count / 2) : (preset == 1 ? count : Mathf.RoundToInt(count * 1.35f));

            for (int k = 0; k < scaledCount; k++)
            {
                int idx = _shrapnelCursor % _shrapnel.Length;
                _shrapnelCursor++;
                ShrapnelPiece p = _shrapnel[idx];
                if (p.tr == null) continue;

                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float hSpd = UnityEngine.Random.Range(2.8f, 8.2f) * speedScale;
                float vSpd = UnityEngine.Random.Range(2.6f, 6.8f) * speedScale;

                p.tr.position = worldPos + new Vector3(Mathf.Cos(ang) * 0.28f, UnityEngine.Random.Range(0.08f, 0.32f), Mathf.Sin(ang) * 0.28f);
                p.tr.rotation = UnityEngine.Random.rotation;
                p.tr.localScale = new Vector3(UnityEngine.Random.Range(0.08f, 0.20f), UnityEngine.Random.Range(0.06f, 0.14f), UnityEngine.Random.Range(0.08f, 0.19f));
                p.vel = new Vector3(Mathf.Cos(ang) * hSpd, vSpd, Mathf.Sin(ang) * hSpd);
                p.angVel = new Vector3(UnityEngine.Random.Range(-420f, 420f), UnityEngine.Random.Range(-420f, 420f), UnityEngine.Random.Range(-420f, 420f));
                p.life = UnityEngine.Random.Range(1.05f, 1.75f);
                p.bounces = 0;
                p.active = true;
                p.tr.gameObject.SetActive(true);
                _shrapnel[idx] = p;
            }
        }

        public void SpawnClashLight(Vector3 worldPos, Color color, float peakIntensity = 8.5f, float range = 6.2f, float duration = 0.12f)
        {
            if (_lights == null || _lights.Length == 0) return;
            int preset = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.PresetIndex : 0;
            int poolLimit = preset == 0 ? 1 : (preset == 1 ? 3 : _lights.Length);

            int idx = _lightCursor % poolLimit;
            _lightCursor++;
            TransientLight tl = _lights[idx];
            if (tl.light == null) return;

            tl.elapsed = 0f;
            tl.duration = Mathf.Max(0.05f, duration);
            tl.peakIntensity = preset == 0 ? peakIntensity * 0.75f : peakIntensity;
            tl.active = true;

            tl.light.transform.position = worldPos;
            tl.light.color = color;
            tl.light.range = preset == 0 ? range * 0.8f : range;
            tl.light.intensity = tl.peakIntensity;
            tl.light.gameObject.SetActive(true);
            _lights[idx] = tl;
        }

        public void TriggerHealSpiral(Transform target, float duration = 0.95f)
        {
            if (_healSpiralRoot == null) return;
            _healFollowTarget = target;
            _healTimer = 0f;
            _healDuration = Mathf.Max(0.3f, duration);
            _healSpiralRoot.position = target != null ? target.position : Vector3.zero;
            _healSpiralRoot.localScale = new Vector3(0.85f, 0.35f, 0.85f);
            _healSpiralRoot.gameObject.SetActive(true);

            SpawnClashLight((target != null ? target.position : Vector3.zero) + Vector3.up * 1.2f, new Color(1.0f, 0.18f, 0.24f), 6.2f, 4.8f, 0.38f);
        }

        public void EnsureCrushPoolInitialized()
        {
            if (_vialCrushPoolRoot != null && _vialShards != null && _crimsonDrops != null) return;

            Transform existing = transform.Find("_VialCrushPool");
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            GameObject rootGo = new GameObject("_VialCrushPool");
            rootGo.transform.SetParent(transform, false);
            _vialCrushPoolRoot = rootGo.transform;

            if (_crimsonLiquidMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                _crimsonLiquidMat = new Material(lit != null ? lit : Shader.Find("Standard"))
                {
                    name = "RuntimeCrimsonElixirLiquid"
                };
                _crimsonLiquidMat.SetColor("_BaseColor", new Color(0.56f, 0.010f, 0.015f, 1f));
                _crimsonLiquidMat.SetFloat("_Metallic", 0.05f);
                _crimsonLiquidMat.SetFloat("_Smoothness", 0.96f);
                _crimsonLiquidMat.EnableKeyword("_EMISSION");
                _crimsonLiquidMat.SetColor("_EmissionColor", new Color(0.88f, 0.015f, 0.022f, 1f));
            }

            Material glassMat = vialGlassMaterial != null ? vialGlassMaterial : _crimsonLiquidMat;
            Material metalMat = vialMetalMaterial != null ? vialMetalMaterial : stoneDebrisMaterial;
            Mesh shardMesh = BuildSharpGlassShardMesh();
            Mesh dropMesh = BuildLiquidDropletMesh();

            _vialShards = new VialShard[24];
            for (int i = 0; i < _vialShards.Length; i++)
            {
                bool isMetal = i >= 18;
                GameObject go = new GameObject(isMetal ? $"VialMetalShard_{i:00}" : $"VialGlassShard_{i:00}");
                go.transform.SetParent(_vialCrushPoolRoot, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = shardMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = isMetal && metalMat != null ? metalMat : glassMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                _vialShards[i] = new VialShard { tr = go.transform, active = false };
            }

            _crimsonDrops = new CrimsonDroplet[64];
            for (int i = 0; i < _crimsonDrops.Length; i++)
            {
                GameObject go = new GameObject($"CrimsonDrop_{i:00}");
                go.transform.SetParent(_vialCrushPoolRoot, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = dropMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _crimsonLiquidMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                _crimsonDrops[i] = new CrimsonDroplet { tr = go.transform, active = false };
            }
        }

        public void SpawnCrimsonVialCrush(Vector3 crushWorldPos, Transform knightRoot, int deterministicSeed = -1)
        {
            EnsureCrushPoolInitialized();
            float groundY = knightRoot != null ? knightRoot.position.y + 0.022f : 0.022f;
            Vector3 localCrush = knightRoot != null ? knightRoot.InverseTransformPoint(crushWorldPos) : Vector3.up * 2.02f;

            System.Random rng = deterministicSeed >= 0 ? new System.Random(deterministicSeed) : new System.Random(System.Environment.TickCount ^ GetInstanceID());
            float NextRange(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // 1. 24 Sharp 3D Vial Shards (18 Ruby Crystal Glass + 6 Dark Metal Cage Fragments!)
            for (int i = 0; i < _vialShards.Length; i++)
            {
                VialShard s = _vialShards[i];
                if (s.tr == null) continue;
                bool isMetal = i >= 18;
                float ang = (i / (float)_vialShards.Length) * Mathf.PI * 2f + NextRange(-0.28f, 0.28f);
                float hSpd = isMetal ? NextRange(1.25f, 2.55f) : NextRange(1.55f, 3.65f);
                float vSpd = isMetal ? NextRange(0.45f, 1.55f) : NextRange(0.65f, 2.35f);

                s.tr.position = crushWorldPos + new Vector3(Mathf.Cos(ang) * 0.045f, NextRange(-0.03f, 0.04f), Mathf.Sin(ang) * 0.045f);
                s.tr.rotation = Quaternion.Euler(NextRange(0f, 360f), NextRange(0f, 360f), NextRange(0f, 360f));
                s.baseScale = isMetal
                    ? new Vector3(NextRange(0.016f, 0.028f), NextRange(0.008f, 0.015f), NextRange(0.020f, 0.034f))
                    : new Vector3(NextRange(0.015f, 0.032f), NextRange(0.005f, 0.011f), NextRange(0.022f, 0.042f));
                s.tr.localScale = s.baseScale;
                s.vel = new Vector3(Mathf.Cos(ang) * hSpd, vSpd, Mathf.Sin(ang) * hSpd);
                s.angVel = new Vector3(NextRange(-780f, 780f), NextRange(-780f, 780f), NextRange(-780f, 780f));
                s.elapsed = 0f;
                s.lifetime = NextRange(1.15f, 1.65f);
                s.groundY = groundY;
                s.bounces = 0;
                s.active = true;
                s.tr.gameObject.SetActive(true);
                _vialShards[i] = s;
            }

            // 2. 64 Gravity Crimson Elixir Droplets (24 Shatter Burst + 40 Overhead Body-Wash Cascade!)
            for (int i = 0; i < _crimsonDrops.Length; i++)
            {
                CrimsonDroplet d = _crimsonDrops[i];
                if (d.tr == null) continue;
                bool isBurst = i < 24;
                float ang = NextRange(0f, Mathf.PI * 2f);
                if (isBurst)
                {
                    float hSpd = NextRange(0.95f, 2.55f);
                    float vSpd = NextRange(0.35f, 1.85f);
                    d.spawnLocalOffset = localCrush + new Vector3(Mathf.Cos(ang) * 0.04f, NextRange(-0.02f, 0.03f), Mathf.Sin(ang) * 0.04f);
                    d.vel = new Vector3(Mathf.Cos(ang) * hSpd, vSpd, Mathf.Sin(ang) * hSpd);
                    d.delay = NextRange(0f, 0.035f);
                    d.baseScale = new Vector3(NextRange(0.010f, 0.019f), NextRange(0.010f, 0.019f), NextRange(0.024f, 0.048f));
                    d.lifetime = NextRange(0.55f, 0.85f);
                }
                else
                {
                    // Cascade shower falling straight from overhead gauntlet over helmet, pauldrons, chest, and boots!
                    float rad = NextRange(0.02f, 0.24f);
                    d.spawnLocalOffset = localCrush + new Vector3(Mathf.Cos(ang) * rad, NextRange(-0.05f, 0.03f), Mathf.Sin(ang) * rad);
                    d.vel = new Vector3(Mathf.Cos(ang) * NextRange(0.10f, 0.42f), NextRange(-1.25f, -0.35f), Mathf.Sin(ang) * NextRange(0.10f, 0.42f));
                    d.delay = NextRange(0.01f, 0.34f);
                    d.baseScale = new Vector3(NextRange(0.011f, 0.020f), NextRange(0.011f, 0.020f), NextRange(0.032f, 0.062f));
                    d.lifetime = NextRange(0.62f, 0.96f);
                }
                d.followRoot = knightRoot;
                d.elapsed = 0f;
                d.groundY = groundY;
                d.spawned = false;
                d.splashedShoulder = false;
                d.hitGround = false;
                d.active = true;
                d.tr.gameObject.SetActive(false);
                _crimsonDrops[i] = d;
            }

            if (Application.isPlaying)
                SpawnClashLight(crushWorldPos, new Color(1.0f, 0.12f, 0.16f), 5.6f, 4.4f, 0.36f);
        }

        public void SimulateVialCrushStep(float dt)
        {
            if (_vialShards != null)
            {
                for (int i = 0; i < _vialShards.Length; i++)
                {
                    if (!_vialShards[i].active) continue;
                    VialShard s = _vialShards[i];
                    s.elapsed += dt;
                    if (s.elapsed >= s.lifetime)
                    {
                        s.active = false;
                        s.tr.gameObject.SetActive(false);
                        _vialShards[i] = s;
                        continue;
                    }

                    s.vel.y -= 16.5f * dt;
                    Vector3 pos = s.tr.position + s.vel * dt;
                    if (pos.y <= s.groundY)
                    {
                        pos.y = s.groundY;
                        if (s.bounces < 2 && Mathf.Abs(s.vel.y) > 0.75f)
                        {
                            s.vel.y = -s.vel.y * (s.bounces == 0 ? 0.38f : 0.22f);
                            s.vel.x *= 0.56f;
                            s.vel.z *= 0.56f;
                            s.angVel *= 0.52f;
                            s.bounces++;
                        }
                        else
                        {
                            s.vel.y = 0f;
                            s.vel.x = Mathf.Lerp(s.vel.x, 0f, 11f * dt);
                            s.vel.z = Mathf.Lerp(s.vel.z, 0f, 11f * dt);
                            s.angVel = Vector3.Lerp(s.angVel, Vector3.zero, 12f * dt);
                        }
                    }
                    s.tr.position = pos;
                    s.tr.Rotate(s.angVel * dt, Space.World);
                    float tailFade = Mathf.Clamp01((s.lifetime - s.elapsed) / 0.26f);
                    s.tr.localScale = s.baseScale * tailFade;
                    _vialShards[i] = s;
                }
            }

            if (_crimsonDrops != null)
            {
                for (int i = 0; i < _crimsonDrops.Length; i++)
                {
                    if (!_crimsonDrops[i].active) continue;
                    CrimsonDroplet d = _crimsonDrops[i];
                    if (d.delay > 0f)
                    {
                        d.delay -= dt;
                        _crimsonDrops[i] = d;
                        continue;
                    }
                    if (!d.spawned)
                    {
                        d.spawned = true;
                        Vector3 startPos = d.followRoot != null
                            ? d.followRoot.TransformPoint(d.spawnLocalOffset)
                            : d.spawnLocalOffset;
                        d.tr.position = startPos;
                        d.tr.localScale = d.baseScale;
                        if (d.vel.sqrMagnitude > 0.001f)
                            d.tr.rotation = Quaternion.LookRotation(d.vel.normalized);
                        d.tr.gameObject.SetActive(true);
                    }

                    d.elapsed += dt;
                    if (d.elapsed >= d.lifetime)
                    {
                        d.active = false;
                        d.tr.gameObject.SetActive(false);
                        _crimsonDrops[i] = d;
                        continue;
                    }

                    d.vel.y -= 13.5f * dt;
                    Vector3 pos = d.tr.position + d.vel * dt;

                    // Subtle liquid splash deflection off the helmet/pauldrons so crimson streams visibly coat the armor!
                    if (!d.splashedShoulder && d.followRoot != null && pos.y <= d.groundY + 1.48f && pos.y >= d.groundY + 1.25f)
                    {
                        Vector3 radial = pos - d.followRoot.position;
                        radial.y = 0f;
                        if (radial.magnitude < 0.34f)
                        {
                            d.splashedShoulder = true;
                            Vector3 outDir = radial.sqrMagnitude > 0.0005f ? radial.normalized : Vector3.forward;
                            d.vel.x += outDir.x * 0.65f;
                            d.vel.z += outDir.z * 0.65f;
                            d.vel.y *= 0.65f;
                        }
                    }

                    if (pos.y <= d.groundY)
                    {
                        pos.y = d.groundY;
                        if (!d.hitGround)
                        {
                            d.hitGround = true;
                            d.vel.y = Mathf.Abs(d.vel.y) * 0.16f;
                            d.vel.x *= 1.45f;
                            d.vel.z *= 1.45f;
                            d.elapsed = Mathf.Max(d.elapsed, d.lifetime - 0.14f);
                        }
                        else
                        {
                            d.vel = Vector3.zero;
                        }
                    }

                    d.tr.position = pos;
                    if (d.vel.sqrMagnitude > 0.01f)
                        d.tr.rotation = Quaternion.LookRotation(d.vel.normalized);
                    float spdStretch = Mathf.Clamp(d.vel.magnitude * 0.26f, 0.65f, 1.30f);
                    float fade = Mathf.Clamp01((d.lifetime - d.elapsed) / 0.18f);
                    d.tr.localScale = new Vector3(d.baseScale.x * fade, d.baseScale.y * fade, d.baseScale.z * spdStretch * fade);
                    _crimsonDrops[i] = d;
                }
            }
        }

        public void ClearVialCrushImmediate()
        {
            if (_vialShards != null)
            {
                for (int i = 0; i < _vialShards.Length; i++)
                {
                    _vialShards[i].active = false;
                    if (_vialShards[i].tr != null) _vialShards[i].tr.gameObject.SetActive(false);
                }
            }
            if (_crimsonDrops != null)
            {
                for (int i = 0; i < _crimsonDrops.Length; i++)
                {
                    _crimsonDrops[i].active = false;
                    if (_crimsonDrops[i].tr != null) _crimsonDrops[i].tr.gameObject.SetActive(false);
                }
            }
            if (!Application.isPlaying && _vialCrushPoolRoot != null)
            {
                DestroyImmediate(_vialCrushPoolRoot.gameObject);
                _vialCrushPoolRoot = null;
                _vialShards = null;
                _crimsonDrops = null;
            }
        }

        public void SpawnGoldenSlamRing(Vector3 center, float radius = 3.8f, float duration = 0.72f)
        {
            if (_telegraphs == null) return;
            for (int k = 0; k < 4; k++)
            {
                int idx = (_telegraphCursor + k) % 4;
                if (!_telegraphs[idx].isRing) continue;
                _telegraphCursor = idx + 1;
                TelegraphDecal td = _telegraphs[idx];
                td.elapsed = 0f;
                td.duration = Mathf.Max(0.25f, duration);
                td.active = true;
                td.tr.SetPositionAndRotation(new Vector3(center.x, 0.045f, center.z), Quaternion.identity);
                td.tr.localScale = new Vector3(radius, 0.05f, radius);
                td.tr.gameObject.SetActive(true);
                _telegraphs[idx] = td;
                return;
            }
        }

        public void SpawnGoldenChargeLine(Vector3 origin, Vector3 forward, float length = 22f, float width = 3.2f, float duration = 0.75f)
        {
            if (_telegraphs == null) return;
            for (int idx = 4; idx < _telegraphs.Length; idx++)
            {
                if (_telegraphs[idx].active && idx < _telegraphs.Length - 1) continue;
                TelegraphDecal td = _telegraphs[idx];
                td.elapsed = 0f;
                td.duration = Mathf.Max(0.25f, duration);
                td.active = true;
                Vector3 dir = new Vector3(forward.x, 0f, forward.z);
                if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
                td.tr.SetPositionAndRotation(new Vector3(origin.x, 0.045f, origin.z), Quaternion.LookRotation(dir.normalized, Vector3.up));
                td.tr.localScale = new Vector3(width, 1f, length);
                td.tr.gameObject.SetActive(true);
                _telegraphs[idx] = td;
                return;
            }
        }

        public void ClearAllActiveVfx()
        {
            if (_waves != null)
                for (int i = 0; i < _waves.Length; i++) { _waves[i].active = false; if (_waves[i].tr != null) _waves[i].tr.gameObject.SetActive(false); }
            if (_shrapnel != null)
                for (int i = 0; i < _shrapnel.Length; i++) { _shrapnel[i].active = false; if (_shrapnel[i].tr != null) _shrapnel[i].tr.gameObject.SetActive(false); }
            if (_lights != null)
                for (int i = 0; i < _lights.Length; i++) { _lights[i].active = false; if (_lights[i].light != null) _lights[i].light.gameObject.SetActive(false); }
            if (_spikes != null)
                for (int i = 0; i < _spikes.Length; i++) { _spikes[i].active = false; _spikes[i].onEruptImpact = null; if (_spikes[i].tr != null) _spikes[i].tr.gameObject.SetActive(false); }
            if (_crescents != null)
                for (int i = 0; i < _crescents.Length; i++) { _crescents[i].active = false; _crescents[i].onHitTarget = null; if (_crescents[i].tr != null) _crescents[i].tr.gameObject.SetActive(false); }
            if (_bolts != null)
                for (int i = 0; i < _bolts.Length; i++) { _bolts[i].active = false; if (_bolts[i].tr != null) _bolts[i].tr.gameObject.SetActive(false); }
            if (_telegraphs != null)
                for (int i = 0; i < _telegraphs.Length; i++) { _telegraphs[i].active = false; if (_telegraphs[i].tr != null) _telegraphs[i].tr.gameObject.SetActive(false); }
            if (_healSpiralRoot != null) _healSpiralRoot.gameObject.SetActive(false);
        }

        // Elden ring 3d tectonic earth & magma spike eruptions
        public void SpawnTectonicSpikeLine(
            Vector3 origin,
            Vector3 forwardDir,
            int spikeCount = 7,
            float spacing = 2.05f,
            float stepDelay = 0.065f,
            float scaleBase = 1.0f,
            bool fiery = false,
            Action<Vector3> onEachSpikeErupt = null)
        {
            if (_spikes == null || _spikes.Length == 0) return;
            Vector3 dir = forwardDir;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();

            for (int i = 0; i < spikeCount; i++)
            {
                Vector3 pos = origin + dir * ((i + 1) * spacing);
                if (new Vector2(pos.x, pos.z).magnitude > 29.2f) break;
                float grow = scaleBase * Mathf.Lerp(0.78f, 1.32f, i / (float)Mathf.Max(1, spikeCount - 1));
                QueueSingleSpike(pos, Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(-12f, UnityEngine.Random.Range(-22f, 22f), 0f),
                    grow, i * stepDelay, 0.52f, fiery, onEachSpikeErupt);
            }
        }

        public void SpawnTectonicSpikeRing(
            Vector3 center,
            float radius = 6.2f,
            int count = 10,
            float delay = 0.08f,
            float scaleBase = 1.18f,
            bool fiery = true,
            Action<Vector3> onEachSpikeErupt = null)
        {
            if (_spikes == null || _spikes.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.08f, 0.08f);
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 pos = new Vector3(center.x, 0f, center.z) + radial * radius;
                if (new Vector2(pos.x, pos.z).magnitude > 29.2f) continue;
                Quaternion rot = Quaternion.LookRotation(radial, Vector3.up) * Quaternion.Euler(-18f, 0f, 0f);
                QueueSingleSpike(pos, rot, scaleBase * UnityEngine.Random.Range(0.88f, 1.18f), delay + (i % 3) * 0.025f, 0.65f, fiery,
                    i == 0 ? onEachSpikeErupt : null);
            }
        }

        private void QueueSingleSpike(Vector3 groundPos, Quaternion rot, float scale, float delay, float hold, bool fiery, Action<Vector3> cb)
        {
            int idx = _spikeCursor % _spikes.Length;
            _spikeCursor++;
            TectonicSpike sp = _spikes[idx];
            if (sp.tr == null) return;

            sp.groundPos = new Vector3(groundPos.x, 0f, groundPos.z);
            sp.targetScale = scale;
            sp.delay = Mathf.Max(0f, delay);
            sp.elapsed = 0f;
            sp.holdDuration = hold;
            sp.erupted = false;
            sp.fiery = fiery;
            sp.onEruptImpact = cb;
            sp.active = true;

            // Keep Blender's 89.98 deg X correction if imported FBX
            Quaternion baseRot = tectonicSpikePrefab != null ? tectonicSpikePrefab.transform.localRotation : Quaternion.identity;
            sp.tr.SetPositionAndRotation(sp.groundPos + Vector3.down * 2.4f, rot * baseRot);
            sp.tr.localScale = Vector3.one * (scale * 0.35f);
            sp.tr.gameObject.SetActive(sp.delay <= 0.001f);
            _spikes[idx] = sp;
        }

        // Elden ring 3d crescent slash wave projectile
        public void SpawnCrescentSlashWave(
            Vector3 startPos,
            Vector3 forwardDir,
            float speed = 23f,
            float duration = 0.62f,
            float widthScale = 1.0f,
            float rollAngleDeg = 0f,
            bool goldenSacred = true,
            Transform targetToHit = null,
            float hitRadius = 2.4f,
            Action<Vector3> onHitTarget = null,
            Vector3 swingTangent = default)
        {
            if (_crescents == null || _crescents.Length == 0) return;
            int idx = _crescentCursor % _crescents.Length;
            _crescentCursor++;

            CrescentWave cw = _crescents[idx];
            if (cw.tr == null) return;

            Vector3 dir = forwardDir.sqrMagnitude > 0.001f ? forwardDir.normalized : Vector3.forward;
            cw.vel = dir * speed;
            cw.elapsed = 0f;
            cw.duration = Mathf.Max(0.15f, duration);
            cw.widthScale = widthScale;
            cw.goldenSacred = goldenSacred;
            cw.hitDelivered = false;
            cw.targetCheck = targetToHit;
            cw.hitRadius = hitRadius;
            cw.onHitTarget = onHitTarget;
            cw.active = true;

            if (cw.mr != null)
            {
                Material mat = goldenSacred
                    ? (crescentGoldMaterial != null ? crescentGoldMaterial : infernoWaveMaterial)
                    : (crescentBloodMaterial != null ? crescentBloodMaterial : infernoWaveMaterial);
                if (mat != null) cw.mr.sharedMaterial = mat;
            }

            Quaternion rot;
            if (swingTangent.sqrMagnitude > 0.01f)
            {
                Vector3 projRight = Vector3.ProjectOnPlane(swingTangent, dir);
                if (projRight.sqrMagnitude > 0.002f)
                {
                    projRight.Normalize();
                    // Keep crescent up vector generally upward-facing while faithfully tilting to match the katana's real 3D swing plane
                    Vector3 planeUp = Vector3.Cross(dir, projRight).normalized;
                    if (Vector3.Dot(planeUp, Vector3.up) < 0f) planeUp = -planeUp;
                    rot = Quaternion.LookRotation(dir, planeUp);
                }
                else
                {
                    rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, rollAngleDeg);
                }
            }
            else
            {
                rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, rollAngleDeg);
            }

            cw.tr.SetPositionAndRotation(startPos, rot);
            cw.tr.localScale = new Vector3(widthScale, widthScale, widthScale);
            cw.tr.gameObject.SetActive(true);
            _crescents[idx] = cw;

            SpawnClashLight(startPos, goldenSacred ? new Color(1.0f, 0.84f, 0.32f) : new Color(1.0f, 0.12f, 0.09f), 9.0f, 6.4f, 0.16f);
        }

        public void SpawnTwinXBloodCrescent(
            Vector3 convergenceOrigin,
            Vector3 forwardDir,
            float speed = 25f,
            float duration = 0.56f,
            float widthScale = 1.28f,
            Transform targetToHit = null,
            float hitRadius = 3.0f,
            Action<Vector3> onHitTarget = null)
        {
            Vector3 dir = forwardDir.sqrMagnitude > 0.001f ? forwardDir.normalized : Vector3.forward;
            SpawnCrescentSlashWave(
                convergenceOrigin,
                dir,
                speed: speed,
                duration: duration,
                widthScale: widthScale,
                rollAngleDeg: -42f,
                goldenSacred: false,
                targetToHit: targetToHit,
                hitRadius: hitRadius,
                onHitTarget: onHitTarget);
            SpawnCrescentSlashWave(
                convergenceOrigin + dir * 0.14f,
                dir,
                speed: speed * 1.03f,
                duration: duration,
                widthScale: widthScale,
                rollAngleDeg: 42f,
                goldenSacred: false,
                targetToHit: null,
                hitRadius: hitRadius,
                onHitTarget: null);
        }

        // Elden ring jagged 3d red lightning bolts
        public void SpawnRedLightningBurst(Vector3 center, int boltCount = 6, float spreadRadius = 3.8f, float heightScale = 1.15f)
        {
            if (_bolts == null || _bolts.Length == 0) return;
            int preset = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.PresetIndex : 0;
            int n = preset == 0 ? Mathf.Max(3, boltCount - 2) : boltCount;

            if (AudioDirector.Instance != null)
                AudioDirector.Instance.PlayRedLightningAt(center);
            SpawnClashLight(center + Vector3.up * 1.8f, new Color(1.0f, 0.14f, 0.12f), 14.5f, 11.5f, 0.22f);

            for (int i = 0; i < n; i++)
            {
                int idx = _boltCursor % _bolts.Length;
                _boltCursor++;
                LightningBolt b = _bolts[idx];
                if (b.tr == null) continue;

                float ang = (i / (float)Mathf.Max(1, n)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.35f, 0.35f);
                float r = i == 0 ? 0.15f : UnityEngine.Random.Range(0.8f, spreadRadius);
                Vector3 pos = new Vector3(center.x + Mathf.Cos(ang) * r, 0.02f, center.z + Mathf.Sin(ang) * r);
                Quaternion tilt = Quaternion.Euler(UnityEngine.Random.Range(-16f, 16f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-16f, 16f));

                b.elapsed = 0f;
                b.duration = UnityEngine.Random.Range(0.20f, 0.34f);
                b.baseScaleY = heightScale * UnityEngine.Random.Range(0.85f, 1.30f);
                b.active = true;

                b.tr.SetPositionAndRotation(pos, tilt);
                b.tr.localScale = new Vector3(1.1f, b.baseScaleY, 1.1f);
                b.tr.gameObject.SetActive(true);
                _bolts[idx] = b;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            // 1. Tick 3D Shockwave Rings
            if (_waves != null)
            {
                for (int i = 0; i < _waves.Length; i++)
                {
                    if (!_waves[i].active) continue;
                    ActiveWave w = _waves[i];
                    w.elapsed += dt;
                    float u = Mathf.Clamp01(w.elapsed / w.duration);
                    float easeOut = 1f - Mathf.Pow(1f - u, 3f);
                    float rad = Mathf.Lerp(w.startRadius, w.endRadius, easeOut);
                    float h = Mathf.Lerp(0.28f, 0.04f, u) * w.heightScale;

                    w.tr.localScale = new Vector3(rad, h, rad);
                    w.tr.Rotate(0f, 95f * dt, 0f, Space.Self);

                    if (w.mr != null && _mpb != null)
                    {
                        float fade = (1f - u) * (1f - u);
                        w.mr.GetPropertyBlock(_mpb);
                        _mpb.SetColor(EdgeColorProp, new Color(w.tint.r * 0.48f, w.tint.g * 0.30f, w.tint.b * 0.18f, w.tint.a * fade));
                        _mpb.SetColor(CoreColorProp, new Color(w.tint.r, w.tint.g, w.tint.b, fade));
                        w.mr.SetPropertyBlock(_mpb);
                    }

                    if (u >= 1f)
                    {
                        w.active = false;
                        w.tr.gameObject.SetActive(false);
                    }
                    _waves[i] = w;
                }
            }

            // 2. Tick Bouncing 3D Stone Shrapnel
            if (_shrapnel != null)
            {
                for (int i = 0; i < _shrapnel.Length; i++)
                {
                    if (!_shrapnel[i].active) continue;
                    ShrapnelPiece p = _shrapnel[i];
                    p.life -= dt;
                    if (p.life <= 0f)
                    {
                        p.active = false;
                        p.tr.gameObject.SetActive(false);
                        _shrapnel[i] = p;
                        continue;
                    }

                    p.vel.y -= 22f * dt;
                    Vector3 pos = p.tr.position + p.vel * dt;
                    if (pos.y <= 0.045f)
                    {
                        pos.y = 0.045f;
                        if (p.bounces < 2 && Mathf.Abs(p.vel.y) > 1.1f)
                        {
                            p.vel.y = -p.vel.y * (p.bounces == 0 ? 0.42f : 0.24f);
                            p.vel.x *= 0.62f;
                            p.vel.z *= 0.62f;
                            p.angVel *= 0.58f;
                            p.bounces++;
                        }
                        else
                        {
                            p.vel.y = 0f;
                            p.vel.x = Mathf.Lerp(p.vel.x, 0f, 10f * dt);
                            p.vel.z = Mathf.Lerp(p.vel.z, 0f, 10f * dt);
                            p.angVel = Vector3.Lerp(p.angVel, Vector3.zero, 12f * dt);
                        }
                    }
                    p.tr.position = pos;
                    p.tr.Rotate(p.angVel * dt, Space.World);
                    _shrapnel[i] = p;
                }
            }

            // 3. Tick Transient Clash Point-Lights
            if (_lights != null)
            {
                for (int i = 0; i < _lights.Length; i++)
                {
                    if (!_lights[i].active) continue;
                    TransientLight tl = _lights[i];
                    tl.elapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(tl.elapsed / tl.duration);
                    float decay = (1f - u) * (1f - u);
                    tl.light.intensity = tl.peakIntensity * decay;
                    if (u >= 1f)
                    {
                        tl.active = false;
                        tl.light.gameObject.SetActive(false);
                    }
                    _lights[i] = tl;
                }
            }

            // 4. Tick Helical Crimson Vial Ribbon & 3D Vial Crush Shards / Liquid Cascade
            SimulateVialCrushStep(dt);
            if (_healSpiralRoot != null && _healSpiralRoot.gameObject.activeSelf)
            {
                _healTimer += dt;
                float u = Mathf.Clamp01(_healTimer / _healDuration);
                if (_healFollowTarget != null)
                    _healSpiralRoot.position = _healFollowTarget.position;
                _healSpiralRoot.Rotate(0f, 340f * dt, 0f, Space.Self);
                float yScale = Mathf.Lerp(0.42f, 1.05f, 1f - Mathf.Pow(1f - u, 2f));
                float rScale = Mathf.Lerp(0.68f, 0.96f, u);
                _healSpiralRoot.localScale = new Vector3(rScale, yScale, rScale);

                if (_healSpiralRenderer != null && _mpb != null)
                {
                    float fade = Mathf.Sin(u * Mathf.PI);
                    _healSpiralRenderer.GetPropertyBlock(_mpb);
                    _mpb.SetColor(CoreColorProp, new Color(3.8f, 0.06f, 0.12f, fade));
                    _mpb.SetColor(EdgeColorProp, new Color(1.75f, 0.01f, 0.04f, fade * 0.92f));
                    _healSpiralRenderer.SetPropertyBlock(_mpb);
                }

                if (u >= 1f)
                    _healSpiralRoot.gameObject.SetActive(false);
            }

            // 5. Tick 3D Tectonic Earth & Magma Spikes
            if (_spikes != null)
            {
                for (int i = 0; i < _spikes.Length; i++)
                {
                    if (!_spikes[i].active) continue;
                    TectonicSpike sp = _spikes[i];
                    if (sp.delay > 0f)
                    {
                        sp.delay -= dt;
                        if (sp.delay <= 0f)
                            sp.tr.gameObject.SetActive(true);
                        _spikes[i] = sp;
                        continue;
                    }

                    if (!sp.erupted)
                    {
                        sp.erupted = true;
                        if (CombatFeelDirector.Instance != null)
                        {
                            CombatFeelDirector.Instance.SpawnGroundDust(sp.groundPos, sp.fiery ? 12 : 8, leaveCrater: i % 2 == 0, craterSize: 2.2f, fieryMagma: sp.fiery);
                            if (sp.fiery) CombatFeelDirector.Instance.SpawnEmberBurst(sp.groundPos + Vector3.up * 0.35f, 10);
                        }
                        if (AudioDirector.Instance != null && i % 2 == 0)
                            AudioDirector.Instance.PlayEarthEruptionAt(sp.groundPos);
                        SpawnStoneShrapnel(sp.groundPos, 4, 0.95f);
                        sp.onEruptImpact?.Invoke(sp.groundPos);
                    }

                    sp.elapsed += dt;
                    const float riseDur = 0.11f;
                    const float sinkDur = 0.36f;
                    float totalDur = riseDur + sp.holdDuration + sinkDur;

                    if (sp.elapsed < riseDur)
                    {
                        float u = sp.elapsed / riseDur;
                        float pop = 1f - Mathf.Pow(1f - u, 3f);
                        sp.tr.position = sp.groundPos + Vector3.down * Mathf.Lerp(2.1f, 0.04f, pop);
                        sp.tr.localScale = Vector3.one * (sp.targetScale * Mathf.Lerp(0.45f, 1.0f, pop));
                    }
                    else if (sp.elapsed < riseDur + sp.holdDuration)
                    {
                        sp.tr.position = sp.groundPos + Vector3.down * 0.04f;
                        sp.tr.localScale = Vector3.one * sp.targetScale;
                    }
                    else if (sp.elapsed < totalDur)
                    {
                        float u = (sp.elapsed - riseDur - sp.holdDuration) / sinkDur;
                        sp.tr.position = sp.groundPos + Vector3.down * Mathf.Lerp(0.04f, 2.4f, u * u);
                    }
                    else
                    {
                        sp.active = false;
                        sp.tr.gameObject.SetActive(false);
                    }
                    _spikes[i] = sp;
                }
            }

            // 6. Tick 3D Crescent Slash-Wave Projectiles
            if (_crescents != null)
            {
                for (int i = 0; i < _crescents.Length; i++)
                {
                    if (!_crescents[i].active) continue;
                    CrescentWave cw = _crescents[i];
                    cw.elapsed += dt;
                    float u = Mathf.Clamp01(cw.elapsed / cw.duration);
                    cw.tr.position += cw.vel * dt;

                    float grow = Mathf.Lerp(0.82f, 1.38f, u) * cw.widthScale;
                    cw.tr.localScale = new Vector3(grow, Mathf.Lerp(0.95f, 1.15f, u) * cw.widthScale, grow);

                    if (!cw.hitDelivered && cw.targetCheck != null && cw.onHitTarget != null)
                    {
                        Vector3 d = cw.targetCheck.position - cw.tr.position;
                        d.y = 0f;
                        if (d.sqrMagnitude <= cw.hitRadius * cw.hitRadius)
                        {
                            cw.hitDelivered = true;
                            cw.onHitTarget.Invoke(cw.tr.position);
                        }
                    }

                    if (cw.mr != null && _mpb != null)
                    {
                        float fade = 1f - u * u;
                        cw.mr.GetPropertyBlock(_mpb);
                        if (cw.goldenSacred)
                        {
                            _mpb.SetColor(CoreColorProp, new Color(5.4f, 4.1f, 1.35f, fade));
                            _mpb.SetColor(EdgeColorProp, new Color(2.8f, 1.45f, 0.22f, fade * 0.92f));
                        }
                        else
                        {
                            _mpb.SetColor(CoreColorProp, new Color(5.4f, 0.055f, 0.045f, fade));
                            _mpb.SetColor(EdgeColorProp, new Color(1.65f, 0.012f, 0.025f, fade * 0.96f));
                        }
                        cw.mr.SetPropertyBlock(_mpb);
                    }

                    if (u >= 1f || new Vector2(cw.tr.position.x, cw.tr.position.z).magnitude > 30.5f)
                    {
                        cw.active = false;
                        cw.tr.gameObject.SetActive(false);
                    }
                    _crescents[i] = cw;
                }
            }

            // 7. Tick 3D Jagged Ancient Red Lightning Bolts
            if (_bolts != null)
            {
                for (int i = 0; i < _bolts.Length; i++)
                {
                    if (!_bolts[i].active) continue;
                    LightningBolt b = _bolts[i];
                    b.elapsed += dt;
                    float u = Mathf.Clamp01(b.elapsed / b.duration);
                    // Rapid high-voltage strobe + razor decay
                    float strobe = 0.65f + 0.35f * Mathf.Sin(b.elapsed * 95f);
                    float fade = (1f - u) * strobe;
                    float widthPulse = Mathf.Lerp(1.35f, 0.25f, u);
                    b.tr.localScale = new Vector3(widthPulse, b.baseScaleY, widthPulse);

                    if (b.mr != null && _mpb != null)
                    {
                        b.mr.GetPropertyBlock(_mpb);
                        _mpb.SetColor(CoreColorProp, new Color(6.8f, 0.65f, 0.22f, fade));
                        _mpb.SetColor(EdgeColorProp, new Color(3.2f, 0.05f, 0.08f, fade * 0.95f));
                        b.mr.SetPropertyBlock(_mpb);
                    }

                    if (u >= 1f)
                    {
                        b.active = false;
                        b.tr.gameObject.SetActive(false);
                    }
                    _bolts[i] = b;
                }
            }

            // 8. Tick Golden Ground Telegraphs
            if (_telegraphs != null)
            {
                for (int i = 0; i < _telegraphs.Length; i++)
                {
                    if (!_telegraphs[i].active) continue;
                    TelegraphDecal td = _telegraphs[i];
                    td.elapsed += dt;
                    float u = Mathf.Clamp01(td.elapsed / td.duration);
                    float pulse = Mathf.Sin(u * Mathf.PI) * (0.65f + 0.35f * Mathf.Sin(td.elapsed * 22f));
                    if (td.mr != null && _mpb != null)
                    {
                        td.mr.GetPropertyBlock(_mpb);
                        _mpb.SetColor(CoreColorProp, new Color(2.8f, 2.2f, 0.85f, pulse * 0.72f));
                        _mpb.SetColor(EdgeColorProp, new Color(1.4f, 0.95f, 0.25f, pulse * 0.55f));
                        td.mr.SetPropertyBlock(_mpb);
                    }
                    if (u >= 1f)
                    {
                        td.active = false;
                        td.tr.gameObject.SetActive(false);
                    }
                    _telegraphs[i] = td;
                }
            }
        }

        private static Mesh BuildChargeLaneMesh()
        {
            Vector3[] verts =
            {
                new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f),
                new Vector3(-0.5f, 0f, 1f), new Vector3(0.5f, 0f, 1f)
            };
            Vector2[] uvs =
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 1f), new Vector2(1f, 1f)
            };
            Color[] cols =
            {
                new Color(1f, 1f, 1f, 0.85f), new Color(1f, 1f, 1f, 0.85f),
                new Color(1f, 1f, 1f, 0.15f), new Color(1f, 1f, 1f, 0.15f)
            };
            int[] tris = { 0, 2, 1, 1, 2, 3 };
            Mesh m = new Mesh { name = "ProceduralChargeLane" };
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        // Procedural 3d mesh generators
        private static Mesh BuildBeveledShockwaveRingMesh(int segs)
        {
            int ringVerts = segs + 1;
            Vector3[] verts = new Vector3[ringVerts * 3];
            Vector2[] uvs = new Vector2[ringVerts * 3];
            Color[] cols = new Color[ringVerts * 3];
            int[] tris = new int[segs * 12];

            float[] radii = { 0.42f, 0.90f, 1.00f };
            float[] heights = { 0.0f, 0.36f, 0.02f };
            float[] vCoord = { 0.0f, 0.78f, 1.0f };
            float[] alphas = { 0.0f, 1.0f, 0.15f };

            for (int r = 0; r < 3; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * ringVerts + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * radii[r], heights[r], Mathf.Sin(ang) * radii[r]);
                    uvs[idx] = new Vector2(u * 2f, vCoord[r]);
                    cols[idx] = new Color(1f, 1f, 1f, alphas[r]);
                }
            }

            int ti = 0;
            for (int r = 0; r < 2; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * ringVerts + s;
                    int b = a + 1;
                    int c = (r + 1) * ringVerts + s;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            Mesh m = new Mesh { name = "ProceduralShockwaveRing" };
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildCrescentBladeWaveMesh(int segs, float spanWidth, float chordDepth)
        {
            // Volumetric 3-plane swept 3D V-wedge crescent blade wave:
            // All 3 planes converge onto ONE razor-sharp cutting edge (lead.y = 0) while the trailing wake fans into 3D depth (zero triple-line split!)
            const int planes = 3;
            int vPerPlane = (segs + 1) * 2;
            Vector3[] verts = new Vector3[planes * vPerPlane];
            Vector2[] uvs = new Vector2[planes * vPerPlane];
            Color[] cols = new Color[planes * vPerPlane];
            int[] tris = new int[planes * segs * 6];

            float[] planeTrailY = { 0f, 0.15f, -0.15f };
            float[] planeDepthMul = { 1.0f, 0.72f, 0.72f };
            float[] planeAlphaMul = { 1.0f, 0.68f, 0.68f };

            int ti = 0;
            for (int p = 0; p < planes; p++)
            {
                int vBase = p * vPerPlane;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float ang = (u - 0.5f) * 2.35f;
                    float taper = Mathf.Sin(u * Mathf.PI);

                    Vector3 lead = new Vector3(Mathf.Sin(ang) * (spanWidth * 0.5f), 0f, Mathf.Cos(ang) * (spanWidth * 0.36f));
                    Vector3 trail = lead - new Vector3(0f, -planeTrailY[p] * taper, chordDepth * planeDepthMul[p] * (0.24f + 0.76f * taper));

                    verts[vBase + i * 2] = trail;
                    verts[vBase + i * 2 + 1] = lead;
                    uvs[vBase + i * 2] = new Vector2(u, 0f);
                    uvs[vBase + i * 2 + 1] = new Vector2(u, 1f);
                    cols[vBase + i * 2] = new Color(1f, 1f, 1f, 0f);
                    cols[vBase + i * 2 + 1] = new Color(1f, 1f, 1f, taper * planeAlphaMul[p]);
                }

                for (int i = 0; i < segs; i++)
                {
                    int a = vBase + i * 2, b = a + 1, c = a + 2, d = a + 3;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }

            Mesh m = new Mesh { name = "ProceduralCrescentWave3D" };
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildJaggedLightningBoltMesh(int steps, float height, float halfWidth)
        {
            // Crossed perpendicular jagged 3D lightning bolt ribbons so it looks volumetric from every camera angle!
            int planes = 2;
            int vPerPlane = (steps + 1) * 2;
            Vector3[] verts = new Vector3[planes * vPerPlane];
            Vector2[] uvs = new Vector2[planes * vPerPlane];
            Color[] cols = new Color[planes * vPerPlane];
            int[] tris = new int[planes * steps * 6];

            Vector3[] spine = new Vector3[steps + 1];
            float[] offsetsX = { 0f, 0.22f, -0.18f, 0.31f, -0.26f, 0.19f, -0.34f, 0.14f, -0.22f, 0.28f, -0.15f, 0.24f, -0.19f, 0.12f, -0.08f, 0.04f, 0f };
            float[] offsetsZ = { 0f, -0.16f, 0.25f, -0.14f, 0.29f, -0.22f, 0.18f, -0.28f, 0.15f, -0.19f, 0.24f, -0.12f, 0.16f, -0.11f, 0.07f, -0.03f, 0f };
            for (int s = 0; s <= steps; s++)
            {
                float v = s / (float)steps;
                spine[s] = new Vector3(offsetsX[s % offsetsX.Length], v * height, offsetsZ[s % offsetsZ.Length]);
            }

            int ti = 0;
            for (int p = 0; p < planes; p++)
            {
                Vector3 side = p == 0 ? Vector3.right : Vector3.forward;
                int baseV = p * vPerPlane;
                for (int s = 0; s <= steps; s++)
                {
                    float v = s / (float)steps;
                    float w = halfWidth * (1f - 0.65f * v);
                    verts[baseV + s * 2] = spine[s] - side * w;
                    verts[baseV + s * 2 + 1] = spine[s] + side * w;
                    uvs[baseV + s * 2] = new Vector2(0f, 0.92f);
                    uvs[baseV + s * 2 + 1] = new Vector2(1f, 0.92f);
                    float a = 1f - 0.35f * v;
                    cols[baseV + s * 2] = new Color(1f, 1f, 1f, a);
                    cols[baseV + s * 2 + 1] = new Color(1f, 1f, 1f, a);

                    if (s < steps)
                    {
                        int i0 = baseV + s * 2;
                        tris[ti++] = i0; tris[ti++] = i0 + 2; tris[ti++] = i0 + 1;
                        tris[ti++] = i0 + 1; tris[ti++] = i0 + 2; tris[ti++] = i0 + 3;
                    }
                }
            }

            Mesh m = new Mesh { name = "ProceduralRedLightningBolt" };
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildFallbackCrystalSpikeMesh()
        {
            Vector3[] v =
            {
                new Vector3(0f, 2.3f, 0.25f),
                new Vector3(-0.42f, 0f, -0.35f),
                new Vector3(0.42f, 0f, -0.35f),
                new Vector3(0.46f, 0f, 0.35f),
                new Vector3(-0.46f, 0f, 0.35f)
            };
            int[] t = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4 };
            Mesh m = new Mesh { name = "FallbackSpike" };
            m.vertices = v;
            m.triangles = t;
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildDoubleHelixRibbonMesh(int steps, float height, float radius, float ribbonWidth)
        {
            int strands = 2;
            int vertsPerStrand = (steps + 1) * 2;
            Vector3[] verts = new Vector3[strands * vertsPerStrand];
            Vector2[] uvs = new Vector2[strands * vertsPerStrand];
            Color[] cols = new Color[strands * vertsPerStrand];
            int[] tris = new int[strands * steps * 6];

            int ti = 0;
            for (int st = 0; st < strands; st++)
            {
                float phaseOffset = st * Mathf.PI;
                int vBase = st * vertsPerStrand;
                for (int s = 0; s <= steps; s++)
                {
                    float u = s / (float)steps;
                    float ang = u * Mathf.PI * 3.6f + phaseOffset;
                    float r = radius * Mathf.Lerp(1.08f, 0.58f, u);
                    float y = u * height + 0.08f;
                    Vector3 center = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                    Vector3 radial = new Vector3(Mathf.Cos(ang), 0.35f, Mathf.Sin(ang)).normalized;

                    float w = ribbonWidth * Mathf.Sin(u * Mathf.PI);
                    verts[vBase + s * 2] = center - radial * w;
                    verts[vBase + s * 2 + 1] = center + radial * w;
                    uvs[vBase + s * 2] = new Vector2(u * 2f, 0.15f);
                    uvs[vBase + s * 2 + 1] = new Vector2(u * 2f, 0.92f);
                    float alpha = Mathf.Sin(u * Mathf.PI);
                    cols[vBase + s * 2] = new Color(1f, 1f, 1f, alpha * 0.4f);
                    cols[vBase + s * 2 + 1] = new Color(1f, 1f, 1f, alpha);

                    if (s < steps)
                    {
                        int a = vBase + s * 2;
                        int b = a + 1;
                        int c = a + 2;
                        int d = a + 3;
                        tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                        tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                    }
                }
            }

            Mesh m = new Mesh { name = "ProceduralCrimsonHealHelix" };
            m.vertices = verts;
            m.uv = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildSharpGlassShardMesh()
        {
            // Thin angular jagged glass crystal splinter (triangular bevel wedge, unmistakable broken glass!)
            Vector3[] raw =
            {
                new Vector3( 0.00f,  0.14f,  1.00f), // Sharp front needle tip
                new Vector3(-0.68f,  0.10f, -0.42f), // Jagged left corner
                new Vector3( 0.56f,  0.12f, -0.68f), // Jagged right corner
                new Vector3( 0.06f, -0.14f,  0.88f), // Lower beveled tip
                new Vector3(-0.62f, -0.12f, -0.46f), // Lower left
                new Vector3( 0.52f, -0.10f, -0.64f)  // Lower right
            };
            int[,] faces =
            {
                { 0, 2, 1 }, // Top glass facet
                { 3, 4, 5 }, // Bottom glass facet
                { 0, 1, 4 }, { 0, 4, 3 }, // Left sharp edge
                { 0, 3, 5 }, { 0, 5, 2 }, // Right sharp edge
                { 1, 2, 5 }, { 1, 5, 4 }  // Fractured back edge
            };

            Vector3[] verts = new Vector3[24];
            Vector3[] norms = new Vector3[24];
            Vector2[] uvs = new Vector2[24];
            int[] tris = new int[24];
            for (int f = 0; f < 8; f++)
            {
                Vector3 a = raw[faces[f, 0]];
                Vector3 b = raw[faces[f, 1]];
                Vector3 c = raw[faces[f, 2]];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int vi = f * 3;
                verts[vi] = a; verts[vi + 1] = b; verts[vi + 2] = c;
                norms[vi] = n; norms[vi + 1] = n; norms[vi + 2] = n;
                uvs[vi] = Vector2.zero; uvs[vi + 1] = Vector2.right; uvs[vi + 2] = Vector2.up;
                tris[vi] = vi; tris[vi + 1] = vi + 1; tris[vi + 2] = vi + 2;
            }
            Mesh m = new Mesh { name = "ProceduralSharpGlassShard" };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildLiquidDropletMesh()
        {
            // Sleek stretched teardrop oriented along +Z (rounded head at +Z, tapered liquid trail at -Z)
            Vector3[] raw =
            {
                new Vector3( 0.00f,  0.00f,  0.55f), // Rounded liquid head
                new Vector3( 0.00f,  0.00f, -1.00f), // Tapered falling streak tail
                new Vector3( 0.42f,  0.00f,  0.18f),
                new Vector3( 0.00f,  0.42f,  0.18f),
                new Vector3(-0.42f,  0.00f,  0.18f),
                new Vector3( 0.00f, -0.42f,  0.18f)
            };
            int[,] faces =
            {
                { 0, 3, 2 }, { 0, 4, 3 }, { 0, 5, 4 }, { 0, 2, 5 },
                { 1, 2, 3 }, { 1, 3, 4 }, { 1, 4, 5 }, { 1, 5, 2 }
            };
            Vector3[] verts = new Vector3[24];
            Vector3[] norms = new Vector3[24];
            Vector2[] uvs = new Vector2[24];
            int[] tris = new int[24];
            for (int f = 0; f < 8; f++)
            {
                Vector3 a = raw[faces[f, 0]];
                Vector3 b = raw[faces[f, 1]];
                Vector3 c = raw[faces[f, 2]];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int vi = f * 3;
                verts[vi] = a; verts[vi + 1] = b; verts[vi + 2] = c;
                norms[vi] = n; norms[vi + 1] = n; norms[vi + 2] = n;
                uvs[vi] = Vector2.zero; uvs[vi + 1] = Vector2.right; uvs[vi + 2] = Vector2.up;
                tris[vi] = vi; tris[vi + 1] = vi + 1; tris[vi + 2] = vi + 2;
            }
            Mesh m = new Mesh { name = "ProceduralCrimsonDroplet" };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildJaggedRockShardMesh()
        {
            Vector3[] raw =
            {
                new Vector3( 0.00f,  0.85f,  0.10f),
                new Vector3( 0.05f, -0.78f, -0.08f),
                new Vector3( 0.92f,  0.08f,  0.15f),
                new Vector3(-0.88f, -0.12f,  0.12f),
                new Vector3( 0.12f,  0.14f,  0.95f),
                new Vector3(-0.15f, -0.08f, -0.90f)
            };
            int[,] faces =
            {
                { 0, 4, 2 }, { 0, 2, 5 }, { 0, 5, 3 }, { 0, 3, 4 },
                { 1, 2, 4 }, { 1, 5, 2 }, { 1, 3, 5 }, { 1, 4, 3 }
            };

            Vector3[] verts = new Vector3[24];
            Vector3[] norms = new Vector3[24];
            Vector2[] uvs = new Vector2[24];
            int[] tris = new int[24];

            for (int f = 0; f < 8; f++)
            {
                Vector3 a = raw[faces[f, 0]];
                Vector3 b = raw[faces[f, 1]];
                Vector3 c = raw[faces[f, 2]];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int vi = f * 3;
                verts[vi] = a; verts[vi + 1] = b; verts[vi + 2] = c;
                norms[vi] = n; norms[vi + 1] = n; norms[vi + 2] = n;
                uvs[vi] = new Vector2(0f, 0f);
                uvs[vi + 1] = new Vector2(1f, 0f);
                uvs[vi + 2] = new Vector2(0.5f, 1f);
                tris[vi] = vi; tris[vi + 1] = vi + 1; tris[vi + 2] = vi + 2;
            }

            Mesh m = new Mesh { name = "ProceduralRockShard" };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }
    }
}
