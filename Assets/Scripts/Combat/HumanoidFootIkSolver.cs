using UnityEngine;

namespace Colosseum.Combat
{
    public enum DualWieldPoseMode
    {
        Off,
        IdleReady,
        JogReady,
        SprintReady,
        XGuard,
        DrawReach,
        SheatheReach,
        RightSlash,
        LeftSlash,
        DualCrossSlash,
        HeavyChargeCoil,
        CorpsePiler1,
        CorpsePiler2,
        CorpsePiler3,
        MainMenuStance
    }

    [ExecuteAlways]
    [RequireComponent(typeof(Animator))]
    public class HumanoidFootIkSolver : MonoBehaviour
    {
        public const int FootIkSurfaceLayer = 10;

        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField] private float footSoleOffset = 0.108f;
        [SerializeField] private float stanceAnkleThreshold = 0.145f;
        [SerializeField] private float swingReleaseRange = 0.068f;
        [SerializeField] private Transform leftHandGripTarget;
        [SerializeField] private Transform lookAtTarget;
        [SerializeField] private bool dualWieldEnabled;
        [SerializeField] private DualWieldPoseMode defaultDualWieldMode = DualWieldPoseMode.IdleReady;

        private Animator _anim;
        private Transform _hipsBone;
        private Transform _spineBone;
        private Transform _chestBone;
        private Transform _headBone;
        private Transform _leftShoulderBone;
        private Transform _rightShoulderBone;
        private float _armReachMax = 0.58f;
        private float _rightArmReachMax = 0.58f;
        private Quaternion _visualBaseLocalRot = Quaternion.identity;
        private bool _visualBaseRotCached;

        // Dual-layer Stair/Slope Foot IK + Pelvis Drop + Knee Hints + Environmental Sidle & Wall-Brace IK
        private readonly RaycastHit[] _footRayHits = new RaycastHit[8];
        private float _pelvisOffsetY;
        private float _lastLeftFootHitY;
        private float _lastRightFootHitY;
        private bool _lastLeftFootGrounded;
        private bool _lastRightFootGrounded;
        private Vector3 _leftSmoothedNormal = Vector3.up;
        private Vector3 _rightSmoothedNormal = Vector3.up;
        private float _smoothedDirectionalSlopeDeg;

        private float _desiredSidleVisualYawDeg;
        private float _smoothedSidleVisualYawDeg;
        private float _desiredSidleSpineYawDeg;
        private float _smoothedSidleSpineYawDeg;
        private float _desiredShoulderDodgeYawDeg;
        private float _smoothedShoulderDodgeYawDeg;
        private float _desiredSlopeTorsoPitchDeg;
        private float _smoothedSlopeTorsoPitchDeg;
        private bool _useEnvHeadLook;
        private Vector3 _envHeadLookPos;
        private float _envHeadLookWeight;

        private bool _wallBraceLeftActive;
        private Vector3 _wallBraceLeftPos;
        private Vector3 _wallBraceLeftNormal = Vector3.right;
        private float _wallBraceLeftWeight;
        private bool _wallBraceRightActive;
        private Vector3 _wallBraceRightPos;
        private Vector3 _wallBraceRightNormal = Vector3.left;
        private float _wallBraceRightWeight;
        private bool _previewEnvironmentalIkActive;

        public float LastPelvisOffsetY => _pelvisOffsetY;
        public float LastLeftFootHitY => _lastLeftFootHitY;
        public float LastRightFootHitY => _lastRightFootHitY;
        public bool LastLeftFootGrounded => _lastLeftFootGrounded;
        public bool LastRightFootGrounded => _lastRightFootGrounded;
        public float LastDirectionalSlopeDeg => _smoothedDirectionalSlopeDeg;
        public float CurrentSidleTotalYawDeg => _smoothedSidleVisualYawDeg + _smoothedSidleSpineYawDeg;

        private float _groundIkMaster = 1f;
        private float _targetGroundIkMaster = 1f;
        private float _twoHandGripWeight = 1f;
        private float _targetTwoHandGrip = 1f;
        private float _lookAtWeight = 0.7f;
        private float _targetLookAt = 0.7f;

        // Hybrid Dual-Wield Left-Hand Procedural IK State (Rivers of Blood + Uchigatana)
        private DualWieldPoseMode _dualMode = DualWieldPoseMode.IdleReady;
        private float _dualPhase;
        private float _dualWeight = 1f;
        private float _targetDualWeight = 1f;
        private bool _dualPoseSetExternally;
        private bool _dualSmoothInitialized;
        private Vector3 _smoothedLocalHandPos;
        private Vector3 _smoothedLocalElbowPos;
        private Quaternion _smoothedLocalHandRot = Quaternion.identity;

        // Right-Hand IK Layer (only active during Drawn Jog/Sprint/Draw/Sheathe/XGuard so UAL1 arms never poke katana through torso!)
        private float _rightDualWeight;
        private float _targetRightDualWeight;
        private bool _rightDualSmoothInitialized;
        private Vector3 _smoothedLocalRightHandPos;
        private Vector3 _smoothedLocalRightElbowPos;
        private Quaternion _smoothedLocalRightHandRot = Quaternion.identity;

        private float _prevRootYaw;
        private float _smoothedRollLean;
        private float _smoothedPitchLean;
        private float _desiredPitchLean;
        private float _desiredSwingTwistYaw;
        private float _smoothedSwingTwistYaw;

        private Vector2 _hitTiltAngles;
        private Vector2 _hitTiltVel;

        // External physical rail-slide hand IK override (Draw/Sheathe hilt & saya tracking)
        private bool _extLeftActive;
        private Transform _extLeftSpace;
        private Vector3 _extLeftPos;
        private Vector3 _extLeftElbowLocal;
        private float _extLeftWeight;
        private bool _extRightActive;
        private Transform _extRightSpace;
        private Vector3 _extRightPos;
        private Vector3 _extRightElbowLocal;
        private float _extRightWeight;

        // Heavy FromSoftware Pelvis/Knee Weight Compression Spring
        private float _squatOffsetY;
        private float _squatVelY;

        public void ConfigureIkTargets(Transform swordLeftGrip, Transform enemyLookTarget)
        {
            leftHandGripTarget = swordLeftGrip;
            lookAtTarget = enemyLookTarget;
        }

        public void ConfigureDualWield(bool enabled, DualWieldPoseMode defaultMode = DualWieldPoseMode.IdleReady)
        {
            dualWieldEnabled = enabled;
            defaultDualWieldMode = defaultMode;
            _dualMode = defaultMode;
            _targetDualWeight = enabled && defaultMode != DualWieldPoseMode.Off ? 1f : 0f;
            _dualWeight = _targetDualWeight;
            if (enabled)
                leftHandGripTarget = null;
        }

        public void SetDualWieldPose(DualWieldPoseMode mode, float normalizedProgress = 0f, float weight = 1f)
        {
            _dualPoseSetExternally = true;
            _dualMode = mode;
            _dualPhase = Mathf.Clamp01(normalizedProgress);
            _targetDualWeight = (dualWieldEnabled && mode != DualWieldPoseMode.Off) ? Mathf.Clamp01(weight) : 0f;
            bool needRightHand = dualWieldEnabled && (
                mode == DualWieldPoseMode.JogReady
                || mode == DualWieldPoseMode.SprintReady
                || mode == DualWieldPoseMode.DrawReach
                || mode == DualWieldPoseMode.SheatheReach
                || mode == DualWieldPoseMode.XGuard);
            _targetRightDualWeight = needRightHand ? Mathf.Clamp01(weight) : 0f;
        }

