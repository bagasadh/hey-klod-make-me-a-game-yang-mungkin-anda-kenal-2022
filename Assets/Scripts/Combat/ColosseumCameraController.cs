using System.Collections;
using Colosseum.Environment;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Colosseum.Combat
{
    public class ColosseumCameraController : MonoBehaviour
    {
        [Header("Targets & Rig")]
        [SerializeField] private Transform playerTarget;
        [SerializeField] private GladiatorController gladiatorController;
        [SerializeField] private Transform bossLockAnchor;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private CinemachineCamera cinemachineCam;
        [SerializeField] private DestructiblePillar[] arenaPillars;

        [Header("Giant-Boss Elden Ring Framing (5.1m Demigod Scale)")]
        [SerializeField] private float baseDistance = 5.35f;
        [SerializeField] private float closeBossExtraDistance = 2.75f;
        [SerializeField] private float shoulderOffsetRight = 0.54f;
        [SerializeField] private float pivotHeight = 1.62f;
        [SerializeField] private float baseFov = 62f;
        [SerializeField] private float minPitch = -18f;
        [SerializeField] private float maxPitch = 56f;
        [SerializeField] private float arenaSafeRadius = 29.8f;

        private InputAction _lookAction;
        private InputAction _lockOnAction;
        private bool _isLockedOn;
        private float _yaw;
        private float _pitch = 11f;
        private float _lookSensitivity = 1.0f;
        private bool _canLockOn;
        private CinemachineThirdPersonFollow _tpFollow;
        private CinemachineBrain _brain;
        private Camera _mainCam;

        private bool _inCutsceneOverride;
        private Coroutine _blendBackRoutine;

        private float _introFramingTimer;
        private float _executionZoomTimer;
        private float _fovPunchOffset;
        private float _fovPunchTimer;
        private float _currentFov = 62f;

        private Vector2 _kickAngles;
        private Vector2 _kickVel;
        private float _windCameraSwayStrength;
        private float _narrowGapTightness;

        public bool IsLockedOn => _isLockedOn;
        public bool IsInCutsceneOverride => _inCutsceneOverride;
        public Transform BossLockAnchor => bossLockAnchor;
        public float LookSensitivity => _lookSensitivity;

        private void Awake()
        {
            if (InputSystem.actions != null)
            {
                _lookAction = InputSystem.actions.FindAction("Player/Look");
                _lockOnAction = InputSystem.actions.FindAction("Player/LockOn");
            }
            _mainCam = Camera.main;
            if (_mainCam != null)
                _brain = _mainCam.GetComponent<CinemachineBrain>();

            if (cinemachineCam != null)
            {
                _tpFollow = cinemachineCam.GetComponent<CinemachineThirdPersonFollow>();
                baseFov = cinemachineCam.Lens.FieldOfView;
                _currentFov = baseFov;
            }
            _lookSensitivity = PlayerPrefs.GetFloat("Colosseum_Sensitivity", 1.0f);
        }

        private void Start()
        {
            if (playerTarget != null)
                _yaw = playerTarget.eulerAngles.y;
            SnapRigImmediate();
        }

        public void SetSensitivity(float normalized)
        {
            _lookSensitivity = Mathf.Clamp(normalized, 0.25f, 2.5f);
            PlayerPrefs.SetFloat("Colosseum_Sensitivity", _lookSensitivity);
        }

        public void SetLockOnAllowed(bool allowed, bool autoEngage = false)
        {
            _canLockOn = allowed;
            if (!allowed)
                _isLockedOn = false;
            else if (autoEngage && bossLockAnchor != null)
                _isLockedOn = true;
        }

        public void ForceLockOn(bool state)
        {
            _isLockedOn = state && _canLockOn && bossLockAnchor != null;
        }

        public void TriggerBossIntroFraming(float durationSec = 2.15f)
        {
            _introFramingTimer = durationSec;
        }

        public void TriggerExecutionZoom(float durationSec = 1.45f)
        {
            _executionZoomTimer = durationSec;
        }

        public void TriggerFovPunch(float deltaDeg, float durationSec = 0.20f)
        {
            _fovPunchOffset = deltaDeg;
            _fovPunchTimer = durationSec;
        }

        public void TriggerDirectionalKick(Vector2 pitchYawImpulse)
        {
            _kickVel += pitchYawImpulse * 14f;
        }

        public void SetWindCameraSway(float strength01)
        {
            _windCameraSwayStrength = Mathf.Clamp01(strength01);
        }

        public void SetNarrowGapTightness(float tightness01)
        {
            _narrowGapTightness = Mathf.Clamp01(tightness01);
        }

        // Seamless multi-shot cutscene camera rig
        public void EnterCutsceneCameraMode()
        {
            if (_blendBackRoutine != null)
            {
                StopCoroutine(_blendBackRoutine);
                _blendBackRoutine = null;
            }
            if (_mainCam == null) _mainCam = Camera.main;
            if (_brain == null && _mainCam != null) _brain = _mainCam.GetComponent<CinemachineBrain>();

            _inCutsceneOverride = true;
            if (_brain != null) _brain.enabled = false;
        }

        public void SetCutsceneShot(Vector3 worldPos, Quaternion worldRot, float fov)
        {
            if (!_inCutsceneOverride) EnterCutsceneCameraMode();
            if (_mainCam == null) return;
            _mainCam.transform.SetPositionAndRotation(worldPos, worldRot);
            _mainCam.fieldOfView = fov;
        }

        public Coroutine BlendBackToGameplayCamera(float duration = 1.05f)
        {
            if (_blendBackRoutine != null) StopCoroutine(_blendBackRoutine);
            _blendBackRoutine = StartCoroutine(BlendBackRoutine(duration));
            return _blendBackRoutine;
        }

        private IEnumerator BlendBackRoutine(float duration)
        {
            if (_mainCam == null)
            {
                _inCutsceneOverride = false;
                if (_brain != null) _brain.enabled = true;
                yield break;
            }

            // Align gameplay follow rig cleanly behind player facing boss before blending
            if (playerTarget != null && bossLockAnchor != null && _isLockedOn)
            {
                Vector3 toB = bossLockAnchor.position - playerTarget.position;
                if (new Vector2(toB.x, toB.z).sqrMagnitude > 0.1f)
                    _yaw = Mathf.Atan2(toB.x, toB.z) * Mathf.Rad2Deg;
                _pitch = 6.5f;
            }
            else if (playerTarget != null)
            {
                _yaw = playerTarget.eulerAngles.y;
                _pitch = 10f;
            }
            SnapRigImmediate();

            Vector3 startPos = _mainCam.transform.position;
            Quaternion startRot = _mainCam.transform.rotation;
            float startFov = _mainCam.fieldOfView;

            float elapsed = 0f;
            float dur = Mathf.Max(0.15f, duration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float e = u * u * (3f - 2f * u);

                Vector3 pivotNow = playerTarget != null ? (playerTarget.position + Vector3.up * pivotHeight) : cameraPivot.position;
                float targetDist = _isLockedOn ? (baseDistance + 1.4f) : baseDistance;
                Quaternion rigRot = Quaternion.Euler(_pitch, _yaw, 0f);
                Vector3 goalPos = pivotNow + rigRot * new Vector3(shoulderOffsetRight, 0.34f, -targetDist);
                Quaternion goalRot = rigRot;

                _mainCam.transform.SetPositionAndRotation(Vector3.Lerp(startPos, goalPos, e), Quaternion.Slerp(startRot, goalRot, e));
                _mainCam.fieldOfView = Mathf.Lerp(startFov, baseFov, e);
                yield return null;
            }

            _inCutsceneOverride = false;
            if (_brain != null) _brain.enabled = true;
            _blendBackRoutine = null;
        }

        public void ResetBehindPlayer()
        {
            if (_blendBackRoutine != null)
            {
                StopCoroutine(_blendBackRoutine);
                _blendBackRoutine = null;
            }
            _inCutsceneOverride = false;
            if (_brain != null) _brain.enabled = true;

            if (playerTarget == null) return;
            _yaw = playerTarget.eulerAngles.y;
            _pitch = 11f;
            _introFramingTimer = 0f;
            _executionZoomTimer = 0f;
            _kickAngles = Vector2.zero;
            _kickVel = Vector2.zero;
            SnapRigImmediate();
        }

        private void Update()
        {
            if (Time.timeScale <= 0.0001f || _inCutsceneOverride) return;

            if (_canLockOn && _lockOnAction != null && _lockOnAction.WasPressedThisFrame())
            {
                _isLockedOn = !_isLockedOn;
                if (_isLockedOn && bossLockAnchor == null)
                    _isLockedOn = false;
            }
        }

        private void LateUpdate()
        {
            if (playerTarget == null || cameraPivot == null) return;

            float dt = Time.deltaTime;
            if (_introFramingTimer > 0f) _introFramingTimer = Mathf.Max(0f, _introFramingTimer - dt);
            if (_executionZoomTimer > 0f) _executionZoomTimer = Mathf.Max(0f, _executionZoomTimer - dt);
            if (_fovPunchTimer > 0f)
            {
                _fovPunchTimer = Mathf.Max(0f, _fovPunchTimer - dt);
                if (_fovPunchTimer <= 0f) _fovPunchOffset = 0f;
            }

            Vector2 kickAccel = -_kickAngles * 150f - _kickVel * 18f;
            _kickVel += kickAccel * dt;
            _kickAngles += _kickVel * dt;
            _kickAngles.x = Mathf.Clamp(_kickAngles.x, -5f, 5f);
            _kickAngles.y = Mathf.Clamp(_kickAngles.y, -5f, 5f);

            Vector3 pivotGoal = playerTarget.position + Vector3.up * pivotHeight;

            if (_isLockedOn && bossLockAnchor != null && _canLockOn)
            {
                Vector3 toBoss = bossLockAnchor.position - pivotGoal;
                float flatDist = new Vector2(toBoss.x, toBoss.z).magnitude;

                if (flatDist > 0.25f)
                {
                    float desiredYaw = Mathf.Atan2(toBoss.x, toBoss.z) * Mathf.Rad2Deg;
                    if (_executionZoomTimer > 0f) desiredYaw += 28f;
                    _yaw = Mathf.LerpAngle(_yaw, desiredYaw, 1f - Mathf.Exp(-9.5f * dt));
                }

                // Dynamic Giant-Boss upward tilt (plus extra aerial pitch & pull-back during 10m Leap/Meteor jumps so Boss stays framed!)
                float aerialT = Mathf.Clamp01((bossLockAnchor.position.y - 3.6f) / 6.0f);
                float verticalAngle = Mathf.Atan2(toBoss.y + 0.55f, Mathf.Max(2.8f, flatDist)) * Mathf.Rad2Deg;
                float minAerialPitch = Mathf.Lerp(-16f, -34f, aerialT);
                float pitchGain = Mathf.Lerp(0.68f, 0.84f, aerialT);
                float desiredPitch = Mathf.Clamp(9.5f - verticalAngle * pitchGain, minAerialPitch, 24f);
                if (_introFramingTimer > 0f) desiredPitch = -6.0f;
                else if (_executionZoomTimer > 0f) desiredPitch = 2.5f;

                _pitch = Mathf.Lerp(_pitch, desiredPitch, 1f - Mathf.Exp(-8.5f * dt));

                if (_tpFollow != null)
                {
                    float proximityT = 1f - Mathf.Clamp01((flatDist - 4.2f) / 12.5f);
                    float leapBonus = Mathf.Clamp01((bossLockAnchor.position.y - 3.0f) / 5.5f) * 3.45f;
                    float targetDist = baseDistance + proximityT * closeBossExtraDistance + leapBonus;
                    if (_executionZoomTimer > 0f) targetDist = 4.15f;
                    else if (_introFramingTimer > 0f) targetDist = 4.65f;

                    targetDist = ClampDistanceInsideArena(pivotGoal, targetDist);
                    _tpFollow.CameraDistance = Mathf.Lerp(_tpFollow.CameraDistance, targetDist, 1f - Mathf.Exp(-7.5f * dt));
                    _tpFollow.ShoulderOffset = new Vector3(_executionZoomTimer > 0f ? 0.92f : shoulderOffsetRight, _introFramingTimer > 0f ? -0.15f : 0.36f, 0f);
                }
            }
            else
            {
                if (!_inCutsceneOverride && _lookAction != null && Time.timeScale > 0.001f)
                {
                    Vector2 look = _lookAction.ReadValue<Vector2>();
                    bool isGamepad = Gamepad.current != null && Gamepad.current.rightStick.IsActuated(0.12f);
                    float scale = isGamepad ? (135f * dt * _lookSensitivity) : (0.14f * _lookSensitivity);
                    _yaw += look.x * scale;
                    _pitch = Mathf.Clamp(_pitch - look.y * scale * 0.8f, minPitch, maxPitch);
                }

                if (_tpFollow != null)
                {
                    float desiredBase = baseDistance - _narrowGapTightness * 1.45f;
                    float targetDist = ClampDistanceInsideArena(pivotGoal, desiredBase);
                    _tpFollow.CameraDistance = Mathf.Lerp(_tpFollow.CameraDistance, targetDist, 1f - Mathf.Exp(-9f * dt));
                    float shRight = Mathf.Lerp(shoulderOffsetRight * 0.75f, shoulderOffsetRight * 0.32f, _narrowGapTightness);
                    _tpFollow.ShoulderOffset = new Vector3(shRight, Mathf.Lerp(0.26f, 0.14f, _narrowGapTightness), 0f);
                }
            }

            Vector3 curPivot = cameraPivot.position;
            float nextX = Mathf.Lerp(curPivot.x, pivotGoal.x, 1f - Mathf.Exp(-18f * dt));
            float nextZ = Mathf.Lerp(curPivot.z, pivotGoal.z, 1f - Mathf.Exp(-18f * dt));
            float nextY = Mathf.Lerp(curPivot.y, pivotGoal.y, 1f - Mathf.Exp(-(_canLockOn ? 6.5f : 12.5f) * dt));
            float windRoll = 0f;
            float windPitch = 0f;
            if (_windCameraSwayStrength > 0.01f)
            {
                float wt = Time.time;
                windRoll = Mathf.Sin(wt * 2.1f) * 0.55f * _windCameraSwayStrength + Mathf.Sin(wt * 4.7f) * 0.20f * _windCameraSwayStrength;
                windPitch = Mathf.Cos(wt * 1.7f) * 0.28f * _windCameraSwayStrength;
            }
            cameraPivot.position = new Vector3(nextX, nextY, nextZ);
            cameraPivot.rotation = Quaternion.Euler(_pitch + _kickAngles.x + windPitch, _yaw + _kickAngles.y, windRoll);

            if (cinemachineCam != null)
            {
                bool sprinting = gladiatorController != null && gladiatorController.IsSprintingNow;
                float aerialFovBonus = (_isLockedOn && bossLockAnchor != null && _canLockOn)
                    ? Mathf.Clamp01((bossLockAnchor.position.y - 3.6f) / 6.0f) * 6.5f
                    : 0f;
                float narrowFovDelta = (!_isLockedOn ? -4.5f * _narrowGapTightness : 0f);
                float targetFov = baseFov + (sprinting ? 6.2f : 0f) + aerialFovBonus + (_executionZoomTimer > 0f ? -5.5f : 0f) + (_introFramingTimer > 0f ? -3.0f : 0f) + _fovPunchOffset + narrowFovDelta;
                _currentFov = Mathf.Lerp(_currentFov, Mathf.Clamp(targetFov, 48f, 78f), 1f - Mathf.Exp(-9f * dt));
                LensSettings lens = cinemachineCam.Lens;
                lens.FieldOfView = _currentFov;
                cinemachineCam.Lens = lens;
            }

            UpdatePillarObstructionFade(pivotGoal);
        }

        private void UpdatePillarObstructionFade(Vector3 playerChest)
        {
            if (arenaPillars == null || arenaPillars.Length == 0) return;
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return;

            Vector3 camPos = _mainCam.transform.position;
            Vector3 seg = playerChest - camPos;
            float segLen = seg.magnitude;
            if (segLen < 0.4f) return;
            Vector3 segDir = seg / segLen;

            for (int i = 0; i < arenaPillars.Length; i++)
            {
                DestructiblePillar pil = arenaPillars[i];
                if (pil == null || pil.IsBroken) continue;

                Vector3 toPil = pil.transform.position - camPos;
                float proj = Vector3.Dot(new Vector3(toPil.x, 0f, toPil.z), new Vector3(segDir.x, 0f, segDir.z).normalized);
                float flatSegLen = new Vector2(seg.x, seg.z).magnitude;
                if (proj > 0.2f && proj < flatSegLen + 0.4f)
                {
                    Vector2 closestXZ = new Vector2(camPos.x, camPos.z) + new Vector2(segDir.x, segDir.z).normalized * proj;
                    float distToAxis = Vector2.Distance(closestXZ, new Vector2(pil.transform.position.x, pil.transform.position.z));
                    if (distToAxis < 1.68f)
                        pil.MarkCameraObstructedThisFrame();
                }
            }
        }

        private float ClampDistanceInsideArena(Vector3 pivotPos, float desiredDist)
        {
            if (gladiatorController != null && !gladiatorController.IsArenaSealed)
                return desiredDist;
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 backDir = rot * Vector3.back;
            Vector3 testCamPos = pivotPos + backDir * desiredDist;
            Vector2 flatCam = new Vector2(testCamPos.x, testCamPos.z);

            bool inSouthCorridor = Mathf.Abs(testCamPos.x) < 3.4f && testCamPos.z < -28.5f && testCamPos.z > -41.5f;
            if (!inSouthCorridor && flatCam.magnitude > arenaSafeRadius)
            {
                float over = flatCam.magnitude - arenaSafeRadius;
                return Mathf.Max(2.1f, desiredDist - over - 0.35f);
            }
            return desiredDist;
        }

        private void SnapRigImmediate()
        {
            if (playerTarget == null || cameraPivot == null) return;
            cameraPivot.position = playerTarget.position + Vector3.up * pivotHeight;
            cameraPivot.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }
    }
}
