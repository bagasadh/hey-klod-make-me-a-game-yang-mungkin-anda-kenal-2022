using System.Collections.Generic;
using Colosseum.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Colosseum.Environment
{
    /// <summary>
    /// Post-victory golden Site of Grace landmark summoned after Asterion falls.
    /// Procedural gnarled charred roots, feathery crossed golden grace flame, vertical guidance wisp,
    /// soft ember motes, warm point light, and spatial harmonic shimmer.
    /// </summary>
    public class ArenaSiteOfGrace : MonoBehaviour
    {
        private GameObject _visualRoot;
        private Transform _flameCluster;
        private Transform _guidanceRay;
        private Light _graceLight;
        private ParticleSystem _motesPs;
        private AudioSource _humAudio;
        private bool _active;
        private float _revealBlend;
        private float _restPulseTimer;
        private readonly List<Object> _ownedRuntimeAssets = new List<Object>();

        public bool IsGraceActive => _active;

        private T TrackAsset<T>(T asset) where T : Object
        {
            if (asset != null) _ownedRuntimeAssets.Add(asset);
            return asset;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedRuntimeAssets.Count; i++)
                SafeDestroy(_ownedRuntimeAssets[i]);
            _ownedRuntimeAssets.Clear();
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void Awake()
        {
            BuildVisuals();
            SetGraceActive(false);
        }

        private void BuildVisuals()
        {
            if (_visualRoot != null) return;

            _visualRoot = new GameObject("GraceVisualRoot");
            _visualRoot.transform.SetParent(transform, false);

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");

            // 1. Gnarled charred dark-root cradle embedded directly in arena sand (NO primitive disc!)
            GameObject rootsGo = new GameObject("GraceCharredRoots");
            rootsGo.transform.SetParent(_visualRoot.transform, false);
            rootsGo.AddComponent<MeshFilter>().sharedMesh = TrackAsset(BuildCharredRootsMesh());
            MeshRenderer rootsMr = rootsGo.AddComponent<MeshRenderer>();
            Material rootsMat = TrackAsset(new Material(litShader));
            rootsMat.SetColor("_BaseColor", new Color(0.11f, 0.095f, 0.085f, 1f));
            rootsMat.SetFloat("_Smoothness", 0.14f);
            rootsMr.sharedMaterial = rootsMat;
            rootsMr.shadowCastingMode = ShadowCastingMode.On;
            rootsMr.receiveShadows = true;

            // 2. Feathery crossed golden Site of Grace flame ribbons + 4-pointed star core
            Texture2D flameTex = TrackAsset(BuildGraceFlameTexture());
            Texture2D sparkTex = TrackAsset(BuildSoftRadialSparkTexture());

            Material flameMat = TrackAsset(new Material(particleShader));
            flameMat.SetTexture("_BaseMap", flameTex);
            flameMat.SetColor("_BaseColor", new Color(2.35f, 1.78f, 0.56f, 0.96f));
            flameMat.SetFloat("_Surface", 1f);
            flameMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            flameMat.SetInt("_DstBlend", (int)BlendMode.One);
            flameMat.SetInt("_ZWrite", 0);
            flameMat.SetInt("_Cull", (int)CullMode.Off);
            flameMat.renderQueue = 3065;

            GameObject clusterGo = new GameObject("GraceFlameCluster");
            clusterGo.transform.SetParent(_visualRoot.transform, false);
            clusterGo.transform.localPosition = new Vector3(0f, 0.86f, 0f);
            _flameCluster = clusterGo.transform;

            Mesh quadMesh = TrackAsset(BuildDoubleSidedQuad());
            float[] yAngles = { 0f, 60f, 120f };
            for (int i = 0; i < yAngles.Length; i++)
            {
                GameObject blade = new GameObject($"GraceFlameRibbon_{i}");
                blade.transform.SetParent(_flameCluster, false);
                blade.transform.localRotation = Quaternion.Euler(0f, yAngles[i], (i - 1) * 6f);
                blade.transform.localScale = new Vector3(0.72f, 1.32f, 1f);
                blade.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                MeshRenderer mr = blade.AddComponent<MeshRenderer>();
                mr.sharedMaterial = flameMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // Soft warm ambient halo star behind the flame core
            Material haloMat = TrackAsset(new Material(particleShader));
            haloMat.SetTexture("_BaseMap", sparkTex);
            haloMat.SetColor("_BaseColor", new Color(1.55f, 1.12f, 0.34f, 0.45f));
            haloMat.SetFloat("_Surface", 1f);
            haloMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            haloMat.SetInt("_DstBlend", (int)BlendMode.One);
            haloMat.SetInt("_ZWrite", 0);
            haloMat.SetInt("_Cull", (int)CullMode.Off);
            haloMat.renderQueue = 3060;

            for (int i = 0; i < 2; i++)
            {
                GameObject glow = new GameObject($"GraceSoftGlow_{i}");
                glow.transform.SetParent(_flameCluster, false);
                glow.transform.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
                glow.transform.localScale = new Vector3(1.45f, 1.65f, 1f);
                glow.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                MeshRenderer gmr = glow.AddComponent<MeshRenderer>();
                gmr.sharedMaterial = haloMat;
                gmr.shadowCastingMode = ShadowCastingMode.Off;
                gmr.receiveShadows = false;
            }

            // Delicate vertical golden Grace guidance wisp drifting softly upward
            GameObject rayGo = new GameObject("GraceGuidanceThread");
            rayGo.transform.SetParent(_visualRoot.transform, false);
            rayGo.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            _guidanceRay = rayGo.transform;

            Material rayMat = TrackAsset(new Material(particleShader));
            rayMat.SetTexture("_BaseMap", flameTex);
            rayMat.SetColor("_BaseColor", new Color(1.35f, 1.02f, 0.34f, 0.24f));
            rayMat.SetFloat("_Surface", 1f);
            rayMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            rayMat.SetInt("_DstBlend", (int)BlendMode.One);
            rayMat.SetInt("_ZWrite", 0);
            rayMat.SetInt("_Cull", (int)CullMode.Off);
            rayMat.renderQueue = 3055;

            for (int i = 0; i < 2; i++)
            {
                GameObject rCard = new GameObject($"GuidanceWisp_{i}");
                rCard.transform.SetParent(_guidanceRay, false);
                rCard.transform.localRotation = Quaternion.Euler(0f, i * 90f + 30f, 0f);
                rCard.transform.localScale = new Vector3(0.42f, 2.75f, 1f);
                rCard.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                MeshRenderer rmr = rCard.AddComponent<MeshRenderer>();
                rmr.sharedMaterial = rayMat;
                rmr.shadowCastingMode = ShadowCastingMode.Off;
                rmr.receiveShadows = false;
            }

            // 3. Warm golden Grace point light
            GameObject lightGo = new GameObject("GraceLight");
            lightGo.transform.SetParent(_visualRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            _graceLight = lightGo.AddComponent<Light>();
            _graceLight.type = LightType.Point;
            _graceLight.color = new Color(1.0f, 0.80f, 0.34f);
            _graceLight.intensity = 0f;
            _graceLight.range = 14.0f;
            _graceLight.shadows = LightShadows.None;

            // 4. Rising soft golden ember motes
            GameObject psGo = new GameObject("GraceMotesPs");
            psGo.transform.SetParent(_visualRoot.transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            _motesPs = psGo.AddComponent<ParticleSystem>();
            var main = _motesPs.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.42f, 1.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.92f, 0.56f, 0.92f),
                new Color(1.0f, 0.72f, 0.20f, 0.78f));
            main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = _motesPs.emission;
            em.rateOverTime = 22f;

            var shape = _motesPs.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.26f;
            shape.angle = 14f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colLife = _motesPs.colorOverLifetime;
            colLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1.0f, 0.94f, 0.65f), 0f), new GradientColorKey(new Color(1.0f, 0.74f, 0.22f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.22f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(g);

            var psRend = psGo.GetComponent<ParticleSystemRenderer>();
            Material pMat = TrackAsset(new Material(particleShader));
            pMat.SetTexture("_BaseMap", sparkTex);
            pMat.SetColor("_BaseColor", new Color(1.8f, 1.38f, 0.44f, 0.90f));
            pMat.SetFloat("_Surface", 1f);
            pMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            pMat.SetInt("_DstBlend", (int)BlendMode.One);
            pMat.SetInt("_ZWrite", 0);
            pMat.renderQueue = 3070;
            psRend.sharedMaterial = pMat;

            // 5. Spatial ethereal golden shimmer loop
            _humAudio = gameObject.AddComponent<AudioSource>();
            _humAudio.loop = true;
            _humAudio.playOnAwake = false;
            _humAudio.spatialBlend = 1.0f;
            _humAudio.rolloffMode = AudioRolloffMode.Linear;
            _humAudio.minDistance = 2.0f;
            _humAudio.maxDistance = 15.0f;
            _humAudio.dopplerLevel = 0f;
            _humAudio.volume = 0f;
        }

        private static Mesh BuildDoubleSidedQuad()
        {
            Mesh m = new Mesh { name = "GraceQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildCharredRootsMesh()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int rootCount = 6;
            const int rings = 6;
            const int sides = 5;

            for (int r = 0; r < rootCount; r++)
            {
                float baseAng = (r / (float)rootCount) * Mathf.PI * 2f + (r % 2) * 0.24f;
                int rootStart = verts.Count;
                for (int k = 0; k < rings; k++)
                {
                    float u = k / (float)(rings - 1);
                    float ang = baseAng + u * 0.85f * (r % 2 == 0 ? 1f : -1f);
                    float radOut = Mathf.Lerp(0.46f, 0.06f, Mathf.Pow(u, 0.78f));
                    float y = Mathf.Lerp(-0.04f, 0.34f + (r % 3) * 0.05f, Mathf.Pow(u, 1.35f));
                    Vector3 center = new Vector3(Mathf.Cos(ang) * radOut, y, Mathf.Sin(ang) * radOut);
                    Vector3 tangent = new Vector3(-Mathf.Cos(ang) * 0.6f, 0.75f, -Mathf.Sin(ang) * 0.6f).normalized;
                    Vector3 sideA = Vector3.Cross(tangent, Vector3.up).normalized;
                    if (sideA.sqrMagnitude < 0.01f) sideA = Vector3.right;
                    Vector3 sideB = Vector3.Cross(tangent, sideA).normalized;
                    float tubeR = Mathf.Lerp(0.055f, 0.012f, u);

                    for (int s = 0; s < sides; s++)
                    {
                        float sa = (s / (float)sides) * Mathf.PI * 2f;
                        verts.Add(center + (sideA * Mathf.Cos(sa) + sideB * Mathf.Sin(sa)) * tubeR);
                    }
                }
                for (int k = 0; k < rings - 1; k++)
                {
                    int row0 = rootStart + k * sides;
                    int row1 = rootStart + (k + 1) * sides;
                    for (int s = 0; s < sides; s++)
                    {
                        int ns = (s + 1) % sides;
                        tris.Add(row0 + s); tris.Add(row1 + s); tris.Add(row1 + ns);
                        tris.Add(row0 + s); tris.Add(row1 + ns); tris.Add(row0 + ns);
                    }
                }
            }

            Mesh m = new Mesh { name = "GraceCharredRootsMesh" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }

        private static Texture2D BuildGraceFlameTexture()
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = (x / (float)(size - 1)) * 2f - 1f;
                    // Twisted golden Site of Grace S-wave flame silhouette + subtle 4-point star flare at center
                    float sway = Mathf.Sin(v * Mathf.PI * 2.4f) * 0.14f * Mathf.Sin(v * Mathf.PI);
                    float width = Mathf.Sin(Mathf.Pow(v, 0.72f) * Mathf.PI) * 0.42f + 0.04f;
                    float dFlame = Mathf.Abs(u - sway) / Mathf.Max(0.04f, width);
                    float flameCore = Mathf.Exp(-dFlame * dFlame * 2.6f) * Mathf.Sin(v * Mathf.PI);

                    // Feathery 4-pointed Elden Ring grace star centered at v = 0.44
                    float dy = (v - 0.44f) * 2.1f;
                    float dx = u * 1.45f;
                    float starH = Mathf.Exp(-(dy * dy * 28f + dx * dx * 3.8f));
                    float starV = Mathf.Exp(-(dx * dx * 32f + dy * dy * 2.2f));
                    float radialHalo = Mathf.Exp(-(dx * dx + dy * dy) * 3.6f) * 0.55f;

                    float alpha = Mathf.Clamp01(flameCore * 0.88f + starH * 0.65f + starV * 0.75f + radialHalo);
                    // Edge feather to zero on all 4 borders so zero card outline ever shows
                    float border = Mathf.Clamp01(Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y)) / 10f);
                    alpha *= border;

                    Color c = Color.Lerp(new Color(0.95f, 0.62f, 0.14f, 1f), new Color(1.0f, 0.96f, 0.76f, 1f), Mathf.Clamp01(alpha * 1.15f));
                    c.a = alpha;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildSoftRadialSparkTexture()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (float)(size - 1)) * 2f - 1f;
                    float r2 = dx * dx + dy * dy;
                    float a = Mathf.Clamp01(Mathf.Exp(-r2 * 4.5f) * Mathf.Clamp01(1f - r2));
                    px[y * size + x] = new Color(1f, 0.90f, 0.58f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        public void SetGraceActive(bool active, bool summonBurst = false)
        {
            BuildVisuals();
            _active = active;
            if (_visualRoot != null)
                _visualRoot.SetActive(active);

            if (active)
            {
                _revealBlend = summonBurst ? 0.05f : 1f;
                if (_graceLight != null) _graceLight.intensity = 6.8f * _revealBlend;
                if (_flameCluster != null)
                {
                    _flameCluster.localPosition = new Vector3(0f, 0.86f, 0f);
                    _flameCluster.localScale = Vector3.one * _revealBlend;
                }
                if (_guidanceRay != null)
                    _guidanceRay.localScale = Vector3.one * _revealBlend;
                if (_motesPs != null)
                {
                    _motesPs.Play(true);
                    if (summonBurst) _motesPs.Emit(32);
                }
                if (summonBurst)
                    _restPulseTimer = 1.0f;
            }
            else
            {
                _revealBlend = 0f;
                _restPulseTimer = 0f;
                if (_graceLight != null) _graceLight.intensity = 0f;
                if (_motesPs != null) _motesPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (_humAudio != null && _humAudio.isPlaying) _humAudio.Stop();
            }
        }

        public void TriggerRestPulse()
        {
            _restPulseTimer = 1.2f;
            if (_motesPs != null) _motesPs.Emit(44);
        }

        private void Update()
        {
            if (!_active) return;

            float dt = Time.deltaTime;
            _revealBlend = Mathf.MoveTowards(_revealBlend, 1f, dt * 0.85f);
            if (_restPulseTimer > 0f)
                _restPulseTimer = Mathf.Max(0f, _restPulseTimer - dt);

            float t = Time.time;
            float shimmer = 0.90f + 0.10f * Mathf.Sin(t * 3.4f) + 0.06f * Mathf.Cos(t * 7.1f);
            float pulseBoost = 1f + _restPulseTimer * 1.35f;

            if (_flameCluster != null)
            {
                float hoverY = 0.86f + Mathf.Sin(t * 2.1f) * 0.055f;
                _flameCluster.localPosition = new Vector3(0f, hoverY, 0f);
                _flameCluster.localRotation = Quaternion.Euler(0f, t * 28f, Mathf.Sin(t * 1.7f) * 4f);
                float s = _revealBlend * shimmer;
                _flameCluster.localScale = new Vector3(s, s * pulseBoost, s);
            }
            if (_guidanceRay != null)
            {
                _guidanceRay.localRotation = Quaternion.Euler(0f, -t * 14f, 0f);
                float rs = _revealBlend * (0.94f + 0.08f * shimmer);
                _guidanceRay.localScale = new Vector3(rs, rs * (1f + _restPulseTimer * 0.55f), rs);
            }
            if (_graceLight != null)
            {
                _graceLight.intensity = 6.8f * _revealBlend * shimmer * pulseBoost;
            }

            if (_humAudio != null && AudioDirector.Instance != null)
            {
                if (_humAudio.clip == null && AudioDirector.Instance.GraceHumLoopClip != null)
                    _humAudio.clip = AudioDirector.Instance.GraceHumLoopClip;
                bool paused = Time.timeScale < 0.05f || AudioDirector.Instance.IsPausedAudio;
                float targetVol = paused ? 0f : AudioDirector.Instance.SfxVolume * 0.34f * _revealBlend;
                _humAudio.volume = Mathf.MoveTowards(_humAudio.volume, targetVol, 1.2f * Time.unscaledDeltaTime);
                if (!paused && _humAudio.clip != null && !_humAudio.isPlaying)
                    _humAudio.Play();
            }
        }
    }
}
