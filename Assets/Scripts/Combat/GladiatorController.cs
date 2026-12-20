using System;
using Colosseum.Core;
using Colosseum.Environment;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Colosseum.Combat
{
    public enum GladiatorState
    {
        Locomotion,
        Backstep,
        BackstepLunge,
        Rolling,
        Jumping,
        JumpPlunge,
        LightAttack,
        RollingAttack,
        SprintSlash,
        GuardSkid,
        GuardCounter,
        HeavyChargeHold,
        HeavyAttack,
        AshOfWar,
        DeflectRecoil,
        GuardBroken,
        Riposte,
        HitStagger,
        HeavyKnockdown,
        WakeUpRecovery,
        Dead
    }

    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(Rigidbody))]
    public class GladiatorController : MonoBehaviour
    {
        private static readonly int AnimMoveX = Animator.StringToHash("MoveX");
        private static readonly int AnimMoveZ = Animator.StringToHash("MoveZ");
        private static readonly int AnimLocoSpeed = Animator.StringToHash("LocoSpeed");

        // Base Layer (Layer 0) States
        private static readonly int StateLocomotion = Animator.StringToHash("Locomotion");
        private static readonly int StateLocomotionSheathed = Animator.StringToHash("LocomotionSheathed");
        private static readonly int StateBackstep = Animator.StringToHash("Backstep");
        private static readonly int StatePowerCounter = Animator.StringToHash("PowerCounterSlash");
        private static readonly int StateRoll = Animator.StringToHash("Roll");
        private static readonly int StateRollLeft = Animator.StringToHash("RollLeft");
        private static readonly int StateLight1 = Animator.StringToHash("LightAttack1");
        private static readonly int StateLight2 = Animator.StringToHash("LightAttack2");
        private static readonly int StateLight3 = Animator.StringToHash("LightAttack3");
        private static readonly int StateWalkAttack = Animator.StringToHash("WalkAttack");
        private static readonly int StateRollingAtk = Animator.StringToHash("RollingAttack");
        private static readonly int StateSprintSlash = Animator.StringToHash("SprintSlash");
        private static readonly int StateJumpUp = Animator.StringToHash("JumpUp");
        private static readonly int StateJumpPlunge = Animator.StringToHash("JumpPlunge");
        private static readonly int StateCrimsonEclipse = Animator.StringToHash("CrimsonEclipse");
        private static readonly int StateSheatheTransition = Animator.StringToHash("SheatheTransition");
        private static readonly int StateDrawTransition = Animator.StringToHash("DrawTransition");
        private static readonly int StateHeavyWindup = Animator.StringToHash("HeavyChargeWindup");
        private static readonly int StateHeavy = Animator.StringToHash("HeavyChargeSlam");
        private static readonly int StateDeflect = Animator.StringToHash("Deflect");
        private static readonly int StateGuardBreak = Animator.StringToHash("GuardBreak");
        private static readonly int StateRiposte = Animator.StringToHash("Riposte");
        private static readonly int StateStagger = Animator.StringToHash("HitStagger");
        private static readonly int StateKnockdownFall = Animator.StringToHash("KnockdownFall");
        private static readonly int StateKnockdownGetUp = Animator.StringToHash("KnockdownGetUp");
        private static readonly int StateDeath = Animator.StringToHash("Death");

        // Upper-Body AvatarMask Layer (Layer 1)
        private const int UpperBodyLayerIdx = 1;
        private static readonly int StateUpperEmpty = Animator.StringToHash("UpperEmpty");
        private static readonly int StateUpperGuard = Animator.StringToHash("UpperGuard");
        private static readonly int StateUpperDrink = Animator.StringToHash("UpperDrink");
        private static readonly int StateUpperSheathe = Animator.StringToHash("UpperSheathe");
        private static readonly int StateUpperDraw = Animator.StringToHash("UpperDraw");

        private static readonly int WearAmountProp = Shader.PropertyToID("_WearAmount");
        private static readonly int HitFlashProp = Shader.PropertyToID("_HitFlash");
        private static readonly int HitFlashColorProp = Shader.PropertyToID("_HitFlashColor");
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");
        private static readonly int CrimsonWashProp = Shader.PropertyToID("_CrimsonWash");
        private static readonly int CrimsonWashFrontProp = Shader.PropertyToID("_CrimsonWashFront");
        private static readonly int CrimsonWashBaseYProp = Shader.PropertyToID("_CrimsonWashBaseY");
        private static readonly int BladeSheathOpenProp = Shader.PropertyToID("_OpenProgress");
        private static readonly int BladeSheathSweepProp = Shader.PropertyToID("_TraverseRipple");
        private static readonly int BladeSheathCoreColorProp = Shader.PropertyToID("_CoreColor");

        private enum BufferedCmd { None, Dodge, Jump, Light, Heavy, Heal, AshOfWar }

        [Header("Gothic Knight V2 Native 24-Clip Mode")]
        [SerializeField] private bool useV2NativeTimings;

        [Header("References")]
        [SerializeField] private GameConfig config;
        [SerializeField] private Animator animator;
        [SerializeField] private HumanoidFootIkSolver footIkSolver;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private ColosseumCameraController cameraController;
        [SerializeField] private MinotaurBossController boss;
        [SerializeField] private DestructiblePillar[] arenaPillars;
        [SerializeField] private BreakableArenaProp[] breakableProps;
        [SerializeField] private SweptBladeHitbox swordHitbox;
        [SerializeField] private WeaponSlashTrail swordSlashTrail;
        [SerializeField] private SweptBladeHitbox offhandSwordHitbox;
        [SerializeField] private WeaponSlashTrail offhandSlashTrail;
        [SerializeField] private GameObject offhandWeaponVisual;
        [SerializeField] private Renderer riversOfBloodRenderer;
        [SerializeField] private Transform rightHandKatanaSocket;
        [SerializeField] private Transform leftHandKatanaSocket;
        [SerializeField] private Transform rightKatanaTransform;
        [SerializeField] private Transform leftKatanaTransform;
        [SerializeField] private Transform rightSheathedSlot;
        [SerializeField] private Transform leftSheathedSlot;
        [SerializeField] private ParticleSystem sacredBladeAuraParticles;
        [SerializeField] private Renderer bloodflameBladeSheathRenderer;
        [SerializeField] private GameObject crimsonVialHandProp;
        [SerializeField] private GameObject beltVialProp;
        [SerializeField] private Renderer[] knightArmorRenderers;
        [SerializeField] private Transform[] helmetStreamerSegments;
        [SerializeField] private Renderer[] battleWearRenderers;

        [Header("Stride-Synced Movement Tuning (Agile Katana)")]
        [SerializeField] private float slowWalkSpeed = 2.25f;
        [SerializeField] private float walkSpeed = 3.85f;
        [SerializeField] private float strafeSpeed = 4.10f;
        [SerializeField] private float sprintSpeed = 8.05f;
        [SerializeField] private float rollPeakSpeed = 9.8f;

        public event Action OnEmptyVialAttempt;
        public event Action OnStaminaExhaustedAttempt;
        public event Action<Vector3> OnStairwayFell;

        private CharacterController _cc;
        private Rigidbody _rb;
        private InputAction _moveAction;
        private InputAction _sprintAction;
        private InputAction _lightAction;
        private InputAction _heavyAction;
        private InputAction _dodgeAction;
        private InputAction _guardAction;
        private InputAction _healAction;

        private GladiatorState _state = GladiatorState.Locomotion;
        private float _hp;
        private float _stamina;
        private int _vialsRemaining;
        private int _effectiveMaxVials = 3;
        private float _staminaRegenCooldown;

        private float _stateTimer;
        private float _stateDuration;
        private float _desiredAnimBaseSpeed = 1f;
        private int _comboStep;
        private bool _swingWhooshPlayed;
        private bool _swingHitDelivered;
        private bool _offhandHitDelivered;
        private bool _riposteFirstHitDone;
        private Vector3 _rollDir;
        private Vector3 _skidDir;
        private float _heavyChargeTime;
        private float _heavyChargeMultiplier = 1f;
        private float _verticalVelocity;
        private bool _combatArenaSealed;
        private bool _postVictoryOpen;
        private bool _jumpLandingFeedbackFired;
        private float _footScuffCooldown;
        private bool _inputLocked;
        private bool _wasSprinting;
        private Vector3 _preGateSafeSpawn;
        private bool _stairwayFallTriggered;

        // Momentum, Sprint Hard-Stop, 180 Pivot, & Turn-In-Place
        private Vector3 _currentHorizontalVel;
        private float _hardStopTimer;
        private float _pivotPlantTimer;
        private float _prevBodyYaw;
        private float _turnStepAccumDeg;

        // Guard Counter Window, 2-Stage Corpse Piler Ash of War, & Seamless Scripted Cutscene Walk-In
        private float _guardCounterWindowTimer;
        private float _ashOfWarCooldownTimer;
        private float _sacredBuffTimer;
        private bool _ashWaveFired;
        private int _corpsePilerStage;
        private bool _corpsePilerStage2Queued;
        private bool _corpsePilerSlash2Started;
        private bool _corpsePilerWave2Fired;
        private bool _corpsePilerHit2Delivered;
        private bool _jumpPlungeSlamFired;
        private float _jumpEvadeCooldown;
        private bool _iaidoWaveFired;
        private bool _iaidoDrawPending;
        private bool _eclipseSlamFired;
        private bool _lightIsWalkAttack;
        private Vector3 _jumpHorizVel;
        private bool _isScriptedWalking;
        private Vector3 _scriptedWalkDest;
        private float _scriptedWalkSpeed = 2.65f;
        public const float AshOfWarCooldownDuration = 8.0f;
        private MaterialPropertyBlock _robEmissionMpb;
        private MaterialPropertyBlock _knightArmorMpb;
        private Quaternion[] _streamerBaseLocalRots;

        // Dual Katana Physical Axial Rail-Slide Sheathe / Draw State
        private bool _weaponsDrawn;
        private bool _isSheatheTransitioning;
        private bool _transitionTargetDrawn;
        private float _sheatheTransitionTimer;
        private float _sheatheCurrentDuration = 0.96f;
        private const float SheatheTransitionDuration = 0.96f;
        private const float ChiburiPrefixDuration = 0.16f;
        private const float RobClearLocalY = 0.89f;
        private const float UchiClearLocalY = 0.81f;
        private bool _sheatheSwapApplied;
        private bool _sheatheWithChiburi;
        private bool _sheatheUpperClipStarted;
        private bool _hasAttackedSinceSheathe;
        private bool _chiburiTriggered;
        private bool _sfxBeat1SlidePlayed;
        private bool _sfxBeat1ClickPlayed;
        private bool _sfxBeat2SlidePlayed;
        private bool _sfxBeat2ClickPlayed;
        private bool _iaidoSlideSfxPlayed;
        private float _idleCombatTimer;
        private const float AutoSheatheIdleDelay = 5.0f;

        private Transform _scabbardSocket;
        private bool _scabbardSocketCached;
        private Vector3 _scabbardBaseLocalPos;
        private Quaternion _scabbardBaseLocalRot = Quaternion.identity;
        private Vector3 _robSheathedScale = new Vector3(0.88f, 0.95f, 0.88f);
        private Vector3 _uchiSheathedScale = new Vector3(0.88f, 0.95f, 0.88f);

        // Interactive Environmental Body Awareness (Narrow-Gap Sidle, Wall-Brace, Safe Capsule, & Slope Tempo)
        private readonly RaycastHit[] _envHits = new RaycastHit[8];
        private readonly RaycastHit[] _envRayHits = new RaycastHit[8];
        private float _baseCcRadius = 0.42f;
        private float _sidleBlend;
        private float _sidleSideSign = 1f;
        private float _wallGrazeCooldown;
        private bool _scabbardSidleTucked;
        private float _lastMeasuredGapWidth = 99f;
        private bool _lastWallBraceActive;

        public float CurrentSidleBlend => _sidleBlend;
        public float LastMeasuredGapWidth => _lastMeasuredGapWidth;
        public bool IsWallBracingNow => _lastWallBraceActive;

        private struct PhysicalSheathePose
        {
            public Vector3 scabbardPosOffset;
            public Vector3 scabbardEulerOffset;
            public bool robOnRail;
            public float robSlideY;
            public float robHandBlend;
            public Vector3 robChiburiEuler;
            public bool uchiOnRail;
            public float uchiSlideY;
            public float uchiHandBlend;
            public Vector3 uchiChiburiEuler;
            public bool leftIkActive;
            public Transform leftIkSpace;
            public Vector3 leftIkLocalPos;
            public Vector3 leftElbowLocal;
            public float leftIkWeight;
            public bool rightIkActive;
            public Transform rightIkSpace;
            public Vector3 rightIkLocalPos;
            public Vector3 rightElbowLocal;
            public float rightIkWeight;
        }

        // Upper-Body Layer Overlay State
        private bool _isGuardingOverlay;
        private float _guardStartTime;
        private bool _isDrinkingOverlay;
        private float _drinkTimer;
        private const float DrinkDuration = 1.45f;
        private bool _drinkHealApplied;
        private float _crimsonWashTimer;
        private const float CrimsonWashDuration = 1.35f;
        private float _upperLayerWeight;

        private BufferedCmd _bufferedCmd = BufferedCmd.None;
        private float _bufferExpiryTime;
        private bool _suppressJumpForInteract;

        public void SetSuppressJumpForInteract(bool suppress)
        {
            _suppressJumpForInteract = suppress;
            if (suppress && _bufferedCmd == BufferedCmd.Jump)
                _bufferedCmd = BufferedCmd.None;
        }

        private float _footstepAccumDist;
        private float _heartbeatTimer;
        private float _battleWearAmount;
        private float _playerHitFlash;
        private Color _playerHitFlashColor = new Color(4.5f, 1.4f, 0.8f, 1f);
        private MaterialPropertyBlock _wearMpb;
        private MaterialPropertyBlock _bladeSheathMpb;
        private float _bladeIgnitionSweep = 1f;
        private AudioSource _bladeFlameHumSource;

        public GladiatorState State => _state;
        public Animator CharacterAnimator => animator;
        public SweptBladeHitbox SwordHitbox => swordHitbox;
        public bool IsDrinkingVialNow => _isDrinkingOverlay;
        public bool IsGuardingNow => (_isGuardingOverlay && _state == GladiatorState.Locomotion) || _state == GladiatorState.GuardSkid;
        public bool IsGuardCounterWindowOpen => _guardCounterWindowTimer > 0.02f && (_state == GladiatorState.Locomotion || _state == GladiatorState.GuardSkid || _state == GladiatorState.DeflectRecoil);
        public float CurrentHp => _hp;
        public float MaxHp => config != null ? config.maxHp : 100f;
        public float CurrentStamina => _stamina;
        public float MaxStamina => config != null ? config.maxStamina : 100f;
        public int VialsRemaining => _vialsRemaining;
        public int MaxVials => _effectiveMaxVials;
        public bool IsDead => _state == GladiatorState.Dead;
        public bool IsSprintingNow => _wasSprinting && _state == GladiatorState.Locomotion && !_isGuardingOverlay && !_isDrinkingOverlay;
        public bool IsArenaSealed => _combatArenaSealed;
        public bool IsScriptedWalking => _isScriptedWalking;
        public float AshOfWarCooldownRemaining => _ashOfWarCooldownTimer;
        public bool HasSacredBladeBuff => _sacredBuffTimer > 0f;
        public bool CanChainCorpsePiler => _state == GladiatorState.AshOfWar && _corpsePilerStage == 1 && !_corpsePilerStage2Queued;
        public bool AreWeaponsDrawn => _weaponsDrawn;
        private int ActiveLocomotionStateHash => _weaponsDrawn ? StateLocomotion : StateLocomotionSheathed;
        public float TotalDamageTaken { get; private set; }
        public int DeflectsLanded { get; private set; }

        public bool IsInvulnerable =>
            (_state == GladiatorState.Rolling && _stateTimer >= 0.03f && _stateTimer <= 0.48f)
            || (_state == GladiatorState.Backstep && _stateTimer >= 0.02f && _stateTimer <= 0.28f)
            || _state == GladiatorState.Riposte
            || _state == GladiatorState.DeflectRecoil
            || (_state == GladiatorState.HeavyKnockdown && _stateTimer <= 1.15f)
            || (_state == GladiatorState.WakeUpRecovery && _stateTimer <= 0.42f);

        // Elden Ring / Sekiro Lower-Body & Ground-Attack Jump Evasion (dodges Stomp, Shockwaves, Floor Spikes, & Low Sweeps!)
        public bool IsJumpEvadingLowAttack =>
            (_state == GladiatorState.Jumping && _stateTimer >= 0.04f && _stateTimer <= 0.76f)
            || (_state == GladiatorState.JumpPlunge && _stateTimer <= 0.46f);

        public void NotifyJumpEvadeSuccess(Vector3 threatPos)
        {
            if (_jumpEvadeCooldown > 0f) return;
            _jumpEvadeCooldown = 0.48f;
            _stamina = Mathf.Min(MaxStamina, _stamina + 16f);
            if (AudioDirector.Instance != null)
                AudioDirector.Instance.PlaySwing();
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.SpawnWorldPopup(transform.position + Vector3.up * 1.48f, "JUMP EVADE!", new Color(0.55f, 0.94f, 1.0f), 1.20f);
                CombatFeelDirector.Instance.SpawnDeflectSparks(transform.position + Vector3.up * 0.22f, 12, Vector3.up);
            }
        }

        private bool HasPoiseHyperArmor
        {
            get
            {
                float u = _stateTimer / Mathf.Max(0.1f, _stateDuration);
                if (_state == GladiatorState.HeavyAttack) return u >= 0.22f && u <= 0.60f;
                if (_state == GladiatorState.SprintSlash) return u >= 0.24f && u <= 0.62f;
                if (_state == GladiatorState.GuardCounter) return u >= 0.12f && u <= 0.64f;
                if (_state == GladiatorState.AshOfWar) return u >= 0.10f && u <= 0.68f;
                return false;
            }
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (_cc != null)
            {
                _baseCcRadius = _cc.radius;
                _cc.excludeLayers |= (1 << HumanoidFootIkSolver.FootIkSurfaceLayer);
            }
            _rb = GetComponent<Rigidbody>();
            if (_rb == null) _rb = gameObject.AddComponent<Rigidbody>();
            _rb.mass = 78f;
            _rb.useGravity = false;
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.None;
            _rb.constraints = RigidbodyConstraints.FreezeRotation;
            Physics.IgnoreLayerCollision(0, HumanoidFootIkSolver.FootIkSurfaceLayer, true);
            _wearMpb = new MaterialPropertyBlock();
            _robEmissionMpb = new MaterialPropertyBlock();
            _knightArmorMpb = new MaterialPropertyBlock();
            _bladeSheathMpb = new MaterialPropertyBlock();
            if (helmetStreamerSegments != null && helmetStreamerSegments.Length > 0)
            {
                _streamerBaseLocalRots = new Quaternion[helmetStreamerSegments.Length];
                for (int i = 0; i < helmetStreamerSegments.Length; i++)
                    _streamerBaseLocalRots[i] = helmetStreamerSegments[i] != null ? helmetStreamerSegments[i].localRotation : Quaternion.identity;
            }
            if (InputSystem.actions != null)
            {
                _moveAction = InputSystem.actions.FindAction("Player/Move");
                _sprintAction = InputSystem.actions.FindAction("Player/Sprint");
                _lightAction = InputSystem.actions.FindAction("Player/LightAttack");
                _heavyAction = InputSystem.actions.FindAction("Player/HeavyAttack");
                _dodgeAction = InputSystem.actions.FindAction("Player/Dodge");
                _guardAction = InputSystem.actions.FindAction("Player/Guard");
                _healAction = InputSystem.actions.FindAction("Player/Heal");
            }
            _prevBodyYaw = transform.eulerAngles.y;
            EnsureScabbardSocketCached();
            BreakableArenaProp.OnVolatileOilExplosion += HandleVolatileOilSplash;
            InitBladeFlameHumSource();
            ResetStatsOnly();
        }

        private void EnsureScabbardSocketCached()
        {
            if (_scabbardSocketCached && _scabbardSocket != null) return;
            Transform sParent = rightSheathedSlot != null
                ? rightSheathedSlot.parent
                : (leftSheathedSlot != null ? leftSheathedSlot.parent : null);
            if (sParent != null)
            {
                _scabbardSocket = sParent;
                _scabbardBaseLocalPos = sParent.localPosition;
                _scabbardBaseLocalRot = sParent.localRotation;
                _scabbardSocketCached = true;
            }
            if (rightSheathedSlot != null)
                _robSheathedScale = rightSheathedSlot.localScale;
            if (leftSheathedSlot != null)
                _uchiSheathedScale = leftSheathedSlot.localScale;
        }

        private void ResetScabbardAndExternalIkImmediate()
        {
            EnsureScabbardSocketCached();
            if (_scabbardSocket != null)
            {
                _scabbardSocket.localPosition = _scabbardBaseLocalPos;
                _scabbardSocket.localRotation = _scabbardBaseLocalRot;
            }
            if (footIkSolver != null)
                footIkSolver.ClearExternalHandIk();
        }

        private void InitBladeFlameHumSource()
        {
            if (rightKatanaTransform == null || _bladeFlameHumSource != null) return;
            GameObject humGo = new GameObject("BloodflameBladeHum_3D");
            humGo.transform.SetParent(rightKatanaTransform, false);
            humGo.transform.localPosition = new Vector3(0f, 0.58f, 0f);
            _bladeFlameHumSource = humGo.AddComponent<AudioSource>();
            _bladeFlameHumSource.playOnAwake = false;
            _bladeFlameHumSource.loop = true;
            _bladeFlameHumSource.spatialBlend = 0.85f;
            _bladeFlameHumSource.rolloffMode = AudioRolloffMode.Linear;
            _bladeFlameHumSource.minDistance = 1.2f;
            _bladeFlameHumSource.maxDistance = 8.5f;
            _bladeFlameHumSource.dopplerLevel = 0f;
            _bladeFlameHumSource.volume = 0f;
        }

        private void OnDestroy()
        {
            BreakableArenaProp.OnVolatileOilExplosion -= HandleVolatileOilSplash;
        }

        private void HandleVolatileOilSplash(Vector3 center, float blastRadius)
        {
            if (IsDead || IsInvulnerable || _inputLocked) return;
            Vector3 diff = transform.position - center;
            diff.y = 0f;
            if (diff.magnitude <= 2.65f)
                ReceiveBossAttack(16f, center, 0.95f, false, transform.position + Vector3.up * 1.05f);
        }

        public void SetArenaSealed(bool sealedInside)
        {
            _combatArenaSealed = sealedInside;
            if (sealedInside)
            {
                _suppressJumpForInteract = false;
                _postVictoryOpen = false;
                _idleCombatTimer = 0f;
                if (!_weaponsDrawn)
                    StartSheatheTransition(drawTarget: true);
            }
        }

        public void SetPostVictoryOpen(bool open)
        {
            _postVictoryOpen = open;
            if (open)
            {
                _combatArenaSealed = false;
                _idleCombatTimer = 2.0f;
            }
        }

        public void RestAtSiteOfGrace()
        {
            if (_state == GladiatorState.Dead) return;
            _hp = MaxHp;
            _stamina = MaxStamina;
            _vialsRemaining = _effectiveMaxVials;
            _staminaRegenCooldown = 0f;
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SpawnHealGlow(transform.position + Vector3.up * 1.0f, 24, transform);
        }

        public void SetInputLocked(bool locked)
        {
            _inputLocked = locked;
            if (locked && !_isScriptedWalking)
            {
                _currentHorizontalVel = Vector3.zero;
                CancelUpperBodyOverlays();
                if (animator != null && _state == GladiatorState.Locomotion)
                {
                    _desiredAnimBaseSpeed = 1f;
                    animator.speed = 1f;
                    animator.SetFloat(AnimMoveX, 0f);
                    animator.SetFloat(AnimMoveZ, 0f);
                    animator.SetFloat(AnimLocoSpeed, 1f);
                }
            }
            StopAllSlashTrails();
        }

        public void BeginScriptedWalkTo(Vector3 worldDestination, float speed = 2.65f)
        {
            _inputLocked = true;
            _isScriptedWalking = true;
            _scriptedWalkDest = worldDestination;
            _scriptedWalkSpeed = Mathf.Clamp(speed, 1.5f, 4.5f);
            _state = GladiatorState.Locomotion;
            _wasSprinting = false;
            CancelUpperBodyOverlays();
            if (animator != null)
            {
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(ActiveLocomotionStateHash, 0.16f, 0);
            }
        }

        public void StopScriptedWalkImmediate()
        {
            _isScriptedWalking = false;
            _currentHorizontalVel = Vector3.zero;
        }

        public void RepositionForCutsceneWithoutReset(Vector3 worldPos, Quaternion worldRot)
        {
            _isScriptedWalking = false;
            _currentHorizontalVel = Vector3.zero;
            CancelUpperBodyOverlays();
            StopAllSlashTrails();

            _cc.enabled = false;
            transform.SetPositionAndRotation(worldPos, worldRot);
            _cc.enabled = true;

            _state = GladiatorState.Locomotion;
            _stateTimer = 0f;
            _desiredAnimBaseSpeed = 1f;
            _prevBodyYaw = worldRot.eulerAngles.y;
            if (animator != null)
            {
                animator.speed = 1f;
                if (animator.layerCount > UpperBodyLayerIdx)
                    animator.SetLayerWeight(UpperBodyLayerIdx, 0f);
                animator.CrossFadeInFixedTime(ActiveLocomotionStateHash, 0.14f, 0);
                animator.SetFloat(AnimMoveX, 0f);
                animator.SetFloat(AnimMoveZ, 0f);
                animator.SetFloat(AnimLocoSpeed, 1f);
            }
        }

        public void ResetGladiator(Vector3 spawnPos, Quaternion spawnRot, bool arenaSealed)
        {
            _combatArenaSealed = arenaSealed;
            _postVictoryOpen = false;
            _stairwayFallTriggered = false;
            if (!arenaSealed) _preGateSafeSpawn = spawnPos;
            _inputLocked = false;
            _isScriptedWalking = false;
            _ashOfWarCooldownTimer = 0f;
            _sacredBuffTimer = 0f;
            _bladeIgnitionSweep = 1f;
            _corpsePilerStage = 0;
            _corpsePilerStage2Queued = false;
            UpdateBladeBloodflameAura(0f, forceImmediateClear: true);
            UpdateRiversOfBloodGlow();
            UpdateKnightArmorEyeGlow();
            ResetStatsOnly();

            _cc.enabled = false;
            transform.SetPositionAndRotation(spawnPos, spawnRot);
            _cc.enabled = true;

            _state = GladiatorState.Locomotion;
            _stateTimer = 0f;
            _desiredAnimBaseSpeed = 1f;
            _comboStep = 0;
            _bufferedCmd = BufferedCmd.None;
            _wasSprinting = false;
            _currentHorizontalVel = Vector3.zero;
            _hardStopTimer = 0f;
            _pivotPlantTimer = 0f;
            _guardCounterWindowTimer = 0f;
            _prevBodyYaw = spawnRot.eulerAngles.y;
            CancelUpperBodyOverlays();

            _isSheatheTransitioning = false;
            _sheatheTransitionTimer = 0f;
            _sheatheCurrentDuration = SheatheTransitionDuration;
            _sheatheSwapApplied = false;
            _sheatheWithChiburi = false;
            _sheatheUpperClipStarted = false;
            _hasAttackedSinceSheathe = false;
            _iaidoDrawPending = false;
            _iaidoSlideSfxPlayed = false;
            _jumpEvadeCooldown = 0f;
            _idleCombatTimer = 0f;
            _sidleBlend = 0f;
            _scabbardSidleTucked = false;
            _wallGrazeCooldown = 0f;
            if (_cc != null) _cc.radius = _baseCcRadius;
            if (cameraController != null) cameraController.SetNarrowGapTightness(0f);
            if (footIkSolver != null) footIkSolver.ClearEnvironmentalAwarenessImmediate();
            ResetScabbardAndExternalIkImmediate();
            ApplyWeaponsEquippedImmediate(arenaSealed, syncAnimator: false);

            SpringCapeController cape = GetComponentInChildren<SpringCapeController>();
            if (cape != null) cape.ResetClothPoseImmediate();

            ClearAllSlashTrailsImmediate();
            if (animator != null)
            {
                animator.speed = 1f;
                if (animator.layerCount > UpperBodyLayerIdx)
                    animator.SetLayerWeight(UpperBodyLayerIdx, 0f);
                animator.CrossFadeInFixedTime(ActiveLocomotionStateHash, 0.05f, 0);
                animator.SetFloat(AnimMoveX, 0f);
                animator.SetFloat(AnimMoveZ, 0f);
                animator.SetFloat(AnimLocoSpeed, 1f);
            }
        }

        private void ResetStatsOnly()
        {
            int baseVials = config != null ? config.maxCrimsonVials : 3;
            int bonusVials = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.GetBonusCrimsonVials() : 0;
            _effectiveMaxVials = Mathf.Max(1, baseVials + bonusVials);

            _hp = MaxHp;
            _stamina = MaxStamina;
            _vialsRemaining = _effectiveMaxVials;
            _staminaRegenCooldown = 0f;
            _battleWearAmount = 0f;
            _crimsonWashTimer = 0f;
            _suppressJumpForInteract = false;
            ApplyBattleWear(0f);
            UpdateBeltVialVisibility();
            UpdateKnightArmorEyeGlow();
            TotalDamageTaken = 0f;
            DeflectsLanded = 0;
        }

        private void CancelUpperBodyOverlays()
        {
            _isGuardingOverlay = false;
            _isDrinkingOverlay = false;
            _drinkTimer = 0f;
            _sidleBlend = 0f;
            _lastWallBraceActive = false;
            if (cameraController != null) cameraController.SetNarrowGapTightness(0f);
            if (footIkSolver != null) footIkSolver.ClearEnvironmentalAwarenessImmediate();
            if (_isSheatheTransitioning)
            {
                _isSheatheTransitioning = false;
                _sheatheSwapApplied = true;
                ResetScabbardAndExternalIkImmediate();
                ApplyWeaponsEquippedImmediate(_transitionTargetDrawn, syncAnimator: false);
            }
            else if (!_iaidoDrawPending)
            {
                ResetScabbardAndExternalIkImmediate();
            }
            if (crimsonVialHandProp != null) crimsonVialHandProp.SetActive(false);
            if (offhandWeaponVisual != null) offhandWeaponVisual.SetActive(true);
            UpdateBeltVialVisibility();
            if (animator != null && animator.layerCount > UpperBodyLayerIdx)
                animator.Play(StateUpperEmpty, UpperBodyLayerIdx, 0f);
        }

        private void StopAllSlashTrails()
        {
            if (swordSlashTrail != null) swordSlashTrail.SetEmitting(false);
            if (offhandSlashTrail != null) offhandSlashTrail.SetEmitting(false);
        }

        private void ClearAllSlashTrailsImmediate()
        {
            if (swordSlashTrail != null) swordSlashTrail.ClearImmediate();
            if (offhandSlashTrail != null) offhandSlashTrail.ClearImmediate();
        }

        private void BeginDualWeaponSwings()
        {
            _hasAttackedSinceSheathe = true;
            _swingHitDelivered = false;
            _offhandHitDelivered = false;
            if (swordHitbox != null) swordHitbox.BeginSwing();
            if (offhandSwordHitbox != null) offhandSwordHitbox.BeginSwing();
        }

        private void UpdateRiversOfBloodGlow()
        {
            if (riversOfBloodRenderer == null || _robEmissionMpb == null) return;
            Color targetGlow;
            if (!_weaponsDrawn || _state == GladiatorState.Dead)
            {
                targetGlow = new Color(0.32f, 0.03f, 0.02f, 1f);
            }
            else if (HasSacredBladeBuff || _state == GladiatorState.AshOfWar)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10.5f);
                targetGlow = Color.Lerp(new Color(6.4f, 0.28f, 0.12f, 1f), new Color(9.2f, 0.42f, 0.16f, 1f), pulse);
            }
            else
            {
                targetGlow = new Color(4.6f, 0.24f, 0.10f, 1f);
            }
            riversOfBloodRenderer.GetPropertyBlock(_robEmissionMpb, 0);
            _robEmissionMpb.SetColor(EmissionColorProp, targetGlow);
            riversOfBloodRenderer.SetPropertyBlock(_robEmissionMpb, 0);
        }

        private void UpdateBladeBloodflameAura(float dt, bool forceImmediateClear = false)
        {
            bool shouldBurn = !forceImmediateClear
                && _weaponsDrawn
                && _state != GladiatorState.Dead
                && (_sacredBuffTimer > 0f || _state == GladiatorState.AshOfWar);

            if (!shouldBurn)
            {
                if (sacredBladeAuraParticles != null && (sacredBladeAuraParticles.isPlaying || sacredBladeAuraParticles.particleCount > 0))
                    sacredBladeAuraParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                if (bloodflameBladeSheathRenderer != null)
                {
                    if (_bladeSheathMpb != null)
                    {
                        bloodflameBladeSheathRenderer.GetPropertyBlock(_bladeSheathMpb);
                        _bladeSheathMpb.SetFloat(BladeSheathOpenProp, 0f);
                        bloodflameBladeSheathRenderer.SetPropertyBlock(_bladeSheathMpb);
                    }
                    if (bloodflameBladeSheathRenderer.enabled)
                        bloodflameBladeSheathRenderer.enabled = false;
                }
                if (_bladeFlameHumSource != null && _bladeFlameHumSource.isPlaying)
                    _bladeFlameHumSource.Stop();
                return;
            }

            if (_bladeIgnitionSweep < 1f && dt > 0f)
                _bladeIgnitionSweep = Mathf.MoveTowards(_bladeIgnitionSweep, 1f, dt / 0.22f);

            float fadeTail = _state == GladiatorState.AshOfWar
                ? 1.0f
                : Mathf.Clamp01(_sacredBuffTimer / 1.35f);
            float pulse = 0.90f + 0.10f * Mathf.Sin(Time.time * 12.0f);
            float intensity = Mathf.Clamp01(fadeTail * pulse);

            if (sacredBladeAuraParticles != null && !sacredBladeAuraParticles.isPlaying)
                sacredBladeAuraParticles.Play();

            if (_bladeFlameHumSource != null && AudioDirector.Instance != null)
            {
                if (Time.timeScale <= 0.05f)
                {
                    if (_bladeFlameHumSource.isPlaying) _bladeFlameHumSource.Pause();
                }
                else
                {
                    if (_bladeFlameHumSource.clip == null)
                        _bladeFlameHumSource.clip = AudioDirector.Instance.BladeFlameHumLoopClip;
                    _bladeFlameHumSource.volume = intensity * AudioDirector.Instance.SfxVolume * 0.24f;
                    if (_bladeFlameHumSource.clip != null && !_bladeFlameHumSource.isPlaying && _bladeFlameHumSource.isActiveAndEnabled)
                        _bladeFlameHumSource.Play();
                }
            }

            if (bloodflameBladeSheathRenderer != null)
            {
                if (!bloodflameBladeSheathRenderer.enabled)
                    bloodflameBladeSheathRenderer.enabled = true;
                if (_bladeSheathMpb != null)
                {
                    bloodflameBladeSheathRenderer.GetPropertyBlock(_bladeSheathMpb);
                    _bladeSheathMpb.SetFloat(BladeSheathOpenProp, intensity);
                    _bladeSheathMpb.SetFloat(BladeSheathSweepProp, _bladeIgnitionSweep);
                    float boostHdr = _state == GladiatorState.AshOfWar ? 1.25f : 1.0f;
                    _bladeSheathMpb.SetColor(BladeSheathCoreColorProp, new Color(5.4f * boostHdr, 0.16f * boostHdr, 0.09f * boostHdr, 1f));
                    bloodflameBladeSheathRenderer.SetPropertyBlock(_bladeSheathMpb);
                }
            }
        }

        private Vector3 ComputeDualBladeConvergencePoint(float fallbackForwardDist)
        {
            Transform rTip = swordHitbox != null ? swordHitbox.BladeTip : (swordSlashTrail != null ? swordSlashTrail.BladeTip : null);
            Transform lTip = offhandSwordHitbox != null ? offhandSwordHitbox.BladeTip : (offhandSlashTrail != null ? offhandSlashTrail.BladeTip : null);
            if (rTip != null && lTip != null)
                return (rTip.position + lTip.position) * 0.5f;
            if (rTip != null)
                return rTip.position;
            return transform.position + transform.forward * fallbackForwardDist + Vector3.up * 0.85f;
        }

        private void GetPrimaryBladeSegment(out Vector3 basePos, out Vector3 tipPos)
        {
            Transform b = swordHitbox != null ? swordHitbox.BladeBase : (swordSlashTrail != null ? swordSlashTrail.BladeBase : null);
            Transform t = swordHitbox != null ? swordHitbox.BladeTip : (swordSlashTrail != null ? swordSlashTrail.BladeTip : null);
            if (b != null && t != null)
            {
                basePos = b.position;
                tipPos = t.position;
                return;
            }
            basePos = transform.position + Vector3.up * 1.05f + transform.right * 0.25f;
            tipPos = basePos + transform.forward * 0.90f;
        }

        private void UpdateBeltVialVisibility()
        {
            if (beltVialProp == null) return;
            bool shouldShow = _vialsRemaining > 0 && !_isDrinkingOverlay && _state != GladiatorState.Dead;
            if (beltVialProp.activeSelf != shouldShow)
                beltVialProp.SetActive(shouldShow);
        }

        private void UpdateKnightArmorEyeGlow()
        {
            if (knightArmorRenderers == null || knightArmorRenderers.Length == 0 || _knightArmorMpb == null) return;
            Color eyeGlow;
            if (_state == GladiatorState.Dead)
            {
                eyeGlow = Color.black;
            }
            else
            {
                // Keep helmet visor eye-slit subtle and constant; sword Bloodflame buff stays strictly on the katana steel!
                eyeGlow = new Color(3.6f, 0.14f, 0.07f, 1f);
            }

            // Top-to-bottom glossy wet crimson elixir wash sweeping from helmet crown to boots after vial shatter!
            float washIntensity = 0f;
            float washFront = 1.2f;
            if (_crimsonWashTimer > 0.001f)
            {
                float uWash = 1f - Mathf.Clamp01(_crimsonWashTimer / CrimsonWashDuration);
                float fadeIn = Mathf.Clamp01(uWash / 0.10f);
                float fadeOut = 1f - Mathf.SmoothStep(0.55f, 1.0f, uWash);
                washIntensity = fadeIn * fadeOut;
                washFront = Mathf.Lerp(1.08f, -0.14f, Mathf.Clamp01(uWash / 0.54f));
            }

            for (int i = 0; i < knightArmorRenderers.Length; i++)
            {
                Renderer r = knightArmorRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_knightArmorMpb, 0);
                _knightArmorMpb.SetColor(EmissionColorProp, eyeGlow);
                _knightArmorMpb.SetFloat(CrimsonWashProp, washIntensity);
                _knightArmorMpb.SetFloat(CrimsonWashFrontProp, washFront);
                _knightArmorMpb.SetFloat(CrimsonWashBaseYProp, transform.position.y);
                r.SetPropertyBlock(_knightArmorMpb, 0);
            }
        }

        private void UpdateHelmetStreamer(float dt)
        {
            if (helmetStreamerSegments == null || helmetStreamerSegments.Length == 0) return;
            float speed = _currentHorizontalVel.magnitude;
            float windBoost = Mathf.Clamp01(speed / Mathf.Max(1f, sprintSpeed));
            float freq = 3.2f + windBoost * 5.8f;
            float amp = 5.5f + windBoost * 16.0f;
            float liftBack = 8.0f + windBoost * 34.0f;
            float t = Time.time;

            for (int i = 0; i < helmetStreamerSegments.Length; i++)
            {
                Transform seg = helmetStreamerSegments[i];
                if (seg == null) continue;
                Quaternion baseRot = (_streamerBaseLocalRots != null && i < _streamerBaseLocalRots.Length)
                    ? _streamerBaseLocalRots[i]
                    : Quaternion.identity;
                float phase = i * 1.15f;
                float pitchWave = liftBack * (i == 0 ? 0.65f : 0.45f) + Mathf.Sin(t * freq - phase) * amp * 0.65f;
                float yawWave = Mathf.Sin(t * (freq * 0.77f) - phase * 1.2f) * amp;
                Quaternion target = baseRot * Quaternion.Euler(pitchWave, yawWave, yawWave * 0.35f);
                seg.localRotation = Quaternion.Slerp(seg.localRotation, target, 1f - Mathf.Exp(-14f * dt));
            }
        }

        public void ApplyWeaponsEquippedImmediate(bool drawn, bool syncAnimator = true)
        {
            _weaponsDrawn = drawn;
            ResetScabbardAndExternalIkImmediate();
            Transform rTarget = drawn ? rightHandKatanaSocket : rightSheathedSlot;
            Transform lTarget = drawn ? leftHandKatanaSocket : leftSheathedSlot;

            if (rightKatanaTransform != null && rTarget != null)
            {
                rightKatanaTransform.SetParent(rTarget, false);
                rightKatanaTransform.localPosition = Vector3.zero;
                rightKatanaTransform.localRotation = Quaternion.identity;
                rightKatanaTransform.localScale = Vector3.one;
            }
            if (leftKatanaTransform != null && lTarget != null)
            {
                leftKatanaTransform.SetParent(lTarget, false);
                leftKatanaTransform.localPosition = Vector3.zero;
                leftKatanaTransform.localRotation = Quaternion.identity;
                leftKatanaTransform.localScale = Vector3.one;
            }
            if (offhandWeaponVisual != null && !_isDrinkingOverlay)
                offhandWeaponVisual.SetActive(true);

            UpdateBladeBloodflameAura(0f, forceImmediateClear: !drawn);
            UpdateRiversOfBloodGlow();
            UpdateKnightArmorEyeGlow();

            if (syncAnimator && animator != null && _state == GladiatorState.Locomotion)
            {
                SyncLocomotionStatePreservingPhase();
            }
        }

        private void SyncLocomotionStatePreservingPhase()
        {
            if (animator == null || _state != GladiatorState.Locomotion) return;
            float curPhase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f;
            if (curPhase < 0f || float.IsNaN(curPhase)) curPhase = 0f;
            animator.CrossFadeInFixedTime(ActiveLocomotionStateHash, 0.16f, 0, curPhase);
        }

        private static float SmoothRange01(float edge0, float edge1, float x)
        {
            if (Mathf.Approximately(edge0, edge1)) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private void StartSheatheTransition(bool drawTarget)
        {
            if (_weaponsDrawn == drawTarget && !_isSheatheTransitioning) return;
            EnsureScabbardSocketCached();
            _isSheatheTransitioning = true;
            _transitionTargetDrawn = drawTarget;
            _sheatheTransitionTimer = 0f;
            _sheatheSwapApplied = false;
            _sheatheWithChiburi = !drawTarget && (_hasAttackedSinceSheathe || _battleWearAmount > 0.02f);
            _sheatheCurrentDuration = _sheatheWithChiburi ? (SheatheTransitionDuration + ChiburiPrefixDuration) : SheatheTransitionDuration;
            _sheatheUpperClipStarted = false;
            _chiburiTriggered = false;
            _sfxBeat1SlidePlayed = false;
            _sfxBeat1ClickPlayed = false;
            _sfxBeat2SlidePlayed = false;
            _sfxBeat2ClickPlayed = false;
            _idleCombatTimer = 0f;

            if (drawTarget)
            {
                if (useV2NativeTimings && animator != null && _state == GladiatorState.Locomotion && animator.layerCount > UpperBodyLayerIdx)
                {
                    animator.CrossFadeInFixedTime(StateUpperDraw, 0.08f, UpperBodyLayerIdx, 0f);
                    _sheatheUpperClipStarted = true;
                }
            }
            else if (!_sheatheWithChiburi)
            {
                if (useV2NativeTimings && animator != null && _state == GladiatorState.Locomotion && animator.layerCount > UpperBodyLayerIdx)
                {
                    animator.CrossFadeInFixedTime(StateUpperSheathe, 0.08f, UpperBodyLayerIdx, 0f);
                    _sheatheUpperClipStarted = true;
                }
            }
        }

        private void EnsureWeaponsDrawnImmediate(bool playDrawSfx = true)
        {
            _idleCombatTimer = 0f;
            bool wasSheathed = !_weaponsDrawn || (_isSheatheTransitioning && !_transitionTargetDrawn);
            _isSheatheTransitioning = false;
            _sheatheSwapApplied = true;
            _iaidoDrawPending = false;
            _iaidoSlideSfxPlayed = false;
            ResetScabbardAndExternalIkImmediate();
            if (!_weaponsDrawn || (rightKatanaTransform != null && rightKatanaTransform.parent != rightHandKatanaSocket)
                || (leftKatanaTransform != null && leftKatanaTransform.parent != leftHandKatanaSocket))
            {
                ApplyWeaponsEquippedImmediate(true, syncAnimator: false);
            }
            if (wasSheathed && playDrawSfx)
            {
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayKatanaDraw();
                if (CombatFeelDirector.Instance != null)
                {
                    Vector3 hipPos = rightSheathedSlot != null
                        ? rightSheathedSlot.position
                        : (transform.position + Vector3.up * 1.0f - transform.right * 0.22f);
                    CombatFeelDirector.Instance.SpawnDeflectSparks(hipPos, 10, (transform.forward + Vector3.up * 0.4f).normalized);
                }
            }
        }

        private PhysicalSheathePose EvaluatePhysicalSheatheFrame(bool isDraw, float elapsedSec, bool withChiburi)
        {
            PhysicalSheathePose pose = default;
            // Flattened forward-clear Saya-Biki: +X pitch drops front mouth down ~11 deg (clear of armor), -Z pullback brings full 88cm clear-mouth draw comfortably within right-arm reach
            Vector3 sayaPos1 = new Vector3(-0.045f, -0.025f, -0.28f);
            Vector3 sayaRot1 = new Vector3(11f, 7f, 3f);
            Vector3 sayaPos2 = new Vector3(-0.060f, -0.030f, -0.22f);
            Vector3 sayaRot2 = new Vector3(10f, -10f, 5f);
            Vector3 rightElbowHint = new Vector3(0.46f, 1.06f, -0.04f);
            Vector3 leftSayaElbowHint = new Vector3(-0.50f, 1.02f, -0.14f);
            Vector3 leftUchiElbowHint = new Vector3(-0.56f, 1.00f, -0.18f);

            if (isDraw)
            {
                float u = Mathf.Clamp01(elapsedSec / SheatheTransitionDuration);
                float sayaW1 = SmoothRange01(0.10f, 0.36f, u) * (1f - SmoothRange01(0.42f, 0.54f, u));
                float sayaW2 = SmoothRange01(0.48f, 0.74f, u) * (1f - SmoothRange01(0.80f, 0.94f, u));
                pose.scabbardPosOffset = sayaPos1 * sayaW1 + sayaPos2 * sayaW2;
                pose.scabbardEulerOffset = sayaRot1 * sayaW1 + sayaRot2 * sayaW2;

                // Beat 1: Right hand draws Rivers of Blood axially out of upper saya (0.16..0.44), then blends to hand socket (0.44..0.58)
                if (u <= 0.44f)
                {
                    pose.robOnRail = true;
                    pose.robSlideY = SmoothRange01(0.16f, 0.44f, u) * RobClearLocalY;
                    pose.robHandBlend = 0f;
                }
                else if (u < 0.58f)
                {
                    pose.robOnRail = false;
                    pose.robSlideY = RobClearLocalY;
                    pose.robHandBlend = SmoothRange01(0.44f, 0.58f, u);
                }
                else
                {
                    pose.robOnRail = false;
                    pose.robSlideY = RobClearLocalY;
                    pose.robHandBlend = 1f;
                }

                // Beat 2: Left hand draws Uchigatana axially out of lower saya (0.54..0.82), then blends to hand socket (0.82..0.96)
                if (u <= 0.82f)
                {
                    pose.uchiOnRail = true;
                    pose.uchiSlideY = SmoothRange01(0.54f, 0.82f, u) * UchiClearLocalY;
                    pose.uchiHandBlend = 0f;
                }
                else if (u < 0.96f)
                {
                    pose.uchiOnRail = false;
                    pose.uchiSlideY = UchiClearLocalY;
                    pose.uchiHandBlend = SmoothRange01(0.82f, 0.96f, u);
                }
                else
                {
                    pose.uchiOnRail = false;
                    pose.uchiSlideY = UchiClearLocalY;
                    pose.uchiHandBlend = 1f;
                }

                // Right Hand IK tracks RoB upper tsuka (just behind tsuba guard) along the rail
                float rIkW = SmoothRange01(0.05f, 0.15f, u) * (1f - SmoothRange01(0.44f, 0.56f, u));
                if (rIkW > 0.005f && rightSheathedSlot != null)
                {
                    pose.rightIkActive = true;
                    pose.rightIkSpace = rightSheathedSlot;
                    pose.rightIkLocalPos = new Vector3(0f, -pose.robSlideY + 0.08f, 0f);
                    pose.rightElbowLocal = rightElbowHint;
                    pose.rightIkWeight = rIkW;
                }

                // Left Hand IK: Beat 1 steadies upper wooden scabbard body (clear of Uchigatana hilt), Beat 2 draws Uchigatana hilt
                if (u < 0.46f)
                {
                    float lSayaW = SmoothRange01(0.06f, 0.16f, u) * (1f - SmoothRange01(0.38f, 0.46f, u)) * 0.86f;
                    if (lSayaW > 0.005f && rightSheathedSlot != null)
                    {
                        pose.leftIkActive = true;
                        pose.leftIkSpace = rightSheathedSlot;
                        pose.leftIkLocalPos = new Vector3(0f, 0.30f, 0f);
                        pose.leftElbowLocal = leftSayaElbowHint;
                        pose.leftIkWeight = lSayaW;
                    }
                }
                else
                {
                    float lUchiW = SmoothRange01(0.46f, 0.54f, u) * (1f - SmoothRange01(0.82f, 0.94f, u));
                    if (lUchiW > 0.005f && leftSheathedSlot != null)
                    {
                        pose.leftIkActive = true;
                        pose.leftIkSpace = leftSheathedSlot;
                        pose.leftIkLocalPos = new Vector3(0f, -pose.uchiSlideY + 0.02f, 0f);
                        pose.leftElbowLocal = leftUchiElbowHint;
                        pose.leftIkWeight = lUchiW;
                    }
                }
                return pose;
            }

            // SHEATHE: optional post-combat Chiburi wrist-flick prefix (0.16s), then 1-2 physical insertion (0.96s)
            float chiburiDur = withChiburi ? ChiburiPrefixDuration : 0f;
            if (withChiburi && elapsedSec < chiburiDur)
            {
                float k = Mathf.Clamp01(elapsedSec / Mathf.Max(0.01f, chiburiDur));
                float flick = Mathf.Sin(k * Mathf.PI);
                pose.robOnRail = false;
                pose.robSlideY = RobClearLocalY;
                pose.robHandBlend = 1f;
                pose.robChiburiEuler = new Vector3(16f * flick, 0f, -38f * flick);

                pose.uchiOnRail = false;
                pose.uchiSlideY = UchiClearLocalY;
                pose.uchiHandBlend = 1f;
                pose.uchiChiburiEuler = new Vector3(12f * flick, 0f, 32f * flick);

                // Brief crisp outward arm snap for Chiburi blood-flick silhouette
                if (flick > 0.02f)
                {
                    pose.rightIkActive = true;
                    pose.rightIkSpace = transform;
                    pose.rightIkLocalPos = new Vector3(0.46f + 0.14f * flick, 1.00f - 0.10f * flick, 0.24f - 0.06f * flick);
                    pose.rightElbowLocal = new Vector3(0.54f, 1.12f, -0.06f);
                    pose.rightIkWeight = flick * 0.80f;

                    pose.leftIkActive = true;
                    pose.leftIkSpace = transform;
                    pose.leftIkLocalPos = new Vector3(-0.44f - 0.12f * flick, 0.98f - 0.08f * flick, 0.22f - 0.06f * flick);
                    pose.leftElbowLocal = new Vector3(-0.54f, 1.10f, -0.06f);
                    pose.leftIkWeight = flick * 0.72f;
                }
                return pose;
            }

            float s = Mathf.Clamp01((elapsedSec - chiburiDur) / SheatheTransitionDuration);
            float shSayaW2 = SmoothRange01(0.04f, 0.18f, s) * (1f - SmoothRange01(0.38f, 0.50f, s));
            float shSayaW1 = SmoothRange01(0.42f, 0.56f, s) * (1f - SmoothRange01(0.78f, 0.94f, s));
            pose.scabbardPosOffset = sayaPos1 * shSayaW1 + sayaPos2 * shSayaW2;
            pose.scabbardEulerOffset = sayaRot1 * shSayaW1 + sayaRot2 * shSayaW2;

            // Beat 1: Left hand aligns Uchigatana to coaxial lower mouth (0.00..0.16), slides straight in (0.16..0.46)
            if (s < 0.16f)
            {
                pose.uchiOnRail = false;
                pose.uchiSlideY = UchiClearLocalY;
                pose.uchiHandBlend = 1f - SmoothRange01(0.00f, 0.16f, s);
            }
            else
            {
                pose.uchiOnRail = true;
                pose.uchiSlideY = (1f - SmoothRange01(0.16f, 0.46f, s)) * UchiClearLocalY;
                pose.uchiHandBlend = 0f;
            }

            // Beat 2: Right hand aligns Rivers of Blood to coaxial upper mouth (0.42..0.56), slides straight in (0.56..0.86)
            if (s < 0.42f)
            {
                pose.robOnRail = false;
                pose.robSlideY = RobClearLocalY;
                pose.robHandBlend = 1f;
            }
            else if (s < 0.56f)
            {
                pose.robOnRail = false;
                pose.robSlideY = RobClearLocalY;
                pose.robHandBlend = 1f - SmoothRange01(0.42f, 0.56f, s);
            }
            else
            {
                pose.robOnRail = true;
                pose.robSlideY = (1f - SmoothRange01(0.56f, 0.86f, s)) * RobClearLocalY;
                pose.robHandBlend = 0f;
            }

            // Left Hand IK: Beat 1 guides Uchigatana in, Beat 2 steadies upper wooden scabbard body for RoB
            if (s < 0.50f)
            {
                float lInW = SmoothRange01(0.04f, 0.16f, s) * (1f - SmoothRange01(0.46f, 0.50f, s));
                if (lInW > 0.005f && leftSheathedSlot != null)
                {
                    pose.leftIkActive = true;
                    pose.leftIkSpace = leftSheathedSlot;
                    pose.leftIkLocalPos = new Vector3(0f, -pose.uchiSlideY + 0.02f, 0f);
                    pose.leftElbowLocal = leftUchiElbowHint;
                    pose.leftIkWeight = lInW;
                }
            }
            else
            {
                float lSayaW = SmoothRange01(0.50f, 0.58f, s) * (1f - SmoothRange01(0.86f, 0.96f, s)) * 0.86f;
                if (lSayaW > 0.005f && rightSheathedSlot != null)
                {
                    pose.leftIkActive = true;
                    pose.leftIkSpace = rightSheathedSlot;
                    pose.leftIkLocalPos = new Vector3(0f, 0.30f, 0f);
                    pose.leftElbowLocal = leftSayaElbowHint;
                    pose.leftIkWeight = lSayaW;
                }
            }

            // Right Hand IK: Beat 2 guides Rivers of Blood upper tsuka straight into upper saya
            float rInW = SmoothRange01(0.42f, 0.56f, s) * (1f - SmoothRange01(0.86f, 0.96f, s));
            if (rInW > 0.005f && rightSheathedSlot != null)
            {
                pose.rightIkActive = true;
                pose.rightIkSpace = rightSheathedSlot;
                pose.rightIkLocalPos = new Vector3(0f, -pose.robSlideY + 0.08f, 0f);
                pose.rightElbowLocal = rightElbowHint;
                pose.rightIkWeight = rInW;
            }
            return pose;
        }

        private PhysicalSheathePose EvaluateIaidoQuickdrawFrame(float u)
        {
            PhysicalSheathePose pose = default;
            float sayaK = SmoothRange01(0.05f, 0.14f, u) * (1f - SmoothRange01(0.20f, 0.25f, u));
            pose.scabbardPosOffset = new Vector3(-0.055f, -0.020f, -0.20f) * sayaK;
            pose.scabbardEulerOffset = new Vector3(11f, -3f, 4f) * sayaK;

            if (u <= 0.21f)
            {
                pose.robOnRail = true;
                pose.robSlideY = SmoothRange01(0.08f, 0.21f, u) * RobClearLocalY;
                pose.robHandBlend = 0f;
            }
            else
            {
                pose.robOnRail = false;
                pose.robSlideY = RobClearLocalY;
                pose.robHandBlend = SmoothRange01(0.21f, 0.25f, u);
            }

            if (u <= 0.22f)
            {
                pose.uchiOnRail = true;
                pose.uchiSlideY = SmoothRange01(0.10f, 0.22f, u) * UchiClearLocalY;
                pose.uchiHandBlend = 0f;
            }
            else
            {
                pose.uchiOnRail = false;
                pose.uchiSlideY = UchiClearLocalY;
                pose.uchiHandBlend = SmoothRange01(0.22f, 0.25f, u);
            }

            // Keep left arm free for mocap Iaido crouch coil; guide right hand softly toward drawing RoB hilt
            float rW = SmoothRange01(0.04f, 0.10f, u) * (1f - SmoothRange01(0.20f, 0.25f, u)) * 0.65f;
            if (rW > 0.005f && rightSheathedSlot != null)
            {
                pose.rightIkActive = true;
                pose.rightIkSpace = rightSheathedSlot;
                pose.rightIkLocalPos = new Vector3(0f, -pose.robSlideY + 0.08f, 0f);
                pose.rightElbowLocal = new Vector3(0.48f, 1.00f, -0.14f);
                pose.rightIkWeight = rW;
            }
            return pose;
        }

        private void ApplyScabbardAndIkFromPose(in PhysicalSheathePose pose)
        {
            EnsureScabbardSocketCached();
            if (_scabbardSocket != null)
            {
                _scabbardSocket.localPosition = _scabbardBaseLocalPos + pose.scabbardPosOffset;
                _scabbardSocket.localRotation = _scabbardBaseLocalRot * Quaternion.Euler(pose.scabbardEulerOffset);
            }
            if (footIkSolver != null)
            {
                if (pose.leftIkActive || pose.rightIkActive)
                {
                    footIkSolver.SetExternalHandIk(
                        pose.leftIkActive, pose.leftIkSpace, pose.leftIkLocalPos, pose.leftElbowLocal, pose.leftIkWeight,
                        pose.rightIkActive, pose.rightIkSpace, pose.rightIkLocalPos, pose.rightElbowLocal, pose.rightIkWeight);
                }
                else
                {
                    footIkSolver.ClearExternalHandIk();
                }
            }
        }

        private static void ApplySingleBladeRailOrBlend(
            Transform blade,
            Transform sheathedSlot,
            Transform handSocket,
            Vector3 sheathedScale,
            bool onRail,
            float slideY,
            float handBlend,
            Vector3 chiburiEuler)
        {
            if (blade == null || sheathedSlot == null || handSocket == null) return;
            if (onRail)
            {
                if (blade.parent != sheathedSlot)
                    blade.SetParent(sheathedSlot, false);
                blade.localPosition = new Vector3(0f, -slideY, 0f);
                blade.localRotation = Quaternion.identity;
                blade.localScale = Vector3.one;
                return;
            }

            if (blade.parent != handSocket)
                blade.SetParent(handSocket, false);

            if (handBlend >= 0.999f)
            {
                blade.localPosition = Vector3.zero;
                blade.localRotation = chiburiEuler.sqrMagnitude > 0.001f ? Quaternion.Euler(chiburiEuler) : Quaternion.identity;
                blade.localScale = Vector3.one;
                return;
            }

            Vector3 railPosW = sheathedSlot.TransformPoint(new Vector3(0f, -slideY, 0f));
            Quaternion railRotW = sheathedSlot.rotation;
            Vector3 handPosW = handSocket.position;
            Quaternion handRotW = handSocket.rotation;
            blade.SetPositionAndRotation(
                Vector3.Lerp(railPosW, handPosW, handBlend),
                Quaternion.Slerp(railRotW, handRotW, handBlend));
            blade.localScale = Vector3.Lerp(sheathedScale, Vector3.one, handBlend);
        }

        private void ApplyPhysicalWeaponRailPoses()
        {
            if (_isSheatheTransitioning)
            {
                PhysicalSheathePose pose = EvaluatePhysicalSheatheFrame(_transitionTargetDrawn, _sheatheTransitionTimer, _sheatheWithChiburi);
                EnsureScabbardSocketCached();
                if (_scabbardSocket != null)
                {
                    _scabbardSocket.localPosition = _scabbardBaseLocalPos + pose.scabbardPosOffset;
                    _scabbardSocket.localRotation = _scabbardBaseLocalRot * Quaternion.Euler(pose.scabbardEulerOffset);
                }
                ApplySingleBladeRailOrBlend(rightKatanaTransform, rightSheathedSlot, rightHandKatanaSocket, _robSheathedScale, pose.robOnRail, pose.robSlideY, pose.robHandBlend, pose.robChiburiEuler);
                ApplySingleBladeRailOrBlend(leftKatanaTransform, leftSheathedSlot, leftHandKatanaSocket, _uchiSheathedScale, pose.uchiOnRail, pose.uchiSlideY, pose.uchiHandBlend, pose.uchiChiburiEuler);
            }
            else if (_state == GladiatorState.SprintSlash && _iaidoDrawPending)
            {
                float u = Mathf.Clamp01(_stateTimer / Mathf.Max(0.1f, _stateDuration));
                PhysicalSheathePose pose = EvaluateIaidoQuickdrawFrame(u);
                EnsureScabbardSocketCached();
                if (_scabbardSocket != null)
                {
                    _scabbardSocket.localPosition = _scabbardBaseLocalPos + pose.scabbardPosOffset;
                    _scabbardSocket.localRotation = _scabbardBaseLocalRot * Quaternion.Euler(pose.scabbardEulerOffset);
                }
                ApplySingleBladeRailOrBlend(rightKatanaTransform, rightSheathedSlot, rightHandKatanaSocket, _robSheathedScale, pose.robOnRail, pose.robSlideY, pose.robHandBlend, Vector3.zero);
                ApplySingleBladeRailOrBlend(leftKatanaTransform, leftSheathedSlot, leftHandKatanaSocket, _uchiSheathedScale, pose.uchiOnRail, pose.uchiSlideY, pose.uchiHandBlend, Vector3.zero);
            }
        }

        private void LateUpdate()
        {
            if (_state == GladiatorState.Dead) return;
            if (_isSheatheTransitioning || (_state == GladiatorState.SprintSlash && _iaidoDrawPending))
            {
                _scabbardSidleTucked = false;
                ApplyPhysicalWeaponRailPoses();
            }
            else if (_sidleBlend > 0.005f)
            {
                EnsureScabbardSocketCached();
                if (_scabbardSocket != null)
                {
                    _scabbardSocket.localPosition = _scabbardBaseLocalPos + new Vector3(0.065f, 0.025f, 0.055f) * _sidleBlend;
                    _scabbardSocket.localRotation = _scabbardBaseLocalRot * Quaternion.Euler(16f * _sidleBlend, -14f * _sidleBlend, -12f * _sidleBlend);
                    _scabbardSidleTucked = true;
                }
            }
            else if (_scabbardSidleTucked)
            {
                EnsureScabbardSocketCached();
                if (_scabbardSocket != null)
                {
                    _scabbardSocket.localPosition = _scabbardBaseLocalPos;
                    _scabbardSocket.localRotation = _scabbardBaseLocalRot;
                }
                _scabbardSidleTucked = false;
            }
        }

        private bool ProbeLateralWall(Vector3 origin, Vector3 dir, float maxDist, out float clearDist, out Vector3 hitPoint, out Vector3 hitNormal)
        {
            clearDist = 99f;
            hitPoint = origin + dir * maxDist;
            hitNormal = -dir;
            int wallMask = ~((1 << 2) | (1 << 5) | (1 << 8) | (1 << 9) | (1 << HumanoidFootIkSolver.FootIkSurfaceLayer));
            const float SphereR = 0.12f;
            Transform selfRoot = transform.root;
            Transform bossRoot = boss != null ? boss.transform.root : null;

            int count = Physics.SphereCastNonAlloc(origin, SphereR, dir, _envHits, maxDist, wallMask, QueryTriggerInteraction.Ignore);
            bool found = false;
            float bestClear = 99f;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = _envHits[i];
                if (h.collider == null || h.collider is CharacterController) continue;
                Transform hr = h.transform.root;
                if (hr == selfRoot || (bossRoot != null && hr == bossRoot)) continue;
                // Ignore near-horizontal floor/stair surfaces; only walls/pillars/rocks (> 48 deg from up)
                if (h.distance > 0.001f && Vector3.Dot(h.normal, Vector3.up) > 0.65f) continue;

                float c = h.distance + SphereR;
                if (h.distance <= 0.001f)
                {
                    // Sphere started overlapping: refine with thin ray from center using separate buffer
                    int rc = Physics.RaycastNonAlloc(origin, dir, _envRayHits, maxDist, wallMask, QueryTriggerInteraction.Ignore);
                    for (int j = 0; j < rc; j++)
                    {
                        RaycastHit rh = _envRayHits[j];
                        if (rh.collider == null || rh.collider is CharacterController) continue;
                        Transform rhr = rh.transform.root;
                        if (rhr == selfRoot || (bossRoot != null && rhr == bossRoot)) continue;
                        if (Vector3.Dot(rh.normal, Vector3.up) > 0.65f) continue;
                        if (rh.distance < bestClear)
                        {
                            bestClear = rh.distance;
                            hitPoint = rh.point;
                            hitNormal = rh.normal;
                            found = true;
                        }
                    }
                    continue;
                }
                if (c < bestClear)
                {
                    bestClear = c;
                    hitPoint = h.point;
                    hitNormal = h.normal;
                    found = true;
                }
            }
            clearDist = bestClear;
            return found;
        }

        private void TickEnvironmentalAwareness(float dt, float horizontalSpeed, bool instantPreview = false)
        {
            if (footIkSolver == null) return;
            if (_wallGrazeCooldown > 0f && !instantPreview)
                _wallGrazeCooldown = Mathf.Max(0f, _wallGrazeCooldown - dt);

            // Always probe left & right wall clearance at chest & waist heights so capsule expansion safety is always known
            Vector3 chestOrigin = transform.position + Vector3.up * 1.18f;
            Vector3 waistOrigin = transform.position + Vector3.up * 0.86f;
            bool lChestHit = ProbeLateralWall(chestOrigin, -transform.right, 1.15f, out float lChestClear, out Vector3 lHitPos, out Vector3 lHitNorm);
            bool rChestHit = ProbeLateralWall(chestOrigin, transform.right, 1.15f, out float rChestClear, out Vector3 rHitPos, out Vector3 rHitNorm);
            bool lWaistHit = ProbeLateralWall(waistOrigin, -transform.right, 1.15f, out float lWaistClear, out Vector3 lwPos, out Vector3 lwNorm);
            bool rWaistHit = ProbeLateralWall(waistOrigin, transform.right, 1.15f, out float rWaistClear, out Vector3 rwPos, out Vector3 rwNorm);

            bool leftHit = lChestHit || lWaistHit;
            bool rightHit = rChestHit || rWaistHit;
            float leftClear = Mathf.Min(lChestClear, lWaistClear);
            float rightClear = Mathf.Min(rChestClear, rWaistClear);
            if (!lChestHit && lWaistHit) { lHitPos = lwPos; lHitNorm = lwNorm; }
            if (!rChestHit && rWaistHit) { rHitPos = rwPos; rHitNorm = rwNorm; }

            _lastMeasuredGapWidth = (leftHit && rightHit) ? (leftClear + rightClear) : 99f;

            // Directional stair/slope torso weight pitch (+ uphill lean forward, - downhill counterbalance)
            float dirSlope = footIkSolver.LastDirectionalSlopeDeg;
            float slopePitch = 0f;
            if (_state == GladiatorState.Locomotion)
            {
                if (dirSlope > 4f) slopePitch = Mathf.Clamp((dirSlope - 4f) * 0.42f, 0f, 10.5f);
                else if (dirSlope < -4f) slopePitch = Mathf.Clamp((dirSlope + 4f) * 0.28f, -6.5f, 0f);
            }

            // Combat safety: sidle & wall-brace only active during calm exploration locomotion (instant-cancel on combat/sprint/overlays)
            bool envBodyAllowed = _state == GladiatorState.Locomotion
                                  && !_isGuardingOverlay
                                  && !_isDrinkingOverlay
                                  && !_isSheatheTransitioning
                                  && !IsSprintingNow
                                  && !_inputLocked;

            float targetSidle = 0f;
            float shoulderDodgeYaw = 0f;
            bool leftBrace = false;
            bool rightBrace = false;
            float leftBraceW = 0f;
            float rightBraceW = 0f;
            Vector3 leftBraceTarget = lHitPos;
            Vector3 rightBraceTarget = rHitPos;

            if (envBodyAllowed)
            {
                if (leftHit && rightHit && _lastMeasuredGapWidth < 1.36f)
                {
                    targetSidle = SmoothRange01(1.36f, 0.82f, _lastMeasuredGapWidth);
                    if (_sidleBlend < 0.20f)
                        _sidleSideSign = (leftClear <= rightClear) ? 1f : -1f;
                }
                else
                {
                    // Single-side wall proximity: subtle shoulder dodge away from wall + free-hand wall-brace when sheathed!
                    bool leftClose = leftHit && leftClear < 0.68f;
                    bool rightClose = rightHit && rightClear < 0.68f;
                    if (leftClose && (!rightClose || leftClear <= rightClear))
                    {
                        float near01 = SmoothRange01(0.68f, 0.34f, leftClear);
                        shoulderDodgeYaw = 18f * near01;
                        if (!_weaponsDrawn)
                        {
                            leftBrace = true;
                            leftBraceW = near01 * 0.88f;
                            leftBraceTarget = lHitPos + transform.forward * 0.16f + Vector3.up * 0.10f;
                        }
                    }
                    else if (rightClose)
                    {
                        float near01 = SmoothRange01(0.68f, 0.34f, rightClear);
                        shoulderDodgeYaw = -18f * near01;
                        if (!_weaponsDrawn)
                        {
                            rightBrace = true;
                            rightBraceW = near01 * 0.88f;
                            rightBraceTarget = rHitPos + transform.forward * 0.16f + Vector3.up * 0.10f;
                        }
                    }
                }
            }

            _sidleBlend = instantPreview
                ? targetSidle
                : Mathf.Lerp(_sidleBlend, targetSidle, 1f - Mathf.Exp(-9.5f * dt));

            // During active Narrow-Gap Sidle with sheathed weapons, brace hands naturally against rock crevice walls
            if (envBodyAllowed && _sidleBlend > 0.30f && !_weaponsDrawn)
            {
                float braceStrength = SmoothRange01(0.30f, 0.72f, _sidleBlend) * 0.85f;
                if (leftHit && leftClear < 0.72f)
                {
                    leftBrace = true;
                    leftBraceW = Mathf.Max(leftBraceW, braceStrength);
                    leftBraceTarget = lHitPos + transform.forward * 0.16f + Vector3.up * 0.09f;
                }
                if (rightHit && rightClear < 0.72f)
                {
                    rightBrace = true;
                    rightBraceW = Mathf.Max(rightBraceW, braceStrength);
                    rightBraceTarget = rHitPos + transform.forward * 0.16f + Vector3.up * 0.09f;
                }
            }

            _lastWallBraceActive = leftBrace || rightBrace;

            // Safe CharacterController.radius shrink/expand (only restore full radius once both sides have safe clearance!)
            if (_cc != null && !instantPreview)
            {
                float desiredRadius = Mathf.Lerp(_baseCcRadius, 0.24f, _sidleBlend);
                if (desiredRadius > _cc.radius + 0.002f)
                {
                    bool safeToExpand = (!leftHit || leftClear > desiredRadius + 0.06f)
                                        && (!rightHit || rightClear > desiredRadius + 0.06f);
                    if (safeToExpand)
                        _cc.radius = Mathf.MoveTowards(_cc.radius, desiredRadius, 1.4f * dt);
                }
                else
                {
                    _cc.radius = Mathf.MoveTowards(_cc.radius, desiredRadius, 1.8f * dt);
                }
            }

            float visualYaw = _sidleSideSign * 44f * _sidleBlend;
            float spineYaw = _sidleSideSign * 20f * _sidleBlend;
            bool lookForward = _sidleBlend > 0.15f;
            Vector3 lookAheadPos = transform.position + transform.forward * 3.2f + Vector3.up * 1.56f;

            footIkSolver.SetEnvironmentalBodyPose(visualYaw, spineYaw, shoulderDodgeYaw, slopePitch, lookForward, lookAheadPos, _sidleBlend * 0.92f);
            footIkSolver.SetWallBraceHandIk(leftBrace, leftBraceTarget, lHitNorm, leftBraceW, rightBrace, rightBraceTarget, rHitNorm, rightBraceW);

            if (cameraController != null && !instantPreview)
                cameraController.SetNarrowGapTightness(_sidleBlend);

            // Soft stone-armor graze foley with cooldown when moving past tight rock walls
            if (!instantPreview && envBodyAllowed && horizontalSpeed > 0.35f && _wallGrazeCooldown <= 0f)
            {
                float grazeLevel = Mathf.Max(_sidleBlend, Mathf.Max(leftBraceW, rightBraceW));
                if (grazeLevel > 0.42f && AudioDirector.Instance != null)
                {
                    _wallGrazeCooldown = 1.45f;
                    Vector3 grazePt = leftBrace ? leftBraceTarget : (rightBrace ? rightBraceTarget : chestOrigin);
                    AudioDirector.Instance.PlayStoneWallGraze(grazePt, grazeLevel);
                }
            }
        }

        // Batchmode / Edit-mode deterministic preview hook for environmental verification
        public void EvaluateEnvironmentalPreview(bool weaponsDrawn)
        {
            _state = GladiatorState.Locomotion;
            _inputLocked = false;
            _isGuardingOverlay = false;
            _isDrinkingOverlay = false;
            _isSheatheTransitioning = false;
            _wasSprinting = false;
            ApplyWeaponsEquippedImmediate(weaponsDrawn, syncAnimator: false);
            TickEnvironmentalAwareness(0.02f, 1.6f, instantPreview: true);
            if (_sidleBlend > 0.005f && _scabbardSocket != null)
            {
                EnsureScabbardSocketCached();
                _scabbardSocket.localPosition = _scabbardBaseLocalPos + new Vector3(0.065f, 0.025f, 0.055f) * _sidleBlend;
                _scabbardSocket.localRotation = _scabbardBaseLocalRot * Quaternion.Euler(16f * _sidleBlend, -14f * _sidleBlend, -12f * _sidleBlend);
                _scabbardSidleTucked = true;
            }
        }

        // Batchmode / Edit-mode deterministic preview hooks for physical verification
        public void ApplyPhysicalSheathePoseForPreview(bool isDraw, float normalizedU, bool withChiburi = false)
        {
            EnsureScabbardSocketCached();
            float dur = (!isDraw && withChiburi) ? (SheatheTransitionDuration + ChiburiPrefixDuration) : SheatheTransitionDuration;
            float elapsed = Mathf.Clamp01(normalizedU) * dur;
            PhysicalSheathePose pose = EvaluatePhysicalSheatheFrame(isDraw, elapsed, withChiburi);
            ApplyScabbardAndIkFromPose(pose);
            ApplySingleBladeRailOrBlend(rightKatanaTransform, rightSheathedSlot, rightHandKatanaSocket, _robSheathedScale, pose.robOnRail, pose.robSlideY, pose.robHandBlend, pose.robChiburiEuler);
            ApplySingleBladeRailOrBlend(leftKatanaTransform, leftSheathedSlot, leftHandKatanaSocket, _uchiSheathedScale, pose.uchiOnRail, pose.uchiSlideY, pose.uchiHandBlend, pose.uchiChiburiEuler);
        }

        public void ApplyIaidoQuickdrawPoseForPreview(float normalizedU)
        {
            EnsureScabbardSocketCached();
            PhysicalSheathePose pose = EvaluateIaidoQuickdrawFrame(Mathf.Clamp01(normalizedU));
            ApplyScabbardAndIkFromPose(pose);
            ApplySingleBladeRailOrBlend(rightKatanaTransform, rightSheathedSlot, rightHandKatanaSocket, _robSheathedScale, pose.robOnRail, pose.robSlideY, pose.robHandBlend, Vector3.zero);
            ApplySingleBladeRailOrBlend(leftKatanaTransform, leftSheathedSlot, leftHandKatanaSocket, _uchiSheathedScale, pose.uchiOnRail, pose.uchiSlideY, pose.uchiHandBlend, Vector3.zero);
        }

        public void ResetPhysicalSheathePreviewImmediate(bool weaponsDrawn)
        {
            _isSheatheTransitioning = false;
            _iaidoDrawPending = false;
            ApplyWeaponsEquippedImmediate(weaponsDrawn, syncAnimator: false);
        }

        private void TickSheatheSystem(float dt)
        {
            if (_state == GladiatorState.Dead) return;

            bool activeBossFight = _combatArenaSealed && boss != null && !boss.IsDead;

            // Manual toggle with [X] or [D-Pad Down] during free locomotion
            bool sheatheTogglePressed = (Keyboard.current != null && Keyboard.current.xKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.dpad.down.wasPressedThisFrame);
            if (!_inputLocked
                && _state == GladiatorState.Locomotion
                && !_isDrinkingOverlay
                && !_isGuardingOverlay
                && sheatheTogglePressed)
            {
                bool desired = _isSheatheTransitioning ? !_transitionTargetDrawn : !_weaponsDrawn;
                StartSheatheTransition(desired);
            }

            // Auto-draw smoothly when engaging Lock-On while sheathed
            if (!_weaponsDrawn && !_isSheatheTransitioning && cameraController != null && cameraController.IsLockedOn)
            {
                StartSheatheTransition(drawTarget: true);
            }

            if (_isSheatheTransitioning)
            {
                _sheatheTransitionTimer += dt;
                PhysicalSheathePose pose = EvaluatePhysicalSheatheFrame(_transitionTargetDrawn, _sheatheTransitionTimer, _sheatheWithChiburi);
                ApplyScabbardAndIkFromPose(pose);

                if (_transitionTargetDrawn)
                {
                    float u = Mathf.Clamp01(_sheatheTransitionTimer / SheatheTransitionDuration);
                    if (!_sfxBeat1SlidePlayed && u >= 0.16f)
                    {
                        _sfxBeat1SlidePlayed = true;
                        if (AudioDirector.Instance != null) AudioDirector.Instance.PlayKatanaSlide(isDraw: true, pitchOffset: 0.04f);
                    }
                    if (!_sfxBeat1ClickPlayed && u >= 0.44f)
                    {
                        _sfxBeat1ClickPlayed = true;
                        if (CombatFeelDirector.Instance != null && rightSheathedSlot != null)
                        {
                            Vector3 mouthPos = rightSheathedSlot.TransformPoint(new Vector3(0f, 0.16f, 0f));
                            CombatFeelDirector.Instance.SpawnBladeShedSparks(mouthPos, -rightSheathedSlot.up, bloodflame: true, intensity: 0.85f);
                        }
                    }
                    if (!_sheatheSwapApplied && u >= 0.50f)
                    {
                        _sheatheSwapApplied = true;
                        _weaponsDrawn = true;
                        UpdateRiversOfBloodGlow();
                        SyncLocomotionStatePreservingPhase();
                    }
                    if (!_sfxBeat2SlidePlayed && u >= 0.54f)
                    {
                        _sfxBeat2SlidePlayed = true;
                        if (AudioDirector.Instance != null) AudioDirector.Instance.PlayKatanaSlide(isDraw: true, pitchOffset: -0.06f);
                    }
                    if (!_sfxBeat2ClickPlayed && u >= 0.82f)
                    {
                        _sfxBeat2ClickPlayed = true;
                        if (CombatFeelDirector.Instance != null && leftSheathedSlot != null)
                        {
                            Vector3 lowerMouth = leftSheathedSlot.TransformPoint(new Vector3(0f, 0.16f, 0f));
                            CombatFeelDirector.Instance.SpawnBladeShedSparks(lowerMouth, -leftSheathedSlot.up, bloodflame: false, intensity: 0.72f);
                        }
                    }
                }
                else
                {
                    float chiburiDur = _sheatheWithChiburi ? ChiburiPrefixDuration : 0f;
                    if (_sheatheWithChiburi && !_chiburiTriggered && _sheatheTransitionTimer >= 0.03f)
                    {
                        _chiburiTriggered = true;
                        if (AudioDirector.Instance != null) AudioDirector.Instance.PlayChiburiFlick();
                        if (CombatFeelDirector.Instance != null)
                        {
                            Vector3 rTip = rightKatanaTransform != null
                                ? rightKatanaTransform.TransformPoint(new Vector3(0f, 0.88f, 0f))
                                : (transform.position + Vector3.up * 1.05f + transform.right * 0.45f);
                            Vector3 lTip = leftKatanaTransform != null
                                ? leftKatanaTransform.TransformPoint(new Vector3(0f, 0.80f, 0f))
                                : (transform.position + Vector3.up * 1.05f - transform.right * 0.45f);
                            CombatFeelDirector.Instance.SpawnBladeShedSparks(rTip, (transform.right * 0.72f - transform.up * 0.40f + transform.forward * 0.52f).normalized, bloodflame: true, intensity: 1.35f);
                            CombatFeelDirector.Instance.SpawnBladeShedSparks(lTip, (-transform.right * 0.72f - transform.up * 0.40f + transform.forward * 0.52f).normalized, bloodflame: false, intensity: 1.00f);
                        }
                    }
                    if (!_sheatheUpperClipStarted && _sheatheTransitionTimer >= chiburiDur)
                    {
                        _sheatheUpperClipStarted = true;
                        if (useV2NativeTimings && animator != null && _state == GladiatorState.Locomotion && animator.layerCount > UpperBodyLayerIdx)
                            animator.CrossFadeInFixedTime(StateUpperSheathe, 0.08f, UpperBodyLayerIdx, 0f);
                    }
                    if (_sheatheTransitionTimer >= chiburiDur)
                    {
                        float s = Mathf.Clamp01((_sheatheTransitionTimer - chiburiDur) / SheatheTransitionDuration);
                        if (!_sfxBeat1SlidePlayed && s >= 0.16f)
                        {
                            _sfxBeat1SlidePlayed = true;
                            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayKatanaSlide(isDraw: false, pitchOffset: -0.05f);
                        }
                        if (!_sfxBeat1ClickPlayed && s >= 0.46f)
                        {
                            _sfxBeat1ClickPlayed = true;
                            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayKatanaTsubaClick(pitchOffset: -0.05f);
                        }
                        if (!_sheatheSwapApplied && s >= 0.50f)
                        {
                            _sheatheSwapApplied = true;
                            _weaponsDrawn = false;
                            SyncLocomotionStatePreservingPhase();
                        }
                        if (!_sfxBeat2SlidePlayed && s >= 0.56f)
                        {
                            _sfxBeat2SlidePlayed = true;
                            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayKatanaSlide(isDraw: false, pitchOffset: 0.03f);
                            UpdateBladeBloodflameAura(0f, forceImmediateClear: true);
                            UpdateRiversOfBloodGlow();
                        }
                        if (!_sfxBeat2ClickPlayed && s >= 0.86f)
                        {
                            _sfxBeat2ClickPlayed = true;
                            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayKatanaTsubaClick(pitchOffset: 0.06f);
                        }
                    }
                }

                if (_sheatheTransitionTimer >= _sheatheCurrentDuration)
                {
                    _isSheatheTransitioning = false;
                    if (!_transitionTargetDrawn)
                        _hasAttackedSinceSheathe = false;
                    ApplyWeaponsEquippedImmediate(_transitionTargetDrawn, syncAnimator: !_sheatheSwapApplied);
                    if (useV2NativeTimings && animator != null && animator.layerCount > UpperBodyLayerIdx && !_isGuardingOverlay && !_isDrinkingOverlay)
                        animator.CrossFadeInFixedTime(StateUpperEmpty, 0.14f, UpperBodyLayerIdx);
                }
                return;
            }

            // Combat-aware Auto-Sheathe: NEVER interrupts active Boss fight; activates on Stairway & post-victory after 5s calm!
            if (activeBossFight)
            {
                _idleCombatTimer = 0f;
            }
            else if (_weaponsDrawn && _state == GladiatorState.Locomotion && !_isGuardingOverlay && !_isDrinkingOverlay && !_inputLocked)
            {
                _idleCombatTimer += dt;
                if (_idleCombatTimer >= AutoSheatheIdleDelay)
                {
                    _idleCombatTimer = 0f;
                    StartSheatheTransition(drawTarget: false);
                }
            }
            else if (_state != GladiatorState.Locomotion || _isGuardingOverlay)
            {
                _idleCombatTimer = 0f;
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0.0001f)
            {
                if (_bladeFlameHumSource != null && _bladeFlameHumSource.isPlaying)
                    _bladeFlameHumSource.Pause();
                return;
            }

            float hitstopMul = CombatFeelDirector.Instance != null ? CombatFeelDirector.Instance.HitstopAnimMultiplier : 1f;
            if (_playerHitFlash > 0.001f)
            {
                _playerHitFlash = Mathf.MoveTowards(_playerHitFlash, 0f, 8.5f * Time.unscaledDeltaTime);
                ApplyBattleWear(_battleWearAmount);
            }

            // During 65ms Animator-Local Hitstop, capture buffered inputs cleanly while freezing ONLY active non-dead combat states!
            CaptureInputBuffer();
            if (hitstopMul < 0.25f && _state != GladiatorState.Locomotion && _state != GladiatorState.Dead)
            {
                if (animator != null) animator.speed = _desiredAnimBaseSpeed * hitstopMul;
                return;
            }

            float dt = Time.deltaTime;
            if (_guardCounterWindowTimer > 0f) _guardCounterWindowTimer = Mathf.Max(0f, _guardCounterWindowTimer - dt);
            if (_jumpEvadeCooldown > 0f) _jumpEvadeCooldown = Mathf.Max(0f, _jumpEvadeCooldown - dt);
            if (_ashOfWarCooldownTimer > 0f) _ashOfWarCooldownTimer = Mathf.Max(0f, _ashOfWarCooldownTimer - dt);
            if (_sacredBuffTimer > 0f)
                _sacredBuffTimer = Mathf.Max(0f, _sacredBuffTimer - dt);
            if (_crimsonWashTimer > 0f)
                _crimsonWashTimer = Mathf.Max(0f, _crimsonWashTimer - dt);
            UpdateBladeBloodflameAura(dt);
            UpdateRiversOfBloodGlow();
            UpdateKnightArmorEyeGlow();
            UpdateBeltVialVisibility();
            UpdateHelmetStreamer(dt);
            if (_hardStopTimer > 0f) _hardStopTimer = Mathf.Max(0f, _hardStopTimer - dt);
            if (_pivotPlantTimer > 0f) _pivotPlantTimer = Mathf.Max(0f, _pivotPlantTimer - dt);

            TickStamina(dt);
            TickCriticalHpHeartbeat(dt);
            TickSheatheSystem(dt);
            TickEnvironmentalAwareness(dt, _currentHorizontalVel.magnitude);
            UpdateIkWeightsAndUpperLayer(dt);

            if (_state == GladiatorState.Dead)
            {
                if (animator != null) animator.speed = 1f;
                StopAllSlashTrails();
                _currentHorizontalVel = Vector3.Lerp(_currentHorizontalVel, Vector3.zero, 1f - Mathf.Exp(-8f * dt));
                ApplyGravityAndBounds(_currentHorizontalVel, dt);
                return;
            }

            if (_inputLocked)
            {
                if (_isScriptedWalking)
                {
                    TickScriptedWalk(dt);
                }
                else
                {
                    _currentHorizontalVel = Vector3.Lerp(_currentHorizontalVel, Vector3.zero, 1f - Mathf.Exp(-8f * dt));
                    ApplyGravityAndBounds(_currentHorizontalVel, dt);
                    if (animator != null)
                    {
                        animator.SetFloat(AnimMoveX, 0f, 0.16f, dt);
                        animator.SetFloat(AnimMoveZ, 0f, 0.18f, dt);
                        animator.SetFloat(AnimLocoSpeed, 1f, 0.12f, dt);
                    }
                }
                return;
            }

            Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            Vector3 worldMoveDir = ComputeCameraRelativeDirection(moveInput);

            switch (_state)
            {
                case GladiatorState.Locomotion:
                    TickLocomotionAndUpperOverlays(moveInput, worldMoveDir, dt);
                    break;
                case GladiatorState.Backstep:
                    TickBackstep(moveInput, worldMoveDir, dt);
                    break;
                case GladiatorState.Rolling:
                    TickRolling(moveInput, worldMoveDir, dt);
                    break;
                case GladiatorState.Jumping:
                    TickJumping(moveInput, worldMoveDir, dt);
                    break;
                case GladiatorState.JumpPlunge:
                    TickJumpPlunge(moveInput, worldMoveDir, dt);
                    break;
                case GladiatorState.LightAttack:
                    TickLightAttack(moveInput, worldMoveDir, dt);
                    break;
                case GladiatorState.BackstepLunge:
                case GladiatorState.RollingAttack:
                case GladiatorState.SprintSlash:
                case GladiatorState.GuardCounter:
                    TickSpecialSlash(moveInput, worldMoveDir, dt);
                    break;
                case GladiatorState.GuardSkid:
                    TickGuardSkid(moveInput, worldMoveDir, dt);
                    break;
                case GladiatorState.HeavyChargeHold:
                    TickHeavyChargeHold(worldMoveDir, dt);
                    break;
                case GladiatorState.HeavyAttack:
                    TickHeavyAttack(moveInput, worldMoveDir, dt);
                    break;
                case GladiatorState.AshOfWar:
                    TickAshOfWar(moveInput, worldMoveDir, dt);
                    break;
                case GladiatorState.HeavyKnockdown:
                    TickHeavyKnockdown(worldMoveDir, dt);
                    break;
                case GladiatorState.WakeUpRecovery:
                case GladiatorState.Riposte:
                case GladiatorState.DeflectRecoil:
                case GladiatorState.GuardBroken:
                case GladiatorState.HitStagger:
                    TickTimedRecovery(worldMoveDir, dt);
                    break;
            }

            if (animator != null)
                animator.speed = _desiredAnimBaseSpeed * hitstopMul;
        }

        private void UpdateIkWeightsAndUpperLayer(float dt)
        {
            if (footIkSolver != null)
            {
                bool groundActive = _state != GladiatorState.Jumping
                                    && _state != GladiatorState.JumpPlunge
                                    && _state != GladiatorState.Rolling
                                    && _state != GladiatorState.Backstep
                                    && _state != GladiatorState.HeavyKnockdown
                                    && _state != GladiatorState.WakeUpRecovery
                                    && _state != GladiatorState.Dead
                                    && !_stairwayFallTriggered;
                footIkSolver.SetGroundIkActive(groundActive);

                if (useV2NativeTimings)
                {
                    footIkSolver.SetTwoHandGripActive(false, 0f);
                    footIkSolver.SetDualWieldPose(DualWieldPoseMode.Off, 0f, 0f);
                    bool lookV2 = _combatArenaSealed && boss != null && !boss.IsDead
                                  && (_state == GladiatorState.Locomotion || _state == GladiatorState.GuardSkid || _state == GladiatorState.HeavyChargeHold);
                    footIkSolver.SetLookAtActive(lookV2);
                    footIkSolver.SetForwardSprintLean(IsSprintingNow ? 5.0f : 0f);
                    footIkSolver.SetSwingTorsoTwist(0f);
                }
                else
                {
                bool twoHandActive = !_isDrinkingOverlay
                                     && _state != GladiatorState.Rolling
                                     && _state != GladiatorState.Backstep
                                     && _state != GladiatorState.Jumping
                                     && _state != GladiatorState.JumpPlunge
                                     && _state != GladiatorState.HeavyKnockdown
                                     && _state != GladiatorState.WakeUpRecovery
                                     && _state != GladiatorState.Dead;

                bool inSwing = _state == GladiatorState.LightAttack
                               || _state == GladiatorState.SprintSlash
                               || _state == GladiatorState.RollingAttack
                               || _state == GladiatorState.BackstepLunge
                               || _state == GladiatorState.GuardCounter;
                footIkSolver.SetTwoHandGripActive(twoHandActive, inSwing ? 0.72f : 1.0f);

                // Hybrid Dual-Wield Left+Right Arm IK Stance, Sheathe Reach, & Attack Arcs
                float stateU = Mathf.Clamp01(_stateTimer / Mathf.Max(0.08f, _stateDuration));
                DualWieldPoseMode dualMode = DualWieldPoseMode.IdleReady;
                float dualPhase = stateU;
                if (!twoHandActive)
                {
                    dualMode = DualWieldPoseMode.Off;
                }
                else if (_isSheatheTransitioning && _state == GladiatorState.Locomotion)
                {
                    dualMode = _transitionTargetDrawn ? DualWieldPoseMode.DrawReach : DualWieldPoseMode.SheatheReach;
                    dualPhase = Mathf.Clamp01(_sheatheTransitionTimer / SheatheTransitionDuration);
                }
                else if (!_weaponsDrawn && _state == GladiatorState.Locomotion)
                {
                    // Completely free empty arms so UAL1_Standard Idle/Walk/Jog/Sprint swings naturally!
                    dualMode = DualWieldPoseMode.Off;
                }
                else if (IsGuardingNow || _state == GladiatorState.DeflectRecoil)
                {
                    dualMode = DualWieldPoseMode.XGuard;
                }
                else if (_state == GladiatorState.HeavyChargeHold)
                {
                    dualMode = DualWieldPoseMode.HeavyChargeCoil;
                }
                else if (_state == GladiatorState.LightAttack)
                {
                    dualMode = _comboStep == 1
                        ? DualWieldPoseMode.RightSlash
                        : (_comboStep == 2 ? DualWieldPoseMode.LeftSlash : DualWieldPoseMode.DualCrossSlash);
                }
                else if (_state == GladiatorState.HeavyAttack
                         || _state == GladiatorState.SprintSlash
                         || _state == GladiatorState.RollingAttack
                         || _state == GladiatorState.BackstepLunge
                         || _state == GladiatorState.GuardCounter
                         || _state == GladiatorState.Riposte)
                {
                    dualMode = DualWieldPoseMode.DualCrossSlash;
                }
                else if (_state == GladiatorState.AshOfWar)
                {
                    if (_corpsePilerStage == 2)
                    {
                        dualMode = DualWieldPoseMode.CorpsePiler3;
                    }
                    else if (_corpsePilerSlash2Started)
                    {
                        dualMode = DualWieldPoseMode.CorpsePiler2;
                        dualPhase = Mathf.Clamp01((stateU - 0.44f) / 0.46f);
                    }
                    else
                    {
                        dualMode = DualWieldPoseMode.CorpsePiler1;
                        dualPhase = Mathf.Clamp01(stateU / 0.44f);
                    }
                }
                else if (IsSprintingNow)
                {
                    dualMode = DualWieldPoseMode.SprintReady;
                }
                else if (_currentHorizontalVel.sqrMagnitude > 0.20f)
                {
                    dualMode = DualWieldPoseMode.JogReady;
                }
                footIkSolver.SetDualWieldPose(dualMode, dualPhase, 1f);

                bool lookActive = _combatArenaSealed && boss != null && !boss.IsDead
                                  && (_state == GladiatorState.Locomotion || _state == GladiatorState.GuardSkid || _state == GladiatorState.HeavyChargeHold);
                footIkSolver.SetLookAtActive(lookActive);

                float pitchLean = 0f;
                if (IsSprintingNow) pitchLean = 7.2f;
                else if (_hardStopTimer > 0f) pitchLean = -4.5f;
                else if (_state == GladiatorState.GuardSkid) pitchLean = 6.5f;
                footIkSolver.SetForwardSprintLean(pitchLean);

                // Procedural shoulder/torso swing twist
                float swingTwist = 0f;
                if (_state == GladiatorState.LightAttack)
                {
                    float u = Mathf.Clamp01(_stateTimer / Mathf.Max(0.1f, _stateDuration));
                    float dirSign = (_comboStep == 2) ? -1f : 1f;
                    swingTwist = dirSign * Mathf.Sin(u * Mathf.PI * 2f) * -11f;
                }
                else if (_state == GladiatorState.GuardCounter || _state == GladiatorState.BackstepLunge)
                {
                    float u = Mathf.Clamp01(_stateTimer / Mathf.Max(0.1f, _stateDuration));
                    swingTwist = Mathf.Sin(u * Mathf.PI * 2f) * -14f;
                }
                footIkSolver.SetSwingTorsoTwist(swingTwist);
                }
            }

            bool upperSheatheOverlay = useV2NativeTimings && _isSheatheTransitioning && _sheatheUpperClipStarted;
            float targetUpper = ((_state == GladiatorState.Locomotion || _state == GladiatorState.GuardSkid)
                && (_isGuardingOverlay || _isDrinkingOverlay || upperSheatheOverlay)) ? 1f : 0f;
            float upperRate = upperSheatheOverlay ? 13.0f : 6.5f;
            _upperLayerWeight = Mathf.MoveTowards(_upperLayerWeight, targetUpper, upperRate * dt);
            if (animator != null && animator.layerCount > UpperBodyLayerIdx)
                animator.SetLayerWeight(UpperBodyLayerIdx, _upperLayerWeight);
        }

        private void CaptureInputBuffer()
        {
            if (_inputLocked || _state == GladiatorState.Dead) return;
            float now = Time.unscaledTime;

            if (_dodgeAction != null && _dodgeAction.WasPressedThisFrame())
            {
                _bufferedCmd = BufferedCmd.Dodge;
                _bufferExpiryTime = now + 0.24f;
            }
            else if (!_suppressJumpForInteract
                     && ((Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                         || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)))
            {
                _bufferedCmd = BufferedCmd.Jump;
                _bufferExpiryTime = now + 0.24f;
            }
            else if (_lightAction != null && _lightAction.WasPressedThisFrame())
            {
                _bufferedCmd = BufferedCmd.Light;
                _bufferExpiryTime = now + 0.24f;
            }
            else if ((Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
                     || (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame && Gamepad.current.leftTrigger.isPressed))
            {
                _bufferedCmd = BufferedCmd.AshOfWar;
                _bufferExpiryTime = now + 0.26f;
            }
            else if (_heavyAction != null && _heavyAction.WasPressedThisFrame())
            {
                _bufferedCmd = BufferedCmd.Heavy;
                _bufferExpiryTime = now + 0.24f;
            }
            else if (_healAction != null && _healAction.WasPressedThisFrame())
            {
                _bufferedCmd = BufferedCmd.Heal;
                _bufferExpiryTime = now + 0.24f;
            }

            if (_bufferedCmd != BufferedCmd.None && now > _bufferExpiryTime)
                _bufferedCmd = BufferedCmd.None;
        }

        private bool ConsumeBuffer(BufferedCmd expected)
        {
            if (_bufferedCmd == expected && Time.unscaledTime <= _bufferExpiryTime)
            {
                _bufferedCmd = BufferedCmd.None;
                return true;
            }
            return false;
        }

        private void TickCriticalHpHeartbeat(float dt)
        {
            if (_state == GladiatorState.Dead || !_combatArenaSealed) return;
            float hpRatio = _hp / Mathf.Max(1f, MaxHp);
            if (hpRatio > 0f && hpRatio <= 0.25f)
            {
                _heartbeatTimer -= dt;
                if (_heartbeatTimer <= 0f)
                {
                    _heartbeatTimer = 1.05f;
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeartbeat();
                }
            }
        }

        private void TickStamina(float dt)
        {
            if (_staminaRegenCooldown > 0f)
            {
                _staminaRegenCooldown -= dt;
                return;
            }

            if (_state == GladiatorState.Locomotion)
            {
                float rate = (config != null ? config.staminaRegenPerSec : 28f) * (_isGuardingOverlay ? 0.35f : 1f);
                _stamina = Mathf.Min(MaxStamina, _stamina + rate * dt);
            }
        }

        private bool SpendStamina(float amount)
        {
            if (_stamina < 3f)
            {
                OnStaminaExhaustedAttempt?.Invoke();
                return false;
            }
            _stamina = Mathf.Max(0f, _stamina - amount);
            _staminaRegenCooldown = config != null ? config.staminaRegenDelay : 0.72f;
            return true;
        }

        private void AddBattleWear(float delta)
        {
            _battleWearAmount = Mathf.Clamp01(_battleWearAmount + delta);
            ApplyBattleWear(_battleWearAmount);
        }

        private void ApplyBattleWear(float val)
        {
            if (battleWearRenderers == null || _wearMpb == null) return;
            for (int i = 0; i < battleWearRenderers.Length; i++)
            {
                Renderer r = battleWearRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_wearMpb);
                _wearMpb.SetFloat(WearAmountProp, val);
                _wearMpb.SetFloat(HitFlashProp, _playerHitFlash);
                _wearMpb.SetColor(HitFlashColorProp, _playerHitFlashColor);
                r.SetPropertyBlock(_wearMpb);
            }
        }

        private void StrikeNearbyPillars(float reach, Vector3 dir, int structuralDmg)
        {
            if (arenaPillars == null) return;
            Vector3 strikeOrigin = transform.position + transform.forward * 1.45f;
            for (int i = 0; i < arenaPillars.Length; i++)
            {
                if (arenaPillars[i] != null && !arenaPillars[i].IsBroken)
                    arenaPillars[i].TryStrikePillar(strikeOrigin, reach, dir, structuralDmg);
            }
        }

        private void SmashNearbyProps(float radius, Vector3 dir)
        {
            if (breakableProps == null) return;
            for (int i = 0; i < breakableProps.Length; i++)
            {
                if (breakableProps[i] != null && !breakableProps[i].IsBroken)
                    breakableProps[i].TrySmashNear(transform.position, radius, dir);
            }
        }

        // Locomotion, hard-stop, 180 pivot, & turn-in-place
        private void TickLocomotionAndUpperOverlays(Vector2 rawInput, Vector3 worldMoveDir, float dt)
        {
            StopAllSlashTrails();
            _desiredAnimBaseSpeed = 1f;

            if (_isDrinkingOverlay)
            {
                _drinkTimer += dt;
                float uDrink = _drinkTimer / DrinkDuration;

                if (!_drinkHealApplied && uDrink >= 0.46f)
                {
                    _drinkHealApplied = true;
                    _vialsRemaining = Mathf.Max(0, _vialsRemaining - 1);
                    float heal = config != null ? config.vialHealAmount : 55f;
                    _hp = Mathf.Min(MaxHp, _hp + heal);

                    // Crush & shatter the vial overhead: hide intact bottle, explode 3D glass/metal shards + crimson elixir cascade!
                    Vector3 crushPos = crimsonVialHandProp != null
                        ? crimsonVialHandProp.transform.position
                        : (transform.position + Vector3.up * 2.02f);
                    if (crimsonVialHandProp != null) crimsonVialHandProp.SetActive(false);
                    _crimsonWashTimer = CrimsonWashDuration;

                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayVialCrushHeal();
                    if (CombatFeelDirector.Instance != null)
                        CombatFeelDirector.Instance.SpawnHealGlow(transform.position + Vector3.up * 1.45f, 14, transform);
                    if (CombatVfxPool.Instance != null)
                        CombatVfxPool.Instance.SpawnCrimsonVialCrush(crushPos, transform);
                }

                if (uDrink >= 0.68f && ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
                    return;

                if (_drinkTimer >= DrinkDuration)
                {
                    _isDrinkingOverlay = false;
                    if (crimsonVialHandProp != null) crimsonVialHandProp.SetActive(false);
                    if (offhandWeaponVisual != null) offhandWeaponVisual.SetActive(true);
                    UpdateBeltVialVisibility();
                    if (animator != null && animator.layerCount > UpperBodyLayerIdx)
                        animator.CrossFadeInFixedTime(StateUpperEmpty, 0.22f, UpperBodyLayerIdx);
                }
            }
            else
            {
                if (ConsumeBuffer(BufferedCmd.AshOfWar) && TryStartAshOfWar())
                    return;

                if (ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
                    return;

                if (ConsumeBuffer(BufferedCmd.Jump) && TryStartJump(worldMoveDir))
                    return;

                if (ConsumeBuffer(BufferedCmd.Heavy))
                {
                    // Guard Counter priority right after blocking/deflecting!
                    if (_guardCounterWindowTimer > 0f && TryStartGuardCounter())
                        return;
                    if (TryStartHeavyCharge())
                        return;
                }

                if (ConsumeBuffer(BufferedCmd.Light))
                {
                    if (TryTriggerRiposte()) return;
                    if (useV2NativeTimings && _guardCounterWindowTimer > 0f && TryStartGuardCounter()) return;
                    if (_wasSprinting && rawInput.sqrMagnitude > 0.25f && TryStartSprintSlash()) return;
                    bool altHeld = Keyboard.current != null && Keyboard.current.leftAltKey.isPressed;
                    bool walkOpener = useV2NativeTimings && !_wasSprinting && altHeld && rawInput.sqrMagnitude > 0.20f;
                    if (TryStartLightAttack(1, walkOpener)) return;
                }

                if (ConsumeBuffer(BufferedCmd.Heal) && TryStartHealOverlay())
                    return;

                bool wantsGuard = _guardAction != null && _guardAction.IsPressed() && _stamina > 4f;
                if (wantsGuard && !_isGuardingOverlay)
                {
                    EnsureWeaponsDrawnImmediate();
                    _isGuardingOverlay = true;
                    _guardStartTime = Time.time;
                    _wasSprinting = false;
                    if (animator != null && animator.layerCount > UpperBodyLayerIdx)
                        animator.CrossFadeInFixedTime(StateUpperGuard, 0.12f, UpperBodyLayerIdx, 0f);
                }
                else if (!wantsGuard && _isGuardingOverlay)
                {
                    _isGuardingOverlay = false;
                    if (animator != null && animator.layerCount > UpperBodyLayerIdx)
                        animator.CrossFadeInFixedTime(StateUpperEmpty, 0.18f, UpperBodyLayerIdx);
                }
            }

            bool isLocked = cameraController != null && cameraController.IsLockedOn && boss != null && !boss.IsDead;
            bool canSprint = !_isGuardingOverlay && !_isDrinkingOverlay;
            bool wantsSlowWalk = canSprint && Keyboard.current != null && Keyboard.current.leftAltKey.isPressed;
            bool wantsSprint = canSprint && !wantsSlowWalk && _sprintAction != null && _sprintAction.IsPressed() && rawInput.sqrMagnitude > 0.12f && _stamina > 2f;
            bool isSprinting = wantsSprint;

            float prevSpeed = _currentHorizontalVel.magnitude;

            // Detect Sprint Hard-Stop when releasing stick at high speed
            if (_wasSprinting && rawInput.sqrMagnitude <= 0.02f && prevSpeed > 5.8f && _hardStopTimer <= 0f)
            {
                _hardStopTimer = 0.20f;
                if (AudioDirector.Instance != null)
                {
                    AudioDirector.Instance.PlayFootstep(transform.position, 0.72f);
                    AudioDirector.Instance.PlayArmorClankAt(transform.position, 0.44f);
                }
                if (CombatFeelDirector.Instance != null)
                    CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + transform.forward * 0.35f + Vector3.up * 0.05f, 9);
            }

            // Snappy katana pivot reversal (lighter, less sluggish than greatsword)
            if (!isLocked && rawInput.sqrMagnitude > 0.25f && prevSpeed > 4.2f && _pivotPlantTimer <= 0f)
            {
                float revAngle = Vector3.Angle(_currentHorizontalVel.normalized, worldMoveDir);
                if (revAngle > 135f)
                {
                    _pivotPlantTimer = 0.12f;
                    _currentHorizontalVel *= 0.42f;
                    if (AudioDirector.Instance != null)
                    {
                        AudioDirector.Instance.PlayFootstep(transform.position, 0.58f);
                        AudioDirector.Instance.PlayArmorStepFoley(transform.position, 0.62f, !_weaponsDrawn);
                    }
                    if (CombatFeelDirector.Instance != null)
                        CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, 6);
                }
            }

            _wasSprinting = isSprinting;

            float targetSpeed = 0f;
            if (rawInput.sqrMagnitude > 0.02f)
            {
                if (_pivotPlantTimer > 0.04f)
                    targetSpeed = walkSpeed * 0.58f;
                else if (_isDrinkingOverlay)
                    targetSpeed = slowWalkSpeed * 1.05f;
                else if (_isGuardingOverlay)
                    targetSpeed = strafeSpeed * 0.62f;
                else if (wantsSlowWalk)
                    targetSpeed = slowWalkSpeed;
                else if (isSprinting)
                {
                    targetSpeed = sprintSpeed;
                    _stamina = Mathf.Max(0f, _stamina - 7.8f * dt);
                    _staminaRegenCooldown = 0.28f;
                }
                else
                {
                    targetSpeed = isLocked ? strafeSpeed : walkSpeed;
                }

                // Moderate pace smoothly on steep uphill stairs (~0.88x) and inside narrow crevices (~1.75 m/s)
                if (footIkSolver != null && footIkSolver.LastDirectionalSlopeDeg > 8f)
                {
                    float uphillMul = Mathf.Lerp(1.0f, 0.88f, SmoothRange01(8f, 26f, footIkSolver.LastDirectionalSlopeDeg));
                    targetSpeed *= uphillMul;
                }
                if (_sidleBlend > 0.05f)
                {
                    targetSpeed = Mathf.Lerp(targetSpeed, Mathf.Min(targetSpeed, 1.75f), _sidleBlend);
                }
            }

            Vector3 desiredVel = worldMoveDir * targetSpeed;
            float inertiaSharpness = desiredVel.sqrMagnitude > _currentHorizontalVel.sqrMagnitude ? 17.5f : (_hardStopTimer > 0f ? 9.5f : 13.5f);
            _currentHorizontalVel = Vector3.Lerp(_currentHorizontalVel, desiredVel, 1f - Mathf.Exp(-inertiaSharpness * dt));
            float actualSpeed = _currentHorizontalVel.magnitude;

            if ((isLocked && !isSprinting) || _isGuardingOverlay)
            {
                if (boss != null && !boss.IsDead)
                    FaceTargetSmooth(boss.transform.position, 560f, dt);
            }
            else if (worldMoveDir.sqrMagnitude > 0.01f)
            {
                Quaternion goal = Quaternion.LookRotation(worldMoveDir.normalized, Vector3.up);
                float turnRate = _pivotPlantTimer > 0f ? 920f : 740f;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, turnRate * dt);
            }

            float curYaw = transform.eulerAngles.y;
            float signedYawDelta = Mathf.DeltaAngle(_prevBodyYaw, curYaw);
            float yawRateDeg = dt > 0.0001f ? signedYawDelta / dt : 0f;
            _prevBodyYaw = curYaw;

            ApplyGravityAndBounds(_currentHorizontalVel, dt);

            if (actualSpeed > 0.35f && _cc != null && _cc.isGrounded)
            {
                _footstepAccumDist += actualSpeed * dt;
                float strideLen = isSprinting ? 2.55f : (wantsSlowWalk ? 1.32f : 1.92f);
                if (_footstepAccumDist >= strideLen)
                {
                    _footstepAccumDist -= strideLen;
                    if (AudioDirector.Instance != null)
                    {
                        AudioDirector.Instance.PlayFootstep(transform.position, isSprinting ? 0.62f : (wantsSlowWalk ? 0.32f : 0.45f));
                        AudioDirector.Instance.PlayArmorStepFoley(transform.position, isSprinting ? 0.90f : (wantsSlowWalk ? 0.16f : 0.48f), !_weaponsDrawn);
                    }
                    if (CombatFeelDirector.Instance != null)
                        CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, isSprinting ? 6 : 3);
                    if (isSprinting && _footScuffCooldown <= 0f && ArenaDecalPool.Instance != null)
                    {
                        _footScuffCooldown = 0.32f;
                        ArenaDecalPool.Instance.SpawnFootScuff(transform.position, 0.85f);
                    }
                }
            }
            else if (Mathf.Abs(yawRateDeg) > 55f)
            {
                _turnStepAccumDeg += Mathf.Abs(signedYawDelta);
                if (_turnStepAccumDeg >= 44f)
                {
                    _turnStepAccumDeg = 0f;
                    if (AudioDirector.Instance != null)
                    {
                        AudioDirector.Instance.PlayFootstep(transform.position, 0.30f);
                        AudioDirector.Instance.PlayArmorStepFoley(transform.position, 0.24f, !_weaponsDrawn);
                    }
                }
            }
            else
            {
                _footstepAccumDist = 0f;
                _turnStepAccumDeg = 0f;
            }

            if (animator != null)
            {
                float mx = 0f;
                float mz = 0f;
                float locoMult = 1.0f;

                if (actualSpeed > 0.08f)
                {
                    Vector3 localVel = transform.InverseTransformDirection(_currentHorizontalVel);
                    if ((isLocked && !isSprinting) || _isGuardingOverlay)
                    {
                        mx = Mathf.Clamp(localVel.x / strafeSpeed, -1f, 1f) * 0.50f;
                        mz = Mathf.Clamp(localVel.z / strafeSpeed, -1f, 1f) * 0.50f;
                        locoMult = Mathf.Clamp(actualSpeed / strafeSpeed, 0.65f, 1.15f);
                    }
                    else if (wantsSlowWalk || _isDrinkingOverlay)
                    {
                        mx = Mathf.Clamp(yawRateDeg / 380f, -0.12f, 0.12f);
                        mz = Mathf.Clamp(actualSpeed / slowWalkSpeed, 0f, 1f) * 0.25f;
                        locoMult = Mathf.Clamp(actualSpeed / slowWalkSpeed, 0.72f, 1.10f);
                    }
                    else if (isSprinting)
                    {
                        mx = Mathf.Clamp(yawRateDeg / 420f, -0.16f, 0.16f);
                        mz = Mathf.Lerp(0.58f, 1.00f, Mathf.Clamp01((actualSpeed - walkSpeed * 0.85f) / Mathf.Max(0.5f, sprintSpeed - walkSpeed * 0.85f)));
                        locoMult = Mathf.Clamp(actualSpeed / sprintSpeed, 0.85f, 1.12f);
                    }
                    else
                    {
                        mx = Mathf.Clamp(yawRateDeg / 380f, -0.16f, 0.16f);
                        mz = Mathf.Clamp(actualSpeed / walkSpeed, 0f, 1f) * 0.50f;
                        locoMult = Mathf.Clamp(actualSpeed / walkSpeed, 0.76f, 1.12f);
                    }
                }
                else if (Mathf.Abs(yawRateDeg) > 42f && _weaponsDrawn)
                {
                    mx = Mathf.Clamp(yawRateDeg / 240f, -0.34f, 0.34f);
                    mz = 0.05f;
                    locoMult = 0.92f;
                }

                animator.SetFloat(AnimMoveX, mx, 0.08f, dt);
                animator.SetFloat(AnimMoveZ, mz, 0.08f, dt);
                animator.SetFloat(AnimLocoSpeed, locoMult, 0.06f, dt);
            }
        }

        // Quick armored backstep & medium roll
        private bool TryStartDodgeOrBackstep(Vector2 rawInput, Vector3 worldMoveDir)
        {
            if (rawInput.sqrMagnitude <= 0.06f)
                return TryStartBackstep();
            return TryStartDodge(worldMoveDir);
        }

        public bool TryStartBackstep()
        {
            float cost = (config != null ? config.rollStaminaCost : 20f) * 0.58f;
            if (!SpendStamina(cost)) return false;

            CancelUpperBodyOverlays();
            _state = GladiatorState.Backstep;
            _wasSprinting = false;
            _stateTimer = 0f;
            _stateDuration = useV2NativeTimings ? 0.62f : 0.38f;
            _rollDir = -transform.forward;

            StopAllSlashTrails();
            if (animator != null)
            {
                _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 2.25f;
                animator.CrossFadeInFixedTime(StateBackstep, 0.08f, 0);
            }
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayRoll();
                AudioDirector.Instance.PlayArmorClankAt(transform.position, 0.48f);
            }
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.06f, 7);
            return true;
        }

        private void TickBackstep(Vector2 rawInput, Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : (u < 0.55f ? 2.10f : 1.35f);
            float hopSpeed = u < 0.58f ? Mathf.Lerp(7.4f, 4.6f, u / 0.58f) : Mathf.Lerp(4.6f, 0.5f, (u - 0.58f) / 0.42f);
            _currentHorizontalVel = _rollDir * hopSpeed;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);

            // Space -> LMB Backstep Lunge Counter-Slash!
            if (u >= 0.26f && ConsumeBuffer(BufferedCmd.Light) && TryStartBackstepLunge())
                return;

            if (u >= 0.78f && rawInput.sqrMagnitude > 0.15f)
            {
                ReturnToLocomotion(0.16f);
                return;
            }

            if (_stateTimer >= _stateDuration)
                ReturnToLocomotion(0.16f);
        }

        public bool TryStartDodge(Vector3 worldMoveDir)
        {
            float cost = (config != null ? config.rollStaminaCost : 20f) * 0.85f;
            if (!SpendStamina(cost)) return false;

            CancelUpperBodyOverlays();
            _state = GladiatorState.Rolling;
            _wasSprinting = false;
            _stateTimer = 0f;
            _stateDuration = useV2NativeTimings ? 0.68f : 0.66f;
            _rollDir = worldMoveDir.sqrMagnitude > 0.04f ? worldMoveDir.normalized : -transform.forward;

            StopAllSlashTrails();
            if (animator != null)
            {
                _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.88f;
                int rollState = (useV2NativeTimings && Vector3.Dot(transform.right, _rollDir) < -0.15f) ? StateRollLeft : StateRoll;
                animator.CrossFadeInFixedTime(rollState, 0.10f, 0);
            }
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayRoll();
                AudioDirector.Instance.PlayArmorClankAt(transform.position, 0.68f);
            }
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.08f, 8);
            if (_footScuffCooldown <= 0f && ArenaDecalPool.Instance != null)
            {
                _footScuffCooldown = 0.35f;
                ArenaDecalPool.Instance.SpawnFootScuff(transform.position, 0.95f);
            }

            AddBattleWear(0.035f);
            return true;
        }

        private void TickRolling(Vector2 rawInput, Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            Quaternion rollRot = Quaternion.LookRotation(_rollDir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, rollRot, 760f * dt);

            _desiredAnimBaseSpeed = useV2NativeTimings ? 1.02f : (u < 0.56f ? 1.66f : 1.28f);

            float bellSpeed = u < 0.15f
                ? Mathf.Lerp(4.2f, rollPeakSpeed, u / 0.15f)
                : (u < 0.58f ? rollPeakSpeed : Mathf.Lerp(rollPeakSpeed, 2.2f, (u - 0.58f) / 0.42f));

            _currentHorizontalVel = _rollDir * bellSpeed;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);
            SmashNearbyProps(1.1f, _rollDir);

            if (u >= 0.48f && ConsumeBuffer(BufferedCmd.Light) && TryStartRollingAttack())
                return;

            if (u >= 0.82f && rawInput.sqrMagnitude > 0.15f)
            {
                ReturnToLocomotion(0.22f);
                return;
            }

            if (_stateTimer >= _stateDuration)
                ReturnToLocomotion(0.20f);
        }

        // [ E / Gamepad A ] AGILE NINJA JUMP & MID-AIR TWIN-X JUMP PLUNGE
        public bool TryStartJump(Vector3 worldMoveDir)
        {
            if (_cc != null && !_cc.isGrounded) return false;
            if (!SpendStamina(10f)) return false;

            // Keep weapons naturally sheathed when jumping on outer stairway; ensure drawn inside boss arena!
            if (_combatArenaSealed)
                EnsureWeaponsDrawnImmediate();
            CancelUpperBodyOverlays();
            StopAllSlashTrails();
            _state = GladiatorState.Jumping;
            _wasSprinting = false;
            _jumpLandingFeedbackFired = false;
            _stateTimer = 0f;
            _stateDuration = 0.88f;
            _verticalVelocity = useV2NativeTimings ? 8.6f : 4.6f;
            _jumpHorizVel = worldMoveDir.sqrMagnitude > 0.04f
                ? worldMoveDir.normalized * Mathf.Max(walkSpeed * 1.15f, _currentHorizontalVel.magnitude)
                : _currentHorizontalVel * 0.72f;

            if (worldMoveDir.sqrMagnitude > 0.04f)
                transform.rotation = Quaternion.LookRotation(worldMoveDir.normalized, Vector3.up);

            if (animator != null)
            {
                _desiredAnimBaseSpeed = 1.0f;
                animator.CrossFadeInFixedTime(StateJumpUp, 0.08f, 0);
            }
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayRoll();
                AudioDirector.Instance.PlayArmorClankAt(transform.position, 0.42f);
            }
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, 10);
            return true;
        }

        private void TickJumping(Vector2 rawInput, Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            _desiredAnimBaseSpeed = 1.0f;

            if (worldMoveDir.sqrMagnitude > 0.04f)
            {
                _jumpHorizVel = Vector3.Lerp(_jumpHorizVel, worldMoveDir.normalized * (walkSpeed * 1.15f), 4.4f * dt);
                Quaternion goal = Quaternion.LookRotation(worldMoveDir.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, 380f * dt);
            }
            _currentHorizontalVel = _jumpHorizVel;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);

            // Press [LMB] or [Heavy] mid-air -> High-Poise Agile Ninja Twin-X Jump Plunge!
            if (u >= 0.06f && u <= 0.82f && (ConsumeBuffer(BufferedCmd.Light) || ConsumeBuffer(BufferedCmd.Heavy)))
            {
                if (TryStartJumpPlunge())
                    return;
            }

            if (u >= 0.48f && _cc != null && _cc.isGrounded && !_jumpLandingFeedbackFired)
            {
                _jumpLandingFeedbackFired = true;
                if (AudioDirector.Instance != null)
                {
                    AudioDirector.Instance.PlayJumpLand(transform.position);
                    AudioDirector.Instance.PlayArmorClankAt(transform.position, 0.34f);
                }
                if (CombatFeelDirector.Instance != null)
                    CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, 12);
                if (ArenaDecalPool.Instance != null)
                    ArenaDecalPool.Instance.SpawnFootScuff(transform.position, 0.92f);
            }

            if (u >= 0.72f && _cc != null && _cc.isGrounded)
            {
                if (ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
                    return;
                if (rawInput.sqrMagnitude > 0.15f)
                {
                    ReturnToLocomotion(0.16f);
                    return;
                }
            }

            if (_stateTimer >= _stateDuration)
                ReturnToLocomotion(0.18f);
        }

        public bool TryStartJumpPlunge()
        {
            float cost = (config != null ? config.heavyStaminaCost : 30f) * 0.62f;
            if (!SpendStamina(cost)) return false;

            EnsureWeaponsDrawnImmediate();
            CancelUpperBodyOverlays();
            _state = GladiatorState.JumpPlunge;
            _stateTimer = 0f;
            _stateDuration = 0.96f;
            _swingWhooshPlayed = false;
            _jumpPlungeSlamFired = false;
            BeginDualWeaponSwings();

            if (animator != null)
            {
                _desiredAnimBaseSpeed = 1.0f;
                animator.CrossFadeInFixedTime(StateJumpPlunge, 0.10f, 0);
            }
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayKnightHeavyEffort();
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, 6);
            return true;
        }

        private void TickJumpPlunge(Vector2 rawInput, Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            _desiredAnimBaseSpeed = 1.0f;

            if (u < 0.34f) SmoothTrackBossDuringWindup(520f, dt);

            float diveSpeed = u < 0.56f ? Mathf.Lerp(6.8f, 3.2f, u / 0.56f) : 0.25f;
            _currentHorizontalVel = transform.forward * diveSpeed;
            if (u >= 0.20f && _verticalVelocity > -12.0f)
                _verticalVelocity -= 24f * dt;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);
            SmashNearbyProps(1.75f, transform.forward);

            if (!_swingWhooshPlayed && u >= 0.32f)
            {
                _swingWhooshPlayed = true;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwing();
            }

            bool trailOn = u >= 0.26f && u <= 0.64f;
            if (swordSlashTrail != null) swordSlashTrail.SetEmitting(trailOn, fieryEmber: HasSacredBladeBuff || u >= 0.44f, boostLevel: HasSacredBladeBuff ? 1.35f : 0.85f);
            if (offhandSlashTrail != null) offhandSlashTrail.SetEmitting(trailOn, fieryEmber: false, boostLevel: 0.65f);

            // High-Payoff Elden Ring Aerial Punish: strong damage & 62 total Poise Break!
            float plungeDmg = (config != null ? config.heavySlamDamage : 58f) * 1.20f;
            if (!_swingHitDelivered && u >= 0.32f && u <= 0.62f)
                TryDeliverBladeStrike(swordHitbox, plungeDmg * 0.60f, 36f, isHeavy: true, bleedBuildUp: 28f, ref _swingHitDelivered);
            if (!_offhandHitDelivered && offhandSwordHitbox != null && u >= 0.36f && u <= 0.64f)
                TryDeliverBladeStrike(offhandSwordHitbox, plungeDmg * 0.52f, 26f, isHeavy: false, bleedBuildUp: 20f, ref _offhandHitDelivered);

            if (!_jumpPlungeSlamFired && u >= 0.56f)
            {
                _jumpPlungeSlamFired = true;
                Vector3 converge = ComputeDualBladeConvergencePoint(1.25f);
                Vector3 slamPt = new Vector3(converge.x, transform.position.y + 0.04f, converge.z);
                StrikeNearbyPillars(2.5f, transform.forward, 1);
                if (footIkSolver != null) footIkSolver.TriggerWeightSquat(0.95f, 7.2f);
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlamAt(slamPt);
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.42f);
                    CombatFeelDirector.Instance.TriggerRumble(0.48f, 0.34f, 0.16f);
                    CombatFeelDirector.Instance.SpawnGroundDust(slamPt, 22, leaveCrater: true, craterSize: 2.5f);
                }
                if (CombatVfxPool.Instance != null)
                {
                    CombatVfxPool.Instance.SpawnShockwaveRing(slamPt + Vector3.up * 0.14f, endRadius: 3.6f, duration: 0.28f, fieryInferno: HasSacredBladeBuff, heightScale: 0.85f);
                    CombatVfxPool.Instance.SpawnStoneShrapnel(slamPt + Vector3.up * 0.18f, 10, 0.92f);
                    CombatVfxPool.Instance.SpawnClashLight(slamPt + Vector3.up * 0.55f, new Color(1.0f, 0.32f, 0.20f), 7.5f, 5.5f, 0.14f);
                }
                if (cameraController != null)
                {
                    cameraController.TriggerFovPunch(-3.0f, 0.20f);
                    cameraController.TriggerDirectionalKick(new Vector2(1.7f, 0f));
                }
            }

            if (u >= 0.68f && ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
            {
                StopAllSlashTrails();
                return;
            }
            if (u >= 0.82f && rawInput.sqrMagnitude > 0.2f)
            {
                StopAllSlashTrails();
                ReturnToLocomotion(0.18f);
                return;
            }
            if (_stateTimer >= _stateDuration)
            {
                StopAllSlashTrails();
                ReturnToLocomotion(0.20f);
            }
        }

        // Guard skid & guard counter
        private void TickGuardSkid(Vector2 rawInput, Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            _desiredAnimBaseSpeed = 1f;

            float skidSpeed = Mathf.Lerp(6.2f, 0.2f, u * u);
            _currentHorizontalVel = _skidDir * skidSpeed;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);

            if (u < 0.65f && UnityEngine.Random.value < 0.45f && CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, 3);

            // Instant Guard Counter out of Guard Skid!
            if (u >= 0.16f && ConsumeBuffer(BufferedCmd.Heavy) && TryStartGuardCounter())
                return;

            if (u >= 0.45f && ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
                return;

            if (_stateTimer >= _stateDuration)
            {
                _state = GladiatorState.Locomotion;
                _stateTimer = 0f;
            }
        }

        private bool TryStartGuardCounter()
        {
            float cost = (config != null ? config.heavyStaminaCost : 30f) * 0.72f;
            if (!SpendStamina(cost)) return false;

            EnsureWeaponsDrawnImmediate();
            _guardCounterWindowTimer = 0f;
            CancelUpperBodyOverlays();
            _state = GladiatorState.GuardCounter;
            _stateTimer = 0f;
            _stateDuration = useV2NativeTimings ? 1.04f : 0.76f;
            _swingWhooshPlayed = false;
            BeginDualWeaponSwings();

            // Signature Elden Ring Guard-Counter Golden Flash & Steel Ring!
            Vector3 hiltPos = transform.position + Vector3.up * 1.32f + transform.forward * 0.45f;
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayDeflect();
                AudioDirector.Instance.PlayKnightHeavyEffort();
            }
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.SpawnDeflectSparks(hiltPos, 18, transform.up);
                CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, 10);
            }
            if (CombatVfxPool.Instance != null)
                CombatVfxPool.Instance.SpawnClashLight(hiltPos, new Color(1.0f, 0.86f, 0.42f), 7.0f, 5.0f, 0.12f);
            if (cameraController != null)
            {
                cameraController.TriggerFovPunch(-2.8f, 0.18f);
                cameraController.TriggerDirectionalKick(new Vector2(-1.4f, 0.8f));
            }

            if (animator != null)
            {
                _desiredAnimBaseSpeed = useV2NativeTimings ? 1.04f : 0.72f;
                animator.CrossFadeInFixedTime(StatePowerCounter, 0.11f, 0);
            }
            return true;
        }

        // Smooth C1 FromSoftware Swing Time-Warping Curve (Fluid Coil -> Explosive Whip -> Responsive Recovery!)
        private static float EvaluateFromSoftSwingSpeed(float u, float windupEnd, float strikeEnd, float windupSpd, float whipSpd, float settleSpd)
        {
            if (u < windupEnd)
            {
                float t = Mathf.Clamp01(u / Mathf.Max(0.02f, windupEnd));
                float s = t * t * (3f - 2f * t);
                return Mathf.Lerp(Mathf.Max(0.76f, windupSpd), whipSpd, s * t);
            }
            if (u <= strikeEnd)
            {
                float t = Mathf.Clamp01((u - windupEnd) / Mathf.Max(0.02f, strikeEnd - windupEnd));
                float s = t * t * (3f - 2f * t);
                return Mathf.Lerp(whipSpd, settleSpd, s);
            }
            float rec = Mathf.Clamp01((u - strikeEnd) / Mathf.Max(0.05f, 1f - strikeEnd));
            return Mathf.Lerp(settleSpd, 1.08f, rec * (2f - rec));
        }

        // Seamless Physical Fog-Gate Walk-In (Zero Teleportation)
        private void TickScriptedWalk(float dt)
        {
            Vector3 toDest = _scriptedWalkDest - transform.position;
            toDest.y = 0f;
            float dist = toDest.magnitude;

            if (dist <= 0.22f)
            {
                _isScriptedWalking = false;
                _currentHorizontalVel = Vector3.zero;
                if (animator != null)
                {
                    animator.SetFloat(AnimMoveX, 0f);
                    animator.SetFloat(AnimMoveZ, 0f);
                    animator.SetFloat(AnimLocoSpeed, 1f);
                }
                return;
            }

            Vector3 dir = toDest / dist;
            Quaternion goalRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goalRot, 360f * dt);

            float slowDown = Mathf.Clamp01(dist / 1.15f);
            float spd = Mathf.Lerp(0.85f, _scriptedWalkSpeed, slowDown);
            _currentHorizontalVel = Vector3.Lerp(_currentHorizontalVel, dir * spd, 1f - Mathf.Exp(-10f * dt));
            ApplyGravityAndBounds(_currentHorizontalVel, dt);

            float actualSpd = _currentHorizontalVel.magnitude;
            _footstepAccumDist += actualSpd * dt;
            if (_footstepAccumDist >= 1.48f)
            {
                _footstepAccumDist -= 1.48f;
                if (AudioDirector.Instance != null)
                {
                    AudioDirector.Instance.PlayFootstep(transform.position, 0.50f);
                    AudioDirector.Instance.PlayArmorStepFoley(transform.position, 0.34f, !_weaponsDrawn);
                }
                if (CombatFeelDirector.Instance != null)
                    CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, 4);
            }

            if (animator != null)
            {
                animator.speed = 1f;
                animator.SetFloat(AnimMoveX, 0f, 0.12f, dt);
                animator.SetFloat(AnimMoveZ, Mathf.Clamp(actualSpd / walkSpeed, 0.16f, 1.0f) * 0.50f, 0.12f, dt);
                animator.SetFloat(AnimLocoSpeed, Mathf.Clamp(actualSpd / walkSpeed, 0.78f, 1.12f), 0.10f, dt);
            }
        }

        // [F] Ash of War: 2-hit Corpse Piler (Rivers of Blood)
        public bool TryStartAshOfWar()
        {
            if (_ashOfWarCooldownTimer > 0.01f) return false;
            if (!SpendStamina(22f)) return false;

            EnsureWeaponsDrawnImmediate();
            _ashOfWarCooldownTimer = AshOfWarCooldownDuration;
            CancelUpperBodyOverlays();
            _state = GladiatorState.AshOfWar;
            _wasSprinting = false;
            _corpsePilerStage = 1;
            _corpsePilerStage2Queued = false;
            _corpsePilerSlash2Started = false;
            _corpsePilerWave2Fired = false;
            _corpsePilerHit2Delivered = false;
            _stateTimer = 0f;
            _stateDuration = useV2NativeTimings ? 2.15f : 0.94f;
            _swingWhooshPlayed = false;
            _ashWaveFired = false;
            _eclipseSlamFired = false;
            BeginDualWeaponSwings();

            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayKnightAshOfWar();
                AudioDirector.Instance.PlaySwing();
            }
            // Ignite Bloodflame sheath strictly along the Rivers of Blood blade from tsuba to tip (zero chest burst!)
            _bladeIgnitionSweep = 0f;
            UpdateBladeBloodflameAura(0f);
            UpdateRiversOfBloodGlow();
            if (CombatFeelDirector.Instance != null || AudioDirector.Instance != null)
            {
                GetPrimaryBladeSegment(out Vector3 robBasePos, out Vector3 robTipPos);
                if (CombatFeelDirector.Instance != null)
                    CombatFeelDirector.Instance.SpawnBladeIgnitionSweep(robBasePos, robTipPos, bloodflame: true);
                if (AudioDirector.Instance != null)
                    AudioDirector.Instance.PlayBladeIgniteAt((robBasePos + robTipPos) * 0.5f);
            }
            if (cameraController != null)
                cameraController.TriggerFovPunch(-2.8f, 0.22f);

            if (animator != null)
            {
                _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.65f;
                animator.CrossFadeInFixedTime(useV2NativeTimings ? StateCrimsonEclipse : StateLight1, 0.10f, 0);
            }
            return true;
        }

        private bool TryStartCorpsePilerStage2()
        {
            if (!SpendStamina(14f)) return false;

            _corpsePilerStage = 2;
            _corpsePilerStage2Queued = false;
            _stateTimer = 0f;
            _stateDuration = 0.84f;
            _swingWhooshPlayed = false;
            _ashWaveFired = false;
            BeginDualWeaponSwings();

            // ignites 8s crimson Bloodflame Blade Aura strictly on Rivers of Blood steel
            _sacredBuffTimer = 8.0f;
            _bladeIgnitionSweep = 0f;
            UpdateBladeBloodflameAura(0f);
            UpdateRiversOfBloodGlow();
            if (CombatFeelDirector.Instance != null || AudioDirector.Instance != null)
            {
                GetPrimaryBladeSegment(out Vector3 robBasePos, out Vector3 robTipPos);
                if (CombatFeelDirector.Instance != null)
                    CombatFeelDirector.Instance.SpawnBladeIgnitionSweep(robBasePos, robTipPos, bloodflame: true);
                if (AudioDirector.Instance != null)
                    AudioDirector.Instance.PlayBladeIgniteAt((robBasePos + robTipPos) * 0.5f);
            }

            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayKnightHeavyEffort();
                AudioDirector.Instance.PlayDeflect();
            }
            if (cameraController != null)
                cameraController.TriggerFovPunch(-3.8f, 0.26f);

            if (animator != null)
            {
                _desiredAnimBaseSpeed = 1.55f;
                animator.CrossFadeInFixedTime(StateHeavy, 0.10f, 0);
            }
            return true;
        }

        private void TickAshOfWar(Vector2 rawInput, Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            // V2 3-Hit Crimson Eclipse Ultimate: 360 Spin Right -> Reverse 360 Spin Left -> Agile Ninja Twin-X Plunge!
            if (useV2NativeTimings)
            {
                _desiredAnimBaseSpeed = 1.0f;
                if (u < 0.18f || (u >= 0.36f && u < 0.48f) || (u >= 0.64f && u < 0.74f))
                    SmoothTrackBossDuringWindup(560f, dt);

                float surge = 0.3f;
                if (u >= 0.08f && u <= 0.32f) surge = Mathf.Sin(((u - 0.08f) / 0.24f) * Mathf.PI) * 6.8f;
                else if (u >= 0.38f && u <= 0.60f) surge = Mathf.Sin(((u - 0.38f) / 0.22f) * Mathf.PI) * 7.2f;
                else if (u >= 0.66f && u <= 0.85f) surge = Mathf.Sin(((u - 0.66f) / 0.19f) * Mathf.PI) * 7.8f;
                _currentHorizontalVel = transform.forward * surge;
                ApplyGravityAndBounds(_currentHorizontalVel, dt);
                SmashNearbyProps(1.95f, transform.forward);

                bool redTrail = (u >= 0.10f && u <= 0.34f) || (u >= 0.40f && u <= 0.62f) || (u >= 0.68f && u <= 0.88f);
                bool silverTrail = (u >= 0.38f && u <= 0.62f) || (u >= 0.68f && u <= 0.88f);
                if (swordSlashTrail != null) swordSlashTrail.SetEmitting(redTrail, fieryEmber: true, boostLevel: 1.5f);
                if (offhandSlashTrail != null) offhandSlashTrail.SetEmitting(silverTrail, fieryEmber: false, boostLevel: 0.90f);

                // Hit 1: Right 360 Crimson Wave peeling straight off Rivers of Blood swing plane
                if (!_swingHitDelivered && u >= 0.15f && u <= 0.32f)
                    TryDeliverBladeStrike(swordHitbox, 32f, 14f, isHeavy: false, bleedBuildUp: 28f, ref _swingHitDelivered);
                if (!_ashWaveFired && u >= 0.20f)
                {
                    _ashWaveFired = true;
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwing();
                    SpawnCorpsePilerBloodWave(widthScale: 1.24f, rollAngleDeg: -22f, speed: 28f, duration: 0.52f, dmg: 32f, poise: 14f, bleed: 28f, skipIfDirectHit: () => _swingHitDelivered, heavy: false, useOffhandBlade: false);
                }

                // Hit 2: Reverse Left 360 Cyclone Wave peeling straight off the sweeping offhand blade plane
                if (!_corpsePilerHit2Delivered && u >= 0.44f && u <= 0.60f)
                    TryDeliverBladeStrike(offhandSwordHitbox != null ? offhandSwordHitbox : swordHitbox, 34f, 16f, isHeavy: false, bleedBuildUp: 28f, ref _corpsePilerHit2Delivered);
                if (!_corpsePilerWave2Fired && u >= 0.48f)
                {
                    _corpsePilerWave2Fired = true;
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwing();
                    if (CombatFeelDirector.Instance != null)
                        CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, 10);
                    SpawnCorpsePilerBloodWave(widthScale: 1.32f, rollAngleDeg: 22f, speed: 29f, duration: 0.56f, dmg: 34f, poise: 16f, bleed: 28f, skipIfDirectHit: () => _corpsePilerHit2Delivered, heavy: false, useOffhandBlade: true);
                }

                // Hit 3: Agile Ninja Twin-X Plunge Finale -> Twin-X Crossed Bloodflame Crescents bursting straight from the two blade tips + 8s Blade Bloodflame Buff!
                if (!_eclipseSlamFired && u >= 0.80f)
                {
                    _eclipseSlamFired = true;
                    _sacredBuffTimer = 8.0f;
                    _bladeIgnitionSweep = 1f;
                    UpdateBladeBloodflameAura(0f);
                    UpdateRiversOfBloodGlow();

                    bool directFinal = false;
                    TryDeliverBladeStrike(swordHitbox, 54f, 30f, isHeavy: true, bleedBuildUp: 38f, ref directFinal);

                    Vector3 bladeConverge = ComputeDualBladeConvergencePoint(fallbackForwardDist: 1.38f);
                    Vector3 slamPt = new Vector3(bladeConverge.x, transform.position.y + 0.06f, bladeConverge.z);
                    Vector3 crossOrigin = new Vector3(bladeConverge.x, Mathf.Max(transform.position.y + 0.78f, bladeConverge.y), bladeConverge.z);
                    Transform bossTr = (boss != null && !boss.IsDead) ? boss.transform : null;
                    Vector3 fwd = transform.forward;

                    StrikeNearbyPillars(2.8f, fwd, 2);
                    if (footIkSolver != null) footIkSolver.TriggerWeightSquat(1.1f, 8.2f);
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlamAt(slamPt);
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.ShakeCamera(0.62f);
                        CombatFeelDirector.Instance.TriggerRumble(0.68f, 0.54f, 0.22f);
                        CombatFeelDirector.Instance.SpawnGroundDust(slamPt, 24, leaveCrater: true, craterSize: 3.0f, fieryMagma: true);
                        CombatFeelDirector.Instance.SpawnHitSparks(bladeConverge, 24, spawnBlood: true, directionalSpray: fwd);
                        GetPrimaryBladeSegment(out Vector3 robBasePos, out Vector3 robTipPos);
                        CombatFeelDirector.Instance.SpawnBladeIgnitionSweep(robBasePos, robTipPos, bloodflame: true);
                    }
                    if (CombatVfxPool.Instance != null)
                    {
                        CombatVfxPool.Instance.SpawnTwinXBloodCrescent(
                            crossOrigin,
                            fwd,
                            speed: 27f,
                            duration: 0.56f,
                            widthScale: 1.36f,
                            targetToHit: bossTr,
                            hitRadius: 3.0f,
                            onHitTarget: hitPos =>
                            {
                                if (boss != null && !boss.IsDead && !directFinal)
                                    boss.ReceiveDamage(48f, 24f, hitPos + Vector3.up * 1.4f, fwd, heavyHit: true, bleedBuildUp: 34f);
                            });
                        CombatVfxPool.Instance.SpawnShockwaveRing(slamPt + Vector3.up * 0.14f, endRadius: 4.4f, duration: 0.30f, fieryInferno: true, heightScale: 0.85f);
                        CombatVfxPool.Instance.SpawnRedLightningBurst(slamPt, boltCount: 4, spreadRadius: 2.3f, heightScale: 0.95f);
                        CombatVfxPool.Instance.SpawnStoneShrapnel(slamPt + Vector3.up * 0.16f, 12, 1.0f);
                        CombatVfxPool.Instance.SpawnClashLight(bladeConverge, new Color(1.0f, 0.12f, 0.09f), 9.5f, 6.8f, 0.18f);
                    }
                    if (cameraController != null)
                        cameraController.TriggerFovPunch(-3.8f, 0.24f);
                }

                if (u >= 0.88f && ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
                {
                    StopAllSlashTrails();
                    return;
                }
                if (_stateTimer >= _stateDuration)
                {
                    StopAllSlashTrails();
                    ReturnToLocomotion(0.20f);
                }
                return;
            }

            if (_corpsePilerStage == 1)
            {
                if (u < 0.24f || (u >= 0.44f && u < 0.58f))
                    SmoothTrackBossDuringWindup(540f, dt);

                // Queue finisher when player presses [F] again mid-sequence
                if (u >= 0.18f && ConsumeBuffer(BufferedCmd.AshOfWar))
                    _corpsePilerStage2Queued = true;

                // Transition cleanly into second rapid cross-slash at u = 0.44
                if (!_corpsePilerSlash2Started && u >= 0.44f)
                {
                    _corpsePilerSlash2Started = true;
                    if (swordHitbox != null) swordHitbox.BeginSwing();
                    if (offhandSwordHitbox != null) offhandSwordHitbox.BeginSwing();
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwing();
                    if (animator != null)
                        animator.CrossFadeInFixedTime(StateLight2, 0.08f, 0);
                }

                _desiredAnimBaseSpeed = u < 0.44f ? 1.85f : 1.78f;

                // Twin rhythmic forward crimson lunges
                float surge = 0.25f;
                if (u >= 0.06f && u <= 0.36f)
                    surge = Mathf.Sin(((u - 0.06f) / 0.30f) * Mathf.PI) * 7.6f;
                else if (u >= 0.44f && u <= 0.72f)
                    surge = Mathf.Sin(((u - 0.44f) / 0.28f) * Mathf.PI) * 8.2f;
                _currentHorizontalVel = transform.forward * surge;
                ApplyGravityAndBounds(_currentHorizontalVel, dt);
                SmashNearbyProps(1.7f, transform.forward);

                if (swordSlashTrail != null)
                    swordSlashTrail.SetEmitting((u >= 0.10f && u <= 0.40f) || (u >= 0.48f && u <= 0.76f), fieryEmber: true);
                if (offhandSlashTrail != null)
                    offhandSlashTrail.SetEmitting(u >= 0.46f && u <= 0.76f, fieryEmber: true);

                // Slash 1: direct hit + Blood Wave 1 (right-to-left)
                if (!_swingHitDelivered && u >= 0.14f && u <= 0.38f)
                    TryDeliverBladeStrike(swordHitbox, 30f, 12f, isHeavy: false, bleedBuildUp: 28f, ref _swingHitDelivered);

                if (!_ashWaveFired && u >= 0.20f)
                {
                    _ashWaveFired = true;
                    SpawnCorpsePilerBloodWave(widthScale: 1.12f, rollAngleDeg: -24f, speed: 28f, duration: 0.50f, dmg: 30f, poise: 12f, bleed: 28f, skipIfDirectHit: () => _swingHitDelivered, heavy: false);
                }

                // Slash 2: direct hit + Blood Wave 2 (left-to-right cross)
                if (!_corpsePilerHit2Delivered && u >= 0.50f && u <= 0.74f)
                {
                    SweptBladeHitbox hb2 = offhandSwordHitbox != null ? offhandSwordHitbox : swordHitbox;
                    TryDeliverBladeStrike(hb2, 32f, 14f, isHeavy: false, bleedBuildUp: 28f, ref _corpsePilerHit2Delivered);
                }

                if (!_corpsePilerWave2Fired && u >= 0.56f)
                {
                    _corpsePilerWave2Fired = true;
                    if (footIkSolver != null) footIkSolver.TriggerWeightSquat(0.65f, 5f);
                    SpawnCorpsePilerBloodWave(widthScale: 1.18f, rollAngleDeg: 24f, speed: 29f, duration: 0.52f, dmg: 32f, poise: 14f, bleed: 28f, skipIfDirectHit: () => _corpsePilerHit2Delivered, heavy: false);
                }

                // Chain cleanly into if queued!
                if (u >= 0.72f && _corpsePilerStage2Queued && TryStartCorpsePilerStage2())
                    return;

                if (u >= 0.76f && ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
                {
                    StopAllSlashTrails();
                    return;
                }
                if (u >= 0.84f && rawInput.sqrMagnitude > 0.2f)
                {
                    StopAllSlashTrails();
                    ReturnToLocomotion(0.20f);
                    return;
                }
                if (_stateTimer >= _stateDuration)
                {
                    StopAllSlashTrails();
                    ReturnToLocomotion(0.22f);
                }
                return;
            }

            // Wide 3rd Heavy Blood Slash Finisher + Bloodflame Aura Ignition
            if (u < 0.28f) SmoothTrackBossDuringWindup(520f, dt);

            _desiredAnimBaseSpeed = EvaluateFromSoftSwingSpeed(u, 0.22f, 0.50f, 0.92f, 2.38f, 0.78f);

            if (!_swingWhooshPlayed && u >= 0.22f)
            {
                _swingWhooshPlayed = true;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwing();
            }

            float finSurge = (u >= 0.08f && u <= 0.44f)
                ? Mathf.Sin(((u - 0.08f) / 0.36f) * Mathf.PI) * 9.2f
                : 0.18f;
            _currentHorizontalVel = transform.forward * finSurge;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);
            SmashNearbyProps(1.9f, transform.forward);

            bool finTrail = u >= 0.20f && u <= 0.56f;
            if (swordSlashTrail != null) swordSlashTrail.SetEmitting(finTrail, fieryEmber: true);
            if (offhandSlashTrail != null) offhandSlashTrail.SetEmitting(finTrail, fieryEmber: true);

            if (!_swingHitDelivered && u >= 0.26f && u <= 0.52f)
                TryDeliverBladeStrike(swordHitbox, 52f, 28f, isHeavy: true, bleedBuildUp: 38f, ref _swingHitDelivered);

            if (!_ashWaveFired && u >= 0.36f)
            {
                _ashWaveFired = true;
                if (footIkSolver != null) footIkSolver.TriggerWeightSquat(1.15f, 8.5f);
                Vector3 burstOrigin = transform.position + transform.forward * 1.65f;
                StrikeNearbyPillars(2.5f, transform.forward, 2);
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlamAt(burstOrigin);
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.62f);
                    CombatFeelDirector.Instance.TriggerRumble(0.66f, 0.52f, 0.20f);
                    CombatFeelDirector.Instance.SpawnHitSparks(burstOrigin + Vector3.up * 1.1f, 30, spawnBlood: true, directionalSpray: transform.forward);
                }
                if (CombatVfxPool.Instance != null)
                    CombatVfxPool.Instance.SpawnShockwaveRing(burstOrigin + Vector3.up * 0.2f, endRadius: 4.6f, duration: 0.30f, fieryInferno: true, heightScale: 0.9f);

                SpawnCorpsePilerBloodWave(widthScale: 1.50f, rollAngleDeg: -8f, speed: 27f, duration: 0.62f, dmg: 50f, poise: 26f, bleed: 38f, skipIfDirectHit: () => _swingHitDelivered, heavy: true);
            }

            if (u >= 0.60f && ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
            {
                StopAllSlashTrails();
                return;
            }
            if (u >= 0.74f && rawInput.sqrMagnitude > 0.2f)
            {
                StopAllSlashTrails();
                ReturnToLocomotion(0.22f);
                return;
            }
            if (_stateTimer >= _stateDuration)
            {
                StopAllSlashTrails();
                ReturnToLocomotion(0.24f);
            }
        }

        private void SpawnCorpsePilerBloodWave(
            float widthScale,
            float rollAngleDeg,
            float speed,
            float duration,
            float dmg,
            float poise,
            float bleed,
            Func<bool> skipIfDirectHit,
            bool heavy,
            bool useOffhandBlade = false)
        {
            if (CombatVfxPool.Instance == null) return;
            Transform bossTr = (boss != null && !boss.IsDead) ? boss.transform : null;
            Vector3 fwd = transform.forward;

            // Anchor crescent spawn strictly to the actual slashing blade position & real 3D swing plane!
            WeaponSlashTrail srcTrail = (useOffhandBlade && offhandSlashTrail != null) ? offhandSlashTrail : swordSlashTrail;
            SweptBladeHitbox srcHitbox = (useOffhandBlade && offhandSwordHitbox != null) ? offhandSwordHitbox : swordHitbox;
            Transform bBase = srcHitbox != null && srcHitbox.BladeBase != null ? srcHitbox.BladeBase : (srcTrail != null ? srcTrail.BladeBase : null);
            Transform bTip = srcHitbox != null && srcHitbox.BladeTip != null ? srcHitbox.BladeTip : (srcTrail != null ? srcTrail.BladeTip : null);

            Vector3 spawnOrigin;
            if (bBase != null && bTip != null)
            {
                spawnOrigin = Vector3.Lerp(bBase.position, bTip.position, 0.72f) + fwd * 0.22f;
                spawnOrigin.y = Mathf.Max(transform.position.y + 0.58f, spawnOrigin.y);
            }
            else
            {
                spawnOrigin = transform.position + Vector3.up * 1.12f + fwd * 1.05f;
            }

            Vector3 liveTangent = (srcTrail != null && srcTrail.HasValidSwingKinematics)
                ? srcTrail.LatestTipVelocity
                : default;

            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SpawnBladeShedSparks(spawnOrigin, liveTangent.sqrMagnitude > 0.01f ? liveTangent : fwd, bloodflame: true, intensity: 1.5f);

            CombatVfxPool.Instance.SpawnCrescentSlashWave(
                spawnOrigin,
                fwd,
                speed: speed,
                duration: duration,
                widthScale: widthScale,
                rollAngleDeg: rollAngleDeg,
                goldenSacred: false,
                targetToHit: bossTr,
                hitRadius: 2.75f,
                onHitTarget: hitPos =>
                {
                    if (boss != null && !boss.IsDead && (skipIfDirectHit == null || !skipIfDirectHit()))
                        boss.ReceiveDamage(dmg, poise, hitPos + Vector3.up * 1.5f, fwd, heavyHit: heavy, bleedBuildUp: bleed);
                },
                swingTangent: liveTangent);
        }

        private bool TryStartBackstepLunge()
        {
            float cost = (config != null ? config.lightStaminaCost : 15f) * 0.85f;
            if (!SpendStamina(cost)) return false;

            EnsureWeaponsDrawnImmediate();
            CancelUpperBodyOverlays();
            _state = GladiatorState.BackstepLunge;
            _stateTimer = 0f;
            _stateDuration = useV2NativeTimings ? 1.05f : 0.72f;
            _swingWhooshPlayed = false;
            BeginDualWeaponSwings();

            if (animator != null)
            {
                _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.72f;
                animator.CrossFadeInFixedTime(useV2NativeTimings ? StateWalkAttack : StatePowerCounter, 0.09f, 0);
            }
            return true;
        }

        // Dual-katana agile moveset & powerstance curves
        private bool TryStartRollingAttack()
        {
            float cost = (config != null ? config.lightStaminaCost : 15f) * 0.78f;
            if (!SpendStamina(cost)) return false;

            EnsureWeaponsDrawnImmediate();
            CancelUpperBodyOverlays();
            _state = GladiatorState.RollingAttack;
            _stateTimer = 0f;
            _stateDuration = useV2NativeTimings ? 1.08f : 0.76f;
            _swingWhooshPlayed = false;
            BeginDualWeaponSwings();

            if (animator != null)
            {
                _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.70f;
                animator.CrossFadeInFixedTime(StateRollingAtk, 0.10f, 0);
            }
            return true;
        }

        private bool TryStartSprintSlash()
        {
            float cost = (config != null ? config.lightStaminaCost : 15f) * 0.92f;
            if (!SpendStamina(cost)) return false;

            // If starting Iaido Quickdraw from sheathed sprint, drive fast axial rail slide out of hip saya (u = 0.08..0.25)!
            _iaidoDrawPending = useV2NativeTimings && !_weaponsDrawn && !_isSheatheTransitioning;
            _iaidoSlideSfxPlayed = false;
            if (!_iaidoDrawPending)
                EnsureWeaponsDrawnImmediate();
            CancelUpperBodyOverlays();
            _state = GladiatorState.SprintSlash;
            _wasSprinting = false;
            _stateTimer = 0f;
            _stateDuration = useV2NativeTimings ? 0.90f : 0.84f;
            _swingWhooshPlayed = false;
            _iaidoWaveFired = false;
            BeginDualWeaponSwings();

            if (useV2NativeTimings && !_iaidoDrawPending && CombatVfxPool.Instance != null)
            {
                Vector3 hipPos = rightSheathedSlot != null
                    ? rightSheathedSlot.position
                    : (transform.position + Vector3.up * 1.0f - transform.right * 0.22f);
                CombatVfxPool.Instance.SpawnClashLight(hipPos, new Color(1.0f, 0.38f, 0.24f), 6.5f, 4.2f, 0.11f);
            }

            if (animator != null)
            {
                _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.72f;
                animator.CrossFadeInFixedTime(StateSprintSlash, 0.11f, 0);
            }
            return true;
        }

        private void TickSpecialSlash(Vector2 rawInput, Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            bool isSprint = _state == GladiatorState.SprintSlash;
            bool isGuardCtr = _state == GladiatorState.GuardCounter;
            bool isLunge = _state == GladiatorState.BackstepLunge;
            bool isV2LungeFlow = isLunge && useV2NativeTimings;

            if (_iaidoDrawPending && isSprint)
            {
                if (u < 0.25f)
                {
                    PhysicalSheathePose iaidoPose = EvaluateIaidoQuickdrawFrame(u);
                    ApplyScabbardAndIkFromPose(iaidoPose);
                    if (!_iaidoSlideSfxPlayed && u >= 0.08f)
                    {
                        _iaidoSlideSfxPlayed = true;
                        if (AudioDirector.Instance != null) AudioDirector.Instance.PlayKatanaSlide(isDraw: true, pitchOffset: 0.10f);
                        if (CombatFeelDirector.Instance != null && rightSheathedSlot != null)
                        {
                            Vector3 mouthPos = rightSheathedSlot.TransformPoint(new Vector3(0f, 0.16f, 0f));
                            CombatFeelDirector.Instance.SpawnDeflectSparks(mouthPos, 8, -rightSheathedSlot.up);
                        }
                    }
                }
                else
                {
                    _iaidoDrawPending = false;
                    EnsureWeaponsDrawnImmediate(playDrawSfx: false);
                    if (CombatVfxPool.Instance != null)
                    {
                        Vector3 hipPos = rightSheathedSlot != null
                            ? rightSheathedSlot.position
                            : (transform.position + Vector3.up * 1.0f - transform.right * 0.22f);
                        CombatVfxPool.Instance.SpawnClashLight(hipPos, new Color(1.0f, 0.38f, 0.24f), 6.5f, 4.2f, 0.11f);
                    }
                }
            }

            if (u < 0.30f) SmoothTrackBossDuringWindup(490f, dt);

            float strikeStart = isSprint ? 0.24f : (isV2LungeFlow ? 0.20f : (isGuardCtr || isLunge ? 0.18f : 0.16f));
            float strikeEnd = isSprint ? 0.60f : (isV2LungeFlow ? 0.74f : (isGuardCtr || isLunge ? 0.56f : 0.50f));
            _desiredAnimBaseSpeed = useV2NativeTimings
                ? 1.0f
                : EvaluateFromSoftSwingSpeed(u, strikeStart, strikeEnd, 0.92f, 2.32f, 0.88f);

            if (useV2NativeTimings && isSprint && !_iaidoWaveFired && u >= 0.34f)
            {
                _iaidoWaveFired = true;
                SpawnCorpsePilerBloodWave(widthScale: 0.96f, rollAngleDeg: -14f, speed: 24f, duration: 0.36f, dmg: 24f, poise: 12f, bleed: 20f, skipIfDirectHit: () => _swingHitDelivered, heavy: false);
            }
            if (useV2NativeTimings && isGuardCtr && u >= 0.22f && u <= 0.56f && UnityEngine.Random.value < 0.35f && CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, 3);

            if (!_swingWhooshPlayed && u >= strikeStart - 0.04f)
            {
                _swingWhooshPlayed = true;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwing();
                if ((isGuardCtr || isSprint) && footIkSolver != null)
                    footIkSolver.TriggerWeightSquat(0.65f, 4.5f);
            }

            float peakLunge = isLunge ? 7.6f : (isGuardCtr ? 6.8f : (isSprint ? 6.8f : 5.2f));
            float lunge = (u >= 0.08f && u <= strikeEnd)
                ? Mathf.Sin(((u - 0.08f) / Mathf.Max(0.1f, strikeEnd - 0.08f)) * Mathf.PI) * peakLunge
                : 0.20f;
            _currentHorizontalVel = transform.forward * lunge;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);
            SmashNearbyProps(1.45f, transform.forward);

            bool trailOn = u >= (strikeStart - 0.03f) && u <= (strikeEnd + 0.03f);
            float rightBoost = HasSacredBladeBuff ? 1.10f : (isGuardCtr || isSprint ? 0.75f : 0.25f);
            float leftBoost = isGuardCtr ? 0.65f : 0.25f;
            if (swordSlashTrail != null)
                swordSlashTrail.SetEmitting(trailOn && (!isV2LungeFlow || u <= 0.50f), fieryEmber: isGuardCtr || HasSacredBladeBuff, boostLevel: rightBoost);
            if (offhandSlashTrail != null)
                offhandSlashTrail.SetEmitting(trailOn && (!isV2LungeFlow || u >= 0.44f), fieryEmber: false, boostLevel: leftBoost);

            float baseDmg = config != null ? config.lightAttackDamage : 26f;
            float hit1End = isV2LungeFlow ? 0.48f : strikeEnd;
            if (!_swingHitDelivered && u >= strikeStart && u <= hit1End)
            {
                float dmg = isGuardCtr ? baseDmg * 1.18f : (isSprint ? baseDmg * 0.96f : (isLunge ? baseDmg * 0.86f : baseDmg * 0.86f));
                float poise = isGuardCtr ? 28f : (isSprint ? 18f : 14f);
                TryDeliverBladeStrike(swordHitbox, dmg, poise, isHeavy: isGuardCtr || isSprint, bleedBuildUp: 24f, ref _swingHitDelivered);
            }
            float hit2Start = isV2LungeFlow ? 0.46f : (strikeStart + 0.08f);
            if (!_offhandHitDelivered && offhandSwordHitbox != null && u >= hit2Start && u <= strikeEnd)
            {
                float offDmg = isGuardCtr ? baseDmg * 0.82f : (isV2LungeFlow ? baseDmg * 0.78f : baseDmg * 0.62f);
                float offPoise = isGuardCtr ? 16f : (isV2LungeFlow ? 13f : 10f);
                TryDeliverBladeStrike(offhandSwordHitbox, offDmg, offPoise, isHeavy: false, bleedBuildUp: 16f, ref _offhandHitDelivered);
            }

            if (u >= 0.54f)
            {
                if (ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
                {
                    StopAllSlashTrails();
                    return;
                }
                if (ConsumeBuffer(BufferedCmd.Light) && TryStartLightAttack(2))
                {
                    StopAllSlashTrails();
                    return;
                }
                if (u >= 0.70f && rawInput.sqrMagnitude > 0.2f)
                {
                    StopAllSlashTrails();
                    ReturnToLocomotion(0.18f);
                    return;
                }
            }

            if (_stateTimer >= _stateDuration)
            {
                StopAllSlashTrails();
                ReturnToLocomotion(0.20f);
            }
        }

        public bool TryTriggerRiposte()
        {
            if (boss == null || !boss.IsVulnerableToRiposte) return false;

            Vector3 toBoss = boss.transform.position - transform.position;
            toBoss.y = 0f;
            if (toBoss.magnitude > 5.85f) return false;

            EnsureWeaponsDrawnImmediate();
            CancelUpperBodyOverlays();
            _state = GladiatorState.Riposte;
            _stateTimer = 0f;
            _stateDuration = useV2NativeTimings ? 1.05f : 1.56f;
            _swingWhooshPlayed = false;
            _swingHitDelivered = false;
            _riposteFirstHitDone = false;

            BeginDualWeaponSwings();
            if (animator != null)
            {
                _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.52f;
                animator.CrossFadeInFixedTime(StateRiposte, 0.14f, 0);
            }
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlaySwing();
            if (cameraController != null) cameraController.TriggerExecutionZoom(1.48f);
            return true;
        }

        public bool TryStartLightAttack(int step, bool isWalkAttack = false)
        {
            float cost = (config != null ? config.lightStaminaCost : 15f) * 0.80f;
            if (!SpendStamina(cost)) return false;

            EnsureWeaponsDrawnImmediate();
            CancelUpperBodyOverlays();
            _state = GladiatorState.LightAttack;
            _comboStep = Mathf.Clamp(step, 1, 3);
            _lightIsWalkAttack = useV2NativeTimings && isWalkAttack && _comboStep == 1;
            _stateTimer = 0f;
            // Agile Dual-Katana 1-2-3 Tempo: Right RoB -> Left Uchigatana -> Dual X-Slash Finisher (or Walk Thrust->Backhand!)
            if (useV2NativeTimings)
            {
                _stateDuration = _lightIsWalkAttack ? 1.02f : (_comboStep == 1 ? 0.72f : (_comboStep == 2 ? 0.78f : 0.92f));
            }
            else
            {
                _stateDuration = _comboStep == 1 ? 0.74f : (_comboStep == 2 ? 0.68f : 0.86f);
            }
            _swingWhooshPlayed = false;
            BeginDualWeaponSwings();

            if (animator != null)
            {
                int hash = _lightIsWalkAttack ? StateWalkAttack : (_comboStep == 1 ? StateLight1 : (_comboStep == 2 ? StateLight2 : StateLight3));
                animator.CrossFadeInFixedTime(hash, 0.10f, 0);
            }
            return true;
        }

        private void TickLightAttack(Vector2 rawInput, Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            if (u < 0.26f) SmoothTrackBossDuringWindup(480f, dt);

            float strikeStart = 0.22f;
            float strikeEnd = _comboStep == 3 ? 0.58f : 0.56f;

            _desiredAnimBaseSpeed = useV2NativeTimings
                ? 1.02f
                : EvaluateFromSoftSwingSpeed(
                    u,
                    strikeStart,
                    strikeEnd,
                    _comboStep == 3 ? 0.88f : 0.98f,
                    _comboStep == 1 ? 2.55f : (_comboStep == 2 ? 2.42f : 2.50f),
                    _comboStep == 3 ? 0.85f : 0.96f);

            if (!_swingWhooshPlayed && u >= strikeStart - 0.04f)
            {
                _swingWhooshPlayed = true;
                if (AudioDirector.Instance != null)
                {
                    AudioDirector.Instance.PlaySwing();
                    if (_comboStep == 3) AudioDirector.Instance.PlayKnightHeavyEffort();
                }
                if (footIkSolver != null)
                    footIkSolver.TriggerWeightSquat(_comboStep == 3 ? 0.72f : 0.36f, _comboStep == 3 ? 5.5f : 2.8f);
            }

            float lunge = (u >= 0.10f && u <= 0.48f)
                ? Mathf.Sin(((u - 0.10f) / 0.38f) * Mathf.PI) * (_comboStep == 3 ? 5.4f : 4.5f)
                : 0.18f;
            _currentHorizontalVel = transform.forward * lunge;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);
            SmashNearbyProps(1.35f, transform.forward);

            bool trailWindow = u >= (strikeStart - 0.03f) && u <= (strikeEnd + 0.03f);
            float lightRightBoost = HasSacredBladeBuff ? (_comboStep == 3 ? 1.20f : 0.95f) : (_comboStep == 3 ? 0.55f : 0.0f);
            float lightLeftBoost = _comboStep == 3 ? 0.50f : 0.0f;
            if (swordSlashTrail != null)
                swordSlashTrail.SetEmitting(trailWindow && (_comboStep != 2 || _lightIsWalkAttack), fieryEmber: HasSacredBladeBuff, boostLevel: lightRightBoost);
            if (offhandSlashTrail != null)
                offhandSlashTrail.SetEmitting(trailWindow && (_comboStep != 1 || _lightIsWalkAttack), fieryEmber: false, boostLevel: lightLeftBoost);

            float lightBase = config != null ? config.lightAttackDamage : 26f;
            if (_comboStep == 1)
            {
                if (_lightIsWalkAttack)
                {
                    // 2-Hit Walk Flow (Anim_06): Right Red Thrust -> Left Grey Backhand!
                    if (!_swingHitDelivered && u >= 0.20f && u <= 0.48f)
                        TryDeliverBladeStrike(swordHitbox, lightBase * 0.86f, 13f, isHeavy: false, bleedBuildUp: 20f, ref _swingHitDelivered);
                    if (!_offhandHitDelivered && offhandSwordHitbox != null && u >= 0.48f && u <= 0.76f)
                        TryDeliverBladeStrike(offhandSwordHitbox, lightBase * 0.78f, 12f, isHeavy: false, bleedBuildUp: 16f, ref _offhandHitDelivered);
                }
                else
                {
                    // Hit 1: Rivers of Blood fast right slash (high Bleed)
                    if (!_swingHitDelivered && u >= strikeStart && u <= strikeEnd)
                        TryDeliverBladeStrike(swordHitbox, lightBase * 0.94f, 13f, isHeavy: false, bleedBuildUp: 24f, ref _swingHitDelivered);
                }
            }
            else if (_comboStep == 2)
            {
                // Hit 2: Uchigatana crisp left-hand return slash
                if (!_offhandHitDelivered && u >= strikeStart && u <= strikeEnd)
                {
                    SweptBladeHitbox hbLeft = offhandSwordHitbox != null ? offhandSwordHitbox : swordHitbox;
                    TryDeliverBladeStrike(hbLeft, lightBase * 0.88f, 12f, isHeavy: false, bleedBuildUp: 16f, ref _offhandHitDelivered);
                }
            }
            else
            {
                // Hit 3: Dual X-Slash Finisher (2 rapid cross strikes + high Bleed)
                float finTotal = config != null ? config.comboFinisherDamage : 38f;
                if (!_swingHitDelivered && u >= strikeStart && u <= strikeEnd)
                    TryDeliverBladeStrike(swordHitbox, finTotal * 0.68f, 16f, isHeavy: true, bleedBuildUp: 22f, ref _swingHitDelivered);
                if (!_offhandHitDelivered && offhandSwordHitbox != null && u >= (strikeStart + 0.10f) && u <= strikeEnd)
                    TryDeliverBladeStrike(offhandSwordHitbox, finTotal * 0.56f, 14f, isHeavy: false, bleedBuildUp: 18f, ref _offhandHitDelivered);
            }

            if (u >= 0.52f)
            {
                if (ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
                {
                    StopAllSlashTrails();
                    return;
                }
                if (_comboStep < 3 && ConsumeBuffer(BufferedCmd.Light) && TryStartLightAttack(_comboStep + 1))
                {
                    StopAllSlashTrails();
                    return;
                }
                if (ConsumeBuffer(BufferedCmd.AshOfWar) && TryStartAshOfWar())
                {
                    StopAllSlashTrails();
                    return;
                }
                if (u >= 0.68f && rawInput.sqrMagnitude > 0.2f)
                {
                    StopAllSlashTrails();
                    ReturnToLocomotion(0.18f);
                    return;
                }
            }

            if (_stateTimer >= _stateDuration)
            {
                StopAllSlashTrails();
                ReturnToLocomotion(0.20f);
            }
        }

        // Hold-to-charge heavy slam with blade sand-embed
        public bool TryStartHeavyCharge()
        {
            float baseCost = config != null ? config.heavyStaminaCost : 30f;
            if (!SpendStamina(baseCost * 0.65f)) return false;

            EnsureWeaponsDrawnImmediate();
            CancelUpperBodyOverlays();
            _state = GladiatorState.HeavyChargeHold;
            _stateTimer = 0f;
            _heavyChargeTime = 0f;
            _heavyChargeMultiplier = 1f;

            if (animator != null)
            {
                _desiredAnimBaseSpeed = 0.42f;
                animator.CrossFadeInFixedTime(StateHeavyWindup, 0.16f, 0);
            }
            return true;
        }

        private void TickHeavyChargeHold(Vector3 worldMoveDir, float dt)
        {
            _heavyChargeTime += dt;
            _desiredAnimBaseSpeed = 0.42f;
            SmoothTrackBossDuringWindup(240f, dt);
            _currentHorizontalVel = Vector3.Lerp(_currentHorizontalVel, Vector3.zero, 1f - Mathf.Exp(-10f * dt));
            ApplyGravityAndBounds(_currentHorizontalVel, dt);

            if (ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodge(worldMoveDir))
                return;

            bool stillHolding = _heavyAction != null && _heavyAction.IsPressed();
            if (!stillHolding || _heavyChargeTime >= 0.68f)
                ReleaseHeavySlam();
        }

        private void ReleaseHeavySlam()
        {
            float chargeRatio = Mathf.Clamp01(_heavyChargeTime / 0.56f);
            _heavyChargeMultiplier = Mathf.Lerp(1.0f, 1.48f, chargeRatio);
            if (chargeRatio > 0.5f && _stamina > 4f)
                _stamina = Mathf.Max(0f, _stamina - 10f * chargeRatio);

            _state = GladiatorState.HeavyAttack;
            _stateTimer = 0f;
            _stateDuration = useV2NativeTimings ? 0.96f : 1.04f;
            if (useV2NativeTimings && _cc != null && _cc.isGrounded)
                _verticalVelocity = 5.2f;
            _swingWhooshPlayed = false;
            BeginDualWeaponSwings();

            if (animator != null)
            {
                _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.62f;
                animator.CrossFadeInFixedTime(StateHeavy, 0.11f, 0);
            }
        }

        private void TickHeavyAttack(Vector2 rawInput, Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            if (u < 0.26f) SmoothTrackBossDuringWindup(360f, dt);

            _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : EvaluateFromSoftSwingSpeed(u, 0.24f, 0.50f, 0.88f, 2.52f, 0.74f);

            if (!_swingWhooshPlayed && u >= 0.24f)
            {
                _swingWhooshPlayed = true;
                if (AudioDirector.Instance != null)
                {
                    AudioDirector.Instance.PlaySwing();
                    AudioDirector.Instance.PlayKnightHeavyEffort();
                }
            }

            float lunge = (u >= 0.12f && u <= 0.46f)
                ? Mathf.Sin(((u - 0.12f) / 0.34f) * Mathf.PI) * 6.8f
                : 0.14f;
            _currentHorizontalVel = transform.forward * lunge;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);
            SmashNearbyProps(1.6f, transform.forward);

            bool heavyTrail = u >= 0.22f && u <= 0.54f;
            bool fiery = _heavyChargeMultiplier > 1.22f || HasSacredBladeBuff;
            float heavyRightBoost = Mathf.Clamp((_heavyChargeMultiplier - 0.45f) + (HasSacredBladeBuff ? 0.35f : 0f), 0.60f, 1.40f);
            float heavyLeftBoost = Mathf.Clamp(_heavyChargeMultiplier - 0.55f, 0.45f, 1.0f);
            if (swordSlashTrail != null)
                swordSlashTrail.SetEmitting(heavyTrail, fieryEmber: fiery, boostLevel: heavyRightBoost);
            if (offhandSlashTrail != null)
                offhandSlashTrail.SetEmitting(heavyTrail, fieryEmber: false, boostLevel: heavyLeftBoost);

            // Powerstance Twin Cross-Rend: dual-blade rapid cross rend with high Bleed & Poise break
            float baseHeavy = (config != null ? config.heavySlamDamage : 58f) * _heavyChargeMultiplier;
            float basePoise = 42f * _heavyChargeMultiplier;
            if (!_swingHitDelivered && u >= 0.28f && u <= 0.54f)
            {
                bool hitBoss = TryDeliverBladeStrike(swordHitbox, baseHeavy * 0.62f, basePoise * 0.60f, isHeavy: true, bleedBuildUp: 26f * _heavyChargeMultiplier, ref _swingHitDelivered);
                if (!hitBoss && u >= 0.48f)
                {
                    _swingHitDelivered = true;
                    if (footIkSolver != null) footIkSolver.TriggerWeightSquat(0.95f, 7f);
                    Vector3 slamPt = swordHitbox != null && swordHitbox.BladeTip != null
                        ? new Vector3(swordHitbox.BladeTip.position.x, 0.04f, swordHitbox.BladeTip.position.z)
                        : transform.position + transform.forward * 2.0f;
                    StrikeNearbyPillars(2.4f, transform.forward, _heavyChargeMultiplier > 1.2f ? 2 : 1);
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayHeavySlamAt(slamPt);
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.ShakeCamera(0.38f * _heavyChargeMultiplier);
                        CombatFeelDirector.Instance.TriggerRumble(0.45f, 0.28f, 0.15f);
                        CombatFeelDirector.Instance.SpawnGroundDust(slamPt, 18, leaveCrater: true, craterSize: 2.2f);
                    }
                    if (cameraController != null)
                    {
                        cameraController.TriggerFovPunch(-3.0f, 0.20f);
                        cameraController.TriggerDirectionalKick(new Vector2(1.8f, 0f));
                    }
                }
            }
            if (!_offhandHitDelivered && offhandSwordHitbox != null && u >= 0.34f && u <= 0.56f)
            {
                TryDeliverBladeStrike(offhandSwordHitbox, baseHeavy * 0.52f, basePoise * 0.52f, isHeavy: false, bleedBuildUp: 18f * _heavyChargeMultiplier, ref _offhandHitDelivered);
            }

            if (u >= 0.58f)
            {
                if (ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodgeOrBackstep(rawInput, worldMoveDir))
                {
                    StopAllSlashTrails();
                    return;
                }
                if (u >= 0.72f && rawInput.sqrMagnitude > 0.2f)
                {
                    StopAllSlashTrails();
                    ReturnToLocomotion(0.20f);
                    return;
                }
            }

            if (_stateTimer >= _stateDuration)
            {
                StopAllSlashTrails();
                ReturnToLocomotion(0.22f);
            }
        }

        // Upper-body crimson vial drink
        public bool TryStartHealOverlay()
        {
            if (_vialsRemaining <= 0)
            {
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayVialEmpty();
                OnEmptyVialAttempt?.Invoke();
                return false;
            }
            if (_hp >= MaxHp - 0.5f) return false;

            _isGuardingOverlay = false;
            _isDrinkingOverlay = true;
            _drinkTimer = 0f;
            _drinkHealApplied = false;
            _wasSprinting = false;

            if (crimsonVialHandProp != null) crimsonVialHandProp.SetActive(true);
            if (_weaponsDrawn && offhandWeaponVisual != null) offhandWeaponVisual.SetActive(false);
            UpdateBeltVialVisibility();
            if (animator != null && animator.layerCount > UpperBodyLayerIdx)
                animator.CrossFadeInFixedTime(StateUpperDrink, 0.18f, UpperBodyLayerIdx, 0f);
            return true;
        }

        // Knockdown, riposte, & hit reactions
        private void TickHeavyKnockdown(Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);
            _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.65f;
            float slide = u < 0.42f ? -6.2f * (1f - u / 0.42f) : 0f;
            _currentHorizontalVel = transform.forward * slide;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);

            if (u >= 0.72f && ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodge(worldMoveDir))
                return;

            if (_stateTimer >= _stateDuration)
            {
                _state = GladiatorState.WakeUpRecovery;
                _stateTimer = 0f;
                _stateDuration = useV2NativeTimings ? 1.20f : 0.94f;
                if (animator != null)
                {
                    _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.62f;
                    animator.CrossFadeInFixedTime(StateKnockdownGetUp, 0.12f, 0);
                }
            }
        }

        private void TickTimedRecovery(Vector3 worldMoveDir, float dt)
        {
            _stateTimer += dt;
            float u = Mathf.Clamp01(_stateTimer / _stateDuration);

            if (_state == GladiatorState.Riposte)
            {
                // Auto-glide Knight cleanly into execution spot in front of the kneeling 5.1m Boss!
                if (boss != null && !boss.IsDead && u < 0.25f)
                {
                    Vector3 execSpot = boss.transform.position + boss.transform.forward * 2.95f;
                    execSpot.y = 0f;
                    Vector3 toSpot = execSpot - transform.position;
                    toSpot.y = 0f;
                    if (toSpot.magnitude > 0.12f)
                        _cc.Move(toSpot * (8.5f * dt));
                    FaceTargetSmooth(boss.transform.position, 720f, dt);
                }

                bool slashActive = (u >= 0.18f && u <= 0.30f) || (u >= 0.46f && u <= 0.62f);
                if (swordSlashTrail != null)
                    swordSlashTrail.SetEmitting(slashActive, fieryEmber: true);
                if (offhandSlashTrail != null)
                    offhandSlashTrail.SetEmitting(slashActive, fieryEmber: true);

                if (!_riposteFirstHitDone && u >= 0.22f)
                {
                    _riposteFirstHitDone = true;
                    if (boss != null && !boss.IsDead)
                    {
                        float firstDmg = (config != null ? config.criticalRiposteDamage : 145f) * 0.35f;
                        Vector3 hitPos = Vector3.Lerp(transform.position, boss.transform.position, 0.62f) + Vector3.up * 1.4f;
                        boss.ReceiveDamage(firstDmg, 0f, hitPos, transform.forward, heavyHit: true, bleedBuildUp: 35f);
                    }
                }

                if (!_swingHitDelivered && u >= 0.52f)
                {
                    _swingHitDelivered = true;
                    if (boss != null && !boss.IsDead)
                    {
                        float secondDmg = (config != null ? config.criticalRiposteDamage : 145f) * 0.65f;
                        Vector3 hitPos = Vector3.Lerp(transform.position, boss.transform.position, 0.64f) + Vector3.up * 1.5f;
                        boss.ReceiveRiposteStrike(secondDmg, hitPos, transform.right);
                        AddBattleWear(0.18f);
                    }
                }
            }

            // Instant Guard Counter out of Timed Deflect Recoil! (LMB or Heavy -> 360 Spin!)
            if (_state == GladiatorState.DeflectRecoil && u >= 0.22f && (ConsumeBuffer(BufferedCmd.Heavy) || (useV2NativeTimings && ConsumeBuffer(BufferedCmd.Light))) && TryStartGuardCounter())
                return;

            float pushBack = 0f;
            if (_state == GladiatorState.HitStagger) pushBack = -2.4f * (1f - u);
            else if (_state == GladiatorState.GuardBroken) pushBack = -2.8f * (1f - u);
            else if (_state == GladiatorState.DeflectRecoil) pushBack = -1.6f * (1f - u);

            _currentHorizontalVel = transform.forward * pushBack;
            ApplyGravityAndBounds(_currentHorizontalVel, dt);

            if (_state != GladiatorState.GuardBroken && _state != GladiatorState.Riposte && u >= 0.62f)
            {
                if (ConsumeBuffer(BufferedCmd.Dodge) && TryStartDodge(worldMoveDir))
                    return;
            }

            if (_stateTimer >= _stateDuration)
            {
                StopAllSlashTrails();
                ReturnToLocomotion(0.22f);
            }
        }

        // True 3d multi-capsule hurtbox, weak-spots, bleed, & steel weapon clash
        private bool TryDeliverBladeStrike(SweptBladeHitbox activeHitbox, float damage, float poiseDamage, bool isHeavy, float bleedBuildUp, ref bool hitFlag)
        {
            if (isHeavy) StrikeNearbyPillars(2.3f, transform.forward, 1);
            if (boss == null || boss.IsDead || activeHitbox == null) return false;

            // Interactive Blade-vs-Axe Steel Weapon Clash
            bool canClash = isHeavy || _comboStep == 3 || _state == GladiatorState.AshOfWar || _state == GladiatorState.GuardCounter;
            if (canClash && boss.IsInClashableAxeSwing && activeHitbox.CheckBladeClash(boss.AxeHitbox, 1.18f, out Vector3 clashPt))
            {
                hitFlag = true;
                boss.ReceiveWeaponClash(44f, clashPt);
                TriggerSteelWeaponClashRecoil(clashPt);
                return true;
            }

            if (!activeHitbox.CheckSweptHurtboxZone(boss.BossAnimator, boss.transform.position, 5.15f, 1.38f, out Vector3 contactPt, out Vector3 cutDir, out HurtboxZone zone))
                return false;

            hitFlag = true;
            if (footIkSolver != null) footIkSolver.TriggerWeightSquat(isHeavy ? 0.72f : 0.34f, isHeavy ? 5f : 2.5f);

            float buffMul = HasSacredBladeBuff ? 1.20f : 1.0f;
            float bleedMul = HasSacredBladeBuff ? 1.30f : 1.0f;
            bool counterHit = boss.IsInAttackWindup;
            float zoneDmgMul = zone == HurtboxZone.HeadWeakSpot ? 1.45f : 1.0f;
            float zonePoiseMul = zone == HurtboxZone.LegsAnkles ? 1.35f : (zone == HurtboxZone.HeadWeakSpot ? 1.25f : 1.0f);

            float finalDamage = (counterHit ? damage * 1.15f : damage) * buffMul * zoneDmgMul;
            float finalPoise = (counterHit ? poiseDamage * 1.22f : poiseDamage) * (HasSacredBladeBuff ? 1.12f : 1f) * zonePoiseMul;
            float finalBleed = bleedBuildUp * bleedMul;

            boss.ReceiveDamage(finalDamage, finalPoise, contactPt, cutDir, isHeavy || counterHit, zone, counterHit, finalBleed);
            AddBattleWear(isHeavy ? 0.09f : 0.05f);
            if ((isHeavy || zone == HurtboxZone.HeadWeakSpot) && cameraController != null)
            {
                cameraController.TriggerFovPunch(-2.6f, 0.18f);
                cameraController.TriggerDirectionalKick(new Vector2(1.2f, cutDir.x * 1.0f));
            }
            return true;
        }

        private void TriggerSteelWeaponClashRecoil(Vector3 clashPos)
        {
            CancelUpperBodyOverlays();
            StopAllSlashTrails();
            DeflectsLanded++;
            _guardCounterWindowTimer = 0.95f;
            _playerHitFlash = 0.95f;
            _playerHitFlashColor = new Color(5.2f, 4.0f, 1.4f, 1f);
            ApplyBattleWear(_battleWearAmount);

            _state = GladiatorState.DeflectRecoil;
            _stateTimer = 0f;
            _stateDuration = useV2NativeTimings ? 0.62f : 0.44f;
            if (footIkSolver != null) footIkSolver.TriggerDirectionalHitTilt(clashPos, 9f);
            if (animator != null)
            {
                _desiredAnimBaseSpeed = useV2NativeTimings ? 1.05f : 1.42f;
                animator.CrossFadeInFixedTime(StateDeflect, 0.08f, 0);
            }
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayDeflect();
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.TriggerHitstop(0.095f, 0.02f);
                CombatFeelDirector.Instance.ShakeCamera(0.62f);
                CombatFeelDirector.Instance.TriggerRumble(0.68f, 0.88f, 0.18f);
                CombatFeelDirector.Instance.SpawnDeflectSparks(clashPos, 40, Vector3.up);
                CombatFeelDirector.Instance.SpawnWorldPopup(clashPos + Vector3.up * 0.45f, "WEAPON CLASH!", new Color(1.0f, 0.88f, 0.34f), 1.35f);
            }
            if (CombatVfxPool.Instance != null)
                CombatVfxPool.Instance.SpawnShockwaveRing(clashPos, endRadius: 4.4f, duration: 0.28f, fieryInferno: false, heightScale: 1.1f);
            if (cameraController != null)
                cameraController.TriggerFovPunch(-3.6f, 0.22f);
        }

        public bool ReceiveBossAttack(float rawDamage, Vector3 attackerPos, float knockbackPoise = 1f, bool unblockablePerilous = false, Vector3 exactImpactPoint = default)
        {
            if (IsDead || IsInvulnerable)
                return false;

            Vector3 clashPos = exactImpactPoint.sqrMagnitude > 0.01f
                ? exactImpactPoint
                : (transform.position + transform.forward * 0.75f + Vector3.up * 1.28f);

            float diffMult = GraphicsSettingsManager.Instance != null ? GraphicsSettingsManager.Instance.GetIncomingDamageMultiplier() : 1f;
            float scaledDamage = rawDamage * diffMult;

            Vector3 toAttacker = attackerPos - transform.position;
            toAttacker.y = 0f;
            bool facingAttacker = toAttacker.sqrMagnitude < 0.05f || Vector3.Dot(transform.forward, toAttacker.normalized) > -0.18f;

            // Guard, Timed Steel Deflect, & Physical Guard Skid!
            if (!unblockablePerilous && IsGuardingNow && facingAttacker)
            {
                bool isTimedDeflect = (Time.time - _guardStartTime) <= 0.28f;
                if (isTimedDeflect)
                {
                    CancelUpperBodyOverlays();
                    DeflectsLanded++;
                    _guardCounterWindowTimer = 0.90f;
                    SpendStamina(6f);
                    _playerHitFlash = 0.85f;
                    _playerHitFlashColor = new Color(5.0f, 3.8f, 1.3f, 1f);
                    ApplyBattleWear(_battleWearAmount);
                    _state = GladiatorState.DeflectRecoil;
                    _stateTimer = 0f;
                    _stateDuration = useV2NativeTimings ? 0.62f : 0.46f;

                    if (footIkSolver != null) footIkSolver.TriggerDirectionalHitTilt(attackerPos, 7.5f);
                    if (animator != null)
                    {
                        _desiredAnimBaseSpeed = useV2NativeTimings ? 1.05f : 1.45f;
                        animator.CrossFadeInFixedTime(StateDeflect, 0.08f, 0);
                    }
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayDeflect();
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.TriggerHitstop(useV2NativeTimings ? 0.055f : 0.088f, 0.02f);
                        CombatFeelDirector.Instance.ShakeCamera(0.52f);
                        CombatFeelDirector.Instance.TriggerRumble(0.55f, 0.85f, 0.16f);
                        CombatFeelDirector.Instance.SpawnDeflectSparks(clashPos - transform.right * 0.16f, 22, (transform.forward - transform.right * 0.35f + Vector3.up * 0.6f).normalized);
                        CombatFeelDirector.Instance.SpawnDeflectSparks(clashPos + transform.right * 0.16f, 22, (transform.forward + transform.right * 0.35f + Vector3.up * 0.6f).normalized);
                        CombatFeelDirector.Instance.SpawnWorldPopup(clashPos + Vector3.up * 0.35f, "X-GUARD DEFLECT!", new Color(1.0f, 0.88f, 0.36f), 1.24f);
                    }
                    if (CombatVfxPool.Instance != null)
                    {
                        CombatVfxPool.Instance.SpawnClashLight(clashPos, new Color(1.0f, 0.92f, 0.56f), 12.5f, 6.6f, 0.15f);
                        CombatVfxPool.Instance.SpawnShockwaveRing(clashPos, endRadius: 2.9f, duration: 0.19f, fieryInferno: false, heightScale: 0.72f);
                    }
                    if (cameraController != null) cameraController.TriggerFovPunch(-3.2f, 0.18f);
                    if (boss != null)
                        boss.ReceiveDeflectPostureDamage(38f, interruptAttack: knockbackPoise <= 1.35f);
                    return false;
                }

                float blockDrain = (config != null ? config.guardStaminaDrainOnHit : 18f) * knockbackPoise;
                float chipDamage = scaledDamage * 0.25f;
                _hp = Mathf.Max(0f, _hp - chipDamage);
                TotalDamageTaken += chipDamage;

                if (_hp <= 0.01f)
                {
                    EnterDeath();
                    return true;
                }

                if (_stamina <= blockDrain)
                {
                    CancelUpperBodyOverlays();
                    _stamina = 0f;
                    _staminaRegenCooldown = 1.35f;
                    _state = GladiatorState.GuardBroken;
                    _stateTimer = 0f;
                    _stateDuration = useV2NativeTimings ? 1.08f : 1.05f;

                    if (footIkSolver != null) footIkSolver.TriggerDirectionalHitTilt(attackerPos, 15f);
                    if (animator != null)
                    {
                        _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.15f;
                        animator.CrossFadeInFixedTime(StateGuardBreak, 0.10f, 0);
                    }
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayGuardBreak();
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.TriggerHitstop(0.078f, 0.03f);
                        CombatFeelDirector.Instance.ShakeCamera(0.62f);
                        CombatFeelDirector.Instance.TriggerRumble(0.75f, 0.65f, 0.24f);
                        CombatFeelDirector.Instance.SpawnDeflectSparks(clashPos, 24, Vector3.up);
                    }
                    OnStaminaExhaustedAttempt?.Invoke();
                }
                else
                {
                    // Physical Braced Guard Impact Skid + Opens 0.70s Guard Counter Window!
                    SpendStamina(blockDrain);
                    _guardCounterWindowTimer = 0.85f;
                    _playerHitFlash = 0.55f;
                    _playerHitFlashColor = new Color(3.8f, 2.8f, 1.1f, 1f);
                    ApplyBattleWear(_battleWearAmount);
                    _state = GladiatorState.GuardSkid;
                    _stateTimer = 0f;
                    _stateDuration = 0.28f;
                    _skidDir = toAttacker.sqrMagnitude > 0.05f ? -toAttacker.normalized : -transform.forward;

                    if (footIkSolver != null) footIkSolver.TriggerDirectionalHitTilt(attackerPos, 10.5f);
                    if (AudioDirector.Instance != null) AudioDirector.Instance.PlayGuard();
                    if (CombatFeelDirector.Instance != null)
                    {
                        CombatFeelDirector.Instance.TriggerHitstop(0.052f, 0.04f);
                        CombatFeelDirector.Instance.ShakeCamera(0.34f);
                        CombatFeelDirector.Instance.TriggerRumble(0.38f, 0.28f, 0.12f);
                        CombatFeelDirector.Instance.SpawnHitSparks(clashPos - transform.right * 0.14f, 12, spawnBlood: false, directionalSpray: (_skidDir + Vector3.up * 0.6f).normalized);
                        CombatFeelDirector.Instance.SpawnHitSparks(clashPos + transform.right * 0.14f, 12, spawnBlood: false, directionalSpray: (_skidDir + Vector3.up * 0.6f).normalized);
                        CombatFeelDirector.Instance.SpawnFootstepDust(transform.position + Vector3.up * 0.05f, 7);
                    }
                }
                return true;
            }

            // Poise Hyper-Armor check
            if (!unblockablePerilous && HasPoiseHyperArmor && _hp > scaledDamage * 0.65f + 1f)
            {
                float armoredDmg = scaledDamage * 0.65f;
                _hp = Mathf.Max(1f, _hp - armoredDmg);
                TotalDamageTaken += armoredDmg;
                AddBattleWear(0.10f);
                if (footIkSolver != null) footIkSolver.TriggerDirectionalHitTilt(attackerPos, 8.5f);
                if (AudioDirector.Instance != null)
                {
                    AudioDirector.Instance.PlayHit();
                    AudioDirector.Instance.PlayArmorClankAt(transform.position, 0.62f);
                }
                if (CombatFeelDirector.Instance != null)
                {
                    CombatFeelDirector.Instance.ShakeCamera(0.34f);
                    CombatFeelDirector.Instance.TriggerRumble(0.45f, 0.35f, 0.12f);
                    CombatFeelDirector.Instance.SpawnHitSparks(clashPos, 18, spawnBlood: true, directionalSpray: -toAttacker.normalized);
                }
                return true;
            }

            // Unblocked Hit with Directional Recoil & Stretched Blood Spray!
            CancelUpperBodyOverlays();
            StopAllSlashTrails();

            _hp = Mathf.Max(0f, _hp - scaledDamage);
            TotalDamageTaken += scaledDamage;
            _playerHitFlash = 0.95f;
            _playerHitFlashColor = new Color(4.6f, 0.85f, 0.55f, 1f);
            AddBattleWear(0.14f);

            Vector3 sprayDir = toAttacker.sqrMagnitude > 0.05f ? -toAttacker.normalized : -transform.forward;
            if (footIkSolver != null) footIkSolver.TriggerDirectionalHitTilt(attackerPos, 14f);
            if (cameraController != null) cameraController.TriggerDirectionalKick(new Vector2(2.4f, sprayDir.x * 2.0f));
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.PlayHit();
                AudioDirector.Instance.PlayKnightHurt();
                AudioDirector.Instance.PlayArmorClankAt(transform.position, knockbackPoise >= 1.35f ? 0.90f : 0.66f);
            }
            if (CombatFeelDirector.Instance != null)
            {
                CombatFeelDirector.Instance.PingDirectionalThreat(attackerPos, new Color(1.0f, 0.14f, 0.12f), 1.25f);
                if (_hp > 0.01f)
                    CombatFeelDirector.Instance.TriggerHitstop(knockbackPoise >= 1.35f ? 0.082f : 0.058f, 0.03f);
                CombatFeelDirector.Instance.ShakeCamera(knockbackPoise >= 1.35f ? 0.68f : 0.48f);
                CombatFeelDirector.Instance.TriggerRumble(0.78f, 0.55f, 0.22f);
                CombatFeelDirector.Instance.SpawnHitSparks(clashPos, 22, spawnBlood: true, directionalSpray: sprayDir);
            }

            if (_hp <= 0.01f)
            {
                EnterDeath();
            }
            else if (knockbackPoise >= 1.35f || unblockablePerilous)
            {
                _state = GladiatorState.HeavyKnockdown;
                _stateTimer = 0f;
                _stateDuration = useV2NativeTimings ? 1.05f : 1.32f;
                if (toAttacker.sqrMagnitude > 0.05f)
                    transform.rotation = Quaternion.LookRotation(toAttacker.normalized, Vector3.up);
                if (animator != null)
                {
                    _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.65f;
                    animator.CrossFadeInFixedTime(StateKnockdownFall, 0.10f, 0);
                }
            }
            else
            {
                _state = GladiatorState.HitStagger;
                _stateTimer = 0f;
                _stateDuration = 0.58f;
                if (animator != null)
                {
                    _desiredAnimBaseSpeed = useV2NativeTimings ? 1.0f : 1.45f;
                    animator.CrossFadeInFixedTime(StateStagger, 0.09f, 0);
                }
            }
            return true;
        }

        private void EnterDeath()
        {
            if (CombatFeelDirector.Instance != null)
                CombatFeelDirector.Instance.CancelHitstopImmediate();
            if (footIkSolver != null)
                footIkSolver.SetAllIkImmediateOff();

            CancelUpperBodyOverlays();
            _hp = 0f;
            _state = GladiatorState.Dead;
            _stateTimer = 0f;
            _desiredAnimBaseSpeed = 1f;
            StopAllSlashTrails();
            if (animator != null)
            {
                animator.speed = 1f;
                if (animator.layerCount > UpperBodyLayerIdx)
                    animator.SetLayerWeight(UpperBodyLayerIdx, 0f);
                animator.CrossFadeInFixedTime(StateDeath, 0.12f, 0);
            }
        }

        private void ReturnToLocomotion(float crossfadeDuration = 0.22f)
        {
            if (_iaidoDrawPending)
            {
                _iaidoDrawPending = false;
                EnsureWeaponsDrawnImmediate();
            }
            _state = GladiatorState.Locomotion;
            _stateTimer = 0f;
            _desiredAnimBaseSpeed = 1f;
            _comboStep = 0;
            if (animator != null)
            {
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(ActiveLocomotionStateHash, crossfadeDuration, 0);
            }
        }

        private void SmoothTrackBossDuringWindup(float maxDegPerSec, float dt)
        {
            if (boss == null || boss.IsDead) return;
            bool locked = cameraController != null && cameraController.IsLockedOn;
            Vector3 toBoss = boss.transform.position - transform.position;
            toBoss.y = 0f;
            if (toBoss.sqrMagnitude < 0.05f) return;
            if (locked || toBoss.magnitude < 6.0f)
            {
                Quaternion goal = Quaternion.LookRotation(toBoss.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, maxDegPerSec * dt);
            }
        }

        private void FaceTargetSmooth(Vector3 targetWorld, float maxDegPerSec, float dt)
        {
            Vector3 dir = targetWorld - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            Quaternion goal = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, maxDegPerSec * dt);
        }

        private Vector3 ComputeCameraRelativeDirection(Vector2 input)
        {
            if (input.sqrMagnitude < 0.01f) return Vector3.zero;
            Transform refT = cameraPivot != null ? cameraPivot : transform;
            Vector3 fwd = refT.forward;
            Vector3 right = refT.right;
            fwd.y = 0f;
            right.y = 0f;
            fwd.Normalize();
            right.Normalize();
            Vector3 combined = fwd * input.y + right * input.x;
            return combined.sqrMagnitude > 1f ? combined.normalized : combined;
        }

        private void ApplyGravityAndBounds(Vector3 horizontalVel, float dt)
        {
            if (_cc == null || !_cc.enabled) return;

            if (_cc.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;
            else
            {
                float grav = (_state == GladiatorState.Jumping && useV2NativeTimings)
                    ? (_verticalVelocity > 0f ? 21.5f : 27.5f)
                    : 24f;
                _verticalVelocity -= grav * dt;
            }

            Vector3 delta = (horizontalVel + Vector3.up * _verticalVelocity) * dt;
            _cc.Move(delta);

            if (_footScuffCooldown > 0f) _footScuffCooldown -= dt;
            Vector3 p = transform.position;
            bool changed = false;

            if (_combatArenaSealed || _postVictoryOpen)
            {
                if (_combatArenaSealed || p.z > -28.0f)
                {
                    if (p.y < 0f) { p.y = 0f; changed = true; }
                    if (p.z > 17.2f && Mathf.Abs(p.x) < 15.2f)
                    {
                        p.z = 17.2f;
                        changed = true;
                    }
                    Vector2 flat = new Vector2(p.x, p.z);
                    bool inSouthGateLane = _postVictoryOpen && p.z < -23.0f && Mathf.Abs(p.x) < 6.4f;
                    if (!inSouthGateLane && flat.magnitude > 26.5f)
                    {
                        flat = flat.normalized * 26.5f;
                        p.x = flat.x;
                        p.z = flat.y;
                        changed = true;
                    }
                }
            }
            else if (!_isScriptedWalking)
            {
                // Keep player on the outer Cloud Stairway until Fog Gate is traversed; respawn cleanly if falling off an amblas edge
                if (p.z > -30.9f)
                {
                    p.z = -30.9f;
                    changed = true;
                }
                if (p.y < -31.5f && !_stairwayFallTriggered)
                {
                    _stairwayFallTriggered = true;
                    _verticalVelocity = 0f;
                    // Pick nearest safe Cloud Stairway landing so respawn feels generous & natural
                    Vector3 landing;
                    if (p.z > -50.0f)
                        landing = new Vector3(0f, 0.12f, -36.5f);
                    else if (p.z > -75.0f)
                        landing = new Vector3(0f, -10.15f, -63.0f);
                    else
                        landing = _preGateSafeSpawn.sqrMagnitude > 0.01f ? _preGateSafeSpawn : new Vector3(0f, -20.20f, -89.2f);

                    if (OnStairwayFell != null)
                    {
                        _inputLocked = true;
                        OnStairwayFell.Invoke(landing);
                    }
                    else
                    {
                        p = landing;
                        _stairwayFallTriggered = false;
                        changed = true;
                    }
                }
            }

            if (arenaPillars != null)
            {
                for (int i = 0; i < arenaPillars.Length; i++)
                {
                    DestructiblePillar pil = arenaPillars[i];
                    if (pil == null || pil.IsBroken) continue;
                    Vector3 diff = p - pil.transform.position;
                    diff.y = 0f;
                    float minR = 1.56f;
                    if (diff.sqrMagnitude < minR * minR && diff.sqrMagnitude > 0.0001f)
                    {
                        Vector3 pushed = pil.transform.position + diff.normalized * minR;
                        p.x = pushed.x;
                        p.z = pushed.z;
                        changed = true;
                    }
                }
            }

            // Solid body-to-body capsule separation from 5.1m Giant Boss (prevents walking/rolling inside Boss torso)
            if (boss != null && !boss.IsDead && _state != GladiatorState.Riposte)
            {
                Vector3 diffB = p - boss.transform.position;
                diffB.y = 0f;
                float minBossR = boss.IsVulnerableToRiposte ? 1.48f : 1.92f;
                if (diffB.sqrMagnitude < minBossR * minBossR && diffB.sqrMagnitude > 0.0001f)
                {
                    Vector3 pushedB = boss.transform.position + diffB.normalized * minBossR;
                    p.x = pushedB.x;
                    p.z = pushedB.z;
                    changed = true;
                }
            }

            if (changed)
            {
                _cc.enabled = false;
                transform.position = p;
                _cc.enabled = true;
            }

            if (_rb != null)
            {
                _rb.MovePosition(transform.position);
                _rb.MoveRotation(transform.rotation);
            }
        }
    }
}
