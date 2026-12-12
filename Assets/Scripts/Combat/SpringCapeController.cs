using UnityEngine;
using UnityEngine.Rendering;

namespace Colosseum.Combat
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SpringCapeController : MonoBehaviour
    {
        private const int Cols = 9;
        private const int Rows = 12;
        private const int ParticleCount = Cols * Rows; // 108 simulated cloth nodes (< 0.06ms CPU!)

        [SerializeField] private Transform characterRoot;
        [SerializeField] private Transform shoulderMount;
        [SerializeField] private Transform hipsBone;
        [SerializeField] private Transform leftThighBone;
        [SerializeField] private Transform rightThighBone;
        [SerializeField] private Material capeMaterial;

        private Vector3[] _pos;
        private Vector3[] _prevPos;
        private float[] _rowRestY;
        private float[] _rowHalfWidth;
        private float[] _hemTatterOffset;

        private Mesh _mesh;
        private Vector3[] _verts;     // 216 (front + back double-sided)
        private Vector3[] _normals;
        private Vector4[] _tangents;
        private Vector2[] _uvs;
        private int[] _tris;

        private Vector3 _lastMountWorldPos;
        private bool _initialized;
        private float _externalWindMultiplier = 1f;

        public void SetWindStrengthMultiplier(float mul)
        {
            _externalWindMultiplier = Mathf.Clamp(mul, 0.5f, 4.0f);
        }

        public void ConfigureCloth(
            Transform root,
            Transform mount,
            Transform hips,
            Transform leftThigh,
            Transform rightThigh,
            Material mat)
        {
            characterRoot = root;
            shoulderMount = mount;
            hipsBone = hips;
            leftThighBone = leftThigh;
            rightThighBone = rightThigh;
            capeMaterial = mat;

            MeshRenderer mr = GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
        }

        private void Awake()
        {
            BuildClothTopology();
        }

        private void Start()
        {
            ResetClothPoseImmediate();
        }

        private void BuildClothTopology()
        {
            _pos = new Vector3[ParticleCount];
            _prevPos = new Vector3[ParticleCount];
            _rowRestY = new float[Rows];
            _rowHalfWidth = new float[Rows];
            _hemTatterOffset = new float[Cols];

            // Deep jagged tattered war-cloak hem profile for battle-worn slim knight
            float[] tatterPattern = { -0.10f, 0.02f, -0.14f, -0.02f, -0.17f, -0.01f, -0.13f, 0.03f, -0.09f };
            for (int c = 0; c < Cols; c++)
                _hemTatterOffset[c] = tatterPattern[c];

            for (int r = 0; r < Rows; r++)
            {
                float v = r / (float)(Rows - 1);
                _rowRestY[r] = v * 1.04f;
                // Sleek top shoulder clasp flaring cleanly to weathered tattered hem
                _rowHalfWidth[r] = Mathf.Lerp(0.185f, 0.40f, Mathf.Pow(v, 0.86f));
            }

            _verts = new Vector3[ParticleCount * 2];
            _normals = new Vector3[ParticleCount * 2];
            _tangents = new Vector4[ParticleCount * 2];
            _uvs = new Vector2[ParticleCount * 2];

            for (int r = 0; r < Rows; r++)
            {
                float v = r / (float)(Rows - 1);
                for (int c = 0; c < Cols; c++)
                {
                    float u = c / (float)(Cols - 1);
                    int idx = r * Cols + c;
                    _uvs[idx] = new Vector2(u, 1f - v);
                    _uvs[ParticleCount + idx] = new Vector2(u, 1f - v);
                    _tangents[idx] = new Vector4(1f, 0f, 0f, 1f);
                    _tangents[ParticleCount + idx] = new Vector4(-1f, 0f, 0f, 1f);
                }
            }

            int quads = (Rows - 1) * (Cols - 1);
            _tris = new int[quads * 12];
            int ti = 0;
            for (int r = 0; r < Rows - 1; r++)
            {
                for (int c = 0; c < Cols - 1; c++)
                {
                    int a = r * Cols + c;
                    int b = a + 1;
                    int d = (r + 1) * Cols + c;
                    int e = d + 1;

                    // Outer back-facing surface
                    _tris[ti++] = a; _tris[ti++] = d; _tris[ti++] = b;
                    _tris[ti++] = b; _tris[ti++] = d; _tris[ti++] = e;

                    // Inner front-facing lining (reversed winding + offset)
                    int fa = ParticleCount + a;
                    int fb = ParticleCount + b;
                    int fd = ParticleCount + d;
                    int fe = ParticleCount + e;
                    _tris[ti++] = fa; _tris[ti++] = fb; _tris[ti++] = fd;
                    _tris[ti++] = fb; _tris[ti++] = fe; _tris[ti++] = fd;
                }
            }

            _mesh = new Mesh { name = "ProceduralVerletWarCape" };
            _mesh.MarkDynamic();
            _mesh.vertices = _verts;
            _mesh.normals = _normals;
            _mesh.tangents = _tangents;
            _mesh.uv = _uvs;
            _mesh.triangles = _tris;

            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = _mesh;

            MeshRenderer mr = GetComponent<MeshRenderer>();
            if (mr != null && capeMaterial != null)
                mr.sharedMaterial = capeMaterial;
        }

        public void ResetClothPoseImmediate()
        {
            if (_pos == null || _mesh == null)
                BuildClothTopology();
            Transform mount = shoulderMount != null ? shoulderMount : transform;
            Transform root = characterRoot != null ? characterRoot : mount;

            Vector3 backDir = -root.forward;
            Vector3 rightDir = root.right;
            Vector3 origin = mount.position;

            for (int r = 0; r < Rows; r++)
            {
                float v = r / (float)(Rows - 1);
                float hw = _rowHalfWidth[r];
                for (int c = 0; c < Cols; c++)
                {
                    float u = (c / (float)(Cols - 1)) * 2f - 1f;
                    float archZ = (1f - u * u) * 0.035f; // Gentle curved shoulder drape
                    float yDrop = _rowRestY[r] - v * v * _hemTatterOffset[c];
                    Vector3 p = origin
                                + rightDir * (u * hw)
                                + Vector3.down * yDrop
                                + backDir * (0.04f + v * 0.22f + archZ);
                    int idx = r * Cols + c;
                    _pos[idx] = p;
                    _prevPos[idx] = p;
                }
            }

            _lastMountWorldPos = origin;
            _initialized = true;
            UploadClothMesh();
        }

        private void LateUpdate()
        {
            if (_pos == null || _mesh == null) return;
            if (!_initialized) ResetClothPoseImmediate();

            Transform mount = shoulderMount != null ? shoulderMount : transform;
            Transform root = characterRoot != null ? characterRoot : mount;

            float dt = Time.deltaTime;
            if (dt <= 0.0001f || dt > 0.1f)
                return;

            // Teleport guard (e.g. Fog Gate entry or Instant Retry)
            if ((mount.position - _lastMountWorldPos).sqrMagnitude > 2.25f)
            {
                ResetClothPoseImmediate();
                return;
            }

            Vector3 mountVel = (mount.position - _lastMountWorldPos) / dt;
            _lastMountWorldPos = mount.position;

            float simDt = Mathf.Min(dt, 0.025f);
            float dtSq = simDt * simDt;

            Vector3 rootFwd = root.forward;
            rootFwd.y = 0f;
            if (rootFwd.sqrMagnitude < 0.001f) rootFwd = Vector3.forward;
            rootFwd.Normalize();
            Vector3 backDir = -rootFwd;
            Vector3 rightDir = Vector3.Cross(Vector3.up, rootFwd).normalized;

            float horizSpeed = new Vector2(mountVel.x, mountVel.z).magnitude;
            float tNow = Time.time;

            // 1. Pin Top Collar Row (Row 0) smoothly to Knight's Shoulder Pauldrons
            float hw0 = _rowHalfWidth[0];
            Vector3 mountOrigin = mount.position;
            for (int c = 0; c < Cols; c++)
            {
                float u = (c / (float)(Cols - 1)) * 2f - 1f;
                float shoulderArch = (1f - u * u) * 0.03f;
                Vector3 pin = mountOrigin + rightDir * (u * hw0) + backDir * (0.02f + shoulderArch);
                _pos[c] = pin;
                _prevPos[c] = pin;
            }

            // 2. Verlet Integration with Aerodynamic Drag, Wind Waves, & Sprint Billow
            float damping = 0.962f;
            for (int r = 1; r < Rows; r++)
            {
                float v = r / (float)(Rows - 1);
                for (int c = 0; c < Cols; c++)
                {
                    int idx = r * Cols + c;
                    Vector3 cur = _pos[idx];
                    Vector3 vel = (cur - _prevPos[idx]) * damping;

                    // Traveling wind wave + flutter along hem
                    float phase = tNow * (4.8f + (_externalWindMultiplier - 1f) * 1.9f) - r * 0.52f + c * 0.45f;
                    float flutter = (Mathf.Sin(phase) * (0.9f + v * 2.8f) + Mathf.Cos(tNow * 8.3f - r * 0.8f + c) * (v * 1.35f)) * _externalWindMultiplier;
                    float billowPush = 1.6f * _externalWindMultiplier + Mathf.Clamp(horizSpeed * 1.15f, 0f, 8.5f) * (0.35f + v * 0.85f);

                    Vector3 accel = new Vector3(0f, -15.8f, 0f)
                                    + backDir * (billowPush + flutter * 0.55f)
                                    + rightDir * (Mathf.Sin(tNow * 3.1f - r * 0.4f) * (0.7f + v * 1.6f) * _externalWindMultiplier);

                    _prevPos[idx] = cur;
                    _pos[idx] = cur + vel + accel * dtSq;
                }
            }

            // 3. Multi-Iteration Distance Constraints & Body Capsule/Sphere Collision
            Vector3 chestSphere = mountOrigin + rootFwd * 0.04f + Vector3.down * 0.18f;
            Vector3 hipsBase = hipsBone != null ? hipsBone.position : (root.position + Vector3.up * 0.96f);
            Vector3 hipsSphere = hipsBase - rootFwd * 0.07f;
            Vector3 lLegSphere = leftThighBone != null ? (leftThighBone.position + Vector3.down * 0.16f) : (hipsBase + rightDir * -0.14f + Vector3.down * 0.28f);
            Vector3 rLegSphere = rightThighBone != null ? (rightThighBone.position + Vector3.down * 0.16f) : (hipsBase + rightDir * 0.14f + Vector3.down * 0.28f);

            float rowSpacing = 1.02f / (Rows - 1);

            for (int iter = 0; iter < 3; iter++)
            {
                // Vertical structural springs (strict upper-to-lower top-down pass prevents stretch under high G turns!)
                for (int r = 0; r < Rows - 1; r++)
                {
                    for (int c = 0; c < Cols; c++)
                    {
                        int iA = r * Cols + c;
                        int iB = (r + 1) * Cols + c;
                        float restLen = rowSpacing + (r == Rows - 2 ? -_hemTatterOffset[c] * 0.35f : 0f);
                        SolveConstraint(iA, iB, Mathf.Max(0.055f, restLen), aPinned: r == 0);
                    }
                }

                // Horizontal structural springs
                for (int r = 1; r < Rows; r++)
                {
                    float colSpacing = (_rowHalfWidth[r] * 2f) / (Cols - 1);
                    for (int c = 0; c < Cols - 1; c++)
                    {
                        SolveConstraint(r * Cols + c, r * Cols + c + 1, colSpacing, aPinned: false);
                    }
                }

                // Body Sphere Collisions & Spine Plane Guard (never clip through front torso, rear pouch, or thighs!)
                for (int r = 1; r < Rows; r++)
                {
                    float v = r / (float)(Rows - 1);
                    for (int c = 0; c < Cols; c++)
                    {
                        int idx = r * Cols + c;
                        Vector3 p = _pos[idx];

                        PushOutSphere(ref p, chestSphere, 0.26f);
                        PushOutSphere(ref p, hipsSphere, 0.275f);
                        PushOutSphere(ref p, lLegSphere, 0.145f);
                        PushOutSphere(ref p, rLegSphere, 0.145f);

                        // Keep cape behind Knight's dorsal plane so wild 360 spins never swallow the cape through his chest
                        Vector3 relMount = p - mountOrigin;
                        float fwdProj = Vector3.Dot(relMount, rootFwd);
                        float maxFwd = -0.03f - (1f - v) * 0.03f;
                        if (fwdProj > maxFwd)
                            p -= rootFwd * (fwdProj - maxFwd);

                        // Ground floor collision relative to character feet (works on Cloud Stairway at Y=-20m too!)
                        float floorY = root.position.y + 0.055f;
                        if (p.y < floorY)
                            p.y = floorY;

                        _pos[idx] = p;
                    }
                }
            }

            UploadClothMesh();
        }

        private void SolveConstraint(int iA, int iB, float restDist, bool aPinned)
        {
            Vector3 delta = _pos[iB] - _pos[iA];
            float d = delta.magnitude;
            if (d < 0.0001f) return;
            float diff = (d - restDist) / d;
            if (aPinned)
            {
                _pos[iB] -= delta * diff;
            }
            else
            {
                Vector3 corr = delta * (diff * 0.5f);
                _pos[iA] += corr;
                _pos[iB] -= corr;
            }
        }

        private static void PushOutSphere(ref Vector3 p, Vector3 center, float radius)
        {
            Vector3 d = p - center;
            float sqr = d.sqrMagnitude;
            if (sqr < radius * radius && sqr > 0.00001f)
            {
                float dist = Mathf.Sqrt(sqr);
                p = center + d * (radius / dist);
            }
        }

        private void UploadClothMesh()
        {
            // Convert simulated world positions into local space of this GameObject & compute smooth cloth normals
            for (int i = 0; i < ParticleCount; i++)
            {
                Vector3 lp = transform.InverseTransformPoint(_pos[i]);
                _verts[i] = lp;
                _verts[ParticleCount + i] = lp;
            }

            for (int r = 0; r < Rows; r++)
            {
                int rPrev = Mathf.Max(0, r - 1);
                int rNext = Mathf.Min(Rows - 1, r + 1);
                for (int c = 0; c < Cols; c++)
                {
                    int cPrev = Mathf.Max(0, c - 1);
                    int cNext = Mathf.Min(Cols - 1, c + 1);

                    Vector3 dx = _verts[r * Cols + cNext] - _verts[r * Cols + cPrev];
                    Vector3 dy = _verts[rNext * Cols + c] - _verts[rPrev * Cols + c];
                    Vector3 n = Vector3.Cross(dy, dx);
                    if (n.sqrMagnitude < 0.000001f) n = Vector3.back;
                    else n.Normalize();

                    int idx = r * Cols + c;
                    _normals[idx] = n;
                    _normals[ParticleCount + idx] = -n;
                }
            }

            _mesh.vertices = _verts;
            _mesh.normals = _normals;
            _mesh.RecalculateBounds();
        }
    }
}