        public void SetExternalHandIk(
            bool leftActive, Transform leftTargetSpace, Vector3 leftTargetPosOrLocal, Vector3 leftElbowCharLocal, float leftWeight,
            bool rightActive, Transform rightTargetSpace, Vector3 rightTargetPosOrLocal, Vector3 rightElbowCharLocal, float rightWeight)
        {
            _extLeftActive = leftActive && leftWeight > 0.005f;
            _extLeftSpace = leftTargetSpace;
            _extLeftPos = leftTargetPosOrLocal;
            _extLeftElbowLocal = leftElbowCharLocal;
            _extLeftWeight = Mathf.Clamp01(leftWeight);

            _extRightActive = rightActive && rightWeight > 0.005f;
            _extRightSpace = rightTargetSpace;
            _extRightPos = rightTargetPosOrLocal;
            _extRightElbowLocal = rightElbowCharLocal;
            _extRightWeight = Mathf.Clamp01(rightWeight);
        }

        public void ClearExternalHandIk()
        {
            _extLeftActive = false;
            _extLeftSpace = null;
            _extLeftWeight = 0f;
            _extRightActive = false;
            _extRightSpace = null;
            _extRightWeight = 0f;
        }

        public void SetEnvironmentalBodyPose(
            float sidleVisualYawDeg,
            float sidleSpineYawDeg,
            float shoulderDodgeYawDeg,
            float slopeTorsoPitchDeg,
            bool useEnvHeadLook,
            Vector3 envHeadLookPos,
            float envHeadLookWeight)
        {
            _desiredSidleVisualYawDeg = Mathf.Clamp(sidleVisualYawDeg, -56f, 56f);
            _desiredSidleSpineYawDeg = Mathf.Clamp(sidleSpineYawDeg, -26f, 26f);
            _desiredShoulderDodgeYawDeg = Mathf.Clamp(shoulderDodgeYawDeg, -24f, 24f);
            _desiredSlopeTorsoPitchDeg = Mathf.Clamp(slopeTorsoPitchDeg, -10f, 14f);
            _useEnvHeadLook = useEnvHeadLook && envHeadLookWeight > 0.01f;
            _envHeadLookPos = envHeadLookPos;
            _envHeadLookWeight = Mathf.Clamp01(envHeadLookWeight);
        }

        public void SetWallBraceHandIk(
            bool leftActive, Vector3 leftWorldPos, Vector3 leftWallNormal, float leftWeight,
            bool rightActive, Vector3 rightWorldPos, Vector3 rightWallNormal, float rightWeight)
        {
            _wallBraceLeftActive = leftActive && leftWeight > 0.01f;
            _wallBraceLeftPos = leftWorldPos;
            _wallBraceLeftNormal = leftWallNormal.sqrMagnitude > 0.01f ? leftWallNormal.normalized : transform.right;
            _wallBraceLeftWeight = Mathf.Clamp01(leftWeight);

            _wallBraceRightActive = rightActive && rightWeight > 0.01f;
            _wallBraceRightPos = rightWorldPos;
            _wallBraceRightNormal = rightWallNormal.sqrMagnitude > 0.01f ? rightWallNormal.normalized : -transform.right;
            _wallBraceRightWeight = Mathf.Clamp01(rightWeight);
        }

        public void ClearEnvironmentalAwarenessImmediate()
        {
            EnsureBoneCache();
            _desiredSidleVisualYawDeg = 0f;
            _smoothedSidleVisualYawDeg = 0f;
            _desiredSidleSpineYawDeg = 0f;
            _smoothedSidleSpineYawDeg = 0f;
            _desiredShoulderDodgeYawDeg = 0f;
            _smoothedShoulderDodgeYawDeg = 0f;
            _desiredSlopeTorsoPitchDeg = 0f;
            _smoothedSlopeTorsoPitchDeg = 0f;
            _useEnvHeadLook = false;
            _envHeadLookWeight = 0f;
            _wallBraceLeftActive = false;
            _wallBraceLeftWeight = 0f;
            _wallBraceRightActive = false;
            _wallBraceRightWeight = 0f;
            if (_visualBaseRotCached)
                transform.localRotation = _visualBaseLocalRot;
        }

        public void SetEnvironmentalPreviewMode(bool active)
        {
            EnsureBoneCache();
            _previewEnvironmentalIkActive = active;
            if (active)
            {
                _groundIkMaster = 1f;
                _targetGroundIkMaster = 1f;
                _smoothedSidleVisualYawDeg = _desiredSidleVisualYawDeg;
                _smoothedSidleSpineYawDeg = _desiredSidleSpineYawDeg;
                _smoothedShoulderDodgeYawDeg = _desiredShoulderDodgeYawDeg;
                _smoothedSlopeTorsoPitchDeg = _desiredSlopeTorsoPitchDeg;
                if (_visualBaseRotCached)
                    transform.localRotation = _visualBaseLocalRot * Quaternion.Euler(0f, _smoothedSidleVisualYawDeg, 0f);
            }
            else
            {
                _pelvisOffsetY = 0f;
                _smoothedDirectionalSlopeDeg = 0f;
                ClearEnvironmentalAwarenessImmediate();
            }
        }

        public void ApplyEnvironmentalLatePoseImmediate()
        {
            EnsureBoneCache();
            if (_spineBone == null) return;
            _smoothedSidleVisualYawDeg = _desiredSidleVisualYawDeg;
            _smoothedSidleSpineYawDeg = _desiredSidleSpineYawDeg;
            _smoothedShoulderDodgeYawDeg = _desiredShoulderDodgeYawDeg;
            _smoothedSlopeTorsoPitchDeg = _desiredSlopeTorsoPitchDeg;

            if (_visualBaseRotCached)
                transform.localRotation = _visualBaseLocalRot * Quaternion.Euler(0f, _smoothedSidleVisualYawDeg, 0f);

            float spineYaw = _smoothedSidleSpineYawDeg + _smoothedShoulderDodgeYawDeg;
            float slopePitch = _smoothedSlopeTorsoPitchDeg;
            _spineBone.localRotation = _spineBone.localRotation * Quaternion.Euler(slopePitch * 0.58f, spineYaw * 0.54f, 0f);
            if (_chestBone != null && _chestBone != _spineBone)
                _chestBone.localRotation = _chestBone.localRotation * Quaternion.Euler(slopePitch * 0.42f, spineYaw * 0.46f, 0f);
            if (_headBone != null && Mathf.Abs(_smoothedSidleVisualYawDeg + spineYaw) > 1f)
            {
                float counterYaw = Mathf.Clamp(-(_smoothedSidleVisualYawDeg + spineYaw) * 0.58f, -45f, 45f);
                _headBone.localRotation = _headBone.localRotation * Quaternion.Euler(0f, counterYaw, 0f);
            }
        }

