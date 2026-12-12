using UnityEngine;

namespace Colosseum.Combat
{
    [RequireComponent(typeof(Animator))]
    public class BossLookAtIkSolver : MonoBehaviour
    {
        [SerializeField] private Transform lookAtTarget;
        private Animator _anim;
        private float _weight = 0.65f;
        private float _targetWeight = 0.65f;

        public void ConfigureTarget(Transform playerChest)
        {
            lookAtTarget = playerChest;
        }

        public void SetLookActive(bool active)
        {
            _targetWeight = active ? 0.72f : 0f;
        }

        private void Awake()
        {
            _anim = GetComponent<Animator>();
        }

        private void Update()
        {
            _weight = Mathf.MoveTowards(_weight, _targetWeight, 4.0f * Time.deltaTime);
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (_anim == null || !_anim.isHuman || layerIndex != 0 || lookAtTarget == null || _weight <= 0.01f)
            {
                if (_anim != null && _anim.isHuman) _anim.SetLookAtWeight(0f);
                return;
            }

            Vector3 eyeOrigin = transform.position + Vector3.up * 2.5f;
            Vector3 toTarget = lookAtTarget.position + Vector3.up * 1.25f - eyeOrigin;
            float dot = toTarget.sqrMagnitude > 0.05f ? Vector3.Dot(transform.forward, toTarget.normalized) : 1f;
            float cone = Mathf.Clamp01((dot + 0.1f) / 0.65f);

            _anim.SetLookAtWeight(_weight * cone, 0.20f, 0.62f, 0f, 0.60f);
            _anim.SetLookAtPosition(lookAtTarget.position + Vector3.up * 1.25f);
        }
    }
}

