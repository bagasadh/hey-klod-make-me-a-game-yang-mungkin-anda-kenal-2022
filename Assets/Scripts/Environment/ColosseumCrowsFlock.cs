using Colosseum.Combat;
using Colosseum.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Colosseum.Environment
{
    public class ColosseumCrowsFlock : MonoBehaviour
    {
        [SerializeField] private Material crowDarkMaterial;
        [SerializeField] private int crowCount = 16;
        [SerializeField] private float orbitRadius = 46f;
        [SerializeField] private float baseAltitude = 26f;

        private Transform[] _crows;
        private Transform[] _leftWings;
        private Transform[] _rightWings;
        private Vector2[] _orbitCenters;
        private float[] _angles;
        private float[] _radii;
        private float[] _heights;
        private float[] _speeds;
        private float[] _flapOffsets;
        private float _nextCawTimer;
        private ColosseumMatchManager _matchManager;
        private Mesh _wingMesh;
        private Mesh _bodyMesh;

        private void Awake()
        {
            _wingMesh = BuildWingTriangleMesh();
            _bodyMesh = BuildCrowBodyMesh();
            Mesh wingMesh = _wingMesh;
            Mesh bodyMesh = _bodyMesh;
            _crows = new Transform[crowCount];
            _leftWings = new Transform[crowCount];
            _rightWings = new Transform[crowCount];
            _orbitCenters = new Vector2[crowCount];
            _angles = new float[crowCount];
            _radii = new float[crowCount];
            _heights = new float[crowCount];
            _speeds = new float[crowCount];
            _flapOffsets = new float[crowCount];

            for (int i = 0; i < crowCount; i++)
            {
                GameObject root = new GameObject($"ColosseumCrow_{i:00}");
                root.transform.SetParent(transform, false);

                GameObject body = new GameObject("Body");
                body.transform.SetParent(root.transform, false);
                body.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
                MeshRenderer bmr = body.AddComponent<MeshRenderer>();
                if (crowDarkMaterial != null) bmr.sharedMaterial = crowDarkMaterial;
                bmr.shadowCastingMode = ShadowCastingMode.Off;
                bmr.receiveShadows = false;

                _leftWings[i] = CreateWing(root.transform, "WingL", wingMesh, -1f);
                _rightWings[i] = CreateWing(root.transform, "WingR", wingMesh, 1f);

                _crows[i] = root.transform;
                // Split flock across outer citadel towers + Cloud Stairway sky so soaring silhouettes read from every vista
                bool stairwayFlock = i >= (crowCount * 2) / 3;
                _orbitCenters[i] = stairwayFlock ? new Vector2(0f, -52f) : new Vector2(6f, 10f);
                _angles[i] = (i / (float)crowCount) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f);
                _radii[i] = stairwayFlock ? Random.Range(24f, 44f) : orbitRadius + Random.Range(-10f, 24f);
                _heights[i] = (stairwayFlock ? baseAltitude - 6f : baseAltitude) + Random.Range(-4.5f, 12.0f);
                _speeds[i] = Random.Range(0.11f, 0.21f) * (i % 3 == 0 ? -1f : 1f);
                _flapOffsets[i] = Random.Range(0f, 12f);
            }
            _nextCawTimer = Random.Range(4.5f, 9.5f);
            _matchManager = FindFirstObjectByType<ColosseumMatchManager>();
        }

        private void OnDestroy()
        {
            if (_wingMesh != null) Destroy(_wingMesh);
            if (_bodyMesh != null) Destroy(_bodyMesh);
        }

        private Transform CreateWing(Transform parent, string name, Mesh mesh, float sideSign)
        {
            GameObject w = new GameObject(name);
            w.transform.SetParent(parent, false);
            w.transform.localScale = new Vector3(sideSign * 0.78f, 0.78f, 0.68f);
            w.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = w.AddComponent<MeshRenderer>();
            if (crowDarkMaterial != null) mr.sharedMaterial = crowDarkMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return w.transform;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f || _crows == null) return;
            float t = Time.time;

            for (int i = 0; i < _crows.Length; i++)
            {
                _angles[i] += _speeds[i] * dt;
                float a = _angles[i];
                float r = _radii[i] + Mathf.Sin(t * 0.35f + i) * 3.2f;
                float y = _heights[i] + Mathf.Sin(t * 0.55f + _flapOffsets[i]) * 1.8f;

                Vector2 c = _orbitCenters[i];
                Vector3 pos = new Vector3(c.x + Mathf.Cos(a) * r, y, c.y + Mathf.Sin(a) * r);
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(_speeds[i]);
                _crows[i].SetPositionAndRotation(pos, Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, -12f * Mathf.Sign(_speeds[i])));

                // Natural soar-and-glide cadence (gentle wing beats alternating with flat thermal gliding)
                float glideMask = Mathf.Clamp01(Mathf.Sin(t * 0.65f + _flapOffsets[i]) * 1.6f + 0.35f);
                float flap = Mathf.Lerp(6f, Mathf.Sin(t * 7.2f + _flapOffsets[i]) * 30f, glideMask);
                _leftWings[i].localRotation = Quaternion.Euler(0f, 0f, flap);
                _rightWings[i].localRotation = Quaternion.Euler(0f, 0f, -flap);
            }

            // Sparse natural distant crow caws during calm exploration / MainMenu / PreGate / PostVictory
            if (AudioDirector.Instance != null && _crows.Length > 0)
            {
                bool calmState = _matchManager == null
                    || _matchManager.State == ArenaMatchState.PreGate
                    || _matchManager.State == ArenaMatchState.PostVictoryRoam;
                if (calmState && Time.timeScale > 0.5f)
                {
                    _nextCawTimer -= dt;
                    if (_nextCawTimer <= 0f)
                    {
                        _nextCawTimer = Random.Range(8.5f, 16.5f);
                        Transform chosen = _crows[Random.Range(0, _crows.Length)];
                        if (chosen != null)
                        {
                            // Keep sound origin within 3D audibility range so it reads as airy distant sky call
                            Camera cam = Camera.main;
                            Vector3 emitterPos = chosen.position;
                            if (cam != null)
                            {
                                Vector3 dir = (chosen.position - cam.transform.position).normalized;
                                emitterPos = cam.transform.position + dir * Random.Range(18f, 30f);
                            }
                            AudioDirector.Instance.PlayDistantCrowAt(emitterPos, Random.Range(0.22f, 0.34f));
                        }
                    }
                }
            }
        }

        private static Mesh BuildCrowBodyMesh()
        {
            Vector3[] v =
            {
                new Vector3(0f, 0.03f, 0.55f),
                new Vector3(-0.14f, 0f, 0.05f),
                new Vector3(0.14f, 0f, 0.05f),
                new Vector3(0f, -0.05f, -0.52f),
                new Vector3(-0.22f, 0.02f, -0.56f),
                new Vector3(0.22f, 0.02f, -0.56f)
            };
            int[] tr = { 0, 2, 1, 1, 2, 3, 3, 5, 4, 0, 1, 2, 1, 3, 2, 3, 4, 5 };
            Mesh m = new Mesh { name = "CrowBodyMesh" };
            m.vertices = v;
            m.triangles = tr;
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildWingTriangleMesh()
        {
            Vector3[] v =
            {
                new Vector3(0f, 0f, 0.35f),
                new Vector3(0f, 0f, -0.35f),
                new Vector3(1.1f, 0.05f, -0.15f),
                new Vector3(0f, 0f, 0.35f),
                new Vector3(1.1f, 0.05f, -0.15f),
                new Vector3(0f, 0f, -0.35f)
            };
            int[] tr = { 0, 2, 1, 3, 4, 5 };
            Mesh m = new Mesh { name = "CrowWingMesh" };
            m.vertices = v;
            m.triangles = tr;
            m.RecalculateNormals();
            return m;
        }
    }
}