        private void ApplyWallBraceHandIk()
        {
            const float WallStandOff = 0.055f;
            if (!_extLeftActive && _wallBraceLeftActive && _wallBraceLeftWeight > 0.01f)
            {
                Vector3 wp = _wallBraceLeftPos + _wallBraceLeftNormal * WallStandOff;
                if (_leftShoulderBone != null)
                {
                    Vector3 d = wp - _leftShoulderBone.position;
                    float maxR = _armReachMax * 0.90f;
                    if (d.magnitude > maxR && d.sqrMagnitude > 0.0001f)
                        wp = _leftShoulderBone.position + d.normalized * maxR;
                }
                Vector3 elbowHint = (_leftShoulderBone != null ? _leftShoulderBone.position : (transform.position + Vector3.up * 1.42f))
                                    + _wallBraceLeftNormal * 0.16f - Vector3.up * 0.24f - transform.forward * 0.12f;
                _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, _wallBraceLeftWeight);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                _anim.SetIKPosition(AvatarIKGoal.LeftHand, wp);
                _anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, _wallBraceLeftWeight * 0.55f);
                _anim.SetIKHintPosition(AvatarIKHint.LeftElbow, elbowHint);
            }
            if (!_extRightActive && _wallBraceRightActive && _wallBraceRightWeight > 0.01f)
            {
                Vector3 wp = _wallBraceRightPos + _wallBraceRightNormal * WallStandOff;
                if (_rightShoulderBone != null)
                {
                    Vector3 d = wp - _rightShoulderBone.position;
                    float maxR = _rightArmReachMax * 0.90f;
                    if (d.magnitude > maxR && d.sqrMagnitude > 0.0001f)
                        wp = _rightShoulderBone.position + d.normalized * maxR;
                }
                Vector3 elbowHint = (_rightShoulderBone != null ? _rightShoulderBone.position : (transform.position + Vector3.up * 1.42f))
                                    + _wallBraceRightNormal * 0.16f - Vector3.up * 0.24f - transform.forward * 0.12f;
                _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, _wallBraceRightWeight);
                _anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                _anim.SetIKPosition(AvatarIKGoal.RightHand, wp);
                _anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, _wallBraceRightWeight * 0.55f);
                _anim.SetIKHintPosition(AvatarIKHint.RightElbow, elbowHint);
            }
        }

        private void ApplyExternalHandIk()
        {
            const float WristToPalmOffset = 0.052f;
            if (_extLeftActive && _extLeftWeight > 0.005f)
            {
                Vector3 gripW = _extLeftSpace != null ? _extLeftSpace.TransformPoint(_extLeftPos) : _extLeftPos;
                Vector3 wp = gripW;
                if (_leftShoulderBone != null)
                {
                    Vector3 fromShoulder = wp - _leftShoulderBone.position;
                    float dist = fromShoulder.magnitude;
                    if (dist > 0.08f)
                    {
                        float targetDist = Mathf.Min(dist - WristToPalmOffset, _armReachMax * 0.96f);
                        wp = _leftShoulderBone.position + (fromShoulder / dist) * Mathf.Max(0.10f, targetDist);
                    }
                }
                _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, _extLeftWeight);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                _anim.SetIKPosition(AvatarIKGoal.LeftHand, wp);
                _anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, _extLeftWeight * 0.62f);
                _anim.SetIKHintPosition(AvatarIKHint.LeftElbow, transform.TransformPoint(_extLeftElbowLocal));
            }
            if (_extRightActive && _extRightWeight > 0.005f)
            {
                Vector3 gripW = _extRightSpace != null ? _extRightSpace.TransformPoint(_extRightPos) : _extRightPos;
                Vector3 wp = gripW;
                if (_rightShoulderBone != null)
                {
                    Vector3 fromShoulder = wp - _rightShoulderBone.position;
                    float dist = fromShoulder.magnitude;
                    if (dist > 0.08f)
                    {
                        float targetDist = Mathf.Min(dist - WristToPalmOffset, _rightArmReachMax * 0.96f);
                        wp = _rightShoulderBone.position + (fromShoulder / dist) * Mathf.Max(0.10f, targetDist);
                    }
                }
                _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, _extRightWeight);
                _anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                _anim.SetIKPosition(AvatarIKGoal.RightHand, wp);
                _anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, _extRightWeight * 0.62f);
                _anim.SetIKHintPosition(AvatarIKHint.RightElbow, transform.TransformPoint(_extRightElbowLocal));
            }
        }

        private void Awake()
        {
            EnsureBoneCache();
            _prevRootYaw = transform.eulerAngles.y;
            if (dualWieldEnabled)
            {
                _dualMode = defaultDualWieldMode;
                _targetDualWeight = defaultDualWieldMode != DualWieldPoseMode.Off ? 1f : 0f;
                _dualWeight = _targetDualWeight;
            }
        }

        private void EnsureBoneCache()
        {
            if (!_visualBaseRotCached)
            {
                _visualBaseLocalRot = transform.localRotation;
                _visualBaseRotCached = true;
            }
            if (_anim == null) _anim = GetComponent<Animator>();
            if (_anim != null && _anim.isHuman && _hipsBone == null)
            {
                _hipsBone = _anim.GetBoneTransform(HumanBodyBones.Hips);
                _spineBone = _anim.GetBoneTransform(HumanBodyBones.Spine);
                _chestBone = _anim.GetBoneTransform(HumanBodyBones.UpperChest);
                if (_chestBone == null) _chestBone = _anim.GetBoneTransform(HumanBodyBones.Chest);
                if (_spineBone == null) _spineBone = _chestBone;
                _headBone = _anim.GetBoneTransform(HumanBodyBones.Head);

                _leftShoulderBone = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                Transform lFore = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                Transform lHand = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
                if (_leftShoulderBone != null && lFore != null && lHand != null)
                {
                    float measured = Vector3.Distance(_leftShoulderBone.position, lFore.position)
                                     + Vector3.Distance(lFore.position, lHand.position);
                    if (measured > 0.25f) _armReachMax = measured;
                }

                _rightShoulderBone = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Transform rFore = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                Transform rHand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
                if (_rightShoulderBone != null && rFore != null && rHand != null)
                {
                    float measuredR = Vector3.Distance(_rightShoulderBone.position, rFore.position)
                                      + Vector3.Distance(rFore.position, rHand.position);
                    if (measuredR > 0.25f) _rightArmReachMax = measuredR;
                }
            }
        }

        public void SetGroundIkActive(bool active)
        {
            _targetGroundIkMaster = active ? 1f : 0f;
        }

        public void SetTwoHandGripActive(bool active, float maxWeight = 1f)
        {
            _targetTwoHandGrip = active ? Mathf.Clamp01(maxWeight) : 0f;
        }

        public void SetLookAtActive(bool active)
        {
            _targetLookAt = active ? 0.78f : 0f;
        }

        public void SetForwardSprintLean(float forwardPitchDeg)
        {
            _desiredPitchLean = Mathf.Clamp(forwardPitchDeg, -12f, 16f);
        }

        public void SetSwingTorsoTwist(float yawDeg)
        {
            _desiredSwingTwistYaw = Mathf.Clamp(yawDeg, -24f, 24f);
        }

        public void TriggerWeightSquat(float downwardImpulse = 0.85f, float forwardSpineImpulseDeg = 6f)
        {
            _squatVelY -= Mathf.Clamp(downwardImpulse, 0.1f, 2.2f);
            _hitTiltVel.x += forwardSpineImpulseDeg * 14f;
        }

        public void TriggerDirectionalHitTilt(Vector3 attackerWorldPos, float strengthDeg = 12f)
        {
            Vector3 toAttacker = attackerWorldPos - transform.position;
            toAttacker.y = 0f;
            if (toAttacker.sqrMagnitude < 0.01f) toAttacker = transform.forward;
            Vector3 localDir = transform.InverseTransformDirection(toAttacker.normalized);
            _hitTiltVel.x -= localDir.z * strengthDeg * 16f;
            _hitTiltVel.y += localDir.x * strengthDeg * 16f;
            _squatVelY -= 0.45f;
        }

        public void SetAllIkImmediateOff()
        {
            _targetGroundIkMaster = 0f;
            _groundIkMaster = 0f;
            _targetTwoHandGrip = 0f;
            _twoHandGripWeight = 0f;
            _targetDualWeight = 0f;
            _dualWeight = 0f;
            _targetRightDualWeight = 0f;
            _rightDualWeight = 0f;
            _dualMode = DualWieldPoseMode.Off;
            _targetLookAt = 0f;
            _lookAtWeight = 0f;
            _squatOffsetY = 0f;
            _squatVelY = 0f;
            _hitTiltAngles = Vector2.zero;
            _hitTiltVel = Vector2.zero;
            _pelvisOffsetY = 0f;
            ClearExternalHandIk();
            ClearEnvironmentalAwarenessImmediate();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            _groundIkMaster = Mathf.MoveTowards(_groundIkMaster, _targetGroundIkMaster, 6.0f * dt);
            float gripRate = _targetTwoHandGrip < _twoHandGripWeight ? 4.8f : 5.6f;
            _twoHandGripWeight = Mathf.MoveTowards(_twoHandGripWeight, _targetTwoHandGrip, gripRate * dt);
            _lookAtWeight = Mathf.MoveTowards(_lookAtWeight, _targetLookAt, 4.2f * dt);

            if (dualWieldEnabled)
            {
                if (!_dualPoseSetExternally)
                {
                    _dualMode = defaultDualWieldMode;
                    _targetDualWeight = defaultDualWieldMode != DualWieldPoseMode.Off ? 1f : 0f;
                }
                float dualRate = _targetDualWeight < _dualWeight ? 7.5f : 9.2f;
                _dualWeight = Mathf.MoveTowards(_dualWeight, _targetDualWeight, dualRate * dt);
                float rDualRate = _targetRightDualWeight < _rightDualWeight ? 9.5f : 11.0f;
                _rightDualWeight = Mathf.MoveTowards(_rightDualWeight, _targetRightDualWeight, rDualRate * dt);
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            EnsureBoneCache();
            if (_anim == null || !_anim.isHuman) return;

            if (layerIndex != 0)
            {
                if (layerIndex == 1)
                {
                    if (_extLeftActive || _extRightActive)
                        ApplyExternalHandIk();
                    if (_wallBraceLeftActive || _wallBraceRightActive)
                        ApplyWallBraceHandIk();
                }
                return;
            }

            if (!Application.isPlaying)
            {
                if (_previewEnvironmentalIkActive)
                {
                    SolveStairAndSlopeFeet(1f, instant: true);
                }
                if (dualWieldEnabled)
                {
                    SolveDualWieldLeftHand();
                    SolveDualWieldRightHand();
                }
                if (_extLeftActive || _extRightActive)
                    ApplyExternalHandIk();
                if (_wallBraceLeftActive || _wallBraceRightActive)
                    ApplyWallBraceHandIk();
                if (_previewEnvironmentalIkActive && _useEnvHeadLook && _envHeadLookWeight > 0.01f)
                {
                    _anim.SetLookAtWeight(_envHeadLookWeight, 0.14f, 0.85f, 0f, 0.55f);
                    _anim.SetLookAtPosition(_envHeadLookPos);
                }
                return;
            }

            if (_groundIkMaster > 0.01f)
            {
                SolveStairAndSlopeFeet(_groundIkMaster, instant: false);
            }
            else
            {
                _pelvisOffsetY = Mathf.MoveTowards(_pelvisOffsetY, 0f, 2.2f * Time.deltaTime);
                _anim.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
                _anim.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
                _anim.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
                _anim.SetIKHintPositionWeight(AvatarIKHint.LeftKnee, 0f);
                _anim.SetIKHintPositionWeight(AvatarIKHint.RightKnee, 0f);
            }

            if (dualWieldEnabled)
            {
                SolveDualWieldLeftHand();
                SolveDualWieldRightHand();
            }
            else if (leftHandGripTarget != null && _twoHandGripWeight > 0.01f)
            {
                float reachComfort = 1f;
                if (_leftShoulderBone != null)
                {
                    float dist = Vector3.Distance(_leftShoulderBone.position, leftHandGripTarget.position);
                    reachComfort = 1f - Mathf.Clamp01((dist - _armReachMax * 0.89f) / (_armReachMax * 0.24f));
                }

                float finalGrip = _twoHandGripWeight * reachComfort;
                _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, finalGrip);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, finalGrip * 0.78f);
                _anim.SetIKPosition(AvatarIKGoal.LeftHand, leftHandGripTarget.position);
                _anim.SetIKRotation(AvatarIKGoal.LeftHand, leftHandGripTarget.rotation);

                Vector3 elbowHint = transform.position
                                    + transform.up * 1.12f
                                    - transform.right * 0.38f
                                    + transform.forward * 0.08f;
                _anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, finalGrip * 0.45f);
                _anim.SetIKHintPosition(AvatarIKHint.LeftElbow, elbowHint);
            }
            else
            {
                _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                _anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            }

            if (_extLeftActive || _extRightActive)
                ApplyExternalHandIk();
            if (_wallBraceLeftActive || _wallBraceRightActive)
                ApplyWallBraceHandIk();

            if (_useEnvHeadLook && _envHeadLookWeight > 0.01f)
            {
                _anim.SetLookAtWeight(_envHeadLookWeight, 0.14f, 0.85f, 0f, 0.55f);
                _anim.SetLookAtPosition(_envHeadLookPos);
            }
            else if (lookAtTarget != null && _lookAtWeight > 0.01f)
            {
                Vector3 toTarget = lookAtTarget.position - (transform.position + Vector3.up * 1.5f);
                float facingDot = toTarget.sqrMagnitude > 0.05f ? Vector3.Dot(transform.forward, toTarget.normalized) : 1f;
                float coneWeight = Mathf.Clamp01((facingDot + 0.15f) / 0.65f);
                float finalLook = _lookAtWeight * coneWeight;

                _anim.SetLookAtWeight(finalLook, 0.18f, 0.65f, 0f, 0.62f);
                _anim.SetLookAtPosition(lookAtTarget.position);
            }
            else
            {
                _anim.SetLookAtWeight(0f);
            }
        }

        private void SolveDualWieldLeftHand()
        {
            DualWieldPoseMode activeMode = _dualPoseSetExternally ? _dualMode : defaultDualWieldMode;
            float activeWeight = Application.isPlaying
                ? _dualWeight
                : (activeMode != DualWieldPoseMode.Off ? 1f : 0f);

            if (activeMode == DualWieldPoseMode.Off || activeWeight <= 0.01f)
            {
                _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                _anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
                return;
            }

            EvaluateDualWieldLocalTarget(activeMode, _dualPhase, out Vector3 targetLocalPos, out Vector3 targetLocalElbow, out Quaternion targetLocalRot, out float rotWeight);

            bool fastSlash = activeMode == DualWieldPoseMode.LeftSlash
                             || activeMode == DualWieldPoseMode.DualCrossSlash
                             || activeMode == DualWieldPoseMode.CorpsePiler2
                             || activeMode == DualWieldPoseMode.CorpsePiler3;

            float dt = Application.isPlaying ? Time.deltaTime : 1f;
            if (!_dualSmoothInitialized || !Application.isPlaying || dt > 0.25f)
            {
                _smoothedLocalHandPos = targetLocalPos;
                _smoothedLocalElbowPos = targetLocalElbow;
                _smoothedLocalHandRot = targetLocalRot;
                _dualSmoothInitialized = true;
            }
            else
            {
                float sharp = fastSlash ? 26f : 13.5f;
                float k = 1f - Mathf.Exp(-sharp * dt);
                _smoothedLocalHandPos = Vector3.Lerp(_smoothedLocalHandPos, targetLocalPos, k);
                _smoothedLocalElbowPos = Vector3.Lerp(_smoothedLocalElbowPos, targetLocalElbow, k);
                _smoothedLocalHandRot = Quaternion.Slerp(_smoothedLocalHandRot, targetLocalRot, k);
            }

            Vector3 worldHandPos = transform.TransformPoint(_smoothedLocalHandPos);
            Vector3 worldElbowPos = transform.TransformPoint(_smoothedLocalElbowPos);
            Quaternion worldHandRot = transform.rotation * _smoothedLocalHandRot;

            // Clamp target smoothly within natural anatomical arm reach so elbow never locks or pops
            if (_leftShoulderBone != null)
            {
                Vector3 fromShoulder = worldHandPos - _leftShoulderBone.position;
                float maxReach = _armReachMax * 0.94f;
                float d = fromShoulder.magnitude;
                if (d > maxReach && d > 0.001f)
                    worldHandPos = _leftShoulderBone.position + fromShoulder * (maxReach / d);
            }

            _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, activeWeight);
            _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, activeWeight * rotWeight);
            _anim.SetIKPosition(AvatarIKGoal.LeftHand, worldHandPos);
            _anim.SetIKRotation(AvatarIKGoal.LeftHand, worldHandRot);

            _anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, activeWeight * 0.68f);
            _anim.SetIKHintPosition(AvatarIKHint.LeftElbow, worldElbowPos);
        }

        private void SolveDualWieldRightHand()
        {
            DualWieldPoseMode activeMode = _dualPoseSetExternally ? _dualMode : defaultDualWieldMode;
            bool modeUsesRight = activeMode == DualWieldPoseMode.JogReady
                                 || activeMode == DualWieldPoseMode.SprintReady
                                 || activeMode == DualWieldPoseMode.DrawReach
                                 || activeMode == DualWieldPoseMode.SheatheReach
                                 || activeMode == DualWieldPoseMode.XGuard;
            float activeWeight = Application.isPlaying
                ? _rightDualWeight
                : (modeUsesRight ? 1f : 0f);

            if (!modeUsesRight || activeWeight <= 0.01f)
            {
                _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                _anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                _anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
                return;
            }

            EvaluateDualWieldRightLocalTarget(activeMode, _dualPhase, out Vector3 targetLocalPos, out Vector3 targetLocalElbow, out Quaternion targetLocalRot, out float rotWeight);

            bool fastMove = activeMode == DualWieldPoseMode.DrawReach || activeMode == DualWieldPoseMode.SheatheReach;
            float dt = Application.isPlaying ? Time.deltaTime : 1f;
            if (!_rightDualSmoothInitialized || !Application.isPlaying || dt > 0.25f)
            {
                _smoothedLocalRightHandPos = targetLocalPos;
                _smoothedLocalRightElbowPos = targetLocalElbow;
                _smoothedLocalRightHandRot = targetLocalRot;
                _rightDualSmoothInitialized = true;
            }
            else
            {
                float sharp = fastMove ? 22f : 14f;
                float k = 1f - Mathf.Exp(-sharp * dt);
                _smoothedLocalRightHandPos = Vector3.Lerp(_smoothedLocalRightHandPos, targetLocalPos, k);
                _smoothedLocalRightElbowPos = Vector3.Lerp(_smoothedLocalRightElbowPos, targetLocalElbow, k);
                _smoothedLocalRightHandRot = Quaternion.Slerp(_smoothedLocalRightHandRot, targetLocalRot, k);
            }

            Vector3 worldHandPos = transform.TransformPoint(_smoothedLocalRightHandPos);
            Vector3 worldElbowPos = transform.TransformPoint(_smoothedLocalRightElbowPos);
            Quaternion worldHandRot = transform.rotation * _smoothedLocalRightHandRot;

            if (_rightShoulderBone != null)
            {
                Vector3 fromShoulder = worldHandPos - _rightShoulderBone.position;
                float maxReach = _rightArmReachMax * 0.94f;
                float d = fromShoulder.magnitude;
                if (d > maxReach && d > 0.001f)
                    worldHandPos = _rightShoulderBone.position + fromShoulder * (maxReach / d);
            }

            _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, activeWeight);
            _anim.SetIKRotationWeight(AvatarIKGoal.RightHand, activeWeight * rotWeight);
            _anim.SetIKPosition(AvatarIKGoal.RightHand, worldHandPos);
            _anim.SetIKRotation(AvatarIKGoal.RightHand, worldHandRot);

            _anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, activeWeight * 0.65f);
            _anim.SetIKHintPosition(AvatarIKHint.RightElbow, worldElbowPos);
        }

        private static void EvaluateDualWieldRightLocalTarget(
            DualWieldPoseMode mode,
            float u,
            out Vector3 handPos,
            out Vector3 elbowPos,
            out Quaternion handRot,
            out float rotWeight)
        {
            float strideBob = Application.isPlaying ? Mathf.Sin(Time.time * 9.6f) * 0.028f : 0f;
            rotWeight = 0.86f;

            switch (mode)
            {
                case DualWieldPoseMode.JogReady:
                    handPos = new Vector3(0.36f, 0.99f - strideBob, 0.16f + strideBob * 0.6f);
                    elbowPos = new Vector3(0.46f, 1.15f, -0.10f);
                    handRot = Quaternion.Euler(24f, 40f, -16f);
                    return;

                case DualWieldPoseMode.SprintReady:
                    handPos = new Vector3(0.40f, 0.92f - strideBob * 0.7f, -0.08f);
                    elbowPos = new Vector3(0.48f, 1.14f, -0.24f);
                    handRot = Quaternion.Euler(50f, 56f, -22f);
                    return;

                case DualWieldPoseMode.XGuard:
                    handPos = new Vector3(0.06f, 1.30f, 0.44f);
                    elbowPos = new Vector3(0.40f, 1.08f, 0.14f);
                    handRot = Quaternion.Euler(-20f, -44f, 48f);
                    rotWeight = 0.94f;
                    return;

                case DualWieldPoseMode.DrawReach:
                {
                    if (u < 0.46f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, u / 0.46f);
                        handPos = Vector3.Lerp(new Vector3(0.28f, 0.92f, 0.12f), new Vector3(-0.14f, 0.96f, 0.25f), t);
                        elbowPos = Vector3.Lerp(new Vector3(0.38f, 1.12f, -0.05f), new Vector3(0.18f, 1.04f, 0.18f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(10f, 12f, 0f), Quaternion.Euler(22f, -52f, 28f), t);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (u - 0.46f) / 0.54f);
                        float arcFwd = Mathf.Sin(t * Mathf.PI) * 0.18f;
                        handPos = Vector3.Lerp(new Vector3(-0.14f, 0.96f, 0.25f), new Vector3(0.35f, 1.02f, 0.24f), t) + new Vector3(0f, 0.06f * Mathf.Sin(t * Mathf.PI), arcFwd);
                        elbowPos = Vector3.Lerp(new Vector3(0.18f, 1.04f, 0.18f), new Vector3(0.46f, 1.16f, -0.05f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(22f, -52f, 28f), Quaternion.Euler(14f, 32f, -12f), t);
                    }
                    rotWeight = 0.92f;
                    return;
                }

                case DualWieldPoseMode.SheatheReach:
                default:
                {
                    if (u < 0.52f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, u / 0.52f);
                        handPos = Vector3.Lerp(new Vector3(0.35f, 1.02f, 0.24f), new Vector3(-0.14f, 0.96f, 0.25f), t);
                        elbowPos = Vector3.Lerp(new Vector3(0.46f, 1.16f, -0.05f), new Vector3(0.18f, 1.04f, 0.18f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(14f, 32f, -12f), Quaternion.Euler(22f, -52f, 28f), t);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (u - 0.52f) / 0.48f);
                        handPos = Vector3.Lerp(new Vector3(-0.14f, 0.96f, 0.25f), new Vector3(0.28f, 0.90f, 0.08f), t);
                        elbowPos = Vector3.Lerp(new Vector3(0.18f, 1.04f, 0.18f), new Vector3(0.38f, 1.12f, -0.06f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(22f, -52f, 28f), Quaternion.Euler(8f, 10f, 0f), t);
                    }
                    rotWeight = 0.90f;
                    return;
                }
            }
        }

        private static void EvaluateDualWieldLocalTarget(
            DualWieldPoseMode mode,
            float u,
            out Vector3 handPos,
            out Vector3 elbowPos,
            out Quaternion handRot,
            out float rotWeight)
        {
            float breath = Application.isPlaying ? Mathf.Sin(Time.time * 2.15f) * 0.016f : 0f;
            float strideBob = Application.isPlaying ? Mathf.Sin(Time.time * 9.6f) * 0.028f : 0f;
            rotWeight = 0.88f;

            switch (mode)
            {
                case DualWieldPoseMode.MainMenuStance:
                    handPos = new Vector3(-0.38f, 1.02f + breath, 0.26f);
                    elbowPos = new Vector3(-0.48f, 1.18f, -0.04f);
                    handRot = Quaternion.Euler(14f, -32f, 12f);
                    return;

                case DualWieldPoseMode.JogReady:
                    handPos = new Vector3(-0.36f, 0.99f + strideBob, 0.16f - strideBob * 0.6f);
                    elbowPos = new Vector3(-0.46f, 1.15f, -0.10f);
                    handRot = Quaternion.Euler(24f, -40f, 16f);
                    return;

                case DualWieldPoseMode.SprintReady:
                    handPos = new Vector3(-0.40f, 0.92f + strideBob * 0.7f, -0.08f);
                    elbowPos = new Vector3(-0.48f, 1.14f, -0.24f);
                    handRot = Quaternion.Euler(50f, -56f, 22f);
                    return;

                case DualWieldPoseMode.DrawReach:
                {
                    if (u < 0.46f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, u / 0.46f);
                        handPos = Vector3.Lerp(new Vector3(-0.28f, 0.92f, 0.10f), new Vector3(-0.24f, 0.92f, 0.20f), t);
                        elbowPos = Vector3.Lerp(new Vector3(-0.38f, 1.12f, -0.06f), new Vector3(-0.44f, 1.08f, -0.06f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(10f, -12f, 0f), Quaternion.Euler(28f, -18f, 12f), t);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (u - 0.46f) / 0.54f);
                        float arcFwd = Mathf.Sin(t * Mathf.PI) * 0.14f;
                        handPos = Vector3.Lerp(new Vector3(-0.24f, 0.92f, 0.20f), new Vector3(-0.37f, 1.00f, 0.25f), t) + new Vector3(0f, 0.04f * Mathf.Sin(t * Mathf.PI), arcFwd);
                        elbowPos = Vector3.Lerp(new Vector3(-0.44f, 1.08f, -0.06f), new Vector3(-0.46f, 1.16f, -0.05f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(28f, -18f, 12f), Quaternion.Euler(14f, -32f, 12f), t);
                    }
                    rotWeight = 0.92f;
                    return;
                }

                case DualWieldPoseMode.SheatheReach:
                {
                    if (u < 0.52f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, u / 0.52f);
                        handPos = Vector3.Lerp(new Vector3(-0.37f, 1.00f, 0.25f), new Vector3(-0.24f, 0.92f, 0.20f), t);
                        elbowPos = Vector3.Lerp(new Vector3(-0.46f, 1.16f, -0.05f), new Vector3(-0.44f, 1.08f, -0.06f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(14f, -32f, 12f), Quaternion.Euler(28f, -18f, 12f), t);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (u - 0.52f) / 0.48f);
                        handPos = Vector3.Lerp(new Vector3(-0.24f, 0.92f, 0.20f), new Vector3(-0.28f, 0.90f, 0.08f), t);
                        elbowPos = Vector3.Lerp(new Vector3(-0.44f, 1.08f, -0.06f), new Vector3(-0.38f, 1.12f, -0.06f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(28f, -18f, 12f), Quaternion.Euler(8f, -10f, 0f), t);
                    }
                    rotWeight = 0.90f;
                    return;
                }

                case DualWieldPoseMode.XGuard:
                    handPos = new Vector3(-0.04f, 1.32f, 0.42f);
                    elbowPos = new Vector3(-0.40f, 1.10f, 0.14f);
                    handRot = Quaternion.Euler(-20f, 44f, -48f);
                    rotWeight = 0.94f;
                    return;

                case DualWieldPoseMode.RightSlash:
                {
                    float s = Mathf.SmoothStep(0f, 1f, Mathf.Sin(u * Mathf.PI));
                    handPos = Vector3.Lerp(new Vector3(-0.34f, 0.98f, 0.22f), new Vector3(-0.44f, 1.04f, -0.08f), s);
                    elbowPos = Vector3.Lerp(new Vector3(-0.42f, 1.14f, -0.04f), new Vector3(-0.52f, 1.16f, -0.20f), s);
                    handRot = Quaternion.Slerp(Quaternion.Euler(24f, -32f, 14f), Quaternion.Euler(36f, -54f, 18f), s);
                    return;
                }

                case DualWieldPoseMode.LeftSlash:
                {
                    // Rapid left-hand Uchigatana diagonal return slash across front arc
                    if (u < 0.24f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, u / 0.24f);
                        handPos = Vector3.Lerp(new Vector3(-0.36f, 1.00f, 0.16f), new Vector3(-0.48f, 1.22f, -0.06f), t);
                        elbowPos = Vector3.Lerp(new Vector3(-0.44f, 1.14f, -0.06f), new Vector3(-0.54f, 1.26f, -0.20f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(24f, -36f, 14f), Quaternion.Euler(6f, -72f, -14f), t);
                    }
                    else if (u <= 0.58f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (u - 0.24f) / 0.34f);
                        float arcForward = Mathf.Sin(t * Mathf.PI) * 0.24f;
                        handPos = Vector3.Lerp(new Vector3(-0.48f, 1.22f, -0.06f), new Vector3(0.30f, 1.06f, 0.36f), t)
                                  + new Vector3(0f, 0.04f * Mathf.Sin(t * Mathf.PI), arcForward);
                        elbowPos = Vector3.Lerp(new Vector3(-0.54f, 1.26f, -0.20f), new Vector3(-0.14f, 1.04f, 0.26f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(6f, -72f, -14f), Quaternion.Euler(14f, 66f, -44f), t);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (u - 0.58f) / 0.42f);
                        handPos = Vector3.Lerp(new Vector3(0.30f, 1.06f, 0.36f), new Vector3(-0.34f, 0.98f, 0.24f), t);
                        elbowPos = Vector3.Lerp(new Vector3(-0.14f, 1.04f, 0.26f), new Vector3(-0.42f, 1.14f, -0.06f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(14f, 66f, -44f), Quaternion.Euler(24f, -32f, 14f), t);
                    }
                    rotWeight = 0.95f;
                    return;
                }

                case DualWieldPoseMode.HeavyChargeCoil:
                    handPos = new Vector3(-0.46f, 0.92f + breath * 0.4f, -0.10f);
                    elbowPos = new Vector3(-0.52f, 1.14f, -0.26f);
                    handRot = Quaternion.Euler(36f, -66f, 16f);
                    rotWeight = 0.92f;
                    return;

                case DualWieldPoseMode.DualCrossSlash:
                case DualWieldPoseMode.CorpsePiler3:
                {
                    float reachBoost = mode == DualWieldPoseMode.CorpsePiler3 ? 0.08f : 0f;
                    if (u < 0.24f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, u / 0.24f);
                        handPos = Vector3.Lerp(new Vector3(-0.36f, 1.02f, 0.16f), new Vector3(-0.48f, 1.34f, 0.04f), t);
                        elbowPos = Vector3.Lerp(new Vector3(-0.44f, 1.14f, -0.06f), new Vector3(-0.56f, 1.32f, -0.14f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(24f, -36f, 14f), Quaternion.Euler(-16f, -64f, -22f), t);
                    }
                    else if (u <= 0.56f)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (u - 0.24f) / 0.32f);
                        float arcFwd = Mathf.Sin(t * Mathf.PI) * (0.26f + reachBoost);
                        handPos = Vector3.Lerp(new Vector3(-0.48f, 1.34f, 0.04f), new Vector3(0.28f, 0.88f, 0.40f + reachBoost), t)
                                  + new Vector3(0f, 0f, arcFwd);
                        elbowPos = Vector3.Lerp(new Vector3(-0.56f, 1.32f, -0.14f), new Vector3(-0.12f, 0.98f, 0.24f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(-16f, -64f, -22f), Quaternion.Euler(28f, 64f, -48f), t);
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (u - 0.56f) / 0.44f);
                        handPos = Vector3.Lerp(new Vector3(0.28f, 0.88f, 0.40f + reachBoost), new Vector3(-0.34f, 0.98f, 0.24f), t);
                        elbowPos = Vector3.Lerp(new Vector3(-0.12f, 0.98f, 0.24f), new Vector3(-0.42f, 1.14f, -0.06f), t);
                        handRot = Quaternion.Slerp(Quaternion.Euler(28f, 64f, -48f), Quaternion.Euler(24f, -32f, 14f), t);
                    }
                    rotWeight = 0.95f;
                    return;
                }

                case DualWieldPoseMode.CorpsePiler1:
                    handPos = new Vector3(-0.44f, 1.14f, -0.06f);
                    elbowPos = new Vector3(-0.52f, 1.22f, -0.22f);
                    handRot = Quaternion.Euler(14f, -68f, -10f);
                    return;

                case DualWieldPoseMode.CorpsePiler2:
                {
                    float t = Mathf.SmoothStep(0f, 1f, u);
                    float arcFwd = Mathf.Sin(t * Mathf.PI) * 0.28f;
                    handPos = Vector3.Lerp(new Vector3(-0.46f, 1.24f, 0.02f), new Vector3(0.32f, 1.04f, 0.42f), t)
                              + new Vector3(0f, 0.05f * Mathf.Sin(t * Mathf.PI), arcFwd);
                    elbowPos = Vector3.Lerp(new Vector3(-0.54f, 1.28f, -0.16f), new Vector3(-0.12f, 1.04f, 0.28f), t);
                    handRot = Quaternion.Slerp(Quaternion.Euler(4f, -72f, -16f), Quaternion.Euler(16f, 68f, -46f), t);
                    rotWeight = 0.95f;
                    return;
                }

                case DualWieldPoseMode.IdleReady:
                default:
                    handPos = new Vector3(-0.37f, 1.00f + breath, 0.25f);
                    elbowPos = new Vector3(-0.46f, 1.16f, -0.05f);
                    handRot = Quaternion.Euler(14f, -32f, 12f);
                    return;
            }
        }

        private bool TryProbeFootSurface(Vector3 origin, float maxDist, out RaycastHit bestHit)
        {
            bestHit = default;
            Transform selfRoot = transform.root;
            const float SphereRadius = 0.042f;
            int stepMask = 1 << FootIkSurfaceLayer;

            // Priority 1: Dedicated FootIkSurface Layer 10 (individual stone stairs & arena slabs)
            if (TrySphereCastClosest(origin, SphereRadius, maxDist, stepMask, selfRoot, out bestHit))
                return true;

            // Priority 2: Fallback walkable colliders (excluding UI, IgnoreRaycast, prop-cull layers, and FootIkSurface)
            int fallbackMask = groundMask.value & ~((1 << 2) | (1 << 5) | (1 << 8) | (1 << 9) | stepMask);
            return TrySphereCastClosest(origin, SphereRadius, maxDist, fallbackMask, selfRoot, out bestHit);
        }

        private bool TrySphereCastClosest(Vector3 origin, float radius, float maxDist, int layerMask, Transform ignoreRoot, out RaycastHit bestHit)
        {
            bestHit = default;
            if (layerMask == 0) return false;
            int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, _footRayHits, maxDist, layerMask, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = _footRayHits[i];
                if (h.collider == null || h.collider is CharacterController) continue;
                if (ignoreRoot != null && h.transform.root == ignoreRoot) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestHit = h;
                    found = true;
                }
            }
            return found;
        }

        private void SolveStairAndSlopeFeet(float masterWeight, bool instant)
        {
            float dt = instant ? 0.05f : Mathf.Max(0.001f, Time.deltaTime);
            Transform rootTr = transform.parent != null ? transform.parent : transform;
            Vector3 rootPos = rootTr.position;
            Vector3 moveFwd = rootTr.forward;

            // Estimate directional ground slope (+ = uphill, - = downhill) along movement/facing axis
            Vector3 probeFwdOrigin = rootPos + moveFwd * 0.48f + Vector3.up * 0.72f;
            Vector3 probeBackOrigin = rootPos - moveFwd * 0.48f + Vector3.up * 0.72f;
            if (TryProbeFootSurface(probeFwdOrigin, 1.55f, out RaycastHit fwdHit)
                && TryProbeFootSurface(probeBackOrigin, 1.55f, out RaycastHit backHit))
            {
                float rawSlopeDeg = Mathf.Atan2(fwdHit.point.y - backHit.point.y, 0.96f) * Mathf.Rad2Deg;
                rawSlopeDeg = Mathf.Clamp(rawSlopeDeg, -42f, 42f);
                _smoothedDirectionalSlopeDeg = instant
                    ? rawSlopeDeg
                    : Mathf.Lerp(_smoothedDirectionalSlopeDeg, rawSlopeDeg, 1f - Mathf.Exp(-10f * dt));
            }
            else
            {
                _smoothedDirectionalSlopeDeg = instant
                    ? 0f
                    : Mathf.Lerp(_smoothedDirectionalSlopeDeg, 0f, 1f - Mathf.Exp(-8f * dt));
            }

            Vector3 animL = _anim.GetIKPosition(AvatarIKGoal.LeftFoot);
            Vector3 animR = _anim.GetIKPosition(AvatarIKGoal.RightFoot);
            bool hitL = TryProbeFootSurface(animL + Vector3.up * 0.58f, 1.20f, out RaycastHit hL);
            bool hitR = TryProbeFootSurface(animR + Vector3.up * 0.58f, 1.20f, out RaycastHit hR);

            _lastLeftFootGrounded = hitL;
            _lastRightFootGrounded = hitR;
            _lastLeftFootHitY = hitL ? hL.point.y : rootPos.y;
            _lastRightFootHitY = hitR ? hR.point.y : rootPos.y;

            float deltaL = hitL ? Mathf.Clamp((hL.point.y + footSoleOffset) - animL.y, -0.34f, 0.34f) : 0f;
            float deltaR = hitR ? Mathf.Clamp((hR.point.y + footSoleOffset) - animR.y, -0.34f, 0.34f) : 0f;

            // Dynamic Pelvis Drop toward the lower foot (capped at -14cm so knight stays athletic & tall on 41cm stone stairs!)
            float minDelta = 0f;
            if (hitL && hitR) minDelta = Mathf.Min(deltaL, deltaR);
            else if (hitL) minDelta = deltaL;
            else if (hitR) minDelta = deltaR;

            float targetPelvis = Mathf.Clamp(Mathf.Min(0f, minDelta) * 0.55f * masterWeight, -0.14f, 0f);
            _pelvisOffsetY = instant
                ? targetPelvis
                : Mathf.Lerp(_pelvisOffsetY, targetPelvis, 1f - Mathf.Exp(-16f * dt));

            float totalBodyDrop = _pelvisOffsetY + _squatOffsetY;
            if (Mathf.Abs(totalBodyDrop) > 0.0004f)
                _anim.bodyPosition = _anim.bodyPosition + Vector3.up * totalBodyDrop;

            ApplySingleFootIk(AvatarIKGoal.LeftFoot, AvatarIKHint.LeftKnee, true, animL, hitL, hL, masterWeight, ref _leftSmoothedNormal, dt, instant);
            ApplySingleFootIk(AvatarIKGoal.RightFoot, AvatarIKHint.RightKnee, false, animR, hitR, hR, masterWeight, ref _rightSmoothedNormal, dt, instant);
        }

        private void ApplySingleFootIk(
            AvatarIKGoal goal,
            AvatarIKHint kneeHint,
            bool isLeft,
            Vector3 animFootPos,
            bool hasHit,
            in RaycastHit hit,
            float masterWeight,
            ref Vector3 smoothedNormal,
            float dt,
            bool instant)
        {
            if (!hasHit)
            {
                _anim.SetIKPositionWeight(goal, 0f);
                _anim.SetIKRotationWeight(goal, 0f);
                _anim.SetIKHintPositionWeight(kneeHint, 0f);
                return;
            }

            Transform rootTr = transform.parent != null ? transform.parent : transform;
            float localFootHeight = animFootPos.y - rootTr.position.y;
            float liftAboveStance = Mathf.Max(0f, localFootHeight - stanceAnkleThreshold);
            float stancePhase = 1f - Mathf.Clamp01(liftAboveStance / Mathf.Max(0.01f, swingReleaseRange));

            // Reject near-vertical stair riser normals (> 42 deg) so boots always plant flat on horizontal stone treads
            Vector3 targetNormal = Vector3.Angle(Vector3.up, hit.normal) <= 42f ? hit.normal : Vector3.up;
            targetNormal = Vector3.RotateTowards(Vector3.up, targetNormal, 38f * Mathf.Deg2Rad, 0f);
            smoothedNormal = instant
                ? targetNormal
                : Vector3.Slerp(smoothedNormal, targetNormal, 1f - Mathf.Exp(-18f * dt));

            Vector3 planted = new Vector3(animFootPos.x, hit.point.y + footSoleOffset, animFootPos.z);
            float surfaceDelta = Mathf.Abs(planted.y - animFootPos.y);
            float reachFade = Mathf.Clamp01(1f - Mathf.Max(0f, surfaceDelta - 0.30f) / 0.22f);

            // Swing Step-Over Clearance: prevent swinging boot from clipping next stair riser lip when ascending!
            bool climbingOrStepUp = _smoothedDirectionalSlopeDeg > 6f || (planted.y > animFootPos.y + 0.035f);
            Vector3 targetPos = planted;
            float posWeight = masterWeight * stancePhase * reachFade;
            float rotWeight = posWeight * 0.78f;

            if (stancePhase < 0.99f && climbingOrStepUp)
            {
                float swingArc = Mathf.Sin((1f - stancePhase) * Mathf.PI);
                float minClearY = hit.point.y + footSoleOffset + 0.018f + swingArc * 0.085f;
                float blendedSwingY = Mathf.Max(animFootPos.y + swingArc * 0.07f, minClearY);
                targetPos = new Vector3(animFootPos.x, Mathf.Lerp(blendedSwingY, planted.y, stancePhase), animFootPos.z);
                posWeight = Mathf.Max(posWeight, masterWeight * reachFade * 0.85f);
            }

            if (posWeight <= 0.01f)
            {
                _anim.SetIKPositionWeight(goal, 0f);
                _anim.SetIKRotationWeight(goal, 0f);
                _anim.SetIKHintPositionWeight(kneeHint, 0f);
                return;
            }

            _anim.SetIKPositionWeight(goal, posWeight);
            _anim.SetIKRotationWeight(goal, rotWeight);
            _anim.SetIKPosition(goal, targetPos);

            Quaternion groundTilt = Quaternion.FromToRotation(Vector3.up, smoothedNormal) * _anim.GetIKRotation(goal);
            _anim.SetIKRotation(goal, groundTilt);

            // Forward Knee Pole Hint so stepping onto 41cm stone stairs drives knees forward naturally
            Vector3 hipRef = _hipsBone != null ? _hipsBone.position : (rootTr.position + Vector3.up * 0.95f);
            Vector3 kneeMid = (hipRef + targetPos) * 0.5f;
            float sideSign = isLeft ? -1f : 1f;
            Vector3 kneePole = kneeMid + transform.forward * 0.48f + transform.right * (sideSign * 0.10f) + Vector3.up * 0.06f;
            _anim.SetIKHintPositionWeight(kneeHint, posWeight * 0.72f);
            _anim.SetIKHintPosition(kneeHint, kneePole);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            EnsureBoneCache();
            if (_spineBone == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0.0001f || dt > 0.1f)
            {
                _prevRootYaw = transform.eulerAngles.y;
                return;
            }

            float curYaw = transform.parent != null ? transform.parent.eulerAngles.y : transform.eulerAngles.y;
            float yawVel = Mathf.DeltaAngle(_prevRootYaw, curYaw) / dt;
            _prevRootYaw = curYaw;

            float targetRoll = Mathf.Clamp(-yawVel * 0.028f, -9.5f, 9.5f);
            _smoothedRollLean = Mathf.Lerp(_smoothedRollLean, targetRoll, 1f - Mathf.Exp(-9.5f * dt));
            _smoothedPitchLean = Mathf.Lerp(_smoothedPitchLean, _desiredPitchLean, 1f - Mathf.Exp(-8.5f * dt));
            _smoothedSwingTwistYaw = Mathf.Lerp(_smoothedSwingTwistYaw, _desiredSwingTwistYaw, 1f - Mathf.Exp(-14f * dt));

            // Smooth environmental narrow-gap sidle rotation, shoulder wall-dodge, and stair/slope torso weight pitch
            float envExp = 1f - Mathf.Exp(-10.5f * dt);
            _smoothedSidleVisualYawDeg = Mathf.Lerp(_smoothedSidleVisualYawDeg, _desiredSidleVisualYawDeg, envExp);
            _smoothedSidleSpineYawDeg = Mathf.Lerp(_smoothedSidleSpineYawDeg, _desiredSidleSpineYawDeg, envExp);
            _smoothedShoulderDodgeYawDeg = Mathf.Lerp(_smoothedShoulderDodgeYawDeg, _desiredShoulderDodgeYawDeg, envExp);
            _smoothedSlopeTorsoPitchDeg = Mathf.Lerp(_smoothedSlopeTorsoPitchDeg, _desiredSlopeTorsoPitchDeg, 1f - Mathf.Exp(-7.5f * dt));

            if (_visualBaseRotCached)
                transform.localRotation = _visualBaseLocalRot * Quaternion.Euler(0f, _smoothedSidleVisualYawDeg, 0f);

            // Damped spring for directional hit-recoil & follow-through inertia
            Vector2 springAccel = -_hitTiltAngles * 155f - _hitTiltVel * 15f;
            _hitTiltVel += springAccel * dt;
            _hitTiltAngles += _hitTiltVel * dt;
            _hitTiltAngles.x = Mathf.Clamp(_hitTiltAngles.x, -18f, 18f);
            _hitTiltAngles.y = Mathf.Clamp(_hitTiltAngles.y, -18f, 18f);

            // Pelvis/Knee Heavy Weight Squat Spring (applied cleanly via _anim.bodyPosition in OnAnimatorIK so feet stay locked!)
            float squatAccel = -_squatOffsetY * 140f - _squatVelY * 15f;
            _squatVelY += squatAccel * dt;
            _squatOffsetY = Mathf.Clamp(_squatOffsetY + _squatVelY * dt, -0.11f, 0.03f);

            float breathPitch = Mathf.Sin(Time.time * 2.15f) * 1.35f;
            float breathYaw = Mathf.Cos(Time.time * 1.08f) * 0.85f;
            float envSpineYaw = _smoothedSidleSpineYawDeg + _smoothedShoulderDodgeYawDeg;

            float totalPitch = _smoothedPitchLean + _smoothedSlopeTorsoPitchDeg * 0.58f + _hitTiltAngles.x + breathPitch * 0.5f;
            float totalYaw = _smoothedSwingTwistYaw * 0.55f + envSpineYaw * 0.54f + breathYaw;
            float totalRoll = _smoothedRollLean + _hitTiltAngles.y;

            _spineBone.localRotation = _spineBone.localRotation * Quaternion.Euler(totalPitch, totalYaw, totalRoll);
            if (_chestBone != null && _chestBone != _spineBone)
            {
                _chestBone.localRotation = _chestBone.localRotation * Quaternion.Euler(
                    breathPitch * 0.6f + _smoothedSlopeTorsoPitchDeg * 0.42f + _hitTiltAngles.x * 0.35f,
                    _smoothedSwingTwistYaw * 0.45f + envSpineYaw * 0.46f,
                    _hitTiltAngles.y * 0.35f);
            }
            if (_headBone != null && Mathf.Abs(_smoothedSidleVisualYawDeg + envSpineYaw) > 1.5f)
            {
                float headCounter = Mathf.Clamp(-(_smoothedSidleVisualYawDeg + envSpineYaw) * 0.42f, -38f, 38f);
                _headBone.localRotation = _headBone.localRotation * Quaternion.Euler(0f, headCounter, 0f);
            }
        }
    }
}
