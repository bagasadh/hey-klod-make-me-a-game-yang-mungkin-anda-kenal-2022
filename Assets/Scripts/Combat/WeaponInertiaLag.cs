using UnityEngine;

namespace Colosseum.Combat
{
    public class WeaponInertiaLag : MonoBehaviour
    {
        [SerializeField] private float followSharpness = 26f;
        [SerializeField] private float maxLagDegrees = 4.2f;

        private Quaternion _baseLocalRot;
        private Quaternion _smoothedWorldRot;
        private bool _initialized;

        private void Start()
        {
            _baseLocalRot = transform.localRotation;
            _smoothedWorldRot = transform.parent != null ? transform.parent.rotation * _baseLocalRot : transform.rotation;
            _initialized = true;
        }

        private void LateUpdate()
        {
            if (!_initialized || transform.parent == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0.0001f || dt > 0.1f)
            {
                _smoothedWorldRot = transform.parent.rotation * _baseLocalRot;
                transform.localRotation = _baseLocalRot;
                return;
            }

            Quaternion idealWorldRot = transform.parent.rotation * _baseLocalRot;
            _smoothedWorldRot = Quaternion.Slerp(_smoothedWorldRot, idealWorldRot, 1f - Mathf.Exp(-followSharpness * dt));

            // Clamp lag angle so weapon never detaches from gripped palm
            float angleDiff = Quaternion.Angle(idealWorldRot, _smoothedWorldRot);
            if (angleDiff > maxLagDegrees && angleDiff > 0.001f)
            {
                _smoothedWorldRot = Quaternion.Slerp(idealWorldRot, _smoothedWorldRot, maxLagDegrees / angleDiff);
            }

            transform.rotation = _smoothedWorldRot;
        }
    }
}

