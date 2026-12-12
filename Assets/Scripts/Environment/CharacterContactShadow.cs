using UnityEngine;

namespace Colosseum.Environment
{
    /// <summary>
    /// Grounded soft contact shadow decal tracking a character's XZ feet so Knight & Asterion
    /// never look floating beyond realtime shadow cutoff distance.
    /// </summary>
    public class CharacterContactShadow : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Transform targetRoot;
        [SerializeField] private float baseDiameter = 1.65f;
        [SerializeField] private float baseAlpha = 0.56f;
        [SerializeField] private bool clampToArenaFloor = true;

        private MeshRenderer _mr;
        private MaterialPropertyBlock _mpb;

        public void Configure(Transform root, float diameter, float alpha, bool arenaFloorOnly)
        {
            targetRoot = root;
            baseDiameter = diameter;
            baseAlpha = alpha;
            clampToArenaFloor = arenaFloorOnly;
        }

        private void Awake()
        {
            _mr = GetComponent<MeshRenderer>();
            _mpb = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (targetRoot == null) return;
            Vector3 p = targetRoot.position;
            float groundY = (clampToArenaFloor || p.z >= -29.0f) ? 0.025f : (p.y + 0.025f);
            float heightAbove = Mathf.Max(0f, p.y - groundY);
            float scale = baseDiameter * (1f + heightAbove * 0.14f);
            float alpha = baseAlpha * Mathf.Clamp01(1f - heightAbove * 0.18f);

            transform.position = new Vector3(p.x, groundY, p.z);
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            transform.localScale = new Vector3(scale, scale, 1f);

            if (_mr != null && _mpb != null)
            {
                _mr.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, new Color(0.05f, 0.05f, 0.07f, alpha));
                _mr.SetPropertyBlock(_mpb);
            }
        }
    }
}

